using Extractor.Core;
using Extractor.Onnx;
using Microsoft.Extensions.Logging;

namespace Extractor.App;

public static class MauiProgram
{
	/// <summary>The app's own external files folder: adb can push here and the app needs no storage permission.</summary>
	static readonly string ModelPath = Path.Combine(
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

#if DEBUG
		builder.Logging.AddDebug();   // → logcat
#endif

		// THE RUNTIME SWITCH: another runtime is another ITextGenerator here (see README "Switching runtimes").
		builder.Services.AddSingleton<ITextGenerator>(new OnnxGenAiTextGenerator(ModelPath));

		// Without the model, only Rules is offered and the page shows how to get it (checked at startup).
		if (OnnxGenAiTextGenerator.ModelExists(ModelPath))
			builder.Services.AddSingleton<IExtractor>(sp =>
			{
				var log = sp.GetRequiredService<ILogger<LlmExtractor>>();
				return new LlmExtractor(sp.GetRequiredService<ITextGenerator>(), m => log.LogInformation("{Grounding}", m));
			});
		builder.Services.AddSingleton<IExtractor, RuleBasedExtractor>();

		builder.Services.AddSingleton<MainViewModel>();
		builder.Services.AddSingleton<MainPage>();

		return builder.Build();
	}
}
