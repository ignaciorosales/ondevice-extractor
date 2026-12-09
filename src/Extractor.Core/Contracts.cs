namespace Extractor.Core;

/// <summary>Extracted fields. A null field means "not stated in the sentence".</summary>
public sealed record Extraction(string? Object, string? Color, string Engine, TimeSpan Elapsed, string? RawOutput = null);

/// <summary>Sentence → fields. Implemented by the LLM pipeline and by the rules baseline.</summary>
public interface IExtractor
{
    string Name { get; }
    Task<Result<Extraction>> ExtractAsync(string sentence, CancellationToken ct = default);
}

/// <summary>Role is "system", "user" or "assistant".</summary>
public sealed record ChatMessage(string Role, string Content);

/// <summary>JsonSchema is optional: runtimes that can't constrain output ignore it.</summary>
public sealed record GenerationOptions(int MaxNewTokens = 64, string? JsonSchema = null);

/// <summary>
/// The runtime switch point. Each runtime applies its own model's chat template,
/// so Core stays runtime- and model-agnostic.
/// </summary>
public interface ITextGenerator
{
    string Name { get; }
    Task<Result<string>> GenerateAsync(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct = default);
}
