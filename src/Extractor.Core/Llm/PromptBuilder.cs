namespace Extractor.Core;

public static class PromptBuilder
{
    public const string System =
        """Extract the object and its color from the sentence. Return JSON {"object": string|null, "color": string|null}. Use null if a field is not stated. Never guess.""";

    public const string JsonSchema =
        """{"type":"object","properties":{"object":{"type":["string","null"]},"color":{"type":["string","null"]}},"required":["object","color"],"additionalProperties":false}""";

    private static readonly (string User, string Assistant)[] Shots =
    [
        ("I want a blue square", """{"object": "square", "color": "blue"}"""),
        ("I want a car", """{"object": "car", "color": null}"""),
        ("Give me a light blue bike", """{"object": "bike", "color": "light blue"}"""),
    ];

    public static IReadOnlyList<ChatMessage> Build(string sentence) =>
    [
        new("system", System),
        .. Shots.SelectMany(s => new ChatMessage[] { new("user", s.User), new("assistant", s.Assistant) }),
        new("user", sentence),
    ];
}
