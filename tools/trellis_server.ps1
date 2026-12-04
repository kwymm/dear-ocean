# Starts the local TRELLIS.2 API at http://127.0.0.1:7960 (andrakis/TRELLIS.2-stableprojectorz, low-VRAM mode for 8 GB GPUs).
# Installed in $env:USERPROFILE\ai\TRELLIS.2 (ASCII path: CUDA tools break on non-ASCII paths).
# Commercial-safe: MIT UV rasteriser instead of nvdiffrast, and RMBG-2.0 (CC BY-NC) is never loaded,
# so input images need a plain background (tools/trellis_generate.py sends chroma_key=auto) or an alpha channel.
$root = if ($env:TRELLIS_HOME) { $env:TRELLIS_HOME } else { "$env:USERPROFILE\ai\TRELLIS.2" }
$env:HF_HOME = "$root\hf_cache"
$env:HF_HUB_DISABLE_TELEMETRY = "1"
$env:TRELLIS_UV_RASTERIZER = "torch"
$env:TRELLIS_NO_REMBG = "1"
# 16 GB RAM PC: serve 512 only by default, so the two 1024 flow models are never loaded. Set TRELLIS_MAX_RESOLUTION=1536
# before starting to serve 1024/1536: run `python make_fp16_twins.py` once first (their weights are then paged from disk),
# and start it in its own window (tools/trellis_server_window.ps1) so a memory clean-up of the calling app cannot stop it.
if (-not $env:TRELLIS_MAX_RESOLUTION) { $env:TRELLIS_MAX_RESOLUTION = "512" }
$env:MIMALLOC_PURGE_DELAY = "0"
$env:PYTHONNOUSERSITE = "1"
Set-Location $root
& "$root\venv\Scripts\python.exe" -u .\api_spz\main_api.py --host 127.0.0.1 --port 7960 @args
