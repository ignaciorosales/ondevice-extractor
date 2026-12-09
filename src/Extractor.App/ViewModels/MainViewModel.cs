using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Extractor.Core;
using Microsoft.Extensions.Logging;

namespace Extractor.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ILogger<MainViewModel> _log;

    public MainViewModel(IEnumerable<IExtractor> extractors, ILogger<MainViewModel> log)
    {
        _log = log;
        Engines = [.. extractors.Select(e => new EngineOption(e))];
        Engines[0].IsSelected = true;
        ModelMissing = !Engines.Any(e => e.Extractor is LlmExtractor);
    }

    /// <summary>
    /// One tap each: the brief's three examples, then the hard cases (shades, unlisted colors, two objects,
    /// negation, another language) and sentences with nothing to extract. Same sentences as tests/eval/cases.jsonl.
    /// </summary>
    public IReadOnlyList<string> Examples { get; } =
    [
        "I want a blue square", "I want a brown car", "I want a car",
        "Give me a light blue bike", "I'd like a dark-green mug, please.", "I want a crimson scarf",
        "I want a blue pen and a red pencil", "I want a car, but not a red one", "Quiero un coche azul",
        "Something red", "Hello, how are you?",
    ];

    public IReadOnlyList<EngineOption> Engines { get; }
    public bool ModelMissing { get; }
    private IExtractor Engine => Engines.First(e => e.IsSelected).Extractor;

    [ObservableProperty] public partial string Sentence { get; set; } = "";
    [ObservableProperty] public partial bool IsBusy { get; set; }

    // Result card
    [ObservableProperty] public partial bool HasResult { get; set; }
    [ObservableProperty] public partial string? ObjectText { get; set; }
    [ObservableProperty] public partial string? ColorText { get; set; }
    [ObservableProperty] public partial Color? Swatch { get; set; }
    [ObservableProperty] public partial Color? SwatchInk { get; set; }
    [ObservableProperty] public partial string? Details { get; set; }
    [ObservableProperty] public partial string? RawOutput { get; set; }
    [ObservableProperty] public partial bool ShowRaw { get; set; }

    // Error card
    [ObservableProperty] public partial bool HasError { get; set; }
    [ObservableProperty] public partial string? ErrorTitle { get; set; }
    [ObservableProperty] public partial string? ErrorMessage { get; set; }

    [RelayCommand]
    private void SelectEngine(EngineOption option)
    {
        foreach (var e in Engines) e.IsSelected = e == option;
        HasResult = HasError = false;
    }

    [RelayCommand]
    private Task UseExample(string example)
    {
        if (IsBusy) return Task.CompletedTask; // ExecuteAsync skips the command's own guard against overlapping runs
        Sentence = example;
        return ExtractCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void ToggleRaw() => ShowRaw = !ShowRaw;

    // AsyncRelayCommand disables the button while running; the generator runs inference off the UI thread.
    [RelayCommand]
    private async Task ExtractAsync(CancellationToken ct)
    {
        HasResult = HasError = ShowRaw = false;
        IsBusy = true;
        var engine = Engine;
        try
        {
            var result = await engine.ExtractAsync(Sentence, ct);
            if (result.IsSuccess) ShowResult(result.Value!);
            else ShowFailure(engine, result.Error!);
        }
        catch (OperationCanceledException)
        {
            LogCancelled(_log, engine.Name);
        }
        catch (Exception ex)
        {
            // Last resort: expected failures arrive as Result values, so getting here means a bug. Log it, don't crash.
            LogUnexpected(_log, ex, engine.Name);
            ShowError("Something went wrong", "Please try again. The details were logged.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowResult(Extraction x)
    {
        LogExtracted(_log, x.Engine, x.Object is not null, x.Color is not null, (long)x.Elapsed.TotalMilliseconds);
        LogExtractedDetail(_log, Sentence, x.Object, x.Color, x.RawOutput);

        ObjectText = x.Object ?? NotStated;
        ColorText = x.Color ?? NotStated;
        Swatch = ToSwatch(x.Color);
        // Text on the color tile: dark on light colors (yellow, white), white otherwise.
        SwatchInk = Swatch is { } s && 0.2126 * s.Red + 0.7152 * s.Green + 0.0722 * s.Blue > 0.6 ? Color.FromArgb("#111114") : Color.FromArgb("#F4F4F7");
        Details = $"{x.Engine} · {FormatElapsed(x.Elapsed)} · on-device";
        RawOutput = x.RawOutput;
        HasResult = true;
    }

    private void ShowFailure(IExtractor engine, Error error)
    {
        if (error.Exception is not null) LogFailedWithException(_log, error.Exception, engine.Name, error.Code);
        else LogFailed(_log, engine.Name, error.Code);

        var title = error.Code switch
        {
            ErrorCodes.EmptyInput or ErrorCodes.InputTooLong => "Check the sentence",
            ErrorCodes.Unparseable => "Couldn't read the model's answer",
            ErrorCodes.ModelMissing => "Model not available",
            ErrorCodes.Inference => "The model failed to run",
            _ => "Something went wrong",
        };
        ShowError(title, error.Message);
    }

    private void ShowError(string title, string message) => (ErrorTitle, ErrorMessage, HasError) = (title, message, true);

    // The brief: an empty field means "not stated". The page styles this value as an empty slot.
    private const string NotStated = "not stated";

    // CSS names cover most colors ("light blue" -> lightblue, "dark-green" -> darkgreen). CSS "brown" is #A52A2A,
    // which reads as red, so it gets a brown people recognise. No swatch for names CSS doesn't know ("azul").
    private static Color? ToSwatch(string? color) => color switch
    {
        null => null,
        "brown" => Color.FromArgb("#8B5A2B"),
        _ => Color.TryParse(color.Replace(" ", "").Replace("-", ""), out var c) ? c : null,
    };

    private static string FormatElapsed(TimeSpan t) => t.TotalSeconds >= 1 ? $"{t.TotalSeconds:F1} s" : $"{t.TotalMilliseconds:F0} ms";

    // Information logs carry metadata only; the user's text and the raw output are Debug (personal data stays out of release logs).
    [LoggerMessage(EventId = 2001, Level = LogLevel.Information, Message = "Extracted with {Engine}: object={HasObject} color={HasColor} in {ElapsedMs} ms")]
    private static partial void LogExtracted(ILogger logger, string engine, bool hasObject, bool hasColor, long elapsedMs);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Debug, Message = "\"{Sentence}\" -> object={Object} color={Color}; raw output: {RawOutput}")]
    private static partial void LogExtractedDetail(ILogger logger, string sentence, string? @object, string? color, string? rawOutput);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Warning, Message = "{Engine} failed: {Code}")]
    private static partial void LogFailed(ILogger logger, string engine, string code);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Error, Message = "{Engine} failed: {Code}")]
    private static partial void LogFailedWithException(ILogger logger, Exception exception, string engine, string code);

    [LoggerMessage(EventId = 2005, Level = LogLevel.Information, Message = "{Engine} extraction cancelled")]
    private static partial void LogCancelled(ILogger logger, string engine);

    [LoggerMessage(EventId = 2006, Level = LogLevel.Error, Message = "Unexpected error in {Engine} extraction")]
    private static partial void LogUnexpected(ILogger logger, Exception exception, string engine);
}
