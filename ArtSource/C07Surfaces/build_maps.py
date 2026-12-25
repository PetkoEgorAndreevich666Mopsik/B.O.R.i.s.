"""Generate original seamless C-07 material maps. Requires NumPy and Pillow.

All patterns are authored here from periodic noise and signed distances.
No downloaded imagery or other third-party assets are used.
"""

from pathlib import Path

import numpy as np
from PIL import Image


TARGET = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/C07Surfaces"
SIZE = 1024
V, U = np.mgrid[:SIZE, :SIZE].astype(np.float32) / SIZE
TAU = np.float32(2 * np.pi)


def noise(rng, x, y=None):
    """Bicubic noise with a wrapped filter border."""
    w, h = x, y or x
    field = rng.standard_normal((h, w), dtype=np.float32)
    image = Image.fromarray(np.pad(field, 2, mode="wrap"))
    return np.asarray(image.resize((SIZE, SIZE), Image.Resampling.BICUBIC,
                                   box=(2, 2, w + 2, h + 2)))


def wrap(distance):
    return distance - np.round(distance)


def concrete(wall):
    rng = np.random.default_rng(710 if wall else 711)
    grain = rng.standard_normal(U.shape, dtype=np.float32)
    bloom = noise(rng, 6) * .65 + noise(rng, 17) * .5
    chips = noise(rng, 160) * .6 + noise(rng, 384) * .6
    # Narrow light ridges from a trowel, cut by fine aggregate and pores.
    drag = noise(rng, 27, 41) + .26 * noise(rng, 90) + chips * .18
    ridges = np.exp(-((drag + .15 * bloom) * 3.2) ** 2)
    pits = np.clip((chips + grain * .28 - 1.23) * 1.25, 0, 1)
    grit = .48 * noise(rng, 552) + grain * .52
    value = 7 * bloom + 5 * drag + 10 * ridges + 7 * grit - 41 * pits
    height = .13 * drag + .2 * ridges - .56 * pits + .07 * grit
    smooth = (.22 if wall else .35) + .046 * bloom - .04 * grit - .16 * pits
    ao = 1 - .37 * pits
    if wall:
        # Formwork plugs on 0.9 m centres, slightly irregular cast lips.
        dx = wrap(2 * U - .5) * .5
        dy = wrap(2 * V - .5) * .5
        radius = np.hypot(dx, dy) * SIZE + .25 * chips
        inset = np.clip(6 - radius, 0, 1)
        rim = np.exp(-((radius - 6.4) ** 2))
        value += 12 * rim - 53 * inset
        ao -= inset * .33
        height += .25 * rim - 1.4 * inset
        base = (183, 176, 165)
    else:
        # Polished walkways with occasional mineral flecks and worn pits.
        flecks = np.clip(noise(rng, 292) - 1.38, 0, 1)
        value = value * 1.16 + flecks * 24
        smooth += .09 * flecks
        base = (139, 128, 116)
    return value[..., None] + base, height, smooth, ao


def oak():
    rng = np.random.default_rng(712)
    board = (V * 9).astype(int)
    across = V * 9 - board
    knots = np.zeros_like(U)
    bend = noise(rng, 4, 18) * .003 + noise(rng, 17, 86) * .0007
    warp = .0021 * noise(rng, 29, 48) + .0004 * noise(rng, 160)
    for x, y, size in [(.2, .17, .017), (.61, .28, .012), (.49, .51, .023),
                       (.12, .63, .011), (.8, .83, .019), (.35, .94, .015)]:
        dx = wrap(U - x)
        dy = wrap(V - y) + warp + dx * rng.uniform(-.19, .19)
        radius = np.hypot((dx + 2 * warp) * rng.uniform(.38, .79), dy) / size
        bend -= dy * np.exp(-radius * radius * .36)
        knots += np.exp(-radius ** 2 * 2) * (1 + .19 * np.cos(radius * 21))
    grain = V + bend + rng.uniform(0, 1, 9)[board]
    rings = (.5 + .5 * np.cos(TAU * grain * 76)) ** 5
    streak = noise(rng, 16, 440) + .36 * noise(rng, 107, 762)
    pores = np.clip(streak + .5 * rings - 1.26, 0, 1)
    edge = np.minimum(across, 1 - across) * SIZE / 9
    joint = np.exp(-(edge / .71) ** 2)
    cuts = np.maximum(noise(rng, 262, 493) + .4 * streak - 1.6, 0)
    value = (rng.uniform(-12, 12, 9)[board] + 8 * noise(rng, 5, 62)
             + 5 * streak - 17 * rings - 23 * pores - 71 * knots - 65 * joint - 42 * cuts)
    color = (197, 138, 82) + value[..., None] * (1, .91, .66)
    height = .05 * streak - .15 * pores - .09 * rings - .43 * knots - .85 * joint - .38 * cuts
    smooth = .44 - .06 * rings - .15 * pores - .16 * joint + .04 * noise(rng, 7, 55)
    return color, height, smooth, 1 - .22 * pores - .4 * joint


def save_maps(name, albedo, height, smooth, ao):
    def save(kind, values, ext):
        data = np.clip(np.rint(values), 0, 255).astype(np.uint8)
        path = TARGET / f"{name}{kind}.{ext}"
        if ext == "jpg":
            Image.fromarray(data).save(path, quality=95, subsampling=0)
        else:
            Image.fromarray(data).save(path, optimize=True)

    # Unity tangent space uses +Y up. Our raster rows run downwards.
    nx = (np.roll(height, 1, 1) - np.roll(height, -1, 1)) * .5
    ny = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * .5
    normals = np.stack([nx, ny, np.ones_like(nx)], axis=-1)
    normals /= np.linalg.norm(normals, axis=-1, keepdims=True)
    black = np.zeros_like(ao)
    # One linear mask serves both URP/Lit map slots. R metal, G AO, A smoothness.
    mask = np.stack([black, ao, black, smooth], axis=-1)
    save("Color", albedo, "jpg")
    save("Normal", (normals + 1) * 127.5, "png")
    save("Mask", mask * 255, "png")


if __name__ == "__main__":
    TARGET.mkdir(parents=True, exist_ok=True)
    save_maps("Wall", *concrete(wall=True))    # 1.8 x 1.8 metres
    save_maps("Floor", *concrete(wall=False))  # 2.1 x 2.1 metres
    save_maps("Oak", *oak())                   # 1.8 x 1.8 metres, grain along U
