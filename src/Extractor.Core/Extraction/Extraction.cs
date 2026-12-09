namespace Extractor.Core;

/// <summary>Extracted fields. A null field means "not stated in the sentence".</summary>
public sealed record Extraction(string? Object, string? Color, string Engine, TimeSpan Elapsed, string? RawOutput = null);
