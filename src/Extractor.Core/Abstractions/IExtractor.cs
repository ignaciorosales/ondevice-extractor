namespace Extractor.Core;

/// <summary>Sentence → fields. Implemented by the LLM pipeline and by the rules baseline.</summary>
public interface IExtractor
{
    string Name { get; }
    Task<Result<Extraction>> ExtractAsync(string sentence, CancellationToken ct = default);
}
