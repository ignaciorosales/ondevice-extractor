using System.Text.Json;
using Extractor.Core;

namespace Extractor.Core.Tests;

/// <summary>Runs the rules engine over tests/eval/cases.jsonl. Cases marked "rules": false document its limits.</summary>
public class EvalCasesTests
{
    public static TheoryData<string, string?, string?> RuleCases()
    {
        var data = new TheoryData<string, string?, string?>();
        foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "cases.jsonl")))
        {
            var c = JsonDocument.Parse(line).RootElement;
            if (c.GetProperty("rules").GetBoolean())
                data.Add(c.GetProperty("sentence").GetString()!, c.GetProperty("object").GetString(), c.GetProperty("color").GetString());
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(RuleCases))]
    public async Task Rules_handle_case(string sentence, string? obj, string? color)
    {
        var r = await new RuleBasedExtractor().ExtractAsync(sentence);
        Assert.Equal((obj, color), (r.Value!.Object, r.Value.Color));
    }
}
