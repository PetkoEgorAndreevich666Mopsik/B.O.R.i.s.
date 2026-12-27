"""Generate repeatable, periodic breaking-water masks. Uses NumPy and Pillow."""
from pathlib import Path

import numpy as np
from PIL import Image


def breaker(n=1024):
    rng = np.random.default_rng(70931)
    z, x = np.indices((n, n), dtype=np.float32) / n

    def field(w, h, u=x, v=z):
        # Periodic interpolation, including the last texel before every seam.
        a = rng.uniform(-1., 1., (h, w)).astype(np.float32)
        q = (u * w) % w
        p = (v * h) % h
        i, j = q.astype(np.int32), p.astype(np.int32)
        q, p = q-i, p-j
        q, p = q*q*(3-2*q), p*p*(3-2*p)
        def row(y):
            return a[y % h, i % w]*(1-q) + a[y % h, (i+1) % w]*q
        return (row(j)*(1-p) + row(j+1)*p).astype(np.float32)

    def fbm(w, h, u=x, v=z, octaves=5):
        return sum(field(w << i, h << i, u, v)*(.59 ** i) for i in range(octaves))

    # Strain a patch of foam first in broad eddies, then into fine threads.
    u = x + .037 * fbm(5, 7) + .006 * fbm(21, 25)
    v = z + .024 * fbm(7, 6) + .005 * fbm(26, 18)
    u += .018 * fbm(13, 9, u, v) + .0017 * field(129, 97)
    v += .008 * fbm(17, 14, u, v) + .0015 * field(93, 152)
    mottling = fbm(6, 10, u, v)
    ridge = np.abs(fbm(13, 9, u, v, 4))
    film = .447 + .27*mottling + .38*np.exp(-9*ridge)
    spray = .39 + .261*fbm(27, 47, u, v, 4) + .087*field(425, 462)
    spray += .23*np.exp(-13*np.abs(fbm(37, 61, u, v, 3)))
    # Correlated capillary slopes, with greater variation across the wind.
    h = fbm(12, 29, x + .003*field(6, 8), z + .012*field(9, 11))
    packed = [film, spray]
    for axis in (1, 0):
        delta = np.roll(h, -1, axis) - np.roll(h, 1, axis)
        packed.append(.5 + .143*delta/delta.std())
    rgba = np.stack(packed, axis=-1)
    return Image.fromarray(np.rint(rgba.clip(0, 1)*255).astype(np.uint8))


if __name__ == "__main__":
    breaker().save(Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/TideBreaker.png")
