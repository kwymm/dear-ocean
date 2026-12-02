#!/usr/bin/env bash
# UniMate inside WSL: text-driven motion for a rigged asset (e.g. one rigged by tools/wsl_rig.sh).
#   bash tools/wsl_unimate.sh prep   <rigged.glb> <work_dir>          # label joints (offline rules), stop for review
#   bash tools/wsl_unimate.sh build  <rigged.glb> <work_dir>          # after checking <work_dir>/asset/annotation.json
#   bash tools/wsl_unimate.sh motion <work_dir> <prompt> [prompt...]  # sample motions; animated GLB/FBX land in <work_dir>/motions/animated
# Prompts work best in the training style: "An object walks forward." (one motion, starts with "An object").
set -euo pipefail
cmd=${1:?usage: prep|build|motion}; shift
cd /root/ai/UniMate
source .venv/bin/activate
export HF_HUB_DISABLE_TELEMETRY=1
EXP=outputs/unimate_uniml3d_f60_v3

case "$cmd" in
  prep)
    # rule labels: no LLM key needed; unnamed UniRig bones get geometric labels, reviewed before building
    python -m data_process.rig_preprocess run --input "$(realpath "$1")" --output_dir "$(realpath -m "$2")/asset" --annotate rule
    ;;
  build)
    d=$(realpath "$2")/asset
    python -m data_process.rig_preprocess run --input "$(realpath "$1")" --output_dir "$d" --annotation "$d/annotation.json"
    ;;
  motion)
    # env: REPS samples per prompt (2), CFG prompt strength (3; 5-7 when a prompt is ignored), RUN output subfolder name
    d=$(realpath "$1"); shift
    out="$d/motions${RUN:+/$RUN}"
    python -m unimate.inference.sample --exp_dir "$EXP" --asset "$d/asset" --prompt "$@" \
      --num_repetitions "${REPS:-2}" --cfg_scale "${CFG:-3}" --output_dir "$out"
    bash scripts/run_animate_motion.sh "$out"
    ls -la "$out/animated"
    ;;
  *) echo "usage: $0 prep|build|motion ..." >&2; exit 2 ;;
esac
