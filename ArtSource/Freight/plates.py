"""Original atlas for the C-07 freight car. Run with Python 3.12, numpy and Pillow.

The four maps share a grid with the freight variant of FirstArrival.Mould.
Letters and numbers are rasterized using installed Windows fonts. No fonts
or other third party assets are embedded in the build.
"""
from pathlib import Path
import os
from uuid import uuid5, NAMESPACE_URL

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter


destination = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/C07Freight"
destination.mkdir(parents=True, exist_ok=True)
fonts = Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts"
size = 256
rng = np.random.default_rng(44371)
maps = [Image.new(mode, (size*8, size*8)) for mode in ("RGB", "RGB", "RGBA", "RGB")]
Y, X = np.mgrid[0:size, 0:size] / (size - 1)
edge = np.minimum.reduce([X, Y, 1-X, 1-Y])
dist = np.hypot(X-.5, Y-.5)
paints = """161515 39383a 252324 464344 65584f 534942 251c18 978572
cfaf7b bc8038 aa998a c3b5a3 b69d7d 912d23 554e47 49413d
463f3c 545254 565456 525153 535255 ff952c ffdaa1 e5944d 4d4640
424144 ecc083 c7a778 8e271e 44352b 292522 3e3730""".split()
stops = [1] + list(range(6, 121, 6))


def noise(w, h=None):
    source = rng.standard_normal((h or w, w)).astype("float32")
    return np.asarray(Image.fromarray(source).resize((size, size), Image.Resampling.BICUBIC))


def label(value, center, height, width, font="arialbd.ttf"):
    face = ImageFont.truetype(str(fonts / font), height)
    canvas = Image.new("L", (512, 512))
    draw = ImageDraw.Draw(canvas)
    draw.text((256, 256), value, font=face, anchor="mm", fill=255)
    glyph = canvas.crop(canvas.getbbox())
    glyph = glyph.resize((width, height), Image.Resampling.LANCZOS)
    result = Image.new("L", (size, size))
    result.paste(glyph, (round(center[0] - width/2), round(center[1] - height/2)))
    return np.asarray(result, dtype="float32") / 255


