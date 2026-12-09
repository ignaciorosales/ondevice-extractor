# AI log

Format: asked → AI suggested → kept / changed because.

## Where AI accelerated me

- **Platform check:** asked whether the ONNX Runtime GenAI NuGet works on the emulator → it verified that the package ships x86_64 Android binaries → kept; this settled the platform choice early.
- **Model tooling:** asked for a converter setup → it installed the converter and smoke-tested Qwen2.5-0.5B (correct JSON, 162 tok/s on a desktop CPU) → kept; the model choice rests on measurements, not guesses.
- **Verifiable clock:** asked how to prove the time box → it suggested a git tag `start` at minute 0 → kept.
- **Core lane, test-first:** asked for tests before code (parser, grounding, prompt, rules, LLM pipeline with a fake generator) → 41 tests, then an implementation that passed them on the first run → kept; I reviewed the test cases rather than the code.
- **CI:** asked for the workflow in PLAN §1 → test and android jobs passed on the first run, and the APK was uploaded (~28 MB) → kept.
- **Eval console:** asked for an LLM accuracy run over `cases.jsonl` → a ~50-line console comparing Rules with Qwen, schema off and on → kept. Its first run caught a real bug: with schema off (as on Android), the model returned arrays for "a blue pen and a red pencil", and the parser rejected them as Unparseable. PLAN §4 already said "several objects → the first", so this became a test-first parser fix.

- **Reading the real API:** asked how to call ONNX Runtime GenAI from C# → instead of relying on docs, it reflected over the 0.20.0 NuGet (`SetGuidance`, `ApplyChatTemplate`, `Generator` signatures) → kept; the generator compiled against the real API on the first try.
- **Desktop before device:** it ran the same C# generator on Windows first (~250 ms per sentence) before the slow emulator loop → kept; the emulator spike only had to test Android-specific behaviour.
- **Reviewer path:** asked whether reviewers would hit my setup problems → it hosted the converted model on Hugging Face and wrote `get-model` (HTTPS + SHA256, no Python or login), then tested it as a reviewer: empty folder, fresh install → kept.
- **Fresh-clone check (core lane):** asked to follow the README from a clean clone → tests, model download (12 s, all 6 hashes verified) and eval worked, and the eval reproduced the same scores with the hosted model → kept as the check that the reviewer path works.
- **Testing the shipped artifact:** it installed the APK that CI publishes, not just the local build, and found it couldn't run the model (see below).
- **Two lanes:** a device lane and a core lane in separate worktrees, merged through PRs → kept, at two because my review was the bottleneck (at work, 4–6). The lanes reviewed each other: the core lane found that `Lazy` cached a failed model load in the device lane's generator; fixed so the next call retries.

## Where I overrode or corrected it

- **pip command:** the plan's install command missed `onnx-ir` → I added it after the converter failed.
- **Model source:** the suggested `onnx-community` repo is in transformers.js format (no `genai_config.json`) → I converted the model myself instead.
- **Size estimate:** it estimated the model at ~500 MB; measured ~315 MB → I put the measured number in the plan.
- **CI trigger:** the first workflow ran only on `main` and on PRs, so pushes to the lane branch weren't validated → I added `lane/**`.
- **Actions versions:** it wrote `actions/*@v4`; GitHub warned that these target the deprecated Node 20 → I bumped them to the current majors.
- **`.gitignore`:** the scaffold's `*.onnx` pattern also matches the `src/Extractor.Onnx/` folder on case-insensitive Windows git, so the project was silently never committed. The build didn't fail because a missing ProjectReference is only a warning. Fixed on `main`; the CI weights check now uses `git ls-files` pathspecs (`*.onnx`, no trailing `*`), which can't match source folders.
- **Emulator storage:** the existing emulator had 296 MB free and growing its partition meant wiping my other apps → I had it create a dedicated AVD (4 GB RAM, 8 GB data) instead.
- **Guidance fallback:** its first fallback caught the "guidance unavailable" exception around `SetGuidance`; the emulator run showed `Generator` throws it → moved the catch, then verified the fallback on the device.
- **Push order:** pushing the model before installing the app left the folder owned by adb, so the app couldn't read it → `get-model` now opens the app first, so the app owns its folder.
- **AVX2 on the emulator:** it tried `-qemu -cpu host` to expose AVX2 → the emulator didn't boot; reverted and documented ~6 s per sentence instead of spending more time.
- **Misleading metric:** the log's "tok/s" included prompt processing (133 tokens) → relabelled with the prompt and generated token counts.
- **Folders without breaking a parallel lane:** I asked for a clearer structure → Core moved into folders, but namespaces stayed `Extractor.Core` so the core lane's in-flight eval branch kept compiling.
- **CI APK with desktop binaries:** the APK from CI failed with `libpthread.so.0 not found`. On a Linux build host, NuGet's RID fallback (android → linux-bionic → linux) packaged the desktop Linux ONNX Runtime libraries over the Android ones; Windows builds were fine. → The App excludes those native assets, and CI now fails if any `.so` in the APK needs glibc.
- **"No network calls":** the UI claimed it, but the ONNX Runtime `.aar` files request `INTERNET` for a telemetry client → the manifest removes the permission, so Android enforces the claim. Verified the model still runs without it.
- **Duplicate docs work:** both lanes opened a README PR at the same time (#5 and #6) → kept the complete README and folded the other's findings (run order, script policy) into it with credit. The lane split covered code, not the final docs pass; next time one lane owns it.
- **Eval labels:** the run scored "tomatoes" → `tomato` and "blue pen" → `blue pen` as misses. Editing the labels after seeing the scores would inflate them, so I left the labels alone and listed these misses in the README.
- **Brown shown as red:** I saw the swatch for `brown` render red. The color name went straight to the CSS table, where `brown` is #A52A2A → brown gets its own hex; other names still use CSS.
- **Scenario chips:** I asked for chips covering the brief's questions (how the answer becomes two fields, sentences it can't parse). Running every chip on both engines on the emulator found two app bugs: the "Running on device…" row showed while idle in Release (its binding went through the command's interface), and a chip tapped mid-run started a second, overlapping inference. Both fixed: an explicit `IsBusy` and a guard. It also found that grounding keeps nonsense that is in the sentence ("asdf qwerty zxcv" → color `asdf`) → I dropped that chip and listed it as a known limitation rather than add a color vocabulary that would reject `crimson`.
- **UI redesign:** I asked for a design that stands out → it proposed a dark theme built on the app's subject: "Color" in spectrum hues, the color tile filled with the extracted color (text switches dark/light by luminance), and a dashed "not stated" slot for empty fields, which is the brief's rule made visible. Checked on the emulator: the button's glow (`Shadow`) rendered on Android as a clipped rectangle → removed; the template's gray "Disabled" button look clashed → explicit styles fade instead.
- **README run instructions:** the draft said to run `get-model` before installing the app, but the script needs the app's folder to exist; and `./scripts/get-model.ps1` fails on a default Windows machine (scripts are blocked). The fresh-clone check caught both → I fixed the order and added `powershell -ExecutionPolicy Bypass -File`.
