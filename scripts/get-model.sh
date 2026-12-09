#!/usr/bin/env bash
# Same as get-model.ps1, for macOS/Linux. Needs curl, shasum and adb: no Python, no login.
# Usage: ./scripts/get-model.sh [--no-push]
set -euo pipefail
REPO=Ignaciorosales97/Qwen2.5-0.5B-Instruct-onnx-genai-int4-cpu
REVISION=2511bfec6be335f3178c6f133a565230d0075735
PACKAGE=com.ignaciorosales.ondeviceextractor
MODEL=qwen2.5-0.5b-instruct-int4
OUT="$(cd "$(dirname "$0")/.." && pwd)/models/$MODEL"
FILES="
8aa40ce145adb73cb3a75194dc0224702a95850ec5275cabb728496bbd749fc6 chat_template.jinja
18f501d07029d5c4b6ada86a24d760b505636788a5b0d875251085123630b1bc genai_config.json
2b849a52a7b0e92101e06cc938666cd82d8f15e8e7ab69685cdd9d094e1e84da model.onnx
002a353e579e968274206c419d501b67c015b1bfc1c6b21c78e755962cd3d271 model.onnx.data
3fd169731d2cbde95e10bf356d66d5997fd885dd8dbb6fb4684da3f23b2585d8 tokenizer.json
0f878fe2af5851495fe7dca63ab5807dbbb13469e034d902667367b8c47f75ef tokenizer_config.json"

mkdir -p "$OUT"
echo "$FILES" | while read -r sha name; do
  [ -z "$name" ] && continue
  if [ ! -f "$OUT/$name" ] || [ "$(shasum -a 256 "$OUT/$name" | cut -d' ' -f1)" != "$sha" ]; then
    echo "Downloading $name"
    curl -fL --retry 3 -o "$OUT/$name" "https://huggingface.co/$REPO/resolve/$REVISION/$name"
  fi
  [ "$(shasum -a 256 "$OUT/$name" | cut -d' ' -f1)" = "$sha" ] || { echo "SHA256 mismatch for $name" >&2; exit 1; }
done
echo "Model OK (~315 MB, SHA256 verified): $OUT"
[ "${1:-}" = "--no-push" ] && exit 0

adb get-state >/dev/null 2>&1 || { echo "No emulator/device found. Start one and check 'adb devices'." >&2; exit 1; }
adb shell pm list packages "$PACKAGE" | grep -q "$PACKAGE" || {
  echo "Install the app first (dotnet build src/Extractor.App -t:Run -f net10.0-android, or adb install the APK from CI), then re-run." >&2; exit 1; }
# The app must create its own files folder before we push into it; if adb creates it, the app can't read it.
adb shell monkey -p "$PACKAGE" 1 >/dev/null 2>&1; sleep 3
DEST="/sdcard/Android/data/$PACKAGE/files/models/$MODEL"
adb shell mkdir -p "$DEST"
adb push "$OUT/." "$DEST"
echo "Model pushed. Restart the app to use it."
