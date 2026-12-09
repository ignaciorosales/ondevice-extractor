using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Extractor.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.ML.OnnxRuntimeGenAI;

namespace Extractor.Onnx;

/// <summary>
/// <see cref="ITextGenerator"/> on ONNX Runtime GenAI: the only class that touches ONNX.
/// Error boundary: library exceptions become <see cref="ErrorCodes.Inference"/> errors here, keeping the original exception.
/// </summary>
public sealed partial class OnnxGenAiTextGenerator(
    string modelPath,
    ILogger<OnnxGenAiTextGenerator>? logger = null,
    string name = "Qwen 0.5B (ONNX)") : ITextGenerator, IDisposable
{
    private readonly ILogger _log = logger ?? NullLogger<OnnxGenAiTextGenerator>.Instance;
    private readonly Lock _loadLock = new();
    private Model? _model;
    private Tokenizer? _tokenizer;
    private volatile bool _guidanceSupported = true;

    public string Name => name;

    /// <summary>False once the runtime reported it can't constrain output to a JSON schema.</summary>
    public bool GuidanceSupported => _guidanceSupported;

    public static bool ModelExists(string path) => File.Exists(Path.Combine(path, "genai_config.json"));

    public Task<Result<string>> GenerateAsync(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct = default) =>
        Task.Run(() => Generate(messages, options, ct), ct);   // inference never runs on the UI thread

    private Result<string> Generate(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct)
    {
        if (!ModelExists(modelPath))
            return new Error(ErrorCodes.ModelMissing, $"Model not found at {modelPath}. Run scripts/get-model.");

        try
        {
            var (model, tokenizer) = Load();

            // The model's own chat template (Qwen's <|im_start|> format) is applied here, not in Core.
            var json = JsonSerializer.Serialize(messages.Select(m => new { role = m.Role, content = m.Content }));
            var prompt = tokenizer.ApplyChatTemplate(null, json, null, true);

            using var input = tokenizer.Encode(prompt);
            using var parameters = new GeneratorParams(model);
            parameters.SetSearchOption("do_sample", false);   // greedy: same sentence, same answer
            if (options.JsonSchema is { } schema && _guidanceSupported)
                parameters.SetGuidance("json_schema", schema);

            var sw = Stopwatch.StartNew();
            using var generator = new Generator(model, parameters);
            generator.AppendTokenSequences(input);

            var tokens = new List<int>(options.MaxNewTokens);
            while (!generator.IsDone() && tokens.Count < options.MaxNewTokens)
            {
                ct.ThrowIfCancellationRequested();
                generator.GenerateNextToken();
                tokens.Add(generator.GetNextTokens()[0]);
            }

            LogGenerated(_log, (int)generator.TokenCount() - tokens.Count, tokens.Count, sw.ElapsedMilliseconds, tokens.Count / Math.Max(sw.Elapsed.TotalSeconds, 1e-3));
            return Result<string>.Ok(tokenizer.Decode(CollectionsMarshal.AsSpan(tokens)));
        }
        catch (OperationCanceledException)
        {
            throw;   // cancellation is not a failure: the caller asked for it
        }
        catch (OnnxRuntimeGenAIException ex) when (_guidanceSupported && ex.Message.Contains("Guidance is unavailable"))
        {
            // The Android build of ORT GenAI 0.20 ships without guidance (the Windows one has it).
            // Constrained output is optional: the parser and grounding check still protect us. Retry once without it.
            _guidanceSupported = false;
            LogGuidanceUnavailable(_log);
            return Generate(messages, options, ct);
        }
        catch (Exception ex)
        {
            LogInferenceFailed(_log, ex, modelPath);
            return new Error(ErrorCodes.Inference, $"The model failed to run: {ex.Message}", ex);
        }
    }

    /// <summary>Loads once. A failed load caches nothing, so the next call retries (a Lazy would cache the exception).</summary>
    private (Model, Tokenizer) Load()
    {
        lock (_loadLock)
        {
            if (_model is not null) return (_model, _tokenizer!);

            var sw = Stopwatch.StartNew();
            var model = new Model(modelPath);
            try
            {
                _tokenizer = new Tokenizer(model);
            }
            catch
            {
                model.Dispose();
                throw;
            }
            _model = model;
            LogModelLoaded(_log, modelPath, sw.ElapsedMilliseconds);
            return (_model, _tokenizer);
        }
    }

    public void Dispose()
    {
        lock (_loadLock)
        {
            _tokenizer?.Dispose();
            _model?.Dispose();
            _tokenizer = null;
            _model = null;
        }
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Model loaded from {ModelPath} in {ElapsedMs} ms")]
    private static partial void LogModelLoaded(ILogger logger, string modelPath, long elapsedMs);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "Prompt {PromptTokens} tokens + generated {Tokens} tokens in {ElapsedMs} ms ({TokensPerSecond:F1} generated tok/s, prompt processing included)")]
    private static partial void LogGenerated(ILogger logger, int promptTokens, int tokens, long elapsedMs, double tokensPerSecond);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "JSON-schema guidance is unavailable in this ONNX Runtime GenAI build; continuing without constrained output")]
    private static partial void LogGuidanceUnavailable(ILogger logger);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Error, Message = "Inference failed (model at {ModelPath})")]
    private static partial void LogInferenceFailed(ILogger logger, Exception exception, string modelPath);
}
