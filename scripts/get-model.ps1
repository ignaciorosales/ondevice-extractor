# Downloads the converted model (pinned revision) from Hugging Face, checks SHA256,
# and pushes it to the running emulator/device. Needs only PowerShell and adb: no Python, no login.
# Usage: ./scripts/get-model.ps1            (download + push)
#        ./scripts/get-model.ps1 -NoPush    (download only, e.g. for desktop runs)
param([switch]$NoPush)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # Windows PowerShell's progress bar makes downloads very slow

$Repo = 'Ignaciorosales97/Qwen2.5-0.5B-Instruct-onnx-genai-int4-cpu'
$Revision = '2511bfec6be335f3178c6f133a565230d0075735'
$Package = 'com.ignaciorosales.ondeviceextractor'
$ModelName = 'qwen2.5-0.5b-instruct-int4'
$Files = [ordered]@{
    'chat_template.jinja'   = '8aa40ce145adb73cb3a75194dc0224702a95850ec5275cabb728496bbd749fc6'
    'genai_config.json'     = '18f501d07029d5c4b6ada86a24d760b505636788a5b0d875251085123630b1bc'
    'model.onnx'            = '2b849a52a7b0e92101e06cc938666cd82d8f15e8e7ab69685cdd9d094e1e84da'
    'model.onnx.data'       = '002a353e579e968274206c419d501b67c015b1bfc1c6b21c78e755962cd3d271'
    'tokenizer.json'        = '3fd169731d2cbde95e10bf356d66d5997fd885dd8dbb6fb4684da3f23b2585d8'
    'tokenizer_config.json' = '0f878fe2af5851495fe7dca63ab5807dbbb13469e034d902667367b8c47f75ef'
}

$Out = Join-Path $PSScriptRoot "../models/$ModelName"
New-Item -ItemType Directory -Force $Out | Out-Null
foreach ($name in $Files.Keys) {
    $path = Join-Path $Out $name
    if (-not (Test-Path $path) -or (Get-FileHash $path -Algorithm SHA256).Hash -ne $Files[$name]) {
        Write-Host "Downloading $name"
        Invoke-WebRequest "https://huggingface.co/$Repo/resolve/$Revision/$name" -OutFile $path
    }
    if ((Get-FileHash $path -Algorithm SHA256).Hash -ne $Files[$name]) { throw "SHA256 mismatch for $name" }
}
Write-Host "Model OK (~315 MB, SHA256 verified): $Out"
if ($NoPush) { return }

# adb writes progress to stderr; Windows PowerShell 5.1 would treat that as fatal under 'Stop'. Check exit codes instead.
$ErrorActionPreference = 'Continue'
adb get-state 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'No emulator/device found. Start one and check `adb devices`.' }
if (-not (adb shell pm list packages $Package)) {
    throw "Install the app first (dotnet build src/Extractor.App -t:Run -f net10.0-android, or adb install the APK from CI), then re-run."
}
# The app must create its own files folder before we push into it; if adb creates it, the app can't read it.
adb shell "monkey -p $Package 1 >/dev/null 2>&1"
Start-Sleep -Seconds 3
$Dest = "/sdcard/Android/data/$Package/files/models/$ModelName"
adb shell mkdir -p $Dest
adb push "$Out/." $Dest
if ($LASTEXITCODE -ne 0) { throw 'adb push failed (check free space on the emulator: ~350 MB needed).' }
Write-Host 'Model pushed. Restart the app to use it.'
