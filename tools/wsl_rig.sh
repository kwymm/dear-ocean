#!/usr/bin/env bash
# Rig a mesh with UniRig (skeleton + skinning), inside WSL. Output is the input mesh with the predicted rig.
#   wsl -d Ubuntu-24.04 -u root -- bash tools/wsl_rig.sh <in.glb> <out_rigged.glb> [seed]
set -euo pipefail
in=$(realpath "$1"); out=$(realpath -m "$2"); seed=${3:-12345}
work=$(mktemp -d /tmp/rig.XXXXXX)
cd /root/ai/UniRig
source .venv/bin/activate
export HF_HUB_DISABLE_TELEMETRY=1
cp "$in" "$work/mesh.glb"  # work in /tmp: UniRig's scripts do not quote paths

# UniRig's launch scripts exit 0 even when a stage fails, so check each output
stage() { "$@" > "$work/log.txt" 2>&1 || true; }
need() { [ -s "$1" ] || { echo "UniRig: $2 failed, log: $work/log.txt" >&2; tail -5 "$work/log.txt" >&2; exit 1; }; }
stage bash launch/inference/generate_skeleton.sh --input "$work/mesh.glb" --output "$work/skeleton.fbx" --seed "$seed"
need "$work/skeleton.fbx" "skeleton prediction"
stage bash launch/inference/generate_skin.sh --input "$work/skeleton.fbx" --output "$work/skin.fbx"
need "$work/skin.fbx" "skinning"
stage bash launch/inference/merge.sh --source "$work/skin.fbx" --target "$work/mesh.glb" --output "$work/rigged.glb"
need "$work/rigged.glb" "merge"
mkdir -p "$(dirname "$out")"
cp "$work/rigged.glb" "$out"
rm -rf "$work"
echo "rigged -> $out"
