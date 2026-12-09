using System.Diagnostics;

namespace Extractor.Core;

/// <summary>validate → prompt → generate → parse → ground. Runtime-agnostic: the model lives behind ITextGenerator.</summary>
/// <param name="log">Receives grounding decisions; the app wires it to ILogger (Core has no dependencies).</param>
public sealed class LlmExtractor(ITextGenerator generator, Action<string>? log = null) : IExtractor
{
    public string Name => generator.Name;

    public async Task<Result<Extraction>> ExtractAsync(string sentence, CancellationToken ct = default)
    {
        var input = Input.Validate(sentence);
        if (!input.IsSuccess) return input.Error!;

        var sw = Stopwatch.StartNew();
        var raw = await generator.GenerateAsync(
            PromptBuilder.Build(input.Value!), new GenerationOptions(JsonSchema: PromptBuilder.JsonSchema), ct);
        if (!raw.IsSuccess) return raw.Error!;

        var parsed = OutputParser.Parse(raw.Value!);
        if (!parsed.IsSuccess) return parsed.Error!;

        var (obj, color, cleared) = GroundingValidator.Ground(input.Value!, parsed.Value.Object, parsed.Value.Color);
        if (cleared.Count > 0) log?.Invoke($"Grounding cleared {string.Join(", ", cleared)} for \"{input.Value}\"");

        return Result<Extraction>.Ok(new Extraction(obj, color, Name, sw.Elapsed, raw.Value));
    }
}
