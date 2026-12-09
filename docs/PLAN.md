# Plan: On-Device Object & Color Extractor

.NET MAUI (Android) + ONNX Runtime GenAI + Qwen2.5-0.5B-Instruct.
Clock started 2026-12-09 10:57 -03:00 (tag `start`). Target 2h45, hard stop 3h00.
Planning took 0:00–0:20. This file is the contract both work lanes follow.

## 1. Decisions

Each row: what we chose, why, and why not the obvious alternatives.

| Area | Choice | Why | Rejected |
|---|---|---|---|
| Platform | Android, x86_64 emulator | Only platform buildable and testable on Windows. | iOS: needs a Mac. Windows: the brief says Android or iOS. PWA: the brief requires MAUI; a PWA would use onnxruntime-web. |
| .NET | .NET 10 (LTS) | Current LTS, latest MAUI/Android fixes. | .NET 9: STS, out of support. .NET 8: older MAUI. |
| Model | Qwen2.5-0.5B-Instruct, int4, CPU | Measured: ~315 MB, correct JSON in a smoke test, 162 tok/s on a desktop CPU. Apache-2.0, not gated. | Phi-3.5/4-mini: ~2.5 GB, too big for the emulator. Llama 3.2 / Gemma: gated licences, which is friction for reviewers. Qwen3-0.6B: `<think>` output complicates parsing. SmolLM2: weaker at following instructions. BERT-style NER: possibly more accurate, but the brief asks for a generative language model. |
| Runtime | ONNX Runtime GenAI 0.20.0 (NuGet = the Python builder version) | Tokenizer, KV cache and generation loop built in. Same version as the converter avoids config-format drift. | Raw ONNX Runtime: hand-written generation loop + tokenizer, ~2 h. |
| Model delivery | Converted model hosted on Hugging Face at a pinned revision; `get-model` downloads, checks SHA256, `adb push`es. Conversion script kept for reproducibility. | Versioned artifact separate from code, as in production. Reviewer needs 2 commands, not ~2 GB of Python tooling. | Convert-only: heavy for reviewers. Bundle in APK: 300 MB APK, weights in CI. In-app download: best UX, ~45 min; it is "Next steps" and reuses the same URL + hash. |
| Reliability | Few-shot prompt + greedy decoding + JSON schema guidance (if available on Android) + tolerant parser + grounding check | Reliability comes from the setup around the model, not model size. Grounding implements "leave it empty rather than guess". | Fine-tuning: hours. Sampling: non-deterministic for no gain. Regex on free text: fragile. |
| Errors | Small hand-written `Result<T>`; exceptions caught only at the runtime boundary | "Can't parse" is an expected outcome that must reach the UI with the raw output. | FluentResults/OneOf: a dependency for 20 lines. Exceptions everywhere: parse failure isn't exceptional. `null`: loses the reason. |
| UI | MVVM with CommunityToolkit.Mvvm, built-in DI, `ILogger` → logcat | The MAUI standard; source generators keep it as short as code-behind. | Prism/ReactiveUI: framework for one screen. Serilog/Sentry: no value in a demo. |
| Structure | Core (no MAUI, no ONNX) / Onnx / App / Core.Tests | Core tests run on Linux CI fast. Onnx as its own project makes "new runtime = new project + one DI line" visible. | Everything in App: slow, fragile CI tests. Clean Architecture layers: 4 layers for 1 feature. |
| Tests | xUnit on Core, incl. a data-driven test of the rules engine over `tests/eval/cases.jsonl` | Deterministic, runs in CI. | Appium/UI tests: emulator in CI. Model in CI: no weights in the repo. |
| CI | GitHub Actions: `test` job (tests + weights check), `android` job (build APK, upload artifact). Set up **first**. | Every PR after minute ~40 is validated; the APK artifact is the "CD". | Store publishing / release signing: out of scope. |
| Warnings | `Nullable` everywhere; `TreatWarningsAsErrors` on Core + Tests only | MAUI emits platform/trimming warnings we don't control. | Repo-wide warnings-as-errors: could stall the App build. |
| Parallelism | 2 lanes (git worktrees + PRs) | The device lane is the critical path; Core is pure and test-verified, so cheap to review. Limited to 2 because my review is the bottleneck (at work: 4–6). | 1 lane: ends near the 3 h limit. More lanes: more than I can review. |

