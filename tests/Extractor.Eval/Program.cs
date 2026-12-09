// Runs tests/eval/cases.jsonl through each engine and prints a markdown accuracy table.
// Usage: dotnet run --project tests/Extractor.Eval -c Release -- [modelPath]
using System.Text.Json;
using Extractor.Core;
using Extractor.Onnx;

var modelPath = args.Length > 0 ? args[0] : "models/qwen2.5-0.5b-instruct-int4";
var cases = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "cases.jsonl"))
    .Select(l => JsonDocument.Parse(l).RootElement)
    .Select(c => (Sentence: c.GetProperty("sentence").GetString()!, Object: c.GetProperty("object").GetString(), Color: c.GetProperty("color").GetString()))
    .ToList();

using var onnx = new OnnxGenAiTextGenerator(modelPath);
var engines = new List<(string Label, IExtractor Extractor)> { ("Rules", new RuleBasedExtractor()) };
if (OnnxGenAiTextGenerator.ModelExists(modelPath))
{
    // Android's ORT GenAI has no guidance, so "schema off" is what the app does on the phone.
    engines.Add(("Qwen 0.5B, schema off (as on Android)", new LlmExtractor(new NoSchema(onnx))));
    engines.Add(("Qwen 0.5B, schema on (Windows)", new LlmExtractor(onnx)));
}
else Console.Error.WriteLine($"No model at {Path.GetFullPath(modelPath)}: running Rules only.");

await new LlmExtractor(new NoSchema(onnx)).ExtractAsync("warm up");   // load the model outside the timings

var misses = new List<string>();
Console.WriteLine($"| Engine | Object | Color | Both | Errors | Avg ms |\n|---|---|---|---|---|---|");
foreach (var (label, extractor) in engines)
{
    int obj = 0, color = 0, both = 0, errors = 0;
    var ms = 0.0;
    foreach (var c in cases)
    {
        var r = await extractor.ExtractAsync(c.Sentence);
        if (!r.IsSuccess) { errors++; misses.Add($"{label}: \"{c.Sentence}\" → {r.Error!.Code}: {r.Error.Message}"); continue; }
        ms += r.Value!.Elapsed.TotalMilliseconds;
        bool o = r.Value.Object == c.Object, k = r.Value.Color == c.Color;
        obj += o ? 1 : 0; color += k ? 1 : 0; both += o && k ? 1 : 0;
        if (!(o && k)) misses.Add($"{label}: \"{c.Sentence}\" → {r.Value.Object ?? "null"}/{r.Value.Color ?? "null"}, expected {c.Object ?? "null"}/{c.Color ?? "null"}");
    }
    var n = cases.Count;
    Console.WriteLine($"| {label} | {obj}/{n} | {color}/{n} | **{both}/{n}** | {errors} | {ms / Math.Max(1, n - errors):F0} |");
}
Console.WriteLine($"\nMisses:\n{string.Join('\n', misses.Select(m => "- " + m))}");

sealed class NoSchema(ITextGenerator inner) : ITextGenerator
{
    public string Name => inner.Name;
    public Task<Result<string>> GenerateAsync(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct = default) =>
        inner.GenerateAsync(messages, options with { JsonSchema = null }, ct);
}
