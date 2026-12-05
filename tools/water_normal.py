"""A tiling normal map of small water ripples for Shaders/WaterSurface.shader (visual polish, 2026-12-05).

Random waves in the frequency domain (so the map tiles by construction), a soft band of wavelengths with no single
dominant one, made into a height field and then normals. The shader scrolls two copies at different sizes and speeds.
usage: python water_normal.py <out.png> [size=256] [seed=7]
"""
import sys
import numpy as np
from PIL import Image

out = sys.argv[1]
size = int(sys.argv[2]) if len(sys.argv) > 2 else 256
rng = np.random.default_rng(int(sys.argv[3]) if len(sys.argv) > 3 else 7)

k = np.fft.fftfreq(size) * size  # cycles per tile
kx, ky = np.meshgrid(k, k)
kr = np.hypot(kx, ky)
# a band round 6-20 cycles a tile, a little stretched along one direction (wind) so it does not look like cells
amp = np.exp(-((np.log(np.maximum(kr, 1e-6)) - np.log(10.0)) ** 2) / (2 * 0.55 ** 2))
amp *= 1.0 + 0.35 * (kx / np.maximum(kr, 1e-6)) ** 2
amp[0, 0] = 0
spec = amp * np.exp(2j * np.pi * rng.random((size, size)))
h = np.real(np.fft.ifft2(spec))
h /= np.abs(h).max()
# slopes by the spectrum (exact for a periodic field), scaled so the steepest slope is about 0.6
gx = np.real(np.fft.ifft2(spec * 2j * np.pi * kx / size))
gy = np.real(np.fft.ifft2(spec * 2j * np.pi * ky / size))
s = 0.6 / max(np.abs(gx).max(), np.abs(gy).max())
n = np.stack([-gx * s, -gy * s, np.ones_like(gx)], -1)
n /= np.linalg.norm(n, axis=-1, keepdims=True)
img = ((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)
Image.fromarray(img, "RGB").save(out)
# self-check: the map tiles (the first and last columns and rows join as smoothly as neighbours inside)
edge = np.abs(n[:, 0] - n[:, -1]).mean() + np.abs(n[0] - n[-1]).mean()
inner = np.abs(n[:, 1] - n[:, 0]).mean() + np.abs(n[1] - n[0]).mean()
assert edge < inner * 1.5, (edge, inner)
print(f"{out}: {size}px, edge step {edge:.4f} vs inner {inner:.4f}, mean z {n[..., 2].mean():.3f}")
