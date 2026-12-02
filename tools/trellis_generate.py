# /// script
# requires-python = ">=3.10"
# dependencies = ["requests>=2.31"]
# ///
"""Image -> textured 3D model (GLB) with the local TRELLIS.2 server (start it with tools/trellis_server.ps1).

    uv run tools/trellis_generate.py <image.png> <out.glb> [--resolution 512|1024|1536] [--faces 50] [--texture 1024] [--seed N or 1,2,3,7]

The server never loads a background remover, so the image must have a plain, single-colour background
(the border colour is keyed out) or an alpha channel.
Each model gets a <out>.json beside it (image hash, seed, settings, server code version, time taken) so it
can be made again or traced back to its image.
"""
import argparse
import hashlib
import json
import os
import random
import subprocess
import sys
import time

import requests

SERVER = os.environ.get("TRELLIS_URL", "http://127.0.0.1:7960")


def main() -> None:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("image")
    p.add_argument("out")
    p.add_argument("--resolution", type=int, default=512, choices=[512, 1024, 1536], help="the server is set to 512 only on this PC")
    p.add_argument("--faces", type=int, default=50, help="target face count in thousands (server allows 10-1000)")
    p.add_argument("--texture", type=int, default=1024, choices=[512, 1024, 2048, 4096])
    p.add_argument("--seed", default=None,
                   help="one seed, or several to compare (e.g. 1,2,3,7): each is saved as <out>_s<seed>.glb")
    a = p.parse_args()
    if not os.path.isfile(a.image):
        p.error(f"image not found: {a.image}")
    try:
        requests.get(f"{SERVER}/ping", timeout=5).raise_for_status()
    except requests.RequestException:
        sys.exit(f"TRELLIS.2 server is not running at {SERVER}: start it with tools/trellis_server.ps1")

    seeds = [int(s) for s in a.seed.split(",")] if a.seed else [random.randint(0, 2**31 - 1)]
    stem, ext = os.path.splitext(a.out)
    for seed in seeds:
        generate(a, seed, a.out if len(seeds) == 1 else f"{stem}_s{seed}{ext}")


def generate(a, seed: int, out: str) -> None:
    print(f"generating (resolution {a.resolution}, seed {seed})...", flush=True)
    started = time.time()
    form = {
        "seed": seed, "resolution": a.resolution, "mesh_simplify": a.faces, "texture_size": a.texture,
        "apply_texture": "true", "output_format": "glb", "chroma_key": "auto",
    }
    with open(a.image, "rb") as f:
        r = requests.post(f"{SERVER}/generate_no_preview", files={"file": (os.path.basename(a.image), f)}, data=form, timeout=3600)
    if r.status_code != 200:
        sys.exit(f"generation failed ({r.status_code}): {r.text[:500]}")
    glb = requests.get(f"{SERVER}/download/model", timeout=300)
    glb.raise_for_status()
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, "wb") as f:
        f.write(glb.content)
    print(f"saved {out} ({len(glb.content) // 1024} KB, seed {seed})")
    home = os.environ.get("TRELLIS_HOME", os.path.expanduser("~/ai/TRELLIS.2"))
    code = subprocess.run(["git", "-C", home, "rev-parse", "HEAD"], capture_output=True, text=True).stdout.strip()
    with open(a.image, "rb") as f:
        image_sha = hashlib.sha256(f.read()).hexdigest()
    record = {
        "tool": "TRELLIS.2 (andrakis/TRELLIS.2-stableprojectorz)", "code": code or None, "weights": "microsoft/TRELLIS.2-4B",
        "image": os.path.relpath(a.image).replace("\\", "/"), "image_sha256": image_sha, "seed": seed, "settings": form,
        "output_sha256": hashlib.sha256(glb.content).hexdigest(), "seconds": round(time.time() - started, 1),
        "made": time.strftime("%Y-%m-%d %H:%M:%S"),
    }
    with open(os.path.splitext(out)[0] + ".json", "w", encoding="utf-8") as f:
        json.dump(record, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
