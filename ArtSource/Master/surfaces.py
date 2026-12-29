"""Rebuild the linear tangent-normal, roughness and cavity maps. Needs Pillow and NumPy."""
from pathlib import Path
from PIL import Image
import numpy as np

folder = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources"
size=1024
rng=np.random.default_rng(707)
y,x=np.mgrid[:size,:size].astype('f')/size
def noise(n):
    # A periodic grid with extra cells on each side for cubic filtering.
    nodes=rng.standard_normal((n,n)).astype('f')
    extended=np.pad(nodes,2,mode='wrap')
    return np.asarray(Image.fromarray(extended).resize((size,size),Image.Resampling.BICUBIC,
                     box=(2,2,n+2,n+2)))
def smooth(z,k):
    return sum(np.roll(z,(i,j),(0,1)) for i in (-k,0,k) for j in (-k,0,k))/9
def bake(name,cloth):
    source=Image.open(folder/(name+'.jpg')).convert('L').resize((size,size),Image.Resampling.LANCZOS)
    v=np.asarray(source,dtype='f')/255
    fine=(v-smooth(v,2))
    fine=np.clip(fine/max(.025,np.std(fine)), -2,2)
    grain=noise(384)
    scales=noise(16)
    oil=np.clip(-noise(7)-.85,0,1)*np.clip(.7+.3*noise(55),0,1)
    if cloth:
        u=x*258+.028*noise(40)
        w=y*258+.035*noise(36)
        thread=np.cos((u+w)*np.pi)*.20 + np.sin(2*np.pi*u)*np.cos(2*np.pi*w)*.25
        height=.09*fine+.10*grain+.28*thread
        rough=.786-.05*oil+.036*noise(70)+.035*grain
    else:
        cracks=np.exp(-np.square((noise(39)+.45*noise(122))/.21))
        scuff=np.zeros_like(v)
        # Small, irregular abrasion arcs on oiled hide.
        for _ in range(95):
            a,b=rng.uniform(.04,.96,2)
            t=rng.uniform(-3,3)
            u=(x-a)*np.cos(t)+(y-b)*np.sin(t)
            w=(y-b)*np.cos(t)-(x-a)*np.sin(t)
            scuff+=np.exp(-np.square((w+u*u*2)/.0009)-np.square(u/.009))
        height=.135*fine+.09*grain-.092*cracks-.13*scuff
        rough=.556+.04*grain+.045*scales-.135*oil+.07*cracks+.12*scuff
    dx=(np.roll(height,1,1)-np.roll(height,-1,1))*.66
    dy=(np.roll(height,-1,0)-np.roll(height,1,0))*.66
    inv=1/np.sqrt(1+dx*dx+dy*dy)
    ao=np.clip(1+.48*(height-smooth(height,3)),.67,1)
    packed=np.stack((.5+.5*dx*inv,.5+.5*dy*inv,rough,ao),axis=-1)
    Image.fromarray(np.rint(255*np.clip(packed,0,1)).astype('uint8')).save(folder/(name+'PBR.png'))
if __name__=='__main__':
    bake('MasterLeather',False)
    bake('MasterDenim',True)
