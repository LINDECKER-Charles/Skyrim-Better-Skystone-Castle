"""Draws the dial of the pressure gauges and the round it is cut out in: python gauge-dial.py."""
import math
import os
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
SIZE, OVER = 512, 4
FACE, INK, RED = (226, 211, 170), (38, 27, 18), (142, 34, 20)
SWEEP = (-135, 135)

side = SIZE * OVER
picture = Image.new("RGB", (side, side), FACE)
draw = ImageDraw.Draw(picture)


def at(degrees, radius):
    """A place on the dial: 0 is up, clockwise, and the radius is a share of the half side."""
    angle = math.radians(degrees)
    return side / 2 * (1 + radius * math.sin(angle)), side / 2 * (1 - radius * math.cos(angle))


def mark(degrees, inner, outer, width, colour=INK):
    draw.line([at(degrees, inner), at(degrees, outer)], fill=colour, width=int(width * side))


def ring(radius, width, colour=INK, start=0, end=360):
    low, high = side / 2 * (1 - radius), side / 2 * (1 + radius)
    draw.arc([low, low, high, high], start - 90, end - 90, fill=colour, width=int(width * side))


for shade in range(40):
    ring(1.45 - shade * 0.0125, 0.008, tuple(int(c * (0.45 + 0.55 * shade / 40)) for c in FACE))
ring(0.80, 0.008)
ring(0.60, 0.004)
ring(0.795, 0.045, RED, 85, SWEEP[1])
for step in range(41):
    degrees = SWEEP[0] + step * (SWEEP[1] - SWEEP[0]) / 40
    mark(degrees, 0.62 if step % 10 == 0 else 0.68 if step % 5 == 0 else 0.74, 0.80, 0.014 if step % 5 == 0 else 0.005)
for degrees in range(SWEEP[0], SWEEP[1] + 1, 27):
    x, y = at(degrees, 0.50)
    half = side * 0.016
    draw.polygon([(x, y - half * 1.6), (x + half, y), (x, y + half * 1.6), (x - half, y)], outline=INK, width=int(side * 0.004))
for turn in range(8):
    mark(turn * 45, 0.10, 0.24, 0.006)
draw.polygon([at(38, 0.70), at(38 + 90, 0.045), at(38 + 180, 0.22), at(38 - 90, 0.045)], fill=INK)
hub = side * 0.045
draw.ellipse([side / 2 - hub, side / 2 - hub, side / 2 + hub, side / 2 + hub], fill=INK)
picture.resize((SIZE, SIZE), Image.LANCZOS).quantize(128).save(os.path.join(HERE, "gauge-dial.png"), optimize=True)

cut = Image.new("L", (side, side))
ImageDraw.Draw(cut).ellipse([0, 0, side - 1, side - 1], fill=255)
cut.resize((SIZE, SIZE), Image.LANCZOS).save(os.path.join(HERE, "gauge-round.png"), optimize=True)
