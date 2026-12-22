"""Draws the pictures of the Hunters materials, from noise and formulas alone: no picture of anyone goes in. Writes them next to itself.

    python assets/pictures/hunters.py

Each picture repeats on both axes. The normal maps have their green down, as the game wants. Needs numpy and Pillow."""
import pathlib
import numpy as np
from PIL import Image

HERE = pathlib.Path(__file__).parent
N = 1024
LUMINANCE = np.array([.3, .59, .11])
Y, X = np.mgrid[0:N, 0:N] / N


class Noise:
    """Noise that repeats: wide along one axis, narrow along the other."""

    def __init__(self, seed):
        self.random = np.random.default_rng(seed)

    def __call__(self, across, down, power=1.):
        spectrum = np.fft.fft2(self.random.standard_normal((N, N)))
        ky, kx = np.fft.fftfreq(N)[:, None] * N, np.fft.fftfreq(N)[None] * N
        spectrum *= 1 / (1 + (kx / across) ** 2 + (ky / down) ** 2) ** power
        field = np.fft.ifft2(spectrum).real
        return (field - field.mean()) / field.std()


def save(name, colour, height, relief):
    """The colour, and the normal map of the height. The relief is rounded to 64 steps: the file stays small, and the game compresses it further."""
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * relief
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * relief
    normal = np.dstack([-gx, -gy, np.ones_like(height)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    colour = np.clip(colour, 0, 255).astype('u1')
    Image.fromarray(colour).save(HERE / f'Hunters{name}.png', optimize=True)
    Image.fromarray(np.clip(np.round((normal * .5 + .5) * 63) * 255 / 63, 0, 255).astype('u1')).save(HERE / f'Hunters{name}_n.png', optimize=True)
    mean = colour.reshape(-1, 3).mean(0)
    print(f'{name}: mean {mean.round()}, luminance {mean @ LUMINANCE:.0f}')


def bone():
    """Ivory: fine grain, long cracks, pores, and a few brown stains."""
    noise = Noise(5)
    grain, fine, stain, pores = noise(70, 2.5, 1.2), noise(260, 8), noise(3, 2, 1.6), noise(120, 60)
    warp = noise(5, 2, 1.8)
    first = np.abs((X * 7 + warp * .16) % 1 - .5)
    crack = np.clip(1 - first / .016, 0, 1) * (noise(4, 2, 1.5) > -.3)
    second = np.abs((X * 13 + warp * .22 + .3) % 1 - .5)
    crack = np.maximum(crack, .7 * np.clip(1 - second / .009, 0, 1) * (noise(5, 3, 1.5) > .1))
    pore = np.clip((pores - 1.7) * 1.4, 0, 1)
    height = .55 + .05 * grain + .035 * fine - .5 * crack - .25 * pore
    colour = np.clip(.80 + .045 * grain + .03 * fine, 0, 1.1)[..., None] * np.array([222, 216, 198.])
    stained = np.clip(.16 + .24 * stain - .05 * grain, 0, 1)[..., None]
    colour *= 1 - stained * .55 * (1 - np.array([.78, .66, .48]))
    colour *= (1 - .7 * crack[..., None]) * (1 - .45 * pore[..., None])
    save('Bone', np.rot90(colour).copy(), np.rot90(height).copy(), 6)


def timber():
    """Dark oak with two braids of three strands, gilded where they stand out; then the same braid in gold."""
    noise = Noise(9)
    grain, broad = noise(3, 60, 1.2), noise(3, 3, 1.6)
    height, part = np.full((N, N), .35), np.zeros((N, N))
    for centre in (.25, .75):
        for strand in range(3):
            phase = 2 * np.pi * (2 * X + strand / 3)
            slope = .125 * 2 * np.pi * 2 * np.cos(phase)
            distance = np.abs(Y - centre - .125 * np.sin(phase)) / np.sqrt(1 + slope ** 2)
            profile = np.clip(1 - (distance / .040) ** 2, 0, 1)
            top = .55 + .30 * np.sqrt(profile) + .16 * np.sin(2 * phase)
            above = (profile > 0) & (top > height)
            height = np.where(above, top - .16 * np.exp(-((distance - .015) / .004) ** 2), height)
            part = np.where(above, 1, part)
    for centre in (0, .5, 1):
        profile = np.clip(1 - (np.abs(Y - centre) / .05) ** 2, 0, 1)
        height = np.where(profile > 0, .6 + .2 * np.sqrt(profile), height)
        part = np.where(profile > 0, .55, part)
    height = height + .035 * grain
    lit = np.clip((height - .3) / .7, 0, 1) ** .8 * (.85 + .072 * grain + .1 * broad)
    dark, wood = np.array([34, 26, 20.]), np.array([112, 86, 62.])
    colour = dark + (wood - dark) * np.clip(lit, 0, 1.25)[..., None]
    gilt = .5 * np.clip((height - .86) / .12, 0, 1)[..., None] * (part == 1)[..., None]
    colour = colour * (1 - gilt) + np.array([200, 164, 100.]) * gilt
    save('Timber', colour, height, 14)
    light = np.clip((np.clip(colour, 0, 255).mean(2) / 255 - .10) / .38, 0, 1)[..., None]
    low, gold = np.array([30, 25, 18.]), np.array([222, 178, 98.])
    save('Braid', low + (gold - low) * light, height, 14)


def slate():
    """Courses of hewn blocks, cold grey: a burial mound."""
    noise = Noise(21)
    broad, middle, chisel = noise(6, 6, 1.5), noise(40, 40, 1.1), noise(160, 14)
    course = np.floor(Y * 4)
    along = X * 2 + .5 * (course % 2)
    edge = np.minimum(np.minimum(Y * 4 % 1, 1 - Y * 4 % 1) / 4, np.minimum(along % 1, 1 - along % 1) / 2)
    joint = np.clip(edge / .010, 0, 1)
    block = (course * 7 + np.floor(along % 2) * 3) % 8
    shade = .6 * np.array([-.10, .06, .0, .11, -.05, .08, -.08, .03])[block.astype(int)]
    height = (.5 + .06 * middle + .035 * chisel + .03 * broad) * joint + .1 * (1 - joint)
    value = (.62 + shade + .08 * broad + .07 * middle + .03 * chisel) * (.35 + .65 * joint)
    save('Slate', np.clip(value, 0, 1.3)[..., None] * np.array([106, 118, 132.]), height, 8)


if __name__ == '__main__':
    bone()
    timber()
    slate()
