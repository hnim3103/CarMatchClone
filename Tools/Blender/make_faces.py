"""Rasterize five original lamp faces with supersampled coverage, in Blender."""
from pathlib import Path

import bpy
import numpy as np

OUTPUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/Visuals/CarFaces.png"
SAMPLES = 4
size = 64*SAMPLES
y, x = (np.indices((size, size)) + .5) / SAMPLES  # drawing coordinates, top down
ink = (29, 44, 58, 255)
ivory = (255, 251, 235, 255)


def lamp(cx, cy, rx, ry):
    return (abs((x-cx)/rx)**3 + abs((y-cy)/ry)**3) <= 1


def frame(mood):
    pixels = np.zeros((size, size, 4))
    for cx, sign in [(15, 1), (49, -1)]:
        ry = 22 if mood == "excited" else 20
        outer = lamp(cx, 23, 13, ry)
        inner = lamp(cx, 23, 10.6, ry-4)
        if mood == "happy":
            cut = 34 - .07*(x-cx)**2
            outer &= y < cut+4
            inner &= y < cut
        if mood in ("worried", "sad"):
            cut = (15 if mood == "worried" else 22) - sign*(x-cx)*.86
            inner &= y > cut
            outer &= y > cut-4
        pixels[outer] = ink
        pixels[inner] = ivory
        gaze = {"idle": (1,0), "happy": (0,-4), "worried": (-2,4),
                "excited": (0,-1), "sad": (1,8)}[mood]
        pupil = lamp(cx+gaze[0], 23+gaze[1], 5.4, 12 if mood != "excited" else 10)
        pixels[pupil & inner] = ink

    t = (x-32)/10
    if mood == "excited":
        mouth = lamp(32, 52, 8, 10)
    else:
        curve = {"idle": 54-5*t*t, "happy": 56-10*t*t,
                 "worried": 53+4*np.sin(4*t), "sad": 48+9*t*t}[mood]
        mouth = (abs(t) < 1) & (abs(y-curve) < 5.5)
    pixels[mouth] = ink
    # Average premultiplied samples, then store straight alpha for PNG.
    pixels = pixels.reshape(64, SAMPLES, 64, SAMPLES, 4).mean(axis=(1, 3))
    alpha = pixels[:, :, 3:4] / 255
    pixels[:, :, :3] /= np.where(alpha > 0, alpha, 1)
    return pixels


atlas = np.concatenate([frame(m) for m in ("idle", "happy", "worried", "excited", "sad")], axis=1)
image = bpy.data.images.new("CarFaces", width=320, height=64, alpha=True)
image.pixels.foreach_set(np.ascontiguousarray(atlas[::-1] / 255, dtype=np.float32).ravel())
OUTPUT.parent.mkdir(parents=True, exist_ok=True)
image.filepath_raw = str(OUTPUT)
image.file_format = "PNG"
image.save()
