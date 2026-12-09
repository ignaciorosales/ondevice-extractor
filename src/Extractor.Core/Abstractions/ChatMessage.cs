namespace Extractor.Core;

/// <summary>Role is "system", "user" or "assistant".</summary>
public sealed record ChatMessage(string Role, string Content);
