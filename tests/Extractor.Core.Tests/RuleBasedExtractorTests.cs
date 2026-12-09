using Extractor.Core;

namespace Extractor.Core.Tests;

public class RuleBasedExtractorTests
{
    private readonly RuleBasedExtractor _rules = new();

    [Theory]
    [InlineData("I want a blue square", "square", "blue")]
    [InlineData("I want a car", "car", null)]
    [InlineData("Give me a light blue bike", "bike", "light blue")]
    [InlineData("I'd like a dark-green mug, please.", "mug", "dark green")]
    [InlineData("Something red", null, "red")]
    [InlineData("Hello there", null, null)]
    public async Task Extracts_known_colors_and_object_after_article(string sentence, string? obj, string? color)
    {
        var r = await _rules.ExtractAsync(sentence);
        Assert.True(r.IsSuccess);
        Assert.Equal((obj, color), (r.Value!.Object, r.Value.Color));
        Assert.Equal(_rules.Name, r.Value.Engine);
    }

    [Theory]
    [InlineData("", ErrorCodes.EmptyInput)]
    [InlineData("   ", ErrorCodes.EmptyInput)]
    public async Task Validates_input(string sentence, string code) =>
        Assert.Equal(code, (await _rules.ExtractAsync(sentence)).Error!.Code);

    [Fact]
    public async Task Rejects_long_input() =>
        Assert.Equal(ErrorCodes.InputTooLong, (await _rules.ExtractAsync(new string('a', 201))).Error!.Code);
}
