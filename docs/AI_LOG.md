# AI log

Format: asked → AI suggested → kept / changed because.

## Where AI accelerated me

- **Platform check:** asked whether the ONNX Runtime GenAI NuGet works on the emulator → it verified that the package ships x86_64 Android binaries → kept; this settled the platform choice early.
- **Model tooling:** asked for a converter setup → it installed the converter and smoke-tested Qwen2.5-0.5B (correct JSON, 162 tok/s on a desktop CPU) → kept; the model choice rests on measurements, not guesses.
- **Verifiable clock:** asked how to prove the time box → it suggested a git tag `start` at minute 0 → kept.
- **Core lane, test-first:** asked for tests before code (parser, grounding, prompt, rules, LLM pipeline with a fake generator) → 41 tests, then an implementation that passed them on the first run → kept; I reviewed the test cases rather than the code.
- **CI:** asked for the workflow in PLAN §1 → test and android jobs passed on the first run, and the APK was uploaded (~28 MB) → kept.
- **Eval console:** asked for an LLM accuracy run over `cases.jsonl` → a ~50-line console comparing Rules with Qwen, schema off and on → kept. Its first run caught a real bug: with schema off (as on Android), the model returned arrays for "a blue pen and a red pencil", and the parser rejected them as Unparseable. PLAN §4 already said "several objects → the first", so this became a test-first parser fix.
- **Fresh-clone check:** asked to follow the README from a clean clone → tests, model download (12 s, all 6 hashes verified) and eval worked, and the eval reproduced the same scores with the hosted model → kept as the check that the reviewer path works.

## Where I overrode or corrected it

- **pip command:** the plan's install command missed `onnx-ir` → I added it after the converter failed.
- **Model source:** the suggested `onnx-community` repo is in transformers.js format (no `genai_config.json`) → I converted the model myself instead.
- **Size estimate:** it estimated the model at ~500 MB; measured ~315 MB → I put the measured number in the plan.
- **CI trigger:** the first workflow ran only on `main` and on PRs, so pushes to the lane branch weren't validated → I added `lane/**`.
- **Actions versions:** it wrote `actions/*@v4`; GitHub warned that these target the deprecated Node 20 → I bumped them to the current majors.
- **`.gitignore`:** the scaffold's `*.onnx` pattern also matches the `src/Extractor.Onnx/` folder on case-insensitive Windows git, so the project was silently never committed. The build didn't fail because a missing ProjectReference is only a warning. Fixed on `main`; the CI weights check now uses `git ls-files` pathspecs (`*.onnx`, no trailing `*`), which can't match source folders.
- **Eval labels:** the run scored "tomatoes" → `tomato` and "blue pen" → `blue pen` as misses. Editing the labels after seeing the scores would inflate them, so I left the labels alone and listed these misses in the README.
- **README run instructions:** the draft said to run `get-model` before installing the app, but the script needs the app's folder to exist; and `./scripts/get-model.ps1` fails on a default Windows machine (scripts are blocked). The fresh-clone check caught both → I fixed the order and added `powershell -ExecutionPolicy Bypass -File`.
