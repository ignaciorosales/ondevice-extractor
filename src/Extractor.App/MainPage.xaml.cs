using System.Diagnostics;
using Extractor.Onnx;

namespace Extractor.App;

// SPIKE (A1): proves the model loads and generates on the emulator. Replaced by MVVM in A2.
public partial class MainPage : ContentPage
{
	const string Schema = """{"type":"object","properties":{"object":{"type":["string","null"]},"color":{"type":["string","null"]}},"required":["object","color"],"additionalProperties":false}""";
	const string System = "Extract the object and its color from the sentence. Return JSON {\"object\": string|null, \"color\": string|null}. Use null if a field is not stated. Never guess.";

	readonly OnnxGenAiTextGenerator _gen = new(Path.Combine(
		Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath, "models", "qwen2.5-0.5b-instruct-int4"));

	public MainPage()
	{
		InitializeComponent();
	}

	private async void OnCounterClicked(object? sender, EventArgs e)
	{
		CounterBtn.Text = "Running…";
		var lines = new List<string>();
		foreach (var schema in new[] { false, true })
		foreach (var s in new[] { "I want a blue square", "I want a brown car", "I want a car" })
		{
			var sw = Stopwatch.StartNew();
			var r = await _gen.GenerateAsync([new("system", System), new("user", s)], new(64, schema ? Schema : null));
			var line = $"schema={schema} {s} -> {(r.IsSuccess ? r.Value : r.Error)} ({sw.ElapsedMilliseconds} ms)";
			Console.WriteLine("SPIKE " + line);
			lines.Add(line);
		}
		CounterBtn.Text = string.Join("\n", lines);
	}
}
