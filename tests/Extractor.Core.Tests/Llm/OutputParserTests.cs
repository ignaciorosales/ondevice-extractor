using Extractor.Core;

namespace Extractor.Core.Tests;

public class OutputParserTests
{
    [Theory]
    [InlineData("""{"object": "square", "color": "blue"}""", "square", "blue")]
    [InlineData("""{"object": "car", "color": null}""", "car", null)]
    [InlineData("""{"object": null, "color": null}""", null, null)]
    [InlineData("""{"object": "Bike", "color": "Light Blue"}""", "bike", "light blue")]
    [InlineData("""Sure! {"object": "cup", "color": "red"} hope that helps""", "cup", "red")]
    [InlineData("```json\n{\"object\": \"cup\", \"color\": \"red\"}\n```", "cup", "red")]
    [InlineData("""{"object": "  ", "color": ""}""", null, null)]
    [InlineData("""{"color": "red"}""", null, "red")]
    [InlineData("""{"object": ["blue pen", "red pencil"], "color": ["blue", "red"]}""", "blue pen", "blue")]   // several → the first
    [InlineData("""{"object": [], "color": [null]}""", null, null)]
    public void Parses_json_tolerantly(string raw, string? obj, string? color)
    {
        var r = OutputParser.Parse(raw);
        Assert.True(r.IsSuccess);
        Assert.Equal((obj, color), r.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("I don't know")]
    [InlineData("""{"object": "cup", """)]
    [InlineData("""{"object": 42, "color": "red"}""")]
    [InlineData("""["cup", "red"]""")]
    [InlineData("""{"object": [42], "color": "red"}""")]
    public void Unparseable_keeps_raw_output(string raw)
    {
        var r = OutputParser.Parse(raw);
        Assert.False(r.IsSuccess);
        Assert.Equal(ErrorCodes.Unparseable, r.Error!.Code);
        Assert.Contains(raw, r.Error.Message);
    }
}
