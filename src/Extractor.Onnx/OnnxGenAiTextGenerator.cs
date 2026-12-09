using System.Runtime.InteropServices;
using System.Text.Json;
using Extractor.Core;
using Microsoft.ML.OnnxRuntimeGenAI;

namespace Extractor.Onnx;

/// <summary>
/// ITextGenerator on ONNX Runtime GenAI. The model loads lazily, once, on first use.
/// This is the only class that touches ONNX: library exceptions are turned into
/// <see cref="ErrorCodes.Inference"/> errors here, keeping the original exception.
/// </summary>
public sealed class OnnxGenAiTextGenerator(string modelPath, string name = "Qwen 0.5B (ONNX)") : ITextGenerator, IDisposable
{
    private readonly Lazy<(Model Model, Tokenizer Tokenizer)> _loaded = new(() =>
    {
        var model = new Model(modelPath);
        return (model, new Tokenizer(model));
    });

    private volatile bool _guidanceSupported = true;

    public string Name => name;

    /// <summary>False once the runtime reported it can't constrain output to a JSON schema.</summary>
    public bool GuidanceSupported => _guidanceSupported;

    public static bool ModelExists(string path) => File.Exists(Path.Combine(path, "genai_config.json"));

    public Task<Result<string>> GenerateAsync(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct = default) =>
        Task.Run(() => Generate(messages, options, ct), ct);

    private Result<string> Generate(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct)
    {
        if (!ModelExists(modelPath))
            return new Error(ErrorCodes.ModelMissing, $"Model not found at {modelPath}. Run scripts/get-model.");

        try
        {
            var (model, tokenizer) = _loaded.Value;

            // The model's own chat template (Qwen's <|im_start|> format) is applied here, not in Core.
            var json = JsonSerializer.Serialize(messages.Select(m => new { role = m.Role, content = m.Content }));
            var prompt = tokenizer.ApplyChatTemplate(null, json, null, true);

            using var input = tokenizer.Encode(prompt);
            using var parameters = new GeneratorParams(model);
            parameters.SetSearchOption("do_sample", false);   // greedy: same sentence, same answer
            if (options.JsonSchema is { } schema && _guidanceSupported)
                parameters.SetGuidance("json_schema", schema);

            using var generator = new Generator(model, parameters);
            generator.AppendTokenSequences(input);

            var tokens = new List<int>(options.MaxNewTokens);
            while (!generator.IsDone() && tokens.Count < options.MaxNewTokens)
            {
                ct.ThrowIfCancellationRequested();
                generator.GenerateNextToken();
                tokens.Add(generator.GetNextTokens()[0]);
            }

            return Result<string>.Ok(tokenizer.Decode(CollectionsMarshal.AsSpan(tokens)));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (OnnxRuntimeGenAIException ex) when (_guidanceSupported && ex.Message.Contains("Guidance is unavailable"))
        {
            // The Android build of ORT GenAI 0.20 ships without guidance (the Windows one has it).
            // Constrained output is optional: the parser and grounding check still protect us. Retry once without it.
            _guidanceSupported = false;
            return Generate(messages, options, ct);
        }
        catch (Exception ex)
        {
            return new Error(ErrorCodes.Inference, $"Inference failed: {ex.Message}", ex);
        }
    }

    public void Dispose()
    {
        if (!_loaded.IsValueCreated) return;
        _loaded.Value.Tokenizer.Dispose();
        _loaded.Value.Model.Dispose();
    }
}
