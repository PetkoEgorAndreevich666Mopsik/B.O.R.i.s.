"""Round C-07 bench. Run with Python 3, NumPy and Pillow from any directory.

Each linear RGB map stores tone (0.5 = base colour), smoothness and height.
Oak and rubber are unique top views, steel wraps the pedestal once along U.
All distances below are in source texels.
"""

from pathlib import Path

import numpy as np
from PIL import Image


TARGET = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/C07Workstations"


def noise(rng, shape, dx, dy=None):
    """Bicubic noise. Wrap the filter footprint for continuous cylinder UVs."""
    height, width = shape
    w, h = round(width / dx), round(height / (dy or dx))
    field = rng.standard_normal((h, w), dtype=np.float32)
    if field.shape == shape:
        return field
    padded = Image.fromarray(np.pad(field, 2, mode="wrap"))
    return np.asarray(padded.resize((width, height), Image.Resampling.BICUBIC,
                                    box=(2, 2, w + 2, h + 2)))


def scuffs(rng, size, count, inner, outer):
    """Soft tapered tool marks in small groups, concentrated near contact areas."""
    result = np.zeros((size, size), dtype=np.float32)
    for _ in range(count):
        angle = rng.uniform(0, np.pi * 2)
        radius = rng.uniform(inner, outer) * size / 2
        cx = size / 2 + radius * np.cos(angle)
        cy = size / 2 + radius * np.sin(angle)
        heading = rng.uniform(0, np.pi)
        length = rng.uniform(4, 40)
        for offset in np.cumsum(rng.uniform(1, 5, rng.integers(1, 5))):
            theta = heading + rng.normal(0, .03)
            u, v = np.cos(theta), np.sin(theta)
            x, y = int(cx - offset * v), int(cy + offset * u)
            patch = result[max(0, y - 46):y + 47, max(0, x - 46):x + 47]
            j, i = np.indices(patch.shape, dtype=np.float32)
            i -= min(x, 46)
            j -= min(y, 46)
            along = (i * u + j * v) / (length * rng.uniform(.55, 1))
            across = (j * u - i * v + .75 * along ** 2) / rng.uniform(.48, 1.22)
            patch += rng.uniform(.3, 1) * np.maximum(0, 1 - along ** 2 - across ** 2)
    return np.minimum(result, 1)


def board(rng, shape, tint, knot):
    """A single flitch. Bend all the fibres with the growth of the tree."""
    h, w = shape
    y, x = np.indices(shape, dtype=np.float32)
    drift = (noise(rng, shape, 340, 110) * 6 + noise(rng, shape, 87, 54) * 1.5
             + noise(rng, shape, 24, 21) * .55 + noise(rng, shape, 7, 6) * .2)
    fibre = y + drift + rng.uniform(-.013, .013) * (x - w / 2)
    heart = 0
    if knot:
        dx = x - w * knot
        dy = fibre - h * rng.uniform(.24, .76) + dx * rng.uniform(-.12, .12)
        radius = np.hypot(dx * .47, dy) / rng.uniform(7, 15)
        fibre -= dy * np.exp(-.21 * radius ** 2)
        heart = np.exp(-1.3 * radius ** 2) * (1 + .24 * np.sin(radius * 24))

    # Sample elongated noise along curved fibres rather than in image space.
    def streak(dx, dy, path=fibre):
        source = noise(rng, (h + 128, w), dx, dy)
        row = np.clip(path + 64, 0, len(source) - 2)
        low = row.astype(np.int32)
        cols = np.arange(w)
        return source[low, cols] + (row - low).astype(np.float32) * (
            source[low + 1, cols] - source[low, cols])

    # The sawn face cuts growth rings at varying depths. Their broad bands
    # run together where the saw was almost tangent to a ring.
    pith = rng.uniform(-.7, 1.7) * h
    depth = rng.uniform(60, 160) + noise(rng, shape, 430, h) * 9
    phase = np.hypot(fibre - pith, depth) / rng.uniform(6, 11)
    phase += .20 * streak(350, 19) + .045 * streak(50, 8)
    band = np.cos(phase * (2 * np.pi))
    spring = ((1 + band) * .5) ** 3
    grain = streak(89, 3.7) * .72 + streak(28, 1.5) * .52
    vessel = streak(11, 1) + .36 * streak(4, 1)
    pores = np.clip((vessel + .68 * spring - 1.04) * 1.3, 0, 1)
    rays = np.clip(streak(20, 1.9, .6 * fibre + .4 * y + .066 * x - 68) - 1.2, 0, 1)
    dust = noise(rng, shape, 1)
    joint = np.exp(-(np.minimum(y + .5, h - y - .5) / .93) ** 2)
    tone = (.52 + tint + .052 * streak(245, 14) + .082 * grain - .05 * band
            - .18 * pores + .14 * rays - .26 * heart - .064 * joint + .014 * dust)
    smooth = (.39 + .027 * grain - .028 * spring - .11 * pores + .044 * rays
              - .036 * heart - .045 * joint + .022 * streak(98, 24))
    height = (.54 + .048 * grain - .052 * spring - .31 * pores + .07 * rays
              - .115 * heart - .23 * joint + .024 * dust)
    return np.stack((tone, smooth, height), axis=-1)


