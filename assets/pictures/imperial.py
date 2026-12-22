"""Draws the pictures of the Imperial Court that no source has: recoloured stones, star floors, damask, painted skies, leaded glass.

Run it from the root of the repository, after tools/assets.ps1 has filled work/sources: python assets/pictures/imperial.py
The stones and the cloth start from CC0 pictures of ambientCG (Marble009, Marble016, Marble021, Tiles081, Fabric026); the recipes of
assets/materials that name the results also name those works, for their relief, so docs/CREDITS.md lists them.
The whites are kept near 60 % of full light: the lamps of the castle were set for stones half as bright.
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SOURCES = HERE.parent.parent / "work" / "sources"
SIZE = 1024
GOLD = np.array([0.62, 0.47, 0.20])
LEAD = np.array([0.16, 0.15, 0.14])


def read(name):
    path = SOURCES / name / f"{name}_2K-JPG_Color.jpg"
    return np.asarray(Image.open(path).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS), float) / 255


def save(name, colour, colours=256):
    picture = Image.fromarray((np.clip(colour, 0, 1) * 255).round().astype("u1"))
    picture.quantize(colours, Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).save(HERE / f"Imperial{name}.png", optimize=True)


def grey(colour):
    return colour.mean(2, keepdims=True)


def grid(height=SIZE, width=SIZE):
    """x and y of each pixel, 0 to 1."""
    y, x = np.mgrid[0:height, 0:width]
    return (x + 0.5) / width, (y + 0.5) / height


def marble():
    colour = read("Marble021")
    shade = grey(colour)
    vein = np.clip((np.median(shade) - shade) * 4.5, 0, 1)
    save("Marble", colour ** 1.2 * [0.665, 0.645, 0.605] * (1 - vein) + np.array([0.60, 0.42, 0.17]) * vein)


def porphyry():
    save("Porphyry", (grey(read("Marble009")) * 0.85 + 0.13) * [1.45, 0.36, 0.34])


def black():
    shade = grey(read("Marble016"))
    vein = np.clip((shade - np.median(shade)) * 3.5, 0, 1)
    save("Black", (0.05 + 0.35 * shade) * np.array([1, 0.98, 0.96]) * (1 - vein) + np.array([0.66, 0.50, 0.24]) * vein)


def stars():
    colour = read("Tiles081")
    shade = grey(colour)
    light = np.clip((shade - 0.30) * 5, 0, 1)
    dark = np.clip(shade * 1.5 + 0.12, 0, 1)
    white = colour * [0.74, 0.72, 0.68]
    save("FloorPorphyry", white * light + dark * [0.90, 0.36, 0.31] * (1 - light))
    save("FloorGreen", white * light + dark * [0.42, 0.78, 0.60] * (1 - light))


def damask():
    x, y = grid()
    column, row = (x * 4) % 1 - 0.5, (y * 4) % 1 - 0.5
    r, a = np.hypot(column, row), np.arctan2(row, column)
    motif = (np.abs(r - 0.30 - 0.10 * np.cos(4 * a)) < 0.022) | (r < 0.05 + 0.05 * np.cos(4 * a) ** 2) | (np.abs(np.abs(column) + np.abs(row) - 0.5) < 0.014)
    cloth = grey(read("Fabric026"))
    cloth /= cloth.mean()
    save("Damask", np.where(motif[..., None], GOLD * (0.75 + 0.25 * cloth), np.array([0.40, 0.045, 0.06]) * cloth))


def night():
    colour = np.full((SIZE, SIZE, 3), [0.045, 0.075, 0.19])
    x, y = grid()
    rng = np.random.default_rng(5)
    for _ in range(60):
        cx, cy, size = rng.random(), rng.random(), 0.007 + 0.018 * rng.random() ** 2
        dx, dy = (x - cx + 0.5) % 1 - 0.5, (y - cy + 0.5) % 1 - 0.5
        colour[np.hypot(dx, dy) < size * (0.45 + 0.55 * np.abs(np.cos(4 * np.arctan2(dy, dx))) ** 6)] = [0.80, 0.62, 0.28]
    save("Night", colour)


def clouds():
    """Soft clouds, 0 to 1, that repeat in both directions."""
    rng = np.random.default_rng(8)
    waves = np.hypot(*np.meshgrid(np.fft.fftfreq(SIZE) * SIZE, np.fft.fftfreq(SIZE) * SIZE))
    total = np.zeros((SIZE, SIZE))
    for step in range(2, 8):
        band = np.fft.ifft2(np.fft.fft2(rng.standard_normal((SIZE, SIZE))) * np.exp(-(((waves - 2 ** step) / (2 ** step * 0.5)) ** 2))).real
        total += band / band.std() / 2 ** (step * 0.9)
    return np.clip((total - total.mean()) / total.std() * 0.42 + 0.28, 0, 1)[..., None] ** 1.3


def heaven():
    cloud = clouds()
    save("Heaven", np.array([0.40, 0.52, 0.65]) * (1 - cloud) + np.array([0.72, 0.69, 0.64]) * cloud)


def oculus():
    """A round window: the sky behind gilded rays."""
    x, y = grid()
    u, v = 2 * x - 1, 2 * y - 1
    r, a = np.hypot(u, v), np.arctan2(v, u)
    cloud = clouds()
    colour = np.array([0.52, 0.66, 0.82]) * (1 - cloud) + np.array([0.86, 0.87, 0.86]) * cloud
    rays = (np.abs((a / (math.pi / 8) + 0.5) % 1 - 0.5) * r * 0.39 < 0.012) & (r > 0.18) & (r < 0.98)
    rings = (np.abs(r - 0.18) < 0.02) | (np.abs(r - 0.6) < 0.014) | (np.abs(r - 0.98) < 0.03)
    colour[rays | rings] = [0.36, 0.24, 0.08]
    colour[r > 1] = [0.30, 0.05, 0.06]
    save("Oculus", colour)


def window():
    """Tall leaded glass: pale quarries, a border of crimson and gold. Its top is an arch, cut by the model."""
    height, width = 1024, 512
    x, y = grid(height, width)
    px, py = x * 400, y * height
    colour = np.stack([0.58 + 0.14 * y, 0.70 + 0.08 * y, 0.82 - 0.02 * y], -1)
    left, right = (px / 57 + py / 80) % 1, (px / 57 - py / 80) % 1
    colour *= (0.88 + 0.12 * ((np.floor(px / 57 + py / 80) * 7 + np.floor(px / 57 - py / 80) * 13) % 5) / 5)[..., None]
    lead = (np.minimum(left, 1 - left) < 0.035) | (np.minimum(right, 1 - right) < 0.035)
    sides, foot = (px < 34) | (px > 366), py > height - 34
    crimson = np.where(sides, (py // 68) % 2 == 0, (px // 68) % 2 == 0)
    border = sides | foot
    colour[lead] = LEAD
    colour[(np.abs(px - 200) < 4) | (py % 256 < 8)] = LEAD
    colour[border & crimson], colour[border & ~crimson] = [0.34, 0.03, 0.04], [0.50, 0.33, 0.10]
    save("Window", colour)


def sky_glass():
    """Panes of a glass roof, framed in gilded iron: they repeat."""
    x, y = grid(512, 512)
    colour = np.empty((512, 512, 3))
    colour[:] = [0.56, 0.68, 0.80]
    colour[((x * 2) % 1 < 0.03) | ((y * 2) % 1 < 0.03)] = [0.36, 0.24, 0.08]
    save("SkyGlass", colour)


if __name__ == "__main__":
    for draw in (marble, porphyry, black, stars, damask, night, heaven, oculus, window, sky_glass):
        draw()