**Cut on purpose** (each goes to README "What I left out"): iOS, PWA, in-app model download, the 1.5B comparison, crash reporting, localisation, saving results, UI tests.
**First thing to add back if time remains:** eval console (~15 min). Added back as `tests/Extractor.Eval`.

## 2. Structure

> **As built:** this was the plan at minute 13. During the build each project got folders (Core: `Abstractions/`, `Results/`, `Extraction/`, `Llm/`; App: `Views/`, `ViewModels/`, `Logging/`), Core's contracts were split one type per file, and the eval console came back as `tests/Extractor.Eval`. The final layout and its reasons are in the README, "Project structure". The emulator used is a dedicated AVD (`Extractor_API_36`: 4 GB RAM, 8 GB data, 6 cores).

```
ondevice-extractor/
├─ src/
│  ├─ Extractor.Core/        net10.0, no dependencies
│  ├─ Extractor.Onnx/        net10.0, Microsoft.ML.OnnxRuntimeGenAI: the only ONNX code
│  └─ Extractor.App/         MAUI, net10.0-android
├─ tests/
│  ├─ Extractor.Core.Tests/  xUnit
│  └─ eval/cases.jsonl       ~25 labelled sentences
├─ scripts/                  get-model.ps1/.sh, convert-model.ps1
├─ docs/                     PLAN.md, AI_LOG.md
├─ .github/workflows/ci.yml
└─ README.md, CLAUDE.md, LICENSE, .editorconfig, .gitignore, Directory.Build.props, Directory.Packages.props
```

App id: `com.ignaciorosales.ondeviceextractor`.
Model on device: `<GetExternalFilesDir>/models/qwen2.5-0.5b-instruct-int4/` (no storage permission needed).

## 3. Contracts (fixed in the shared scaffold; changes need both lanes to agree)

```csharp
// Extractor.Core
public sealed record Error(string Code, string Message, Exception? Exception = null);
public static class ErrorCodes { EmptyInput, InputTooLong, ModelMissing, Inference, Unparseable }
public readonly record struct Result<T>   // Ok(value) | Fail(error); IsSuccess, Value, Error

public sealed record Extraction(string? Object, string? Color, string Engine, TimeSpan Elapsed, string? RawOutput = null);

public interface IExtractor {
    string Name { get; }
    Task<Result<Extraction>> ExtractAsync(string sentence, CancellationToken ct = default);
}

public sealed record ChatMessage(string Role, string Content);           // "system" | "user" | "assistant"
public sealed record GenerationOptions(int MaxNewTokens = 64, string? JsonSchema = null);

public interface ITextGenerator {                                          // THE RUNTIME SWITCH POINT
    string Name { get; }
    Task<Result<string>> GenerateAsync(IReadOnlyList<ChatMessage> messages, GenerationOptions options, CancellationToken ct = default);
}
```

