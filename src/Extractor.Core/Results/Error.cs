namespace Extractor.Core;

/// <summary>A failure. <paramref name="Exception"/> is kept when the failure came from external code, for logging.</summary>
public sealed record Error(string Code, string Message, Exception? Exception = null);
