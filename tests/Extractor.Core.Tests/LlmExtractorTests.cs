using Extractor.Core;

namespace Extractor.Core.Tests;

public class LlmExtractorTests
{
    private sealed class FakeGenerator(Func<Result<string>> reply) : ITextGenerator
    {
        public string Name => "Fake";
        public IReadOnlyList<ChatMessage>? Messages;
        public GenerationOptions? Options;
        public int Calls;

        public Task<Result<string>> GenerateAsync(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct = default)
        {
            Calls++;
            (Messages, Options) = (messages, options);
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(reply());
        }
    }

    private static FakeGenerator Replying(string text) => new(() => Result<string>.Ok(text));

    [Fact]
    public async Task Happy_path_passes_prompt_and_schema()
    {
        var gen = Replying("""{"object": "square", "color": "blue"}""");
        var r = await new LlmExtractor(gen).ExtractAsync("  I want a blue square ");

        Assert.True(r.IsSuccess);
        Assert.Equal(("square", "blue"), (r.Value!.Object, r.Value.Color));
        Assert.Equal("Fake", r.Value.Engine);
        Assert.Contains("square", r.Value.RawOutput);
        Assert.Equal("I want a blue square", gen.Messages![^1].Content);
        Assert.Equal(64, gen.Options!.MaxNewTokens);
        Assert.Equal(PromptBuilder.JsonSchema, gen.Options.JsonSchema);
    }

    [Fact]
    public async Task Ungrounded_values_are_cleared()
    {
        var r = await new LlmExtractor(Replying("""{"object": "car", "color": "red"}""")).ExtractAsync("I want a car");
        Assert.Equal(("car", (string?)null), (r.Value!.Object, r.Value.Color));
    }

    [Fact]
    public async Task Unparseable_output_is_an_error_with_raw_output()
    {
        var r = await new LlmExtractor(Replying("no idea")).ExtractAsync("I want a car");
        Assert.Equal(ErrorCodes.Unparseable, r.Error!.Code);
        Assert.Contains("no idea", r.Error.Message);
    }

    [Fact]
    public async Task Generator_errors_pass_through()
    {
        var err = new Error(ErrorCodes.ModelMissing, "no model");
        var r = await new LlmExtractor(new FakeGenerator(() => err)).ExtractAsync("I want a car");
        Assert.Same(err, r.Error);
    }

    [Theory]
    [InlineData("", ErrorCodes.EmptyInput)]
    [InlineData("  ", ErrorCodes.EmptyInput)]
    public async Task Invalid_input_never_reaches_the_model(string sentence, string code)
    {
        var gen = Replying("{}");
        Assert.Equal(code, (await new LlmExtractor(gen).ExtractAsync(sentence)).Error!.Code);
        Assert.Equal(0, gen.Calls);
    }

    [Fact]
    public async Task Long_input_never_reaches_the_model()
    {
        var gen = Replying("{}");
        Assert.Equal(ErrorCodes.InputTooLong, (await new LlmExtractor(gen).ExtractAsync(new string('a', 201))).Error!.Code);
        Assert.Equal(0, gen.Calls);
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new LlmExtractor(Replying("{}")).ExtractAsync("I want a car", cts.Token));
    }
}
