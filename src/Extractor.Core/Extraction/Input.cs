namespace Extractor.Core;

public static class Input
{
    public const int MaxLength = 200;

    public static Result<string> Validate(string? sentence)
    {
        var s = sentence?.Trim() ?? "";
        if (s.Length == 0) return new Error(ErrorCodes.EmptyInput, "Type a sentence first.");
        if (s.Length > MaxLength) return new Error(ErrorCodes.InputTooLong, $"Keep it under {MaxLength} characters.");
        return Result<string>.Ok(s);
    }
}
