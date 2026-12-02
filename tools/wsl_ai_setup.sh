#!/usr/bin/env bash
# Installs UniRig (rigging) and UniMate (text-to-motion) inside WSL Ubuntu 24.04, as root.
# Both are Linux-first research code; this follows their READMEs with prebuilt wheels only.
#   wsl -d Ubuntu-24.04 -u root -- bash tools/wsl_ai_setup.sh <base|unirig|unimate|all>
# Re-running a stage is safe.
set -euo pipefail
AI=${AI_HOME:-/root/ai}
export PATH="$HOME/.local/bin:$PATH" DEBIAN_FRONTEND=noninteractive

base() {
  apt-get update -qq
  # git/compilers for the git dependencies; X/GL libs the pip `bpy` (Blender) module loads
  apt-get install -y -qq git git-lfs curl ca-certificates build-essential libgl1 libegl1 libxrender1 libxi6 \
    libxkbcommon0 libsm6 libxxf86vm1 libxfixes3 libglib2.0-0 libgomp1 libusb-1.0-0 >/dev/null
  command -v uv >/dev/null || curl -LsSf https://astral.sh/uv/install.sh | sh
  mkdir -p "$AI"
  [ -d "$AI/UniRig" ] || git clone -q --depth 1 https://github.com/VAST-AI-Research/UniRig "$AI/UniRig"
  [ -d "$AI/UniMate" ] || git clone -q --depth 1 https://github.com/Friedrich-M/UniMate "$AI/UniMate"
  git lfs install -q && git -C "$AI/UniRig" lfs pull  # example meshes are stored in Git LFS
  echo "base OK"
}

unirig() {
  cd "$AI/UniRig"
  [ -d .venv ] || uv venv -q -p 3.11 .venv
  # torch 2.5.1 + CUDA 12.4 so the official prebuilt flash-attn wheel matches (no CUDA toolkit compile)
  uv pip install -q -p .venv torch==2.5.1 torchvision==0.20.1 --index-url https://download.pytorch.org/whl/cu124
  uv pip install -q -p .venv "https://github.com/Dao-AILab/flash-attention/releases/download/v2.7.4.post1/flash_attn-2.7.4.post1+cu12torch2.5cxx11abiFALSE-cp311-cp311-linux_x86_64.whl"
  grep -v '^flash_attn' requirements.txt > /tmp/unirig-req.txt
  uv pip install -q -p .venv -r /tmp/unirig-req.txt spconv-cu120
  uv pip install -q -p .venv --no-build torch_scatter torch_cluster -f https://data.pyg.org/whl/torch-2.5.0+cu124.html
  uv pip install -q -p .venv numpy==1.26.4
  .venv/bin/python -c "import torch, flash_attn, spconv, torch_scatter, torch_cluster, bpy; print('UniRig OK torch', torch.__version__, 'cuda', torch.cuda.is_available())"
}

unimate() {
  cd "$AI/UniMate"
  [ -d .venv ] || uv venv -q -p 3.10 .venv
  uv pip install -q -p .venv "setuptools<81" wheel
  # requirements.txt mixes PyPI, the PyTorch and the Blender indexes
  uv pip install -q -p .venv -r requirements.txt --no-build-isolation --index-strategy unsafe-best-match
  .venv/bin/hf download Linzhan/UniMate --repo-type model --local-dir outputs \
    --include "unimate_uniml3d_f60_v3/*.json" --include "unimate_uniml3d_f60_v3/*.npy" \
    --include "unimate_uniml3d_f60_v3/checkpoints/checkpoint_step_150000.pt" >/dev/null
  # UniMate's scripts call `blender -b ... -P script.py -- args`. A Blender binary's own Python cannot import the
  # venv's torch, so run those scripts on the venv's bpy 4.0 module instead (its README allows either).
  cat > .venv/bin/blender <<'SHIM'
#!/usr/bin/env bash
script=""
while [ $# -gt 0 ]; do case "$1" in -P|--python) script="$2"; shift 2 ;; --) shift; break ;; *) shift ;; esac; done
[ -n "$script" ] || { echo "blender shim: only '-P script.py' is supported" >&2; exit 2; }
exec "$(dirname "$0")/python" "$script" -- "$@"
SHIM
  chmod +x .venv/bin/blender
  .venv/bin/python -c "import torch, bpy, unimate; print('UniMate OK torch', torch.__version__, 'cuda', torch.cuda.is_available())"
}

case "${1:-all}" in
  base) base ;;
  unirig) unirig ;;
  unimate) unimate ;;
  all) base; unirig; unimate ;;
  *) echo "usage: $0 <base|unirig|unimate|all>"; exit 2 ;;
esac
