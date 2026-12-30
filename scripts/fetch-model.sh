#!/usr/bin/env bash
# Downloads the translation model into models/ and checks every file.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p models
base=https://huggingface.co/khabouss/opus-mt-tc-big-en-ar-onnx/resolve/b5a4f26d632c3bfbbd38a007b4c62d193382f156
while read -r hash path; do
  file=models/$(basename "$path")
  echo "$hash  $file" | sha256sum --check --status 2>/dev/null || curl -fL --retry 4 -o "$file" "$base/$path"
  echo "$hash  $file" | sha256sum --check
done <<'LIST'
33ffda492209bfca9d6d00843529a412f7de42923bec6a426c567076ba3f349c onnx/decoder_model_merged_quantized.onnx
d8b018fc4b00f97089c89c2633a05829a4a82ea1d27a9dcd376753633da86dcb onnx/encoder_model_quantized.onnx
0a9b220e324e29d4fbab530747ab82968a79d5408f1b3210f0f6d812d148b7d2 source.spm
960481e296cda090df4cd16f1917984ae128c3faded421927c2ad295fdf5dd69 vocab.json
LIST
