"""Original colour, tangent normal and metallic/smoothness atlas for 48–49.

Run with Python, Pillow and NumPy before exporting the nook in Blender.
Tiles run left to right from the TOP of each image. Each of the last three
is a complete illustration in its own right, including the sign lettering.
"""
from pathlib import Path
import math
import numpy as np
from PIL import Image, ImageDraw

out = Path(__file__).resolve().parents[2] / 'Assets/_Project/Resources/C07Workstations'
size = 512
rng = np.random.default_rng(4907)
yy, xx = np.mgrid[:size, :size] / size
edge = np.minimum.reduce([xx, yy, 1-xx, 1-yy])


def noise(x, y=None):
    return np.asarray(Image.fromarray(rng.normal(0, 1, (y or x, x)).astype('f'))
                      .resize((size, size), Image.Resampling.BICUBIC))


def mix(a, b, t):
    return a + (b - a) * np.clip(t, 0, 1)[..., None]


def rgb(code):
    return np.array(list(bytes.fromhex(code)), dtype=float)


def coast(lighthouse):
    cloud = noise(9, 24)+noise(33, 100)*.37
    sky = mix(rgb('365a72' if lighthouse else '493750'), rgb('fabb76' if lighthouse else 'ff9a35'),
              yy*2.04+cloud*.09)
    horizon = .604
    sea = mix(rgb('2d4956' if lighthouse else '303144'), rgb('1b2332'), yy*2-1)
    wave = noise(5, 80)+noise(25, 240)*.5
    sea = mix(sea, rgb('f8b765'), .22+.24*wave)
    if not lighthouse:
        rad = ((xx-.57)**2 + (yy-.51)**2*.44)**.5
        sky = mix(sky, rgb('ffde71'), np.exp(-8*rad))
        sky[rad < .05] = rgb('fff0b5')
        sea = mix(sea, rgb('ffbe43'), (1+wave)*np.exp(-abs(xx-.57)*17))
    i = Image.fromarray(np.where(yy[..., None] < horizon, sky, sea).clip(0, 255).astype('uint8'))
    d = ImageDraw.Draw(i)
    for x, y in [(122, 148), (179, 118), (148, 181)]:
        d.line([(x-12, y-7), (x, y), (x+6, y-6), (x+14, y-8)], '#473837', 3)
    if lighthouse:
        d.polygon([(59,370),(160,319),(191,263),(263,233),(341,246),(392,308),(460,352)], '#442e2a')
        d.polygon([(170,327),(239,252),(266,240),(221,314)], '#9d6950')
        d.polygon([(273,282),(307,239),(324,245),(301,263)], '#c49763')
        d.polygon([(259,255),(269,136),(298,136),(310,255)], '#eed7a9')
        d.polygon([(264,198),(266,168),(301,168),(304,198)], '#b4391d')
        d.rectangle((264,114,302,140), '#503934')
        d.rectangle((270,117,296,135), '#ffd258')
        d.rectangle((255,140,311,149), '#51271a')
        d.polygon([(257,114),(283,88),(310,114)], '#a52e1f')
        d.line((283,91,283,70), '#3f2a24', 3)
        d.rectangle((279,219,290,250), '#51271a')
        for x in (90,196,293,376):
            d.line([(x-28,383),(x,371),(x+33,375),(x+56,367)], '#e5d6b4', 4)
    d.rectangle((0,0,511,511), outline='#d9bd8f', width=26)
    return np.asarray(i).astype(float)


