# On-Device Object & Color Extractor

[![CI](https://github.com/ignaciorosales/ondevice-extractor/actions/workflows/ci.yml/badge.svg)](https://github.com/ignaciorosales/ondevice-extractor/actions/workflows/ci.yml)

Type a sentence; a small language model running **on the phone** returns the object and its color, or leaves a field empty when the sentence doesn't state it.
.NET MAUI (Android) · ONNX Runtime GenAI 0.20 · Qwen2.5-0.5B-Instruct (int4, ~315 MB, CPU) · no network permission.

<p>
  <img src="docs/screenshots/result.png" width="200" alt="Result: object car; the color tile is filled brown; the raw model output below" />
  <img src="docs/screenshots/empty-field.png" width="200" alt="I want a car: the color tile is a dashed 'not stated' slot" />
  <img src="docs/screenshots/error.png" width="200" alt="Error card: empty sentence" />
  <img src="docs/screenshots/no-model.png" width="200" alt="Banner when the model is missing; only Rules is offered" />
</p>

## TL;DR for reviewers

- **What:** "I want a blue square" → `square` / `blue`; "I want a car" → `car` / *not stated*. Inference is on-device; the app has no `INTERNET` permission.
- **Run it** (emulator running): install the APK, then fetch the model. [Quick start](#quick-start) has both ways.
- **Interesting code:** [`LlmExtractor`](src/Extractor.Core/Extraction/LlmExtractor.cs) (the pipeline) · [`GroundingValidator`](src/Extractor.Core/Llm/GroundingValidator.cs) ("empty rather than guess") · [`ITextGenerator`](src/Extractor.Core/Abstractions/ITextGenerator.cs) (the runtime switch point) · [`OnnxGenAiTextGenerator`](src/Extractor.Onnx/OnnxGenAiTextGenerator.cs) (the only ONNX code) · [`MainViewModel`](src/Extractor.App/ViewModels/MainViewModel.cs) (error handling and logging).
- **Results:** Qwen gets both fields right in 20/25 eval sentences, against 16/25 for a rules baseline. [Evaluation](#evaluation).
- **Decisions:** [Decisions & trade-offs](#decisions--trade-offs), full table in [docs/PLAN.md](docs/PLAN.md). **AI usage:** [docs/AI_LOG.md](docs/AI_LOG.md).

## Quick start

You need an Android emulator (x86_64, 4 GB RAM, ~1 GB free storage) or an arm64 phone, and `adb` on the PATH.

**A. No .NET needed: the APK from CI**
1. Open the latest green [CI run on `main`](https://github.com/ignaciorosales/ondevice-extractor/actions/workflows/ci.yml?query=branch%3Amain) → *Artifacts* → `extractor-apk`, and unzip it.
2. `adb install com.ignaciorosales.ondeviceextractor-Signed.apk`
3. Windows: `powershell -ExecutionPolicy Bypass -File scripts/get-model.ps1` (a plain `./scripts/get-model.ps1` is blocked by Windows' default script policy). macOS/Linux: `./scripts/get-model.sh`.
4. Open the app. (If it was already open, close it and open it again: the model is detected at startup.)

**B. Build it:** .NET 10 SDK and `dotnet workload install maui-android`.
```
dotnet build src/Extractor.App -t:Run -f net10.0-android   # installs and opens the app
powershell -ExecutionPolicy Bypass -File scripts/get-model.ps1   # then reopen the app (macOS/Linux: ./scripts/get-model.sh)
dotnet test tests/Extractor.Core.Tests                      # 60 tests, no model needed
```

The order matters: the app must be installed (and opened once) before the model is pushed. `get-model` checks this and opens the app for you. The app looks for the model at startup, so restart it after pushing. **If the banner says "Model not found":** reinstalling the app deletes its files folder, model included. Run `get-model` again (the download is cached, so it only re-pushes), then restart the app.
Without the model the app still works, with the rules engine only, and a banner explains how to get the model.

## Getting the model ⭐

The weights are never committed: `.gitignore` excludes them and CI fails if any are tracked.

| | |
|---|---|
| Hosted at | [Ignaciorosales97/Qwen2.5-0.5B-Instruct-onnx-genai-int4-cpu](https://huggingface.co/Ignaciorosales97/Qwen2.5-0.5B-Instruct-onnx-genai-int4-cpu), revision `2511bfec6be335f3178c6f133a565230d0075735` |
| Built from | [Qwen/Qwen2.5-0.5B-Instruct](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct) at `7ae557604adf67be50417f59c2c2f167def9a775`, Apache-2.0 (attribution in the model card) |
| Size | 6 files, 329 MB (`model.onnx.data` is 317 MB) |
| On the device | `/sdcard/Android/data/com.ignaciorosales.ondeviceextractor/files/models/qwen2.5-0.5b-instruct-int4/` (the app's own folder: no storage permission) |

`scripts/get-model.ps1` / `.sh` download the files over plain HTTPS at that pinned revision, check each SHA256 (listed in the script and the model card), and `adb push` them. No Python, no Hugging Face login. It takes about 15 s on a fast connection.

`scripts/convert-model.ps1` reproduces the hosted files from the original Qwen weights (Python + `onnxruntime-genai` 0.20.0, ~10 min). The NuGet runtime version matches the converter's, because the `genai_config.json` format changes between versions.

To try a bigger model (e.g. Qwen2.5-1.5B), convert it with the same script and change the folder name in `MauiProgram.cs`. Nothing else changes.

**Why hosted, not converted by each reviewer:** converting needs ~2 GB of Python tooling. A versioned artifact with a hash is also how production apps ship models. The in-app download (same URL and hash) is the first item under [next steps](#would-add-next-in-priority-order).

## How it works

```
sentence → Input.Validate        trim; empty → EmptyInput; > 200 chars → InputTooLong
         → PromptBuilder         system prompt + 3 few-shot turns (incl. "no color → null", "light blue")
         → ITextGenerator        greedy decoding, ≤ 64 new tokens, JSON schema when the runtime supports it
         → OutputParser          first {...} in the output (or first element of an array), lowercased;
                                 anything else → Unparseable, with the raw output
         → GroundingValidator    clears any value that isn't in the sentence (logged)
         → Extraction(object, color, engine, elapsed, raw output)
```

**Reliability comes from the setup around a small model, not from a bigger model:** few-shot examples, greedy decoding (the same sentence always gets the same answer), schema guidance where available, a tolerant parser, and a grounding check that turns "leave it empty rather than guess" into code.

On Android, **JSON-schema guidance is not available**: the Android build of ONNX Runtime GenAI 0.20 ships without it (the Windows build has it). The generator detects this once, logs a warning and continues unconstrained; the parser and the grounding check still apply. The eval measures the difference: 20/25 without guidance, 21/25 with it.

### Sentences it can't parse

- **Empty or too long:** rejected before the model runs ("Check the sentence").
- **Model output that isn't the expected JSON:** an `Unparseable` error. The UI shows "Couldn't read the model's answer" with the raw output; nothing is guessed.
- **A field the sentence doesn't state:** `null`, shown as a dashed *not stated* tile. A value the model invents (not in the sentence) is cleared by the grounding check.
- **No model on the device / runtime failure:** a clear message and the rules engine keeps working.

### The example chips, on the emulator

The app's chips are the brief's three examples plus the hard cases (swipe the row). Results from the emulator, both engines; **"Show raw model output"** shows the JSON each answer was read from.

| Chip | Qwen 0.5B | Rules | What it shows |
|---|---|---|---|
| I want a blue square | square / blue | square / blue | brief example |
| I want a brown car | car / brown | car / brown | brief example |
| I want a car | car / *not stated* | car / *not stated* | brief example: no color → empty, not guessed |
| Give me a light blue bike | bike / light blue | bike / light blue | two-word color |
| I'd like a dark-green mug, please. | mug / green ✗ | mug / dark green | shade: Qwen drops "dark" |
| I want a crimson scarf | scarf / crimson | crimson ✗ / *not stated* | color not in the rules' word list |
| I want a blue pen and a red pencil | blue pen ✗ / blue | pen / blue | two objects → the first |
| I want a car, but not a red one | car / *not stated* | car / red ✗ | negation |
| Quiero un coche azul | coche / azul | *not stated* / *not stated* | another language |
| Something red | red ✗ / *not stated* | *not stated* / red | no object |
| Hello, how are you? | *not stated* / *not stated* | *not stated* / *not stated* | nothing to extract → both empty |

These match the eval below: Qwen wins on meaning (unlisted colors, negation, other languages), the rules engine on literal word lists.

### Error handling, in 4 layers

| Layer | What | Log level |
|---|---|---|
| Expected failures | `Result<T>` values with a code (`EmptyInput`, `Unparseable`, `ModelMissing`…), shown as a message | Warning |
| Runtime boundary | `OnnxGenAiTextGenerator` turns library exceptions into an `Inference` error, keeping the exception. A failed model load is not cached, so the next call retries. | Error |
| Last resort | `MainViewModel` catches anything unexpected: "Something went wrong", no crash | Error |
| Global | `AppDomain`, `TaskScheduler` and Android handlers in [`GlobalExceptionHandlers`](src/Extractor.App/Logging/GlobalExceptionHandlers.cs): where a crash reporter would plug in | Critical |

### Logging

`ILogger` with `[LoggerMessage]` events (ids 1001–1004 runtime, 2001–2006 UI, 9001 crashes), written to logcat by [`LogcatLoggerProvider`](src/Extractor.App/Logging/LogcatLoggerProvider.cs) in Debug and Release:

```
adb logcat -s Extractor
I [OnnxGenAiTextGenerator] Model loaded from …/qwen2.5-0.5b-instruct-int4 in 399 ms (event 1001)
W [OnnxGenAiTextGenerator] JSON-schema guidance is unavailable in this ONNX Runtime GenAI build; continuing without constrained output (event 1003)
I [OnnxGenAiTextGenerator] Prompt 133 tokens + generated 12 tokens in 5949 ms (event 1002)
I [MainViewModel] Extracted with Qwen 0.5B (ONNX): object=True color=False in 5968 ms (event 2001)
```

Release builds log metadata only. What the user typed and the raw model output are logged at Debug level, so they stay out of release logs.

### Privacy

The app has **no network permission**. The ONNX Runtime `.aar` files request `INTERNET` for a built-in telemetry client (seen in logcat trying to start, including a device-ID collection step); the manifest removes the permission, so Android guarantees nothing leaves the device.

### Rules engine

[`RuleBasedExtractor`](src/Extractor.Core/Extraction/RuleBasedExtractor.cs) is the **fallback when the model is missing** and the **baseline** the LLM is measured against, not an equal alternative. It's a keyword heuristic: a color word list and the first noun after an article. It never invents a value, because it only picks words from the sentence, but it can pick the wrong word.

### Known limitations

- **Speed on the emulator:** ~6 s per sentence, because the emulated x86_64 CPU exposes no AVX2, so ONNX Runtime falls back to slower kernels. The same code takes ~0.4 s on a desktop CPU; a physical arm64 phone wasn't measured.
- **Rules can pick the wrong word:** "a big red car" → object `big`. Unlisted colors (`crimson`) and sentences without an article ("Tomatoes are red") are missed.
- **Shades and multiple colors:** "dark-green" → `green`; "pink and black" keeps one. With several objects, the first is taken (by design).
- **Grounding checks presence, not meaning:** a value is kept if the word is in the sentence, so "asdf qwerty zxcv" gave color `asdf`. A color vocabulary check would fix that but drop unlisted colors like `crimson`; I kept presence-only.
- **Negation** ("a car, but not a red one") and **non-English input:** the rules engine fails both. Qwen got the eval's single case of each right, which is too few to claim it handles them.

## Switching runtimes ⭐

The switch point is [`ITextGenerator`](src/Extractor.Core/Abstractions/ITextGenerator.cs): messages in, text out. The prompt, the parser, the grounding check, the UI and the tests are shared, so everything that makes the results reliable carries over to any runtime. Each runtime applies its own model's chat template, which is why the interface takes messages and not a prompt string. Schema guidance is an optional field in `GenerationOptions`, so a runtime that can't constrain output simply ignores it.

Today, `MauiProgram.cs` registers the runtime with one line:

```csharp
builder.Services.AddOnnxGenAiTextGenerator(ModelPath);
```

**Adding a runtime** = a new project next to `Extractor.Onnx` with an `XxxTextGenerator : ITextGenerator` and its own `AddXxxTextGenerator()`, then swapping that line. Core and the App don't change.

**Same runtime, other hardware:** ONNX Runtime execution providers are set in the model's `genai_config.json`, with no code change: XNNPACK on CPU, QNN for Qualcomm NPUs, CoreML on iOS. (NNAPI is deprecated from Android 15.)

**Different runtime:**

| Runtime | Models | Trade-off | What `XxxTextGenerator` would wrap |
|---|---|---|---|
| [LLamaSharp](https://github.com/SciSharp/LLamaSharp) (llama.cpp) | GGUF, the widest choice | Mature ARM CPU kernels; supports grammars, so JSON can be constrained on Android too. Its native Android libraries need the same packaging care we needed here. | An executor per call, with a JSON grammar from `GenerationOptions.JsonSchema` |
| MediaPipe LLM Inference / LiteRT-LM | Gemma family (`.task` / `.litertlm`) | GPU on Android, maintained by Google. Needs a .NET binding for the Java/Kotlin API. | `LlmInference` session calls through the binding |
| Gemini Nano (ML Kit GenAI) | System model, nothing to ship | No download and no app size, but only on supported recent phones (not the emulator) | The ML Kit GenAI client, with ONNX as the fallback when it's unavailable |
| Apple Foundation Models / Core ML | System model on iOS 26+ / any Core ML model | Free and on-device, with guided generation for structured output. iOS only, needs a Mac and a native Swift wrapper. | The Swift session through a binding |

**Proof it works today:** the engine toggle already switches between two `IExtractor`s at runtime, and the eval console runs the same `ITextGenerator` on Windows that the app runs on Android.
**Next step:** choose the runtime from configuration and run `tests/eval/cases.jsonl` against each runtime in CI.

## Project structure

```
src/
├─ Extractor.Core/        pure .NET, no dependencies; runs and is tested anywhere
│  ├─ Abstractions/       IExtractor, ITextGenerator, ChatMessage, GenerationOptions
│  ├─ Results/            Result<T>, Error, ErrorCodes
│  ├─ Extraction/         Extraction, LlmExtractor, RuleBasedExtractor, Input
│  └─ Llm/                PromptBuilder, OutputParser, GroundingValidator   (the reliability steps)
├─ Extractor.Onnx/        the only ONNX code: OnnxGenAiTextGenerator + AddOnnxGenAiTextGenerator()
└─ Extractor.App/         MAUI, Android only
   ├─ Views/ ViewModels/  MVVM (CommunityToolkit.Mvvm)
   ├─ Logging/            logcat provider, global exception handlers
   └─ Platforms/Android/  manifest (no network permission)
tests/
├─ Extractor.Core.Tests/  xUnit, mirrors Core's folders
├─ Extractor.Eval/        console: cases.jsonl through each engine (needs the model)
└─ eval/cases.jsonl       25 labelled sentences
scripts/                  get-model (.ps1/.sh), convert-model
docs/                     PLAN.md (decisions), AI_LOG.md, screenshots/
```

**Why this split:** Core has no MAUI and no ONNX, so its tests run on Linux CI in seconds. ONNX lives in one project, so a new runtime is literally a new project. The App only holds UI and wiring. Inside Core, the folders separate what a runtime implements (`Abstractions/`) from the reliability steps (`Llm/`). Namespaces stay flat (`Extractor.Core`) because consumers need one `using`.

**Rejected:** Clean Architecture layers (Domain / Application / Infrastructure projects): four projects for one feature. Feature folders: with a single feature, it's one more folder around everything.

## Decisions & trade-offs

Every decision with the alternatives it beat is in [docs/PLAN.md §1](docs/PLAN.md). The main ones:

| Decision | Chosen | Rejected, and why |
|---|---|---|
| Platform | Android (x86_64 emulator) | iOS: needs a Mac to build. PWA: the brief requires MAUI. |
| Model | Qwen2.5-0.5B-Instruct, int4 | Phi-3.5/4-mini: ~2.5 GB, too big for the emulator. Llama 3.2 / Gemma: gated licences, friction for reviewers. Qwen3-0.6B: `<think>` output complicates parsing. BERT-style NER: possibly more accurate, but the brief asks for a generative language model. |
| Runtime | ONNX Runtime GenAI | Raw ONNX Runtime: a hand-written tokenizer and generation loop, ~2 h. |
| Model delivery | Hosted at a pinned revision + hash, `get-model` script | Bundled in the APK: 300 MB APK. Convert locally: ~2 GB of tooling per reviewer. In-app download: next step. |
| Errors | Hand-written `Result<T>` (~20 lines) | FluentResults/OneOf: a dependency for 20 lines. Exceptions everywhere: a parse failure isn't exceptional. |
| UI | MVVM with CommunityToolkit.Mvvm | Prism/ReactiveUI: a framework for one screen. |
| Warnings as errors | Core and tests only | The MAUI app gets platform warnings we don't control (e.g. XA0141 from the ONNX `.aar`). |

## Evaluation

[`tests/Extractor.Eval`](tests/Extractor.Eval/Program.cs) runs the 25 labelled sentences in [`tests/eval/cases.jsonl`](tests/eval/cases.jsonl) through each engine, on Windows, with the model from `get-model`. It needs the weights, so CI builds it but doesn't run it.

```
powershell -ExecutionPolicy Bypass -File scripts/get-model.ps1 -NoPush   # desktop download only, no emulator needed
dotnet run --project tests/Extractor.Eval -c Release -- models/qwen2.5-0.5b-instruct-int4
```

| Engine | Object | Color | Both | Errors | Avg ms (Windows desktop CPU) |
|---|---|---|---|---|---|
| Rules | 17/25 | 20/25 | **16/25** | 0 | 0 |
| Qwen 0.5B, schema off (as on Android) | 22/25 | 22/25 | **20/25** | 0 | 369 |
| Qwen 0.5B, schema on (Windows) | 23/25 | 22/25 | **21/25** | 0 | 417 |

Qwen lifts the score from 16 to 20/25 over the rules engine in the Android-equivalent setup (schema off). It fixes 7 cases (unlisted colors like crimson, sky blue and navy; adjectives before the noun; negation; Spanish) and breaks 3 (shades, "Something red", "blue pen"). Its remaining misses: shades ("dark-green" → `green`), a color read as the object ("Something red" → object `red`), two colors ("pink and black"), "blue pen" instead of `pen`, and singularising ("tomatoes" → `tomato`). The labels were not edited after seeing the scores.

The first eval run also found a bug: without schema guidance, the model sometimes answers with a JSON array. The parser now takes the first element, as the plan specified for "several objects", with a test.

## Testing & CI

- **Unit tests:** xUnit on Core, written test-first (60 tests). The LLM pipeline is tested with a fake `ITextGenerator`, including the generator returning an error. A data-driven test runs the rules engine over the eval cases it should handle.
- **On the emulator:** every flow above was checked through the UI with adb: the brief's examples, empty input, no model, a fresh install with `get-model`, and the CI-built APK itself. A fresh clone with the hosted model reproduces the eval scores.
- **GitHub Actions** ([ci.yml](.github/workflows/ci.yml)), on every push and PR:
  - `test`: no model weights tracked → Core tests → the eval console compiles.
  - `android`: builds the Release APK → **checks that every native library in it is an Android build** → uploads the APK as an artifact.

That APK check exists because of a real bug. On a Linux build host, NuGet resolved the desktop Linux ONNX Runtime binaries for Android, and they overwrote the Android ones. The APK built fine and failed at runtime (`libpthread.so.0 not found`). Windows builds were unaffected, so it only showed up when the CI artifact was installed on the emulator. The App now excludes those assets, and CI fails if a glibc library ever gets in again.

## What I left out

### Cut on purpose

| Cut | Why |
|---|---|
| iOS | Needs a Mac to build. Core and Onnx are already platform-neutral; the app needs an iOS model path and a test pass. |
| PWA | The brief requires MAUI. Core would be reusable behind a web runtime (onnxruntime-web). |
| In-app model download | ~45 min of UI, progress, retries and hash checks. `get-model` does the same steps from a script. |
| Qwen 1.5B comparison | 0.5B passed the eval; 1.5B is one conversion away. |
| Crash reporting | The hook is in place (`GlobalExceptionHandlers`). |
| Cancel button, saving results, localisation | Not needed for one feature. Cancellation is already plumbed through to the generation loop. |
| UI tests in CI | They need an emulator in CI: slow and flaky. The flows were checked on the emulator instead. |
| Release signing, store publishing | The CI APK is signed with the debug key, which is enough to install. |

### Would add next, in priority order

1. In-app model download on first launch, reusing the same URL and SHA256, with progress.
2. Runtime chosen from configuration, and the eval run against each runtime in CI.
3. Grow `cases.jsonl` and tune the prompt with it (few-shot examples for shades and for "Something red").
4. Measure on a physical arm64 phone, and try the QNN/XNNPACK execution providers.
5. A crash reporter behind `GlobalExceptionHandlers`.
6. iOS.

## How I used AI

Built with Claude Code in **two parallel lanes**, each a git worktree and branch merged through PRs: a device lane (emulator, runtime, app) and a core lane (pipeline test-first, CI, eval, docs). I kept it to two because my review was the bottleneck; at work I'd run 4–6. The core lane was the one to delegate, because its tests verify the AI's work; the device lane needed someone at the emulator.

The pattern that worked: **plan first, then verify everything on the real target.** The AI read the NuGet package by reflection instead of trusting docs, and tested every claim on the emulator, including installing the CI artifact as a reviewer would. That's how the two worst bugs were found: the `.gitignore` that silently dropped the ONNX project from the repo, and the APK carrying desktop Linux binaries. The lanes also reviewed each other: the core lane caught a cached-failure bug in the device lane's model loading.

Every acceleration and correction is in [docs/AI_LOG.md](docs/AI_LOG.md).

## Time spent

Wall clock from the [`start`](https://github.com/ignaciorosales/ondevice-extractor/releases/tag/start) tag (10:57) to [`v1.0`](https://github.com/ignaciorosales/ondevice-extractor/releases/tag/v1.0), with two lanes working in parallel. Times come from the commit history.

| Time | Work |
|---|---|
| Before the clock | Toolchain install, converting Qwen to ONNX, emulator check (stated honestly; not counted) |
| 0:00–0:13 | Planning: decisions and rejected alternatives, contracts, the lane split ([docs/PLAN.md](docs/PLAN.md)) |
| 0:13–0:16 | Shared scaffold: solution, 4 projects, contracts, central package versions |
| 0:16–0:56 | **Device lane:** emulator spike (a new AVD, since the old one had 296 MB free), model on Hugging Face + `get-model`, the app, then folders, logging, error layers and the UI redesign |
| 0:18–1:02 | **Core lane:** CI, Core test-first, eval cases, the eval console (which found the array bug), docs |
| 0:56–1:21 | PR reviews and merges; found and fixed the CI APK's desktop binaries |
| 1:21–1:36 | Closing: no-network manifest, README, AI_LOG (folding in the core lane's fresh-clone findings) |
| 1:36–2:15 | Demo pass: scenario chips checked on both engines, brown swatch, busy indicator and overlapping-run fixes, new screenshots, merge with #5 |
| 2:15–2:30 | UI redesign: dark theme, the color tile filled with the extracted color, dashed "not stated" slots; tag `v1.0` |

**Total: ~2 h 30 min** to the final docs commit (the `v1.0` tag follows its merge), well under the 3-hour limit.