def oak():
    # 3.51 m square with a quiet glue line between matched boards.
    rng = np.random.default_rng(1903)
    ends = [0, 178, 401, 614, 823, 1072, 1280, 1463, 1664, 1868, 2048]
    tints = [.015, -.025, -.01, .019, -.017, .009, .023, -.016, .01, -.004]
    knots = [None, .37, .73, .12, None, .91, None, .22, .63, None]
    result = np.empty((2048, 2048, 3), dtype=np.float32)
    for a, b, tint, knot in zip(ends, ends[1:], tints, knots):
        result[a:b] = board(rng, (b - a, 2048), tint, knot)
    marks = scuffs(rng, 2048, 290, .63, .991)
    result += marks[..., None] * np.array([.21, -.105, -.19], dtype=np.float32)
    return result


def rubber():
    # A 2.04 m moulded pad. Round the tops of irregular granules and keep
    # the shallow valleys visible in grazing light, even on dark graphite.
    rng = np.random.default_rng(1904)
    size = 1536
    shape = (size, size)
    y, x = np.indices(shape, dtype=np.float32)
    x = (x + noise(rng, shape, 6) * 1.32) / 8 + 1
    y = (y + noise(rng, shape, 6) * 1.32) / 8 + 1
    i, j = x.astype(np.int32), y.astype(np.int32)
    centers = rng.uniform(.1, .9, (2, size // 8 + 4, size // 8 + 4)).astype(np.float32)
    first, second = np.full_like(x, 4), np.full_like(x, 4)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            dx = x - (i + a) - centers[0, j + b, i + a]
            dy = y - (j + b) - centers[1, j + b, i + a]
            distance = np.hypot(dx, dy).astype(np.float32)
            second = np.minimum(second, np.maximum(distance, first))
            first = np.minimum(distance, first)
    groove = np.exp(-((second - first) / .165) ** 2)
    grit = noise(rng, shape, 1) * .57 + noise(rng, shape, 2.4) * .66
    rub = noise(rng, shape, 113) * .7 + noise(rng, shape, 27) * .3
    marks = scuffs(rng, size, 156, .08, .92)
    tone = .515 - .064 * groove + .021 * grit + .017 * rub + .12 * marks
    smooth = .246 - .052 * groove + .018 * grit + .03 * rub + .063 * marks
    height = .59 - .228 * groove - .10 * first + .068 * grit - .155 * marks
    return np.stack((tone, smooth, height), axis=-1)


def steel():
    # One turn of the 1.2 m diameter pedestal, 1 m high.
    rng = np.random.default_rng(1905)
    shape = (1024, 1024)
    satin = noise(rng, shape, 35, 1) * .75 + noise(rng, shape, 9, 1) * .44
    grain = noise(rng, shape, 1)
    brush = noise(rng, shape, 67, 5) + .55 * noise(rng, shape, 22, 2)
    polish = noise(rng, shape, 31, 97) + .32 * noise(rng, shape, 8, 30)
    nicks = np.clip(noise(rng, shape, 3, 2) + .32 * grain - 1.75, 0, 1)
    tone = .5 + .033 * satin + .016 * brush + .015 * polish - .148 * nicks + .01 * grain
    smooth = .55 + .032 * satin + .021 * brush + .03 * polish - .14 * nicks
    height = .5 + .059 * satin + .018 * brush + .029 * grain - .25 * nicks
    return np.stack((tone, smooth, height), axis=-1)


if __name__ == "__main__":
    TARGET.mkdir(parents=True, exist_ok=True)
    for name, generate in (("BenchOak", oak), ("BenchMat", rubber), ("BenchSteel", steel)):
        pixels = np.clip(np.rint(generate() * 255), 0, 255).astype(np.uint8)
        Image.fromarray(pixels).save(TARGET / f"{name}.png")
