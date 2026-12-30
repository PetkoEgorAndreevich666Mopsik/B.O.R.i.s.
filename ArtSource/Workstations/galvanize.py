"""Seamless zinc spangle and brushed wear for the C-07 kick plates. Python + Pillow."""
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw, ImageChops

TARGET = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/C07Workstations"


def spangle(size=1024, pitch=16):
    rng = Random(7409)
    count = size // pitch
    seeds = {(i, j): (rng.random(), rng.random(), rng.randint(187, 227))
             for i in range(count) for j in range(count)}
    sheet = Image.new("L", (size, size))
    pixels = sheet.load()
    for i in range(count):
        for j in range(count):
            nearby = []
            for u in range(i - 2, i + 3):
                for v in range(j - 2, j + 3):
                    dx, dy, shade = seeds[u % count, v % count]
                    nearby.append((pitch * (u + dx), pitch * (v + dy), shade))
            for y in range(j * pitch, (j + 1) * pitch):
                for x in range(i * pitch, (i + 1) * pitch):
                    a, b, gray = min(nearby, key=lambda p: (p[0]-x)**2 + (p[1]-y)**2)
                    pixels[x, y] = int(gray + .6*(x-a) - .35*(y-b) + rng.gauss(0, 8))
    grain = Image.frombytes("L", (size, size), bytes(rng.randrange(40, 80) for _ in range(size*size)))
    sheet = ImageChops.add(sheet, grain, scale=1.08, offset=-44)
    wear = ImageDraw.Draw(sheet)
    for _ in range(1600):
        x, y = rng.randrange(size), rng.randrange(size)
        length = int(rng.expovariate(.026))
        slope = int(rng.gauss(0, 2))
        shade = rng.choice((159, 186, 222, 240))
        for u in (x, x-size):
            for v in (y-size, y, y+size):
                wear.line((u, v, u+length, v+slope), shade)
    return sheet.convert("RGB")


if __name__ == "__main__":
    spangle().save(TARGET / "Spangle.png")
