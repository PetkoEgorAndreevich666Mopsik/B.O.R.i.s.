"""Build C-07's seamless slope / spindrift / caustic tile (NumPy + Pillow)."""
from pathlib import Path

import numpy as np
from PIL import Image


def generate(n=1024):
    rng = np.random.default_rng(1817)
    z, x = np.indices((n, n), dtype=np.float32) / n

    def noise(count):
        # Periodic value noise. Wrapping before filtering keeps the tile continuous.
        a = rng.uniform(-1, 1, (count, count)).astype(np.float32)
        i, j = (x * count).astype(int), (z * count).astype(int)
        u, v = count * x - i, count * z - j
        u = u * u * (3 - 2 * u)
        v = v * v * (3 - 2 * v)
        h = a[j, i] * (1 - u) + a[j, (i + 1) % count] * u
        k = a[(j + 1) % count, i] * (1 - u) + a[(j + 1) % count, (i + 1) % count] * u
        return (1 - v) * h + v * k

    def network(count, u, v):
        # Fractured cell boundaries rather than white discs filling the foam.
        seeds = rng.uniform(.08, .92, (count, count, 2)).astype(np.float32)
        i, j = np.floor(u * count).astype(int), np.floor(v * count).astype(int)
        nearest = second = np.full_like(x, 5.)
        for dx in (-1, 0, 1):
            for dz in (-1, 0, 1):
                a, b = i + dx, j + dz
                point = seeds[b % count, a % count]
                d = (a + point[:, :, 0] - count * u) ** 2 + (b + point[:, :, 1] - count * v) ** 2
                second = np.minimum(second, np.maximum(nearest, d))
                nearest = np.minimum(nearest, d)
        return np.sqrt(second) - np.sqrt(nearest)

    # Set total variance independently of texture resolution.
    h = sum(noise(f) * ((7 / f) ** 1.25) for f in (7, 13, 21, 36, 67, 131, 224))
    gradients = []
    for axis in (1, 0):
        g = np.roll(h, -1, axis) - np.roll(h, 1, axis)
        gradients.append(.5 + .155 * g / g.std())

    u = x + noise(9) * .024 + noise(38) * .004
    v = z + noise(7) * .023 + noise(43) * .004
    lace = np.exp(-network(20, u, v) * 12) * .63
    lace += np.exp(-network(63, u, v) * 10) * .31
    lace += .26 + noise(26) * .18 + noise(160) * .09 + noise(502) * .13
    caustic = np.exp(-network(13, u, v) * 14) * .92 + .06
    rgba = np.stack([*gradients, lace, caustic], axis=-1)
    return Image.fromarray(np.round(255 * rgba.clip(0, 1)).astype(np.uint8))


if __name__ == '__main__':
    generate().save(Path(__file__).resolve().parents[2] / 'Assets/_Project/Resources/TideRipple.png')
