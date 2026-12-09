namespace Extractor.Core;

/// <summary>
/// The runtime switch point. Each runtime applies its own model's chat template,
/// so Core stays runtime- and model-agnostic.
/// </summary>
public interface ITextGenerator
{
    string Name { get; }
    Task<Result<string>> GenerateAsync(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct = default);
}
