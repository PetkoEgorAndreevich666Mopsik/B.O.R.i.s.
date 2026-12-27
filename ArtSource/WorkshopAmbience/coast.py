"""Prepare the approved Sound recordings (10.8 and 10.10) for C-07.

Usage: python coast.py <design/references> <path to ffmpeg>
Source takes live in the external art library. All are environmental sounds.
"""
from pathlib import Path
import subprocess
import sys
import wave

import numpy as np


def encode(path, name, start, stop, loop):
    with wave.open(str(path), 'rb') as file:
        rate = file.getframerate()
        assert file.getsampwidth() == 2 and file.getnchannels() == 2
        file.setpos(round(start * rate))
        data = np.frombuffer(file.readframes(round((stop-start)*rate)), '<i2')
        data = data.reshape(-1,2).astype(np.float32)/32768
    data -= data.mean(axis=0)
    n = int((1.65 if loop else .16)*rate)
    fade = np.linspace(0,np.pi/2,n)[:,None]
    data[:n] *= np.sin(fade)
    data[-n:] *= np.cos(fade)
    if loop:
        data[-n:] += data[:n]
        data = data[n:]
    data *= min(.87/np.abs(data).max(), .095/np.sqrt(np.mean(data**2)))
    dest = Path(__file__).resolve().parents[2]/'Assets/_Project/Resources/WorkshopSounds'
    subprocess.run([sys.argv[2],'-loglevel','error','-y','-f','f32le','-ar',str(rate),
                    '-ac','2','-i','pipe:0','-ac','2' if loop else '1',
                    '-ar','32000','-c:a','libvorbis','-q:a','5',str(dest/f'Coast{name}.ogg')],
                   input=data.astype('<f4').tobytes(),check=True)


if __name__ == '__main__':
    library = Path(sys.argv[1])
    for label, seconds, start, end, loop in [
        ('Surf',40,1,39,True), ('Pool',27,.2,26.7,True),
        ('Machines',38,.15,18,True), ('Rain',24,.12,23.95,True),
        ('Thunder',36,1,14,False), ('Gull',16,1.1,6.9,False),
        ('Vessel',28,.4,23.9,False), ('Rattle',23,.48,2.29,False),
        ('Valve',38,21,26,False)]:
        group = 'weather' if label == 'Rain' else 'coast-sound'
        source = library/f'2026-12-27-{group}/v01/source'
        encode(next(source.glob(f'music-{seconds}s-*.wav')),label,start,end,loop)
