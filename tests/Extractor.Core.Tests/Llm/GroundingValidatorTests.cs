using Extractor.Core;

namespace Extractor.Core.Tests;

public class GroundingValidatorTests
{
    [Theory]
    [InlineData("I want a blue square", "square", "blue", "square", "blue")]
    [InlineData("I want a car", "car", "red", "car", null)]          // guessed color cleared
    [InlineData("I want a blue thing", "square", "blue", null, "blue")]
    [InlineData("A LIGHT BLUE Bike", "bike", "light blue", "bike", "light blue")]
    [InlineData("two red cars", "car", "red", "car", "red")]          // plural in sentence
    [InlineData("I want a carpet", "car", null, null, null)]          // whole words only
    [InlineData("anything", null, null, null, null)]
    public void Keeps_only_values_present_in_sentence(string sentence, string? obj, string? color, string? expObj, string? expColor)
    {
        var (o, c, _) = GroundingValidator.Ground(sentence, obj, color);
        Assert.Equal((expObj, expColor), (o, c));
    }

    [Fact]
    public void Reports_cleared_values()
    {
        var (_, _, cleared) = GroundingValidator.Ground("I want a car", "car", "red");
        Assert.Equal(["color=red"], cleared);
    }
}
