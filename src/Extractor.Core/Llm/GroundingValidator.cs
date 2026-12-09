using System.Text.RegularExpressions;

namespace Extractor.Core;

/// <summary>"Leave it empty rather than guess": a value the sentence doesn't contain (as whole words) is cleared.</summary>
public static class GroundingValidator
{
    public static (string? Object, string? Color, IReadOnlyList<string> Cleared) Ground(string sentence, string? obj, string? color)
    {
        var text = Words(sentence);
        var cleared = new List<string>();
        string? Keep(string name, string? value)
        {
            if (value is null || Regex.IsMatch(text, $@"\b{Regex.Escape(Words(value))}(s|es)?\b")) return value;
            cleared.Add($"{name}={value}");
            return null;
        }
        return (Keep("object", obj), Keep("color", color), cleared);
    }

    /// <summary>Lowercase, non-letters to single spaces: "Dark-Green" → "dark green".</summary>
    internal static string Words(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}]+", " ").Trim();
}
