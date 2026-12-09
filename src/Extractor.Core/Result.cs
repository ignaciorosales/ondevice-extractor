namespace Extractor.Core;

public sealed record Error(string Code, string Message, Exception? Exception = null);

public static class ErrorCodes
{
    public const string EmptyInput = nameof(EmptyInput);
    public const string InputTooLong = nameof(InputTooLong);
    public const string ModelMissing = nameof(ModelMissing);
    public const string Inference = nameof(Inference);
    public const string Unparseable = nameof(Unparseable);
}

public readonly record struct Result<T>
{
    private Result(T? value, Error? error) => (Value, Error) = (value, error);

    public T? Value { get; }
    public Error? Error { get; }
    public bool IsSuccess => Error is null;

    public static Result<T> Ok(T value) => new(value, null);
    public static Result<T> Fail(Error error) => new(default, error);

    public static implicit operator Result<T>(Error error) => Fail(error);
}
