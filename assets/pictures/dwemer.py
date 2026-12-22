"""Draws the glass and the dial of the Dwemer theme. Needs numpy and Pillow: python dwemer.py writes the pictures beside this file."""
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).parent
CYAN, GREEN = (0.10, 0.86, 1.00), (0.22, 1.00, 0.66)
BRASS, ONYX = (0.66, 0.50, 0.25), (0.045, 0.055, 0.065)
TAU = 2 * np.pi


def save(name, colour):
    Image.fromarray((np.clip(colour, 0, 1) * 255 + 0.5).astype(np.uint8)).save(HERE / name, optimize=True)


def grid(size):
    axis = (np.arange(size) + 0.5) / size * 2 - 1
    x, y = np.meshgrid(axis, axis)
    return x, y, np.hypot(x, y), np.arctan2(y, x)


def lit(strength, hue):
    """Coloured light that turns white where it is strongest."""
    s = strength[..., None]
    return np.clip(s, 0, 1) * np.array(hue) + np.clip(s - 0.8, 0, 1) * 0.9


def lens(hue, size=512):
    """A pressed lens: rings of a lighthouse glass around a bright heart."""
    _, _, r, angle = grid(size)
    rings = 0.72 + 0.28 * np.cos(r * TAU * 7) ** 2
    spokes = 1 - 0.14 * (np.abs(np.sin(angle * 6)) < 0.05) * (r > 0.22)
    return lit((1.35 * np.exp(-(r / 0.30) ** 2) + 0.62 * (1 - r ** 3)) * rings * spokes, hue)


def glass(hue, size=256):
    """Ribbed glass that repeats both ways, for bands and lanterns."""
    x, y, _, _ = grid(size)
    ribs = 0.55 + 0.45 * np.abs(np.cos(x * TAU))
    waves = 0.90 + 0.10 * np.cos(y * np.pi)
    return lit(ribs * waves, hue)


def dial(size=1024):
    """The face of a tonal clock: brass circles and marks on onyx, and the light that shows through them."""
    x, y, r, angle = grid(size)
    edge = 1.6 / size * 2

    def ring(at, width):
        return np.clip((width / 2 - np.abs(r - at)) / edge + 0.5, 0, 1)

    def marks(count, inner, outer, width, turn=0.0):
        off = (angle / TAU * count + turn + 0.5) % 1 - 0.5
        near = np.clip((width / 2 - np.abs(off) * TAU / count * r) / edge + 0.5, 0, 1)
        return near * (r > inner) * (r < outer)

    def small_circles(count, at, radius, width):
        out = np.zeros_like(r)
        for i in range(count):
            a = TAU * i / count
            d = np.hypot(x - at * np.cos(a), y - at * np.sin(a))
            out = np.maximum(out, np.clip((width / 2 - np.abs(d - radius)) / edge + 0.5, 0, 1))
        return out

    def star(count, step, at, width):
        """The chords from each of count points of a circle to the one step further."""
        out = np.zeros_like(r)
        for i in range(count):
            a, b = TAU * i / count, TAU * (i + step) / count
            normal = np.array([np.cos((a + b) / 2), np.sin((a + b) / 2)])
            d = np.abs(x * normal[0] + y * normal[1] - at * np.cos((b - a) / 2))
            out = np.maximum(out, np.clip((width / 2 - d) / edge + 0.5, 0, 1) * (r < at))
        return out

    brass = np.max([ring(0.965, 0.07), ring(0.70, 0.045), ring(0.34, 0.035), marks(8, 0.36, 0.69, 0.030, 0.5), small_circles(8, 0.52, 0.085, 0.022)], axis=0)
    light = np.max([ring(0.90, 0.016), ring(0.755, 0.014), marks(64, 0.775, 0.815, 0.010), marks(16, 0.775, 0.87, 0.020), star(8, 3, 0.66, 0.016),
                    small_circles(8, 0.52, 0.045, 0.014), ring(0.24, 0.02), 0.9 * np.clip((0.13 - r) / 0.03, 0, 1)], axis=0)
    halo = np.max([0.30 * np.exp(-np.abs(r - 0.90) / 0.03), 0.26 * np.exp(-np.abs(r - 0.755) / 0.03), 0.5 * np.exp(-(r / 0.22) ** 2)], axis=0)
    inside = (r < 1)[..., None]
    light = np.maximum(light, halo) * (1 - brass)
    colour = np.where(brass[..., None] > 0, brass[..., None] * BRASS + (1 - brass[..., None]) * ONYX, np.array(ONYX))
    return np.where(inside, np.maximum(colour, lit(light, CYAN) * 0.8), np.array(ONYX)), lit(light, CYAN) * inside


if __name__ == "__main__":
    for name, hue in (("Cyan", CYAN), ("Green", GREEN)):
        save(f"DwemerLens{name}.png", lens(hue))
        save(f"DwemerGlass{name}.png", glass(hue))
    face, glow = dial()
    save("DwemerDial.png", face)
    save("DwemerDial_g.png", glow)
