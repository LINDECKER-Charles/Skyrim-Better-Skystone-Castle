"""Draws the glowing glass of the lanterns and of the leaded windows: python lamp-glass.py. Every picture repeats without a seam."""
import os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SIZE = 512
DEEP = {"amber": (0.50, 0.17, 0.03), "teal": (0.03, 0.26, 0.27)}
PALE = {"amber": (1.00, 0.66, 0.25), "teal": (0.45, 0.95, 0.86)}


def clouds(seed, roughness):
    """Smooth noise from 0 to 1 that repeats, by filtering its spectrum."""
    waves = np.fft.fftfreq(SIZE) * SIZE
    reach = np.maximum(np.hypot(*np.meshgrid(waves, waves)), 1)
    noise = np.random.default_rng(seed).standard_normal((SIZE, SIZE))
    field = np.fft.ifft2(np.fft.fft2(noise) * reach ** -roughness).real
    low, high = np.percentile(field, (1, 99))
    return np.clip((field - low) / (high - low), 0, 1)


def glass(colour, light):
    deep, pale = np.array(DEEP[colour]), np.array(PALE[colour])
    return deep + (pale - deep) * light[..., None]


def leaded(colour, across=4, lead=5):
    """Lozenges of glass, each with its own light, held by strips of lead."""
    y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE * across
    a, b = x + y / 2, x - y / 2
    inside = np.minimum.reduce([a % 1, 1 - a % 1, b % 1, 1 - b % 1]) * SIZE / across
    panes = np.random.default_rng(7).uniform(-0.28, 0.12, (across, across * 2))
    column, row = np.floor(a).astype(int), np.floor(b).astype(int)
    pane = panes[(column - row) % across, (column + row) % (across * 2)]
    picture = glass(colour, np.clip(0.35 + 0.45 * clouds(11, 1.7) + pane, 0, 1))
    held = np.clip((inside - lead) / 2, 0, 1)[..., None]
    return picture * held + 0.012 * (1 - held)


def save(name, picture):
    Image.fromarray((np.clip(picture, 0, 1) * 255).round().astype("uint8")).quantize(192).save(os.path.join(HERE, f"{name}.png"), optimize=True)


for colour in DEEP:
    save(f"lamp-{colour}", glass(colour, 0.25 + 0.65 * clouds(3, 1.8)))
    save(f"leaded-{colour}", leaded(colour))