def enamel_sign():
    # Cut the condensed letters by hand. Coordinates on a 6 x 10 module.
    glyphs = {
        'В': ('00 40 61 64 45 05', '45 66 69 4A 0A 00'),
        'П': ('0A 00 60 6A',), 'Р': ('0A 00 40 61 64 45 05',),
        'О': ('20 40 61 69 4A 2A 09 01 20',), 'Ц': ('00 0A 6A 60', '6A 6C'),
        'Е': ('60 00 0A 6A', '05 55'), 'С': ('62 61 40 20 01 09 2A 4A 69 68',),
        'А': ('0A 30 6A', '17 57'), 'Б': ('60 00 0A 4A 69 66 45 05',),
        'Т': ('00 60', '30 3A'), 'Ы': ('00 0A 3A 49 46 35 05', '70 7A'),
    }
    i = Image.new('RGB', (1024,1024), '#dbca9f')
    d = ImageDraw.Draw(i)
    d.rounded_rectangle((33,53,990,970),radius=58,outline='#443b33',width=9)
    for y, line in ((209,'В ПРОЦЕССЕ'), (561,'РАБОТЫ')):
        pitch = 81 if len(line)>8 else 88
        x = 512-((len(line)-1)*pitch+54)//2
        for ch in line:
            for stroke in glyphs.get(ch, ()):
                points = [(x+int(p[0],16)*9, y+int(p[1],16)*21) for p in stroke.split()]
                # Scale the pen along Y to preserve the same stroke on the wide plate.
                for o in range(-8,9):
                    d.line([(a,b+o) for a,b in points], '#2f2d29', 15, joint='curve')
            x += pitch
    return np.asarray(i.resize((512,512),Image.Resampling.LANCZOS)).astype(float)


def tile(n, code, metallic, gloss):
    broad, patina, grain = noise(8), noise(53), noise(size)
    speckle = patina*.62+grain*.39+noise(114)*.4
    variation = broad*4+speckle*7
    relief = speckle*.13
    color = rgb(code)
    if n == 0:
        veins = np.sin(342*yy+noise(5,12)*1.8+np.sin(60*yy)*1.5)
        oak = veins*.46 + noise(6,174)+noise(18,412)*.65
        variation += oak*10
        relief += oak*.27
    if n in (1,2,3):
        oxide = np.clip((patina*.45+broad*.5+grain*.19)-.35,0,1)
        color = mix(color,rgb('496158' if n!=3 else '824829'),oxide*.86)
        relief += oxide*.48
        gloss -= oxide*77
    if n in (4,5,7):
        rub = np.clip((noise(28)*.74+speckle*.93-1.96)*1.4,0,1)
        color = mix(color,rgb('bd834a'),rub*.51)
        relief -= rub*.44
    if n == 9:
        warp = np.cos(2*math.pi*110*xx)
        weft = np.sin(math.pi*52*yy+warp*1.4)
        wool = noise(221,39)+noise(120,7)
        relief = warp*.43+weft*.38+speckle*.12
        variation += wool*10+relief*33
        # Woven border and fine undyed selvedge along both ends.
        dist = np.minimum(xx,1-xx)
        variation += np.where((dist<.061)&(dist>.04),-36,0)+np.where(abs(dist-.077)<.005,36,0)
    if n in (13,14,15):
        color = enamel_sign() if n==15 else coast(n==13)
        chip = np.clip((.044-edge)*40 + speckle*.58+broad*.32-.3,0,1)
        color = mix(color,rgb('7b4024'),chip*.85)
        relief -= chip*.44
        if n==15:
            relief -= .47*(color[:,:,1] < 120)
    albedo = (color+variation[:,:,None]).clip(0,255)
    mask = np.stack(np.broadcast_arrays(metallic,0,0,gloss+variation*.78),axis=-1).clip(0,255)
    dy,dx = np.gradient(relief)
    normal = np.stack((-dx,dy,np.ones_like(dx)),axis=-1)
    normal /= np.linalg.norm(normal,axis=-1,keepdims=True)
    return albedo, mask, normal*127+128


if __name__ == '__main__':
    finishes = [('86542f',0,90),('b17a37',178,152),('633f20',151,108),('42423f',169,122),
                ('68221b',6,115),('242a35',0,75),('efdfbe',9,134),('284037',8,113),
                ('201e1b',9,69),('924027',0,34),('d79c48',191,177),('efe0bd',0,56),
                ('397b78',79,216),('fffefe',0,44),('fffefe',0,44),('fffefe',44,138)]
    atlases = [Image.new(mode,(2048,2048)) for mode in ('RGB','RGBA','RGB')]
    for idx, vals in enumerate(finishes):
        for atlas, data in zip(atlases,tile(idx,*vals)):
            atlas.paste(Image.fromarray(data.astype('uint8')),(idx%4*512,idx//4*512))
    for atlas, suffix in zip(atlases,('Color','Mask','Normal')):
        atlas.save(out / ('Nook'+suffix+'.png'))
