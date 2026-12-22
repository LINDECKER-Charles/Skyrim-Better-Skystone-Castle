"""Draws the patterns that materials carve or lay into stone, wood, hide and metal, from formulas alone: no source picture.

Run it from anywhere, with numpy and Pillow: python assets/pictures/patterns.py [Name...]
Each picture covers one repeat of a texture, about 256 units on the walls and floors of the game, and repeats without a seam.
Red: where the second material of the recipe shows. Green: the height. Blue: the light that reaches the place.
"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SIZE = 1024
UNIT = SIZE / 256  # pixels for one unit of the game
Y, X = np.mgrid[0:SIZE, 0:SIZE] + 0.5
DRAWN = {}


def pattern(function):
    DRAWN[function.__name__] = function
    return function


# ---- tools: all of them repeat at the edges

def blur(field, radius):
    """Gaussian, by its transform: the edges meet."""
    f = np.fft.fftfreq(SIZE)
    kernel = np.exp(-2 * (math.pi * radius) ** 2 * (f[:, None] ** 2 + f[None, :] ** 2))
    return np.fft.ifft2(np.fft.fft2(field) * kernel).real


def noise(seed, across, down=None, octaves=5, rough=0.55):
    """Clouds from 0 to 1. across, down: how many of them fit in the picture."""
    down = down or across
    rng, total, weight = np.random.default_rng(seed), np.zeros((SIZE, SIZE)), 1.0
    for _ in range(octaves):
        if max(across, down) > SIZE // 2:
            break
        grid = rng.random((down, across))
        x, y = X / SIZE * across, Y / SIZE * down
        i, j = np.floor(x).astype(int), np.floor(y).astype(int)
        u, v = x - i, y - j
        u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
        at = lambda b, a: grid[b % down, a % across]
        total += weight * ((at(j, i) * (1 - u) + at(j, i + 1) * u) * (1 - v) + (at(j + 1, i) * (1 - u) + at(j + 1, i + 1) * u) * v)
        across, down, weight = across * 2, down * 2, weight * rough
    low, high = np.percentile(total, [0.5, 99.5])
    return np.clip((total - low) / (high - low), 0, 1)


def step(field, low, high):
    t = np.clip((field - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def inside(distance, soft=1.2):
    """1 where the distance to the edge is negative."""
    return step(-distance, -soft, soft)


def cells(width, height, shift=0.0):
    """Place inside a cell, from its middle, and the number of the cell. shift: of every second row, as a share of the width."""
    row = np.floor(Y / height).astype(int)
    x = X + (row % 2) * shift * width
    column = np.floor(x / width).astype(int) % round(SIZE / width)
    return x % width - width / 2, Y % height - height / 2, column, row


def box(x, y, half_width, half_height, round_=0.0):
    dx, dy = np.abs(x) - half_width + round_, np.abs(y) - half_height + round_
    return np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0) - round_


def chance(seed, *numbers):
    """A number from 0 to 1 for each cell."""
    table = np.random.default_rng(seed).random((64, 64))
    a = numbers[0]
    b = numbers[1] if len(numbers) > 1 else 0 * a
    return table[a % 64, b % 64]


def voronoi(seed, count, stretch=1.0, wander=0.0, seams=False):
    """Distance to the nearest point, to the edge between two cells, and the number of the cell. stretch: cells taller than wide. wander: edges that bend.
    seams: also the way along the nearest edge, and the distance to the end of that edge."""
    X, Y = (globals()[k] + wander * (noise(seed + n, 5, 5, 4) - 0.5) for k, n in (("X", 100), ("Y", 200)))
    rng = np.random.default_rng(seed)
    down = max(1, round(count / stretch))
    a, b = np.meshgrid(np.arange(count), np.arange(down))
    points = np.stack([(a + 0.5 + (rng.random(a.shape) - 0.5) * 0.8) * SIZE / count, (b + 0.5 + (rng.random(a.shape) - 0.5) * 0.8) * SIZE / down], -1)
    i, j = np.floor(X / SIZE * count).astype(int), np.floor(Y / SIZE * down).astype(int)
    ds, ps, ids = [], [], []
    for dj in range(-2, 3):
        for di in range(-2, 3):
            q = points[(j + dj) % down, (i + di) % count]
            px = q[..., 0] + np.floor((i + di) / count) * SIZE - X
            py = (q[..., 1] + np.floor((j + dj) / down) * SIZE - Y) / stretch
            ds.append(np.hypot(px, py)); ps.append(np.stack([px, py], -1)); ids.append(((j + dj) % down) * count + (i + di) % count)
    ds, ps, ids = np.stack(ds), np.stack(ps), np.stack(ids)
    first = ds.argmin(0)
    take = lambda s: np.take_along_axis(s, first[None], 0)[0]
    p0, near = np.take_along_axis(ps, first[None, ..., None], 0)[0], take(ds)
    edge, second, way = np.full((SIZE, SIZE), 1e9), np.full((SIZE, SIZE), 1e9), np.zeros((SIZE, SIZE))
    for d, p in zip(ds, ps):
        gap = p - p0
        length = np.hypot(gap[..., 0], gap[..., 1])
        far = length > 1e-6
        here = np.where(far, ((p0 + p) * gap).sum(-1) / 2 / np.where(far, length, 1), 1e9)
        way = np.where(here < edge, (-p0[..., 0] * gap[..., 1] + p0[..., 1] * gap[..., 0]) / np.where(far, length, 1), way)
        edge, second = np.minimum(edge, here), np.where(here < edge, edge, np.minimum(second, here))
    return (near, edge, take(ids), way, second - edge) if seams else (near, edge, take(ids))


def strokes(lines, closed=False):
    """Distance to broken lines, each a list of points in pixels. They repeat at the edges."""
    best = np.full((SIZE, SIZE), 1e9)
    for line in lines:
        points = np.asarray(line, float)
        ends = np.roll(points, -1, 0) if closed else points[1:]
        for a, b in zip(points, ends):
            middle, reach = (a + b) / 2, np.hypot(*(b - a)) / 2 + 60
            for sx in (-SIZE, 0, SIZE):
                for sy in (-SIZE, 0, SIZE):
                    cx, cy = middle + (sx, sy)
                    x0, x1, y0, y1 = [int(np.clip(v, 0, SIZE)) for v in (cx - reach, cx + reach, cy - reach, cy + reach)]
                    if x0 >= x1 or y0 >= y1:
                        continue
                    x, y = X[y0:y1, x0:x1] - a[0] - sx, Y[y0:y1, x0:x1] - a[1] - sy
                    d = b - a
                    t = np.clip((x * d[0] + y * d[1]) / max(d @ d, 1e-9), 0, 1)
                    best[y0:y1, x0:x1] = np.minimum(best[y0:y1, x0:x1], np.hypot(x - t * d[0], y - t * d[1]))
    return best


def bevel(distance, wide):
    """Height of a raised shape: 0 at its edge, 1 from wide pixels inside."""
    return step(-distance, 0, wide)


def dome(distance, radius):
    return np.sqrt(np.clip(1 - (distance / radius) ** 2, 0, 1))


def save(name, cover, height, light=1.0, hollow=0.75, reach=9, tone=1.0):
    """hollow: how dark the bottom of a hole gets. tone: light and dark places that are no shadow."""
    low, high = height.min(), height.max()
    height = (height - low) / max(high - low, 1e-6)
    shade = 1 - hollow * np.clip(0.5 * (blur(height, reach) - height) + 0.8 * (blur(height, reach / 3) - height), 0, 1) * 2
    light = np.round(np.clip(shade, 0.12, 1) * light * tone * 63) / 63  # fewer steps: a smaller file
    picture = np.stack([np.clip(cover, 0, 1) * np.ones((SIZE, SIZE)), height, light], -1)
    Image.fromarray((np.clip(picture, 0, 1) * 255).round().astype("u1")).save(HERE / f"Pattern{name}.png", optimize=True)


def rivets(x, y, radius):
    d = np.hypot(x, y)
    return dome(d, radius), inside(d - radius)


# ---- stone of the court

@pattern
def Panels():
    """Two slabs side by side, a low one under a tall one, each in a raised gilt moulding; a lozenge on the low ones."""
    half = SIZE / 2
    x = X % half - half / 2
    tall, low = 696, SIZE - 696
    up = Y < tall
    y = np.where(up, Y - tall / 2, Y - tall - low / 2)
    high = np.where(up, tall, low) / 2
    slab = box(x, y, half / 2 - 5, high - 5, 3)
    frame = np.abs(box(x, y, half / 2 - 42, high - 42, 4)) - 7
    inner = np.abs(box(x, y, half / 2 - 66, high - 66, 2)) - 2
    lozenge = (np.abs(x) / 1.35 + np.abs(y)) / 1.25 - 62
    disc = np.hypot(x, y) - 26
    ring = np.where(up, 99.0, np.minimum(np.abs(lozenge) - 4, disc))
    gilt = np.minimum(np.minimum(frame, inner), ring)
    height = 0.45 * bevel(slab, 6) - 0.16 * inside(box(x, y, half / 2 - 60, high - 60, 2), 5) + 0.45 * dome(np.minimum(np.abs(box(x, y, half / 2 - 42, high - 42, 4)), 7), 7) + 0.12 * inside(inner) + np.where(up, 0, 0.25 * bevel(ring, 8))
    save("Panels", inside(gilt), height, tone=0.93 + 0.07 * chance(3, (X // half).astype(int), up.astype(int)))


@pattern
def Guilloche():
    """Floor of the old basilicas: discs of two kinds that touch, each in a ribbon of teeth, small lozenges between them."""
    pitch, r = SIZE / 2, 252.0
    x, y, a, b = cells(pitch, pitch)
    d, t = np.hypot(x, y), np.arctan2(y, x)
    turn = lambda count: np.abs((t / math.tau * count) % 1 - 0.5) * 2
    ribbon = np.maximum(inside(np.abs(d - r + 5) - 5), inside(np.abs(d - r + 56) - 3))
    ribbon = np.maximum(ribbon, inside(np.abs(d - r + 31) - 15) * step(turn(40), 0.44, 0.56))
    wheel = np.maximum(inside(d - r + 74) * inside(116 + 50 * turn(8) - d), inside(np.abs(d - 74) - 5))
    wheel = np.maximum(wheel, inside(d - 40))
    plain = np.maximum(inside(np.abs(d - 128) - 44), inside(np.maximum(np.abs(x), np.abs(y)) - 38) * inside(d - 62))
    cover = np.maximum(ribbon, np.where((a + b) % 2 == 0, wheel, plain) * inside(d - r + 70))
    u, v = (X + Y + 64) % 128 - 64, (X - Y + 64) % 128 - 64
    cover = np.where(d > r + 6, inside(np.maximum(np.abs(u), np.abs(v)) - 38) - inside(np.maximum(np.abs(u), np.abs(v)) - 16), cover)
    joints = np.abs(blur(cover, 1.6) - 0.5)
    save("Guilloche", cover, step(joints, 0.0, 0.32), hollow=0.5, reach=4)


@pattern
def Coffers():
    """A ceiling of square coffers, three steps deep, a rose at the bottom of each."""
    wide = SIZE / 2
    x, y, a, b = cells(wide, wide)
    d = np.maximum(np.abs(x), np.abs(y))
    height = 1.0 * step(d, 196, 204) + 0.62 * (step(d, 158, 164) - step(d, 196, 204)) + 0.3 * (step(d, 126, 130) - step(d, 158, 164))
    beads = np.hypot((np.where(np.abs(x) > np.abs(y), y, x)) % 24 - 12, d - 178)
    height = height + 0.17 * dome(beads, 9) + 0.12 * dome(np.abs(d - 144), 7) + 0.1 * dome(np.abs(d - 232), 6)
    r, t = np.hypot(x, y), np.arctan2(y, x)
    rose = np.zeros_like(r)
    for count, reach, turn, tall in ((8, 104, 0.0, 0.3), (8, 74, 0.5, 0.42), (6, 44, 0.0, 0.52)):
        petal = np.abs(((t / math.tau * count + turn) % 1) - 0.5) * 2
        edge = reach * (0.62 + 0.38 * np.sqrt(np.clip(1 - petal ** 2.2, 0, 1)))
        rose = np.maximum(rose, inside(r - edge, 2) * tall * (0.55 + 0.45 * np.clip(r / reach, 0, 1)) * (1 - 0.35 * petal ** 6))
    rose = np.maximum(rose, 0.62 * dome(r, 17))
    height = np.maximum(height, rose)
    gilt = np.maximum.reduce([inside(r - 100) * step(rose, 0.05, 0.12), inside(np.abs(d - 178) - 11), inside(np.abs(d - 144) - 6), inside(np.abs(d - 232) - 6), inside(np.abs(d - 130) - 3)])
    save("Coffers", gilt, height, hollow=0.9, reach=20, tone=np.where(d > 196, 1, np.where(d > 158, 0.86, 0.5 + 0.3 * step(rose, 0.05, 0.12))))


def spiral(cx, cy, radius, turns, start, way, points=70):
    t = np.linspace(0, 1, points)
    r, a = radius * (1 - t) ** 0.8 + 5, start + way * t * turns * math.tau
    return np.stack([cx + r * np.cos(a), cy + r * np.sin(a)], -1), t


@pattern
def Scrolls():
    """Foliage in relief: a stem that waves, a spiral in each bend, leaves on both."""
    height = np.zeros((SIZE, SIZE))
    bands = 3
    for band in range(bands):
        base = SIZE * (band + 0.5) / bands
        t = np.linspace(0, 1, 160)
        flip = 1 if band % 2 == 0 else -1
        stem = np.stack([t * SIZE, base + flip * 104 * np.sin(t * math.tau * 2)], -1)
        height = np.maximum(height, 0.75 * dome(strokes([stem]), 13))
        for bend in range(4):
            way = flip * (1 if bend % 2 == 0 else -1)
            cx, cy = SIZE * (bend + 0.5) / 4, base - way * 18
            line, along = spiral(cx, cy, 98, 1.6, math.pi / 2 * way, way)
            height = np.maximum(height, 0.8 * dome(strokes([line]), 10))
            height = np.maximum(height, dome(np.hypot((X - cx + SIZE / 2) % SIZE - SIZE / 2, Y - cy), 24))
            for k in range(5, 52, 6):
                p, q = line[k], line[k + 1]
                out = math.atan2(p[1] - cy, p[0] - cx)
                along_ = math.atan2(q[1] - p[1], q[0] - p[0])
                size = 58 * (1 - along[k]) + 14
                direction = out + 0.7 * math.remainder(along_ - out, math.tau)
                tip = p + size * np.array([math.cos(direction), math.sin(direction)])
                height = np.maximum(height, leaf(p, tip, size * 0.3))
        for k in range(10, 160, 13):
            p, q = stem[k], stem[min(k + 1, 159)]
            a = math.atan2(q[1] - p[1], q[0] - p[0])
            for side in (-1, 1):
                direction = a + side * 0.85
                tip = p + 62 * np.array([math.cos(direction), math.sin(direction)])
                height = np.maximum(height, 0.9 * leaf(p, tip, 17))
    save("Scrolls", step(height, 0.08, 0.3), height, hollow=0.9, reach=8)


def leaf(foot, tip, wide):
    """Height of a pointed leaf with a groove along it."""
    d = np.asarray(tip) - foot
    length = math.hypot(*d)
    x, y = (X - foot[0] + SIZE / 2) % SIZE - SIZE / 2, (Y - foot[1] + SIZE / 2) % SIZE - SIZE / 2
    along, off = (x * d[0] + y * d[1]) / length ** 2, (x * d[1] - y * d[0]) / length
    half = wide * np.sin(math.pi * np.clip(along, 0, 1) ** 0.75)
    return np.where((along > 0) & (along < 1), np.clip(1 - np.abs(off) / np.maximum(half, 1e-3), 0, 1) ** 0.5 * (0.55 + 0.25 * step(np.abs(off), 0, 4)), 0)


@pattern
def Tufts():
    """Padded cloth held by gilt buttons, in lozenges."""
    wide, tall = SIZE / 8, SIZE / 6
    a, b = X / wide + Y / tall, X / wide - Y / tall
    u, v = np.abs((a % 1) - 0.5) * 2, np.abs((b % 1) - 0.5) * 2
    puff = np.sqrt(np.clip((1 - u ** 2.4) * (1 - v ** 2.4), 0, 1))
    x, y = np.minimum(a % 1, 1 - a % 1), np.minimum(b % 1, 1 - b % 1)
    px, py = (x + y) / 2 * wide, (x - y) / 2 * tall
    p1 = np.hypot((X + wide / 2) % wide - wide / 2, (Y + tall / 2) % tall - tall / 2)
    p2 = np.hypot(X % wide - wide / 2, Y % tall - tall / 2)
    d = np.minimum(p1, p2)
    height = 0.9 * puff + 0.25 * dome(d, 9)
    save("Tufts", inside(d - 8), height, hollow=1.0, reach=12, tone=0.72 + 0.28 * puff ** 0.7)


# ---- wood, stone, hide and iron of the hunters

@pattern
def Shingles():
    """Shingles of a stave church: rounded ends, each row over the one below."""
    wide, tall = SIZE / 10, SIZE / 8
    height, tone, best = np.zeros((SIZE, SIZE)), np.ones((SIZE, SIZE)), np.full((SIZE, SIZE), -1.0)
    for back in (0, 1):  # the row whose foot is here, then the one above that hangs over it
        row = np.floor(Y / tall).astype(int) - back
        x = X + (row % 2) * wide / 2
        column = np.floor(x / wide).astype(int) % 10
        x = x % wide - wide / 2
        lean = (chance(11, column, row % 8) - 0.5) * 10
        y = Y - np.floor(Y / tall) * tall + back * tall + lean
        long = tall * 1.32
        tip = np.where(y > long - wide / 2, np.hypot(x, y - long + wide / 2) - wide / 2 + 2.5, np.abs(x) - wide / 2 + 2.5)
        here = inside(tip, 1.5)
        level = 0.30 + 0.70 * np.clip(y / long, 0, 1) + 0.10 * chance(12, column, row % 8) - 0.14 * (1 - bevel(tip, 5))
        level = np.where(here > 0.5, level, -1)
        above = level > best
        best = np.where(above, level, best)
        tone = np.where(above, 0.62 + 0.38 * chance(13, column, row % 8), tone)
    height = np.maximum(best, 0)
    grain = noise(5, 90, 6, 3)
    save("Shingles", 0, height + 0.05 * grain, hollow=1.0, reach=10, tone=tone * (0.86 + 0.14 * grain))


def plait(centre, half, strands, waves, wide):
    """Height of a plait that runs across the picture."""
    best = np.zeros((SIZE, SIZE))
    for k in range(strands):
        t = np.linspace(0, 1, 90 * waves + 1)
        angle = math.tau * (t * waves + k / strands)
        y = centre + half * np.sin(angle) * (1 - 0.12 * np.cos(2 * angle))
        lift = np.cos((strands - 1) * angle) if strands % 2 == 0 else np.sin((strands - 1) * angle)
        for i in range(len(t) - 1):
            a, b = np.array([t[i] * SIZE, y[i]]), np.array([t[i + 1] * SIZE, y[i + 1]])
            x0, x1 = int(max(0, a[0] - wide - 2)), int(min(SIZE, b[0] + wide + 2))
            y0, y1 = int(max(0, min(a[1], b[1]) - wide - 2)), int(min(SIZE, max(a[1], b[1]) + wide + 2))
            px, py, d = X[y0:y1, x0:x1] - a[0], Y[y0:y1, x0:x1] - a[1], b - a
            s = np.clip((px * d[0] + py * d[1]) / (d @ d), 0, 1)
            off = np.hypot(px - s * d[0], py - s * d[1])
            level = np.where(off < wide, 0.62 + 0.2 * lift[i] + 0.18 * dome(off, wide) - 0.10 * (np.abs(off - wide * 0.45) < 1.8), 0)
            best[y0:y1, x0:x1] = np.maximum(best[y0:y1, x0:x1], level)
    return best


@pattern
def Knotwork():
    """Boards that lie, with a carved plait between two mouldings, once per repeat."""
    boards = 8
    y = Y % (SIZE / boards)
    gap = np.minimum(y, SIZE / boards - y)
    row = np.floor(Y / (SIZE / boards)).astype(int)
    band = np.abs(Y - 512 + 0.0)
    wood = 0.72 * step(gap, 1, 7)
    carved = plait(512, 100, 4, 3, 24)
    trough = inside(band - 136, 2)
    rail = dome(np.abs(band - 152), 15)
    height = np.where(band < 172, np.maximum(0.72 * (1 - trough) * 0.9, np.maximum(carved * trough, 0.95 * rail)), wood)
    nails = np.hypot((X + 128 * (row % 2)) % 512 - 256, y - SIZE / boards / 2)
    height = np.where(band > 172, height + 0.18 * dome(nails, 9), height)
    save("Knotwork", np.where(band > 172, inside(nails - 8), 0), height, hollow=1.0, reach=9, tone=np.where(band < 136, 0.45 + 0.55 * step(carved, 0.3, 0.75), 0.74 + 0.26 * chance(21, row, row)))


RUNES = {  # strokes on a grid 2 wide and 4 high, from the top
    "f": [[(0, 0), (0, 4)], [(0, 1.4), (1.6, 0)], [(0, 2.6), (1.6, 1.2)]], "u": [[(0, 4), (0, 0), (1.7, 1.3), (1.7, 4)]],
    "th": [[(0, 0), (0, 4)], [(0, 1), (1.4, 2), (0, 3)]], "a": [[(0, 0), (0, 4)], [(0, 0), (1.5, 1.2)], [(0, 1.3), (1.5, 2.5)]],
    "r": [[(0, 4), (0, 0), (1.5, 1), (0, 2), (1.6, 4)]], "k": [[(1.4, 0.6), (0, 2), (1.4, 3.4)]], "g": [[(0, 0), (1.9, 4)], [(1.9, 0), (0, 4)]],
    "h": [[(0, 0), (0, 4)], [(1.7, 0), (1.7, 4)], [(0, 1.4), (1.7, 2.6)]], "n": [[(0.8, 0), (0.8, 4)], [(0, 1.4), (1.7, 2.6)]], "i": [[(0.8, 0), (0.8, 4)]],
    "s": [[(1.5, 0), (0, 1.6), (1.5, 2.4), (0, 4)]], "t": [[(0.9, 0), (0.9, 4)], [(0, 1.1), (0.9, 0), (1.8, 1.1)]], "b": [[(0, 0), (0, 4)], [(0, 0), (1.4, 1), (0, 2), (1.4, 3), (0, 4)]],
    "m": [[(0, 4), (0, 0), (1.9, 1.7)], [(1.9, 4), (1.9, 0), (0, 1.7)]], "o": [[(0, 4), (1.8, 1.6), (0.9, 0), (0, 1.6), (1.8, 4)]], "z": [[(0.9, 0), (0.9, 4)], [(0, 0), (0.9, 1.4), (1.8, 0)]],
}


def rock(seed, joints):
    """Surface of a split stone, from 0 to 1."""
    big, fine = noise(seed, 7, 9, 6, 0.6), noise(seed + 1, 40, 40, 4, 0.7)
    split = np.abs(noise(seed + 2, 5, 11, 4) - 0.5)
    return (0.62 * big + 0.24 * fine + 0.14 * step(split, 0, 0.08)) * joints


def courses(seed, rows, joint=4.0, wander=7):
    """Rows of blocks of uneven length: distance to the edge of the block and its number."""
    shift = (noise(seed, 9, 9, 3) - 0.5) * wander
    y, x = Y + shift, X + (noise(seed + 1, 9, 9, 3) - 0.5) * wander
    edges = np.cumsum([0] + rows) / sum(rows) * SIZE
    row = np.clip(np.searchsorted(edges, y % SIZE, "right") - 1, 0, len(rows) - 1)
    top, bottom = edges[row], edges[row + 1]
    rng = np.random.default_rng(seed)
    best, number = np.full((SIZE, SIZE), 0.0), np.zeros((SIZE, SIZE), int)
    for r in range(len(rows)):
        parts = rng.integers(2, 4)
        cuts = np.sort((np.arange(parts) + rng.random(parts) * 0.5) / parts * SIZE)
        gaps = np.abs(((x[..., None] - cuts) + SIZE / 2) % SIZE - SIZE / 2).min(-1)
        which = np.searchsorted(cuts, x % SIZE) % parts
        best, number = np.where(row == r, gaps, best), np.where(row == r, r * 8 + which, number)
    edge = np.minimum(best, np.minimum(y % SIZE - top, bottom - y % SIZE))
    return edge - joint, number


@pattern
def Runes():
    """Split blocks, and a smooth course of runes between two lines."""
    band_at, half = 330, 82
    edge, number = courses(31, [330 - half, 2 * half, 210, 230, 172])
    band = np.abs(Y - band_at) - half
    flat = inside(band - 2, 2)
    stone = rock(32, 1.0) * (0.75 + 0.25 * chance(33, number)) + 0.25
    groove = np.where(flat > 0.5, step(-band, -1, 6), step(edge, -4, 7))
    height = np.where(flat > 0.5, 0.80 + 0.06 * noise(35, 30), stone) * groove
    text = "f u th a r k g s i t b m o z h n u r a t".split()
    lines, size = [], 23.0
    room = SIZE - sum(max(p[0] for line in RUNES[c] for p in line) for c in text) * size
    space = room / len(text)
    at = space / 2
    for c in text:
        wide = max(p[0] for line in RUNES[c] for p in line) * size
        lines += [[(at + px * size, band_at - 2 * size + py * size) for px, py in line] for line in RUNES[c]]
        at += wide + space
    cut = np.minimum(strokes(lines) - 5.5, np.abs(np.abs(Y - band_at) - 64) - 3)
    height = height - 0.34 * inside(cut, 3)
    save("Runes", inside(cut, 1.5), height, hollow=1.0, reach=9, tone=np.where(flat > 0.5, 1, 0.72 + 0.28 * chance(36, number)))


@pattern
def Stitches():
    """Hides sewn together: a seam that pulls, and a thong through it."""
    near, edge, cell, along, ends = voronoi(41, 3, wander=55, seams=True)
    wave = (noise(42, 12, 12, 4) - 0.5) * 10
    edge = np.maximum(edge + wave * 0.6, 0)
    height = 0.72 * step(edge, 1, 34) + 0.16 * noise(43, 10) + 0.1 * noise(44, 60, 60, 3)
    pucker = np.clip(1 - edge / 46, 0, 1)
    stitch = np.abs(along % 34 - 17)
    thong = inside(stitch - 4) * inside(edge - 15, 2) * step(ends, 8, 16)
    height = height + 0.10 * pucker * np.cos(along / 34 * math.tau) + 0.5 * thong * dome(np.minimum(stitch, 5), 5.5)
    save("Stitches", 0.8 * thong, height, hollow=0.9, reach=10, tone=0.55 + 0.45 * chance(45, cell))


@pattern
def Hammered():
    """Sheet iron beaten by hand, with riveted straps both ways."""
    near, edge, cell = voronoi(51, 26)
    beaten = 0.34 * step(near, 0, 26) + 0.12 * chance(52, cell) + 0.08 * noise(53, 8)
    x, y = X % SIZE - SIZE / 2, Y % (SIZE / 2) - SIZE / 4
    strap = np.minimum(np.abs(x) - 44, np.abs(y) - 34)
    raised = 0.34 + 0.4 * beaten
    height = np.where(strap < 0, beaten + raised * bevel(strap, 7), beaten)
    on_x = (np.abs(x) < 44) & (np.abs(y) > 60)
    d1 = np.hypot(np.abs(x) - 22, y % 64 - 32)
    d2 = np.hypot(x % 64 - 32, np.abs(y) - 15 + 0 * x)
    d = np.where(np.abs(x) < 44, np.where(np.abs(y) > 48, d1, 99), np.where(np.abs(y) < 34, d2, 99))
    boss = np.hypot(x, y)
    height = height + 0.36 * dome(d, 9) + 0.55 * dome(boss, 34)
    save("Hammered", 0.75 * inside(strap), height, hollow=0.9, reach=8, tone=0.8 + 0.2 * noise(54, 6))


def hair():
    """Hair combed downwards, from 0 to 1, and how far down its tuft each place is."""
    grain = np.random.default_rng(131).random((SIZE, SIZE))
    lean = (noise(132, 4, 4, 4) - 0.5) * 1.7
    total, x, y, weight = np.zeros((SIZE, SIZE)), X - 0.5, Y - 0.5, 0.0
    for k in range(64):
        share = 1 - k / 64
        total += share * grain[np.round(y).astype(int) % SIZE, np.round(x).astype(int) % SIZE]
        weight += share
        i, j = np.round(x).astype(int) % SIZE, np.round(y).astype(int) % SIZE
        x, y = x + np.sin(lean[j, i]), y - np.cos(lean[j, i])
    total = (total / weight - 0.5) * 7 + 0.5
    near, edge, cell = voronoi(133, 15, 1.9, 40)
    return np.clip(total, 0, 1), step(edge, 0, 30), cell


@pattern
def Fur():
    """Relief of a pelt."""
    strands, tuft, cell = hair()
    save("Fur", 0, 0.5 * strands + 0.5 * tuft * (0.7 + 0.3 * chance(134, cell)), hollow=0.9, reach=9)


@pattern
def FurColour():
    """Colour of a pelt: brown at the root, pale at the tips, darker along the back."""
    strands, tuft, cell = hair()
    back = noise(135, 3, 3, 4)
    pale = np.clip(0.20 + 0.42 * strands * (0.45 + 0.55 * tuft) + 0.30 * (back - 0.5) + 0.10 * (chance(136, cell) - 0.5), 0, 1)[..., None]
    root, middle, tip = np.array([0.10, 0.07, 0.05]), np.array([0.36, 0.26, 0.17]), np.array([0.66, 0.56, 0.43])
    colour = np.where(pale < 0.5, root + (middle - root) * pale * 2, middle + (tip - middle) * (pale - 0.5) * 2)
    Image.fromarray((np.clip(colour, 0, 1) * 255).round().astype("u1")).quantize(128, Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).save(HERE / "PatternFurColour.png", optimize=True)


# ---- stone, metal and glass of the machine

def key_band(centre, half, count):
    """Distance to a square meander that runs across the picture."""
    step_, lines = SIZE / count, []
    u = step_ / 6
    v = half / 2
    for k in range(count):
        x0, y0 = k * step_, centre
        path = [(0, 2), (0, -2), (5, -2), (5, 1), (2, 1), (2, -0.4), (3.4, -0.4)]
        lines += [[(x0 + a * u, y0 + b * v) for a, b in path], [(x0, y0 + 2 * v), (x0 + step_, y0 + 2 * v)]]
    return strokes(lines)


@pattern
def Key():
    """Slabs of basalt, chamfered, and a course with a bronze meander."""
    band_at, half = 172, 80
    top, bottom = band_at - half, band_at + half
    band = np.abs(Y - band_at) - half
    y = np.where(Y > bottom, Y - bottom, np.where(Y < top, Y + SIZE - bottom, 0))
    room = SIZE - 2 * half
    row = np.where(y < room / 2, 0, 1)
    x = (X + row * 256) % 512 - 256
    slab = box(x, y % (room / 2) - room / 4, 256 - 3, room / 4 - 3, 2)
    key = key_band(band_at, 52, 8) - 6.5
    rails = np.abs(np.abs(Y - band_at) - 73) - 4
    laid = np.minimum(key, rails)
    height = np.where(band < 0, 0.62 + 0.26 * bevel(laid, 4), 0.85 * bevel(slab, 26) + 0.08 * noise(61, 30, 30, 4) * bevel(slab, 26))
    number = row * 2 + (((X + row * 256) // 512) % 2).astype(int)
    save("Key", np.where(band < 0, inside(laid), 0), height, hollow=0.8, reach=9, tone=np.where(band < 0, 0.9, 0.78 + 0.22 * chance(62, number)))


@pattern
def Columns():
    """Basalt as it cools: upright prisms of six sides, broken across here and there."""
    count = 7
    wide = SIZE / count
    bend = (noise(71, 3, 4, 3) - 0.5) * 16
    x = X + bend
    k = np.floor(x / wide).astype(int) % count
    u = (x % wide) / wide - 0.5
    face = 1 - np.where(np.abs(u) < 0.27, 0.06 * np.abs(u) / 0.27, 0.06 + 0.72 * (np.maximum(np.abs(u) - 0.27, 0) / 0.23) ** 1.15)
    rng = np.random.default_rng(72)
    crack, number, lift = np.full((SIZE, SIZE), 99.0), np.zeros((SIZE, SIZE), int), np.zeros((SIZE, SIZE))
    for c in range(count):
        cuts = np.sort(rng.random(3) * 0.2 + np.arange(3) / 3 + 0.05) * SIZE
        tilt = Y + u * 14 * rng.choice([-1, 1]) + (noise(73, 12) - 0.5) * 6
        gap = np.abs((tilt[..., None] - cuts + SIZE / 2) % SIZE - SIZE / 2).min(-1)
        which = np.searchsorted(cuts, tilt % SIZE) % 3
        crack, number = np.where(k == c, gap, crack), np.where(k == c, c * 3 + which, number)
    lift = chance(74, number)
    height = (0.72 * face + 0.2 * lift + 0.08 * noise(75, 34, 34, 4)) * step(crack, 0, 6)
    save("Columns", 0, height, hollow=0.8, reach=9, tone=0.7 + 0.3 * chance(76, number))


@pattern
def Plating():
    """Sheets of brass in raised frames with rivets, the damp in their corners."""
    wide, tall = SIZE / 2, SIZE / 3
    row = np.floor(Y / tall).astype(int)
    x = (X + (row % 2) * wide / 2)
    column = np.floor(x / wide).astype(int) % 2
    x, y = x % wide - wide / 2, Y % tall - tall / 2
    d = box(x, y, wide / 2, tall / 2)
    frame = 34.0
    pane = box(x, y, wide / 2 - frame, tall / 2 - frame, 14)
    seam = step(-d, 1, 5)
    height = seam * (0.62 - 0.42 * bevel(pane, 9) + 0.30 * bevel(box(x, y, wide / 2 - 68, tall / 2 - 68, 10), 18))
    along = np.where(np.abs(x) / wide * tall > np.abs(y) + 0 * x, 0, 1)
    rx, ry = np.abs(x) - (wide / 2 - 17), np.abs(y) - (tall / 2 - 17)
    sx, sy = wide / 8, tall / 5
    side = np.hypot(rx, (y + sy / 2) % sy - sy / 2)
    edge = np.hypot(ry, (x + sx / 2) % sx - sx / 2)
    d2 = np.minimum(side, edge)
    height = height + 0.34 * dome(d2, 9)
    damp = noise(81, 10, 6, 6, 0.62)
    corner = np.clip(1 + pane / 60, 0, 1) * (pane < 0) + 0.55 * (pane >= 0) * (1 - dome(d2, 10))
    drips = noise(82, 60, 3, 4)
    rot = step(0.62 * damp + 0.30 * corner + 0.18 * drips, 0.60, 0.80)
    save("Plating", 0.6 * rot, height, hollow=0.85, reach=8, tone=0.84 + 0.16 * chance(83, column, row))


@pattern
def Patina():
    """Copper sheets where the green runs down from the seams."""
    wide, tall = SIZE / 3, SIZE / 2
    column = np.floor(X / wide).astype(int)
    y = (Y + (column % 3) * tall / 3)
    row = np.floor(y / tall).astype(int) % 2
    x, y = X % wide - wide / 2, y % tall
    fold = np.minimum(wide / 2 - np.abs(x), 99)
    height = 0.5 * step(fold, 0, 3) + 0.4 * dome(np.minimum(np.abs(fold - 9), 9), 9) + 0.22 * step(y, 0, 10) - 0.18 * y / tall + 0.10 * noise(91, 6)
    runs = noise(92, 46, 2, 5, 0.6)
    clouds = noise(93, 7, 5, 6, 0.6)
    top = np.exp(-y / 190)
    green = step(0.42 * runs + 0.46 * clouds + 0.40 * top + 0.25 * np.exp(-fold / 16), 0.60, 0.98)
    save("Patina", 0.72 * green, height, hollow=0.8, reach=8, tone=0.82 + 0.18 * chance(94, column, row))


@pattern
def Bracing():
    """Dark plates held by brass straps in a cross, with a boss where they meet."""
    half = SIZE / 2
    x, y, a, b = cells(half, half)
    border = half / 2 - np.maximum(np.abs(x), np.abs(y)) - 24
    cross = np.minimum(np.abs(x - y), np.abs(x + y)) / math.sqrt(2) - 13
    r = np.hypot(x, y)
    strap = np.minimum(np.minimum(border, cross), r - 52)
    height = 0.12 * noise(101, 16) + 0.48 * bevel(strap, 6) + 0.3 * bevel(r - 52, 8) + 0.35 * dome(r, 26) - 0.12 * inside(np.abs(r - 38) - 3)
    t = np.where(np.abs(x) > np.abs(y), y, x)
    d = np.hypot(half / 2 - np.maximum(np.abs(x), np.abs(y)) - 0, (t + 32) % 64 - 32)
    s = (np.abs(x) + np.abs(y)) / math.sqrt(2)
    e = np.hypot(np.minimum(np.abs(x - y), np.abs(x + y)) / math.sqrt(2), (s - 96) % 58 - 29)
    e = np.where((s > 70) & (border > 12), e, 99)
    height = height + 0.24 * dome(d, 10) + 0.22 * dome(e, 7)
    save("Bracing", inside(strap), height, hollow=0.95, reach=9, tone=np.where(strap < 0, 1, 0.75 + 0.25 * chance(102, a, b)))


@pattern
def Grating():
    """A lattice of brass bars over a dark shaft."""
    pitch = SIZE / 8
    u, v = np.abs((X + Y) % pitch - pitch / 2), np.abs((X - Y) % pitch - pitch / 2)
    u, v = (pitch / 2 - u) / math.sqrt(2), (pitch / 2 - v) / math.sqrt(2)
    weave = np.where((np.floor((X + Y) / pitch) + np.floor((X - Y) / pitch)) % 2 == 0, 0.10, 0)
    first, second = u - 11, v - 11
    half = SIZE / 2
    frame = half / 2 - np.maximum(np.abs(X % half - half / 2), np.abs(Y % half - half / 2)) - 20
    bars = np.minimum(np.minimum(first, second), frame)
    height = np.maximum.reduce([(0.66 + weave) * bevel(first, 5), (0.76 - weave) * bevel(second, 5), 0.95 * bevel(frame, 6)])
    d = np.hypot(half / 2 - np.maximum(np.abs(X % half - half / 2), np.abs(Y % half - half / 2)), (np.where(np.abs(X % half - half / 2) > np.abs(Y % half - half / 2), Y, X) + 32) % 64 - 32)
    height = height + 0.16 * dome(d, 9)
    shaft = np.where(bars < 0, 1, 0.16 + 0.30 * np.clip(1 - Y % half / half, 0, 1))
    save("Grating", inside(bars), height, light=np.clip(blur(shaft, 1), 0.1, 1), hollow=0.5, reach=6)


@pattern
def Gears():
    """Floor of basalt: a large toothed wheel of brass, small ones in the corners."""
    laid, joints = np.full((SIZE, SIZE), 99.0), np.full((SIZE, SIZE), 99.0)
    c = SIZE / 2
    for cx, cy, r, teeth, spokes in ((c, c, 330, 36, 8), (0, 0, 180, 20, 6)):
        x, y = (X - cx + c) % SIZE - c, (Y - cy + c) % SIZE - c
        d, t = np.hypot(x, y), np.arctan2(y, x)
        tooth = np.abs((t / math.tau * teeth) % 1 - 0.5) * 2
        rim = r + 26 * step(tooth, 0.42, 0.62)
        wheel = np.maximum(d - rim, r - 30 - d)
        hub = np.abs(d - r * 0.30) - 11
        q = math.tau / spokes
        s = (t + q / 2) % q - q / 2
        arm = np.maximum(np.abs(d * np.sin(s)) - 11, np.maximum(r * 0.30 - d, d - r + 24))
        dots = np.hypot(d - r * 0.66, ((t / q) % 1 - 0.5) * q * r * 0.66) - 17
        fine = np.abs(d - r + 52) - 3
        laid = np.minimum.reduce([laid, wheel, hub, arm, dots, fine, d - r * 0.10])
        joints = np.minimum(joints, np.abs(d - rim - 9))
    half = np.minimum(np.abs((X + 0) % c - c / 2), np.abs((Y + 0) % c - c / 2))
    outside = laid > 30
    joint = np.where(outside, np.minimum(np.abs((X % c) - c / 2), np.abs((Y % c) - c / 2)), 99)
    height = 0.6 + 0.08 * noise(111, 40, 40, 4) + 0.32 * bevel(laid, 4) - 0.5 * inside(joint - 2.5, 1.5)
    save("Gears", inside(laid), height, hollow=0.6, reach=6, tone=0.86 + 0.14 * noise(112, 6))


@pattern
def Leads():
    """Panes of glass in brass: long hexagons."""
    d = leads()
    wave = noise(121, 14, 10, 4)
    save("Leads", inside(d - 7), 0.25 * wave + 0.75 * dome(np.minimum(d, 9), 9), hollow=0.3, reach=6)


def leads():
    """Distance to the bars between the panes."""
    wide, tall = SIZE / 4, SIZE / 3
    places = [(X - (i + s / 2) * wide, Y - (j + s / 2) * tall) for s in (0, 1) for i in range(-1, 6) for j in range(-1, 5)]
    far = np.stack([np.hypot(x, y) for x, y in places])
    x0, y0 = (np.take_along_axis(np.stack([p[k] for p in places]), far.argmin(0)[None], 0)[0] for k in (0, 1))
    best = np.full((SIZE, SIZE), 1e9)
    for x, y in places:
        gx, gy = x - x0, y - y0
        length = np.hypot(gx, gy)
        best = np.where(length > 1, np.minimum(best, ((x0 + x) * gx + (y0 + y) * gy) / 2 / np.maximum(length, 1)), best)
    return best


@pattern
def LeadsLight():
    """The light behind those panes."""
    d = leads()
    glow = 0.42 + 0.38 * noise(122, 5, 7, 5) + 0.35 * step(noise(123, 9, 12, 5), 0.62, 0.95)
    glow = glow * step(d, 7, 26)
    picture = np.stack([0.16 * glow + 0.35 * np.clip(glow - 0.75, 0, 1), 0.82 * glow, 0.92 * glow], -1)
    Image.fromarray((np.clip(picture, 0, 1) * 255).round().astype("u1")).resize((512, 512), Image.LANCZOS).save(HERE / "PatternLeadsLight.png", optimize=True)


# ---- the observatory

@pattern
def Stars():
    """Inlaid stars of three sizes, some tied by a line, on polished stone."""
    rng = np.random.default_rng(7)
    points = []
    while len(points) < 34:
        p = rng.random(2) * SIZE
        if all(np.hypot(*((p - q + SIZE / 2) % SIZE - SIZE / 2)) > 108 for q, _ in points):
            points.append((p, rng.choice([11, 18, 30], p=[0.4, 0.36, 0.24])))
    cover = np.zeros((SIZE, SIZE))
    for (px, py), size in points:
        x, y = (X - px + SIZE / 2) % SIZE - SIZE / 2, (Y - py + SIZE / 2) % SIZE - SIZE / 2
        r, t = np.hypot(x, y), np.arctan2(y, x)
        ray = np.abs((t / math.tau * 8) % 1 - 0.5) * 2
        long = np.where(np.floor(t / math.tau * 8 + 0.5) % 2 == 0, 1.0, 0.55)
        cover = np.maximum(cover, inside(r - size * (0.32 + 1.05 * long * ray ** 0 * (1 - np.abs(((t / math.tau * 8 + 0.5) % 1) - 0.5) * 2) ** 3)))
    lines = []
    left = [p for p, _ in points]
    for length in (6, 5, 4, 5):  # each constellation goes from a star to the nearest one that is still free
        path = [left.pop(0)]
        for _ in range(length - 1):
            gaps = [(q - path[-1] + SIZE / 2) % SIZE - SIZE / 2 for q in left]
            k = int(np.argmin([np.hypot(*g) for g in gaps]))
            path.append(path[-1] + gaps[k])
            left.pop(k)
        lines.append(path)
        near = [min(np.hypot(*((q - p + SIZE / 2) % SIZE - SIZE / 2)) for line in lines for p in line) for q in left]
        left.insert(0, left.pop(int(np.argmax(near))))
    cover = np.maximum(cover, 0.85 * inside(strokes(lines) - 2))
    save("Stars", cover, 1 - 0.0 * cover - 0.5 * np.abs(blur(cover, 1.5) - cover), hollow=0.2, reach=4)


if __name__ == "__main__":
    for name in sys.argv[1:] or DRAWN:
        DRAWN[name]()
        print(name)
