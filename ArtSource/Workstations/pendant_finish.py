"""Generate the circumferential albedo and metal/smoothness maps for pendant.py.
Python 3 + Pillow. UV height follows the accumulated profile length.
"""
from math import cos, sin, tau, exp
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw

out = Path(__file__).resolve().parents[2] / 'Assets/_Project/Resources/C07Workstations'
rng = Random(5702)


def field(w, h, size):
    # Periodic around the spun parts. Pad the last/lower edges for interpolation.
    src = Image.new('L',(w+4,h+4))
    for y in range(h+4):
        row = [rng.randrange(256) for _ in range(w)]
        for x in range(w+4):
            src.putpixel((x,y),row[(x-2)%w])
    return src.resize(size, Image.Resampling.BICUBIC, (2,2,w+2,h+2))


def glaze():
    size = w,h = 1024,512
    cloud, patina, fines = [field(x,y,size).load() for x,y in ((21,12),(139,63),(626,282))]
    chips = Image.new('L',size)
    draw = ImageDraw.Draw(chips)
    for _ in range(131):
        # Most loss is confined to the rolled edge, a little at the neck.
        x = rng.random()*w
        v = rng.choices([rng.uniform(.012,.036),rng.uniform(.454,.487),rng.uniform(.052,.41)],
                        weights=[7,1,2])[0]
        y = v*h
        r = rng.triangular(1,7,1.4) * (1 if v<.045 else .61)
        for _ in range(rng.randint(2,10)):
            a = rng.gauss(x,r*.65)
            b = rng.gauss(y,r*.32)
            q = r*rng.uniform(.09,.48)
            draw.ellipse((a-q,b-.7*q,a+q,b+.7*q),fill=rng.randint(136,255))
    for _ in range(37):
        a,b = rng.uniform(0,w),rng.uniform(4,210)
        draw.line((a,b,a+rng.uniform(4,22),b+rng.uniform(-4,4)),fill=rng.randint(19,82))
    base = Image.new('RGB',size)
    mask = Image.new('RGBA',size)
    wear, albedo, metal = chips.load(),base.load(),mask.load()
    for y in range(h):
        v = y/h
        gutter = .094*exp(-((v-.042)/.011)**2) + .17*exp(-((v-.478)/.028)**2)
        for x in range(w):
            mottling = (cloud[x,y]-130)*.00029+(patina[x,y]-128)*.00034
            grain = (fines[x,y]-128)/128
            shade = 1-gutter + mottling + grain*.013
            # A light porcelain return on the inner face.
            paint = (233,164,44) if v<.512 else (219,204,175)
            damage = min(1,wear[x,y]/235*(1+grain*.29))
            substrate = (67,47,38) if grain<.25 else (122,91,68)
            albedo[x,y] = tuple(round(a*shade*(1-damage)+b*damage) for a,b in zip(paint,substrate))
            metal[x,y] = (round(26+damage*129),0,0,round(151+grain*9+mottling*200-damage*72))
    base.transpose(Image.Transpose.FLIP_TOP_BOTTOM).save(out/'Glaze57.png')
    mask.transpose(Image.Transpose.FLIP_TOP_BOTTOM).save(out/'Glaze57Metal.png')


def pear():
    size = w,h = 256,256
    fibre, rays = [field(x,y,size).load() for x,y in ((193,8),(39,11))]
    im = Image.new('RGB',size)
    base = im.load()
    for y in range(h):
        v = y/h
        ring = .17*exp(-((v-.335)/.026)**2)+.11*exp(-((v-.86)/.042)**2)
        for x in range(w):
            a = tau*x/w
            r = cos(a+.38*v)*(.51+.29*sin(5*v))+.092*sin(2*a+3*v)
            dark = (.5+.5*sin(57*r+.8*sin(12*v+3*a)))**5
            i = (int(x+2*sin(a+4*v))%w,y)
            shade = 1-ring-.16*dark+(fibre[i]-129)*.00082+(rays[i]-125)*.00075
            base[x,y] = tuple(round(c*shade) for c in (204,131,61))
    im.transpose(Image.Transpose.FLIP_TOP_BOTTOM).save(out/'Pear57.png')


if __name__ == '__main__':
    glaze()
    pear()
