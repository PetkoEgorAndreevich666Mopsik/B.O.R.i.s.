"""Prepare the approved Sound recordings (10.8 and 10.10) for C-07.

Usage: python coast.py <design/references> <path to ffmpeg> [--only Rain Valve]
Source takes live in the external art library. All are environmental sounds.
"""
import argparse
from pathlib import Path
import subprocess
import wave

import numpy as np


def clean_pressure(data, rate, name):
    # Wind on the microphone dominates these two takes at 9 and 27 Hz.
    # Work on the joined loop so the zero-phase high-pass shares the seam.
    if name == 'Rain':
        cutoff, target = 75, -22.35  # about -22.5 dBFS after Vorbis
    else:
        cutoff, target = 135, -23
        data = data.mean(axis=1, keepdims=True)  # measure the point source in mono
    freq = np.fft.rfftfreq(len(data), 1 / rate)
    response = (1 + (cutoff / np.maximum(freq, .01))**8)**-.5
    spectrum = np.fft.rfft(data, axis=0)
    data = np.fft.irfft(spectrum * response[:, None], n=len(data), axis=0)
    if name == 'Rain':
        # Start in steady rain, away from the loud cluster at the old edit.
        data = np.roll(data, -5 * rate, axis=0)
    else:
        # Feather the short filter tails at both ends of the valve release.
        edge = np.sin(np.linspace(0, np.pi/2, rate//50))[:, None]
        data[:len(edge)] *= edge
        data[-len(edge):] *= edge[::-1]
    rms = np.sqrt(np.mean(data**2))
    return data * min(10**(-2.75/20) / np.abs(data).max(), 10**(target/20) / rms)


def encode(path, name, start, stop, loop, ffmpeg):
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
    if name in ('Rain', 'Valve'):
        data = clean_pressure(data, rate, name)
    else:
        data *= min(.87/np.abs(data).max(), .095/np.sqrt(np.mean(data**2)))
    dest = Path(__file__).resolve().parents[2]/'Assets/_Project/Resources/WorkshopSounds'
    subprocess.run([ffmpeg,'-loglevel','error','-y','-f','f32le','-ar',str(rate),
                    '-ac',str(data.shape[1]),'-i','pipe:0','-ac','2' if loop else '1',
                    '-ar','32000','-c:a','libvorbis','-q:a','5',str(dest/f'Coast{name}.ogg')],
                   input=data.astype('<f4').tobytes(),check=True)


if __name__ == '__main__':
    takes = [
        ('Surf',40,1,39,True), ('Pool',27,.2,26.7,True),
        ('Machines',38,.15,18,True), ('Rain',24,.12,23.95,True),
        ('Thunder',36,1,14,False), ('Gull',16,1.1,6.9,False),
        ('Vessel',28,.4,23.9,False), ('Rattle',23,.48,2.29,False),
        ('Valve',38,21,26,False)]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('library', type=Path)
    parser.add_argument('ffmpeg')
    parser.add_argument('--only', nargs='+', choices=[take[0] for take in takes])
    args = parser.parse_args()
    for label, seconds, start, end, loop in takes:
        if args.only and label not in args.only:
            continue
        group = 'weather' if label == 'Rain' else 'coast-sound'
        source = args.library/f'2026-12-27-{group}/v01/source'
        encode(next(source.glob(f'music-{seconds}s-*.wav')),label,start,end,loop,args.ffmpeg)
