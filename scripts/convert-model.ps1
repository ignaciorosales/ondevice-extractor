# Reproduces the hosted model from the original Qwen weights (optional: get-model.ps1 downloads the result).
# Needs Python 3.10+ and ~2 GB of tooling. Takes ~5-10 min on a desktop CPU.
$ErrorActionPreference = 'Stop'
python -m pip install --user onnxruntime-genai==0.20.0 onnx onnx-ir transformers torch --index-url https://download.pytorch.org/whl/cpu --extra-index-url https://pypi.org/simple
python -c "from huggingface_hub import snapshot_download as d; d('Qwen/Qwen2.5-0.5B-Instruct', revision='7ae557604adf67be50417f59c2c2f167def9a775', local_dir='models/hf/Qwen2.5-0.5B-Instruct')"
python -m onnxruntime_genai.models.builder -i models/hf/Qwen2.5-0.5B-Instruct -o models/qwen2.5-0.5b-instruct-int4 -p int4 -e cpu -c models/cache