for i in range(64):
    color = paints[i] if i < 32 else "cbb491" if i < 53 else "201b19" if i < 63 else "893f32"
    base = np.array(list(bytes.fromhex(color)), dtype="float32")
    fleck = noise(256)
    patina = noise(7)*.4 + noise(19)*.35 + noise(67)*.2 + fleck*.4
    relief = fleck*.018 + patina*.05
    light = 1 + .059*patina + fleck*.018
    occlusion = 1 - .38*np.exp(-23*np.maximum(edge-.025, 0))
    ink = np.zeros_like(X)
    metal, polish = .39, .39
    emission = .0
    if i in (1, 3, 4, 5, 7, 8, 10, 15, 16, 24, 63):
        scars = Image.new("L", (size, size))
        brush = ImageDraw.Draw(scars)
        for _ in range(60):
            x, y = rng.integers(0, size, 2)
            a, b = rng.integers(-16, 17, 2)
            brush.line((x, y, x+a, y+b), int(rng.integers(12, 100)))
        scratch = np.asarray(scars.filter(ImageFilter.GaussianBlur(.46))) / 255
        rim = np.clip(1.15 + .72*patina - 72*np.abs(edge - .031), 0, 1)
        light = light*occlusion + .48*rim + scratch
        relief += (rim - scratch)*.25
        metal = .58 if i in (7, 8, 10) else .28
        polish = .48 if i in (7, 8, 10) else .32
        if i == 3:  # vertical collection of dust at the folds of the door
            light = (1 + .041*patina + .026*fleck + .5*scratch) * occlusion + .28*rim
            polish = .33 + .05*noise(22, 5)
        if i == 63:
            light += .91*rim
        if i in (7, 8, 10):
            light += .04*noise(5, 256)
    elif i == 14:  # Diamond plate. Tile frequency matched to the cabin floor.
        # Eight stamps plus a periodic margin for the oblique view from the hall.
        u, v = (X-.125)/.75*12, (Y-.125)/.75*12
        odd = np.where((np.floor(u)+np.floor(v)) % 2, 1, -1)
        a, b = u%1-.5, v%1-.5
        stamp = np.maximum(0, 1 - np.hypot((a+b*odd)/.735, (a-b*odd)/.145)**2)
        relief += 1.35*stamp
        light += .25*stamp
        metal, polish = .50, .435
    elif 17 <= i <= 20:  # Matte mineral slabs, pinholes, slight variations in the cast.
        pores = np.maximum(0, fleck - 1.93)
        light = (1 + .051*patina + .014*fleck - pores*.18) * (.52+.48*occlusion)
        light *= 1 - .12*np.exp(-9*np.maximum(.976-Y,0)) - .16*np.exp(-9*np.maximum(Y-.024,0))
        relief = .052*patina + .027*fleck - pores*.225
        metal, polish = 0., .115
    elif i == 25:  # Graphite rubber. Cart impact polishes a narrow strip.
        shoulder = np.exp(-((Y-.47+.017*noise(4))/.24)**2)
        rub = np.abs(noise(7,112)) * shoulder
        light = (light + .105*rub + .12*np.exp(-((Y-.1)/.045)**2))*occlusion
        metal, polish = .0, .19 + .14*shoulder
        relief += .042*rub
    elif i == 26:  # The upper half of the disc is visible above the barrel register.
        r, theta = np.hypot(X-.5, Y-.5), np.arctan2(.5-Y, .5-X)
        ticks = (theta-.055)/(np.pi-.11)*119
        nearest = np.rint(ticks)
        major = (nearest == 0) | ((nearest+1)%10 == 0)
        ink = ((ticks > -.4) & (ticks < 119.4) & (r < .456) &
               (r > np.where(major, .379, .422)) &
               (np.abs(ticks-nearest) < np.where(major,.345,.16))).astype(float)
        for number in [1] + list(range(10, 121, 10)):
            ang = .055 + (number-1)/119*(np.pi-.11)
            ink = np.maximum(ink, label(str(number), (128-84*np.cos(ang),128-84*np.sin(ang)),
                                        11, 7*len(str(number))))
        ink = np.maximum(ink, label("ЭТАЖ", (128, 84), 8, 37))
        light = .98+.028*patina - .52*(r*1.97)**5
        metal, polish, emission = .04, .25, .33
    elif i in (21, 22, 23):
        light = 1-.33*dist + .018*patina
        metal, polish, emission = .03, .39, (1.48, 1.31, .82)[i-21]
    elif i in (27, 28, 29, 30, 31):
        text = ["СБРОС", "ХОД", "ЦЕЛЬ", "C • 07", "МШ  21"][i-27]
        ink = label(text, (128, 128), 98, 165)
        light *= occlusion
    elif 32 <= i <= 52:
        text = str(stops[i-32])
        ink = label(text, (128,128), 86, 48*len(text), "consolab.ttf")
        relief -= ink*.58
        light = 1.05-.26*Y+.15*np.cos((Y-.34)*4)+.05*patina-.3*(dist*2)**6
        light += .22*np.exp(-((dist-.427)/.019)**2)
        metal, polish = .23, .41
    elif 53 <= i <= 62:
        ink = label(str(i-53), (128,128), 166, 127, "consolab.ttf")
        light = 1-.64*((Y-.49)*2)**2
        metal, polish, emission = .0, .24, .33
    dye = [255,226,178] if i in (28, 29, 30, 31) or i >= 53 else [26,17,14]
    albedo = light[...,None] * (base + ink[...,None] * (dye - base))
    dy, dx = np.gradient(relief)
    normal = np.stack([-dx, dy, np.ones_like(dx)], -1)
    normal /= np.linalg.norm(normal, axis=2)[...,None]
    mask = np.stack([metal + .03*patina, np.ones_like(X), np.zeros_like(X), polish + .05*patina], -1)
    offset = ((i%8)*size, (7-i//8)*size)
    for atlas, image in zip(maps, [albedo, (normal+1)*127.5, mask*255, albedo*emission]):
        atlas.paste(Image.fromarray(np.clip(image, 0, 255).astype("uint8")), offset)

for atlas, name in zip(maps, ["Foundry", "Stamping", "Finish", "Pilot"]):
    path = destination / (name+".png")
    atlas.save(path, compress_level=4)
    if not Path(str(path)+".meta").exists():
        source = "OakNormal.png.meta" if name == "Stamping" else "OakMask.png.meta" if name=="Finish" else "OakColor.jpg.meta"
        meta = (destination.parent / "C07Surfaces" / source).read_text()
        guid = uuid5(NAMESPACE_URL, "BORis/C07Freight/"+name).hex
        meta = meta.replace(meta.splitlines()[1], "guid: "+guid).replace("maxTextureSize: 1024","maxTextureSize: 2048")
        Path(str(path)+".meta").write_text(meta, encoding="utf8")
