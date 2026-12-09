using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Extractor.Core;
using Microsoft.Extensions.Logging;

namespace Extractor.App;

public partial class MainViewModel : ObservableObject
{
	readonly ILogger<MainViewModel> _log;

	public MainViewModel(IEnumerable<IExtractor> extractors, ILogger<MainViewModel> log)
	{
		_log = log;
		Extractors = [.. extractors];
		Selected = Extractors[0];
		ModelMissing = !Extractors.Any(e => e is LlmExtractor);
	}

	public IReadOnlyList<IExtractor> Extractors { get; }
	public bool ModelMissing { get; }

	[ObservableProperty] public partial IExtractor Selected { get; set; }
	[ObservableProperty] public partial string Sentence { get; set; } = "";
	[ObservableProperty] public partial string? Object { get; set; }
	[ObservableProperty] public partial string? Color { get; set; }
	[ObservableProperty] public partial string? Details { get; set; }
	[ObservableProperty] public partial string? ErrorMessage { get; set; }
	[ObservableProperty] public partial bool HasResult { get; set; }

	// AsyncRelayCommand disables the button while running; inference runs off the UI thread inside the generator.
	[RelayCommand]
	async Task ExtractAsync(CancellationToken ct)
	{
		HasResult = false;
		ErrorMessage = null;

		var result = await Selected.ExtractAsync(Sentence, ct);
		if (!result.IsSuccess)
		{
			var e = result.Error!;
			_log.LogWarning(e.Exception, "{Engine} failed [{Code}] for \"{Sentence}\": {Message}", Selected.Name, e.Code, Sentence, e.Message);
			ErrorMessage = e.Message;
			return;
		}

		var x = result.Value!;
		_log.LogInformation("{Engine} \"{Sentence}\" → object={Object} color={Color} in {Ms} ms. Raw: {Raw}",
			x.Engine, Sentence, x.Object, x.Color, (int)x.Elapsed.TotalMilliseconds, x.RawOutput);
		Object = x.Object ?? "(empty)";
		Color = x.Color ?? "(empty)";
		Details = $"{x.Engine} · {x.Elapsed.TotalMilliseconds:N0} ms";
		HasResult = true;
	}
}
