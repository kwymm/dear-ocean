"""Bring a base colour texture into the art bible's colour range (docs/ART_BIBLE.md), in place.

    blender -b -P tools/blender_grade.py -- <basecolor.png> <saturation> <brightness>

saturation and brightness are multipliers (1 = unchanged), e.g. 0.85 1.05.
tools/blender_review.py shows each model's mean saturation/brightness and the range to aim for.
"""
import os
import sys

import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
path, sat, val = os.path.abspath(argv[0]), float(argv[1]), float(argv[2])
img = bpy.data.images.load(path)
px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
lum = (px[:, :3] @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32))[:, None]
px[:, :3] = np.clip((lum + (px[:, :3] - lum) * sat) * val, 0, 1)
img.pixels.foreach_set(px.ravel())
img.save()
print(f"GRADE {path}: saturation x{sat}, brightness x{val}")
