using Extractor.Core;

namespace Extractor.Core.Tests;

public class PromptBuilderTests
{
    [Fact]
    public void System_then_three_few_shot_turns_then_user()
    {
        var m = PromptBuilder.Build("I want a green ball");

        Assert.Equal(8, m.Count);
        Assert.Equal("system", m[0].Role);
        Assert.Contains("Never guess", m[0].Content);
        for (var i = 1; i < 7; i += 2)
        {
            Assert.Equal("user", m[i].Role);
            Assert.Equal("assistant", m[i + 1].Role);
        }
        Assert.Equal(new ChatMessage("user", "I want a green ball"), m[^1]);
    }

    [Fact]
    public void Few_shot_answers_parse_and_cover_null_color()
    {
        var m = PromptBuilder.Build("x");
        var answers = m.Where(x => x.Role == "assistant").Select(x => OutputParser.Parse(x.Content).Value).ToList();
        Assert.Equal([("square", "blue"), ("car", null), ("bike", "light blue")], answers);
    }

    [Fact]
    public void Schema_is_valid_json() =>
        Assert.Equal("object", System.Text.Json.JsonDocument.Parse(PromptBuilder.JsonSchema).RootElement.GetProperty("type").GetString());
}
