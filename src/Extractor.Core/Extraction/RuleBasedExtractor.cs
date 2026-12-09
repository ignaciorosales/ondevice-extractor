using System.Diagnostics;

namespace Extractor.Core;

/// <summary>
/// Baseline and fallback: a color word list, and the first noun after an article.
/// ponytail: naive heuristic (no POS tagging); the eval cases show where it stops working.
/// </summary>
public sealed class RuleBasedExtractor : IExtractor
{
    private static readonly HashSet<string> Colors =
    [
        "red", "orange", "yellow", "green", "blue", "purple", "violet", "pink", "brown", "black", "white",
        "gray", "grey", "silver", "gold", "beige", "cyan", "magenta", "turquoise", "navy", "teal", "maroon",
    ];
    private static readonly HashSet<string> Shades = ["light", "dark", "pale", "bright", "deep"];
    private static readonly HashSet<string> Articles = ["a", "an", "the", "some", "my", "one"];

    public string Name => "Rules";

    public Task<Result<Extraction>> ExtractAsync(string sentence, CancellationToken ct = default)
    {
        var input = Input.Validate(sentence);
        if (!input.IsSuccess) return Task.FromResult<Result<Extraction>>(input.Error!);

        var sw = Stopwatch.StartNew();
        var words = GroundingValidator.Words(input.Value!).Split(' ');

        string? color = null;
        var c = Array.FindIndex(words, Colors.Contains);
        if (c >= 0) color = c > 0 && Shades.Contains(words[c - 1]) ? $"{words[c - 1]} {words[c]}" : words[c];

        string? obj = null;
        var a = Array.FindIndex(words, Articles.Contains);
        if (a >= 0) obj = words.Skip(a + 1).FirstOrDefault(w => !Colors.Contains(w) && !Shades.Contains(w));

        return Task.FromResult(Result<Extraction>.Ok(new Extraction(obj, color, Name, sw.Elapsed)));
    }
}
