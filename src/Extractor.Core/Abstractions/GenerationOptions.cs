namespace Extractor.Core;

/// <summary>JsonSchema is optional: runtimes that can't constrain output ignore it.</summary>
public sealed record GenerationOptions(int MaxNewTokens = 64, string? JsonSchema = null);
