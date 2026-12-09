# On-Device Object & Color Extractor

[![CI](https://github.com/ignaciorosales/ondevice-extractor/actions/workflows/ci.yml/badge.svg)](https://github.com/ignaciorosales/ondevice-extractor/actions/workflows/ci.yml)

Type a sentence ("I want a light blue bike"); an on-device language model returns the object (`bike`) and its color (`light blue`), or leaves a field empty when the sentence doesn't state it.
.NET MAUI (Android) + ONNX Runtime GenAI + Qwen2.5-0.5B-Instruct (int4, ~315 MB, CPU).

<p>
  <img src="docs/screenshots/result.png" width="250" alt="Qwen extracts square / blue on the emulator">
  <img src="docs/screenshots/no-model.png" width="250" alt="Model missing: only Rules, with a banner">
  <img src="docs/screenshots/error.png" width="250" alt="Error shown with the raw model output">
</p>

## TL;DR for reviewers

- **What:** an Android app; the LLM runs fully offline. A rules engine is the fallback when the model is missing, and the baseline the LLM is measured against.
- **Run it** (x86_64 Android emulator running):
  ```
  dotnet build src/Extractor.App -t:Run -f net10.0-android   # install and start the app
  powershell -ExecutionPolicy Bypass -File scripts/get-model.ps1   # download (~315 MB, SHA256-checked) + adb push
  ```
  On macOS/Linux, use `./scripts/get-model.sh`. `-ExecutionPolicy Bypass` is needed because Windows blocks scripts by default.
  Then restart the app. Without the model it still runs, offering "Rules" only.
- **Interesting code:** [`LlmExtractor`](src/Extractor.Core/Extraction/LlmExtractor.cs) (the pipeline), [`GroundingValidator`](src/Extractor.Core/Llm/GroundingValidator.cs) ("empty rather than guess"), [`ITextGenerator`](src/Extractor.Core/Abstractions/ITextGenerator.cs) (the runtime switch point), implemented by [`OnnxGenAiTextGenerator`](src/Extractor.Onnx/OnnxGenAiTextGenerator.cs).
- **Decisions:** [docs/PLAN.md](docs/PLAN.md) §1. **AI usage:** [docs/AI_LOG.md](docs/AI_LOG.md).

## Quick start

Prerequisites: .NET 10 SDK, `dotnet workload install maui-android`, an x86_64 Android emulator (4 GB RAM).

```
dotnet test tests/Extractor.Core.Tests     # Core tests, no model needed
```

## Getting the model ⭐

The weights are not in the repo; CI fails if any are committed. The converted model is hosted on Hugging Face at a pinned revision. `get-model` downloads it, checks the SHA256 and `adb push`es it to `<app external files>/models/qwen2.5-0.5b-instruct-int4/`.
`scripts/convert-model.ps1` rebuilds it from the original Qwen weights for reproducibility.
Without the model the app still runs: the picker only offers "Rules", and a banner explains how to get the model.

- **Model:** [`Ignaciorosales97/Qwen2.5-0.5B-Instruct-onnx-genai-int4-cpu`](https://huggingface.co/Ignaciorosales97/Qwen2.5-0.5B-Instruct-onnx-genai-int4-cpu), revision `2511bfec6be335f3178c6f133a565230d0075735`. SHA256 for each of the 6 files is pinned in [`get-model.ps1`](scripts/get-model.ps1) / [`get-model.sh`](scripts/get-model.sh).
- **Order:** install the app first. `get-model` needs the app's files folder to exist, and if adb created it, the app couldn't read it.
- **Desktop only (eval console):** `powershell -ExecutionPolicy Bypass -File scripts/get-model.ps1 -NoPush` (or `get-model.sh --no-push`) downloads to `models/qwen2.5-0.5b-instruct-int4/` without an emulator.
- **Rebuild from source:** [`convert-model.ps1`](scripts/convert-model.ps1) converts `Qwen/Qwen2.5-0.5B-Instruct` at a pinned revision with `onnxruntime-genai` 0.20.0 (needs Python, ~2 GB of tooling, ~5–10 min).

## How it works

```
input → validate (trim, empty, >200 chars)
      → PromptBuilder: system + 3 few-shot turns + user
      → ITextGenerator (greedy, 64 tokens, JSON schema when supported)
      → OutputParser: first {...} in the output, lowercased; else Unparseable + raw output
      → GroundingValidator: clear any value the sentence doesn't contain
      → Extraction(object, color, engine, elapsed)
```

**Reliability** comes from the setup around a small model, not from a bigger model: few-shot examples, greedy decoding, schema guidance, a tolerant parser and a grounding check.
**Errors:** expected failures (empty input, model missing, unparseable output) are `Result<T>` values with a code, shown in the UI along with the raw output. Exceptions are caught only where the runtime runs.

**Rules engine** (`RuleBasedExtractor`): the fallback when the model is missing, and the baseline. It never invents a value, because it only picks words from the sentence.

### Known limitations

- **Rules can pick the wrong word:** it takes the first word after an article that isn't a color, so "a big red car" → object `big`. Unlisted colors (`crimson`) and sentences without an article ("Tomatoes are red") are missed.
- **Negation** ("a car, but not a red one") and **non-English input:** the rules engine fails both. Qwen got the eval's single case of each right, which is too few to claim it handles them.
- **LLM misses** are listed under the eval table below.

## Switching runtimes ⭐

**Same runtime, other hardware:** ONNX Runtime execution providers (XNNPACK, NNAPI/QNN, CoreML) are set in `genai_config.json`, with no code change.

**Different runtime** (LLamaSharp/GGUF, MediaPipe/LiteRT-LM, Gemini Nano via ML Kit, Apple Foundation Models): add a project that implements `ITextGenerator` (it applies its own model's chat template), then register it with one DI line. Core doesn't change.

**Next step:** choose the runtime from configuration and run `tests/eval/cases.jsonl` against each runtime in CI.

## Decisions & trade-offs

The full table, with rejected alternatives, is in [docs/PLAN.md §1](docs/PLAN.md). Highlights:
- **Qwen2.5-0.5B int4:** small enough for the emulator, Apache-2.0 and not gated. Phi-3.5/4-mini (~2.5 GB) and the gated Llama/Gemma were rejected.
- **ONNX Runtime GenAI:** gives the tokenizer, KV cache and generation loop. Raw ONNX Runtime would have cost ~2 h of plumbing.
- **Grounding over guessing:** the brief prefers an empty field to a wrong one, and the validator enforces that.
- **Hand-written `Result<T>`:** about 20 lines, instead of a dependency.

## Testing & CI

- xUnit on Core, written test-first. The LLM pipeline is tested with a fake `ITextGenerator`.
- `tests/eval/cases.jsonl`: 25 labelled sentences. A data-driven test runs the rules engine over the cases it should handle. The cases marked `"rules": false` (negation, non-English, unlisted colors, no article) document its limits.
- **Eval console** (`tests/Extractor.Eval`): runs the 25 cases through each engine, on Windows, with the model from `get-model`:
  ```
  dotnet run --project tests/Extractor.Eval -c Release -- models/qwen2.5-0.5b-instruct-int4
  ```
  | Engine | Object | Color | Both | Errors | Avg ms (Windows desktop CPU) |
  |---|---|---|---|---|---|
  | Rules | 17/25 | 20/25 | **16/25** | 0 | 0 |
  | Qwen 0.5B, schema off (as on Android) | 22/25 | 22/25 | **20/25** | 0 | 369 |
  | Qwen 0.5B, schema on (Windows) | 23/25 | 22/25 | **21/25** | 0 | 417 |

  A fresh clone with the hosted model reproduces these scores.
  Qwen lifts the score from 16 to 20/25 over the rules engine in the Android-equivalent setup (schema off). It fixes 7 cases (unlisted colors like crimson, sky blue and navy; adjectives before the noun; negation; Spanish) and breaks 3 (shades, "Something red", "blue pen"). The misses list printed by the console shows each case.
  The timings come from a Windows desktop CPU. On the x86_64 emulator a sentence takes ~6–7 s, because the emulated CPU has no AVX2. The Android build of ORT GenAI has no schema guidance, so "schema off" is what the phone runs. The LLM's remaining misses: shades ("dark-green" → `green`), a color read as the object ("Something red" → object `red`), two colors ("pink and black"), "blue pen" instead of `pen`, and singularising ("tomatoes" → `tomato`).
- GitHub Actions: a `test` job (tests plus a check that no weights are committed) and an `android` job (builds the APK and uploads it as an artifact).

## What I left out

**Cut on purpose:** iOS (needs a Mac), PWA, in-app model download, the 1.5B comparison, crash reporting, localisation, saving results, UI tests.

**Would add next, in priority order:**
1. In-app model download, reusing the same URL and hash.
2. Runtime chosen from configuration, plus an eval run per runtime in CI.
3. Grow `cases.jsonl` and use the eval to tune the prompt (e.g. a few-shot example for shades and for "Something red").

## How I used AI

See [docs/AI_LOG.md](docs/AI_LOG.md).

## Time spent

<!-- TODO: breakdown from the timeline (clock tag `start`, 2026-12-09 10:57 -03:00) -->
