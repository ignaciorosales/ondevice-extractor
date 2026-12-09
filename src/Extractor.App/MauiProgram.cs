using Extractor.App.Logging;
using Extractor.App.ViewModels;
using Extractor.App.Views;
using Extractor.Core;
using Extractor.Onnx;
using Microsoft.Extensions.Logging;

namespace Extractor.App;

public static class MauiProgram
{
    /// <summary>The app's own external files folder: adb can push here and the app needs no storage permission.</summary>
    private static readonly string ModelPath = Path.Combine(
        Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath, "models", "qwen2.5-0.5b-instruct-int4");

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // The page draws its own rounded field around the Entry, so drop Android's underline.
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, _) =>
            handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent));

        // Logging → logcat (adb logcat -s Extractor). Debug builds include the user's text; Release logs metadata only.
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(new LogcatLoggerProvider());
#if DEBUG
        builder.Logging.SetMinimumLevel(LogLevel.Debug);
#else
        builder.Logging.SetMinimumLevel(LogLevel.Information);
#endif

        // THE RUNTIME SWITCH: another runtime is another project with its own Add…() call here (README "Switching runtimes").
        builder.Services.AddOnnxGenAiTextGenerator(ModelPath);

        // Without the model only Rules is offered, and the page explains how to get it (checked at startup).
        if (OnnxGenAiTextGenerator.ModelExists(ModelPath))
            builder.Services.AddSingleton<IExtractor>(sp =>
            {
                var log = sp.GetRequiredService<ILogger<LlmExtractor>>();
                return new LlmExtractor(sp.GetRequiredService<ITextGenerator>(), m => log.LogDebug("{Grounding}", m));
            });
        builder.Services.AddSingleton<IExtractor, RuleBasedExtractor>();

        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainPage>();

        var app = builder.Build();
        GlobalExceptionHandlers.Register(app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Unhandled"));
        return app;
    }
}