Why `ITextGenerator` takes messages, not a prompt string: the chat template is model/runtime specific
(`<|im_start|>` is Qwen's). Each runtime applies its own template, so Core stays runtime- and model-agnostic.

## 4. Flow

```
MainViewModel ─► IExtractor (Picker: "Qwen 0.5B (ONNX)" | "Rules")
   LlmExtractor: validate input → PromptBuilder (system + 3 few-shot turns + user)
                 → ITextGenerator.GenerateAsync(messages, { MaxNewTokens=64, JsonSchema })
                 → OutputParser (tolerant JSON → Unparseable keeps raw output)
                 → GroundingValidator (clear values not present in the sentence; log them)
                 → Result<Extraction>
UI: object, color, engine, ms; on error a message + raw output.
```

- Input: trimmed; empty → `EmptyInput`; > 200 chars → `InputTooLong`.
- Output values lowercased. Several objects → the first. Negation ("not red") and non-English input: known limitations.
- Model loads lazily, once (singleton), off the UI thread; `CancellationToken` honoured.
- Model files missing → only "Rules" in the Picker + a banner explaining `get-model`.

**Prompt.** System: `Extract the object and its color from the sentence. Return JSON {"object": string|null, "color": string|null}. Use null if a field is not stated. Never guess.`
Few-shot: "I want a blue square" → square/blue; "I want a car" → car/null; "Give me a light blue bike" → bike/light blue.
**Decoding.** Greedy (`do_sample=false`), max 64 new tokens. JSON schema guidance via `GeneratorParams.SetGuidance("json_schema", …)` if the Android package supports it. Verified in the spike; result recorded in AI_LOG either way.

## 5. Lanes

Shared scaffold first (on `main`, before splitting): solution, 4 projects, props files, central package versions, contracts from §3, `.editorconfig`, CLAUDE.md, LICENSE. Must build.

| | 🅰️ Lane Device | 🅱️ Lane Core |
|---|---|---|
| Folder | `ondevice-extractor` (has `models/`) | `ondevice-extractor-core` (worktree) |
| Branch | `lane/device` | `lane/core` |
| Owns | `src/Extractor.App`, `src/Extractor.Onnx`, `scripts/` | `src/Extractor.Core`, `tests/`, `.github/`, `docs/`, `README.md` |
| Step 1 | Spike: load the model in the emulator, one generation, test `SetGuidance`. | CI workflow green + README badge. |
| Step 2 | `OnnxGenAiTextGenerator` (applies the chat template), DI, ViewModel, page, Picker, banner, logging. | Core test-first: Result, OutputParser, GroundingValidator, PromptBuilder, RuleBasedExtractor, LlmExtractor (with a fake `ITextGenerator`). |
| Step 3 | Upload the model to HF; `get-model.ps1/.sh` (download pinned revision, SHA256, adb push); `convert-model.ps1`. | `cases.jsonl` + rules data test; README and AI_LOG drafts. |
| Done when | App shows a correct extraction on the emulator from the LLM and from Rules. | `dotnet test` green in CI; PR open. |

Rules: each lane edits only what it owns; a needed contract change is raised, not made.
Lane Core merges only with CI green and after I read the PR. Commits carry the `Co-Authored-By` trailer.

## 6. Timeline (from the clock start)

| Time | Work |
|---|---|
| 0:00–0:20 | Planning (this file) |
| 0:20–0:35 | Shared scaffold → `main`; worktree + branches |
| 0:35–1:05 | A1 emulator spike ‖ B1 CI |
| 1:05–1:45 | A2 generator + UI ‖ B2 Core test-first |
| 1:45–2:05 | A3 HF + scripts ‖ B3 cases + docs drafts |
| 2:05–2:25 | Merge both PRs, end-to-end run on emulator, screenshot |
| 2:25–2:45 | README final, AI_LOG, time breakdown, tag `v1.0` |

**Cut order if behind:** (1) ms display in the UI → (2) `.sh` script (keep `.ps1`) → (3) HF hosting (fall back to the convert script).
**Never cut:** Rules engine, CI, the grounding check, README sections "Getting the model" and "Switching runtimes".

## 7. README outline

TL;DR for reviewers (what, 3 commands, where the interesting code is, where the decisions are) · CI badge + screenshot ·
Quick start · Getting the model ⭐ · How it works (flow, reliability steps, error handling) · Switching runtimes ⭐ ·
Decisions & trade-offs (incl. "Considered and rejected") · Testing & CI · What I left out ("Cut on purpose" / "Would add next", in priority order) ·
How I used AI (→ docs/AI_LOG.md) · Time spent.

**Switching runtimes** covers two levels: same runtime on other hardware (ONNX Runtime execution providers: XNNPACK, NNAPI/QNN, CoreML set in `genai_config.json`, no code change), and a different runtime (LLamaSharp/GGUF, MediaPipe/LiteRT-LM, Gemini Nano via ML Kit, Apple Foundation Models): each is a new project implementing `ITextGenerator` + one DI line. Next step: pick the runtime from configuration and run `cases.jsonl` against each in CI.

## 8. AI_LOG

Two headings, in the brief's words: **Where AI accelerated me** / **Where I overrode or corrected it**. Format: asked → AI suggested → kept / changed because. At least 3 real entries each. Known so far:
- Accelerated: verified the NuGet ships x86_64; installed and smoke-tested the converter; tag `start` for a verifiable clock.
- Corrected: the plan's pip command missed `onnx-ir`; the suggested `onnx-community` repo is transformers.js format (no `genai_config.json`); model is ~315 MB, not the estimated ~500 MB.

## 9. Risks

| Risk | Fallback |
|---|---|
| Model fails to load on the emulator | Check AVD RAM (4 GB) and `adb shell ls` of the model folder; else a physical phone. |
| `SetGuidance` missing on Android | Prompt + parser + grounding still hold; documented. |
| No chat-template API in the C# package | Hard-code Qwen's template inside `Extractor.Onnx` (it's model-specific there anyway). |
| Slow MAUI build in CI | Cache NuGet; green-but-slow is fine. |
| Over 3 h | Stop; cover the rest in the video. |
