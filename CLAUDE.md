# CLAUDE.md

Take-home assessment, time-boxed (< 3 h). Follow `docs/PLAN.md`: it holds the decisions, the contracts and the lane split. Keep changes minimal: no speculative abstractions, no new dependencies without a reason written in the plan.

## Layout
- `src/Extractor.Core`: pure logic, no MAUI, no ONNX. Contracts in `Contracts.cs` and `Result.cs`; don't change them without agreement from both lanes.
- `src/Extractor.Onnx`: the only code that references ONNX Runtime GenAI.
- `src/Extractor.App`: MAUI, Android only.
- `tests/Extractor.Core.Tests`: xUnit, test-first for Core.

## Rules
- Expected failures are `Result<T>` values with an `ErrorCodes` code; catch exceptions only where external code runs (the runtime), and keep the exception in `Error`.
- Model weights are never committed (`models/` is gitignored; CI checks it).
- Each lane edits only the folders it owns (see `docs/PLAN.md` §5).
- Record AI corrections and accelerations in `docs/AI_LOG.md` as they happen.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Commands
- Tests: `dotnet test tests/Extractor.Core.Tests`
- App: `dotnet build src/Extractor.App -t:Run -f net10.0-android` (emulator running)
- Model on Windows: `models/qwen2.5-0.5b-instruct-int4/`
