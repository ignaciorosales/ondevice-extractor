using System.Text.Json;

namespace Extractor.Core;

/// <summary>Tolerant: takes the first {...} in the output, so chatter and code fences around it are ignored.</summary>
public static class OutputParser
{
    public static Result<(string? Object, string? Color)> Parse(string raw)
    {
        int start = raw.IndexOf('{'), end = raw.LastIndexOf('}');
        if (start < 0 || end < start) return Fail(raw);
        try
        {
            using var doc = JsonDocument.Parse(raw.AsMemory(start, end - start + 1));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return Fail(raw);
            if (!TryField(doc.RootElement, "object", out var obj) || !TryField(doc.RootElement, "color", out var color)) return Fail(raw);
            return Result<(string?, string?)>.Ok((obj, color));
        }
        catch (JsonException) { return Fail(raw); }
    }

    private static bool TryField(JsonElement root, string name, out string? value)
    {
        value = null;
        if (!root.TryGetProperty(name, out var e)) return true;
        if (e.ValueKind == JsonValueKind.Array)   // several objects → the first (PLAN §4)
        {
            if (e.GetArrayLength() == 0) return true;
            e = e[0];
        }
        if (e.ValueKind == JsonValueKind.Null) return true;
        if (e.ValueKind != JsonValueKind.String) return false;
        var s = e.GetString()!.Trim().ToLowerInvariant();
        value = s.Length == 0 ? null : s;
        return true;
    }

    private static Error Fail(string raw) => new(ErrorCodes.Unparseable, $"Model output is not the expected JSON: {raw}");
}
