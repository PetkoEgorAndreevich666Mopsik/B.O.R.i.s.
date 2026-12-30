"""C-07. Build the extra 10.10 ambience from the approved external Sound takes.
Run python build_seaward.py <design/references> <ffmpeg> with NumPy installed.
"""
from pathlib import Path
import subprocess
import sys
import wave

import numpy as np

RATE = 48000
OUTPUT_RATE = 32000
DEST = Path(__file__).resolve().parents[2] / 'Assets/_Project/Resources/WorkshopSounds'


def take(source, name, start, end):
    with wave.open(str(source / name), 'rb') as f:
        assert (f.getframerate(), f.getnchannels(), f.getsampwidth()) == (RATE, 2, 2)
        f.setpos(round(start * RATE))
        stereo = np.frombuffer(f.readframes(round((end - start) * RATE)), '<i2')
    return stereo.astype(float).reshape(-1, 2) / 32768


def ease(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def band(data, low, high):
    hz = np.fft.rfftfreq(len(data), 1 / RATE)
    weight = 1 / ((1 + (low / np.maximum(.01, hz)) ** 4) * (1 + (hz / high) ** 4))
    return np.fft.irfft(np.fft.rfft(data, axis=0) * weight[:, None], n=len(data), axis=0)


def call(stereo, speed, low, high, attack, release):
    # Keep the pitch and duration of each gesture from the listening sketch.
    mono = stereo.mean(axis=1)
    t = np.arange(0, len(mono) - 1, speed)
    clip = np.interp(t, np.arange(len(mono)), mono)[:, None]
    time = np.arange(len(clip))[:, None] / RATE
    fade = ease(time / attack) * ease((time[-1] - time) / release)
    return band(clip * fade, low, high) * fade


def wind(data):
    # One long gust from after the last thunderclap. Blend both channels
    # together over the same arc, then filter as a periodic signal.
    overlap = round(1.75 * RATE)
    angle = ease(np.arange(overlap)[:, None] / overlap) * (np.pi / 2)
    data[:overlap] = data[:overlap] * np.sin(angle) + data[-overlap:] * np.cos(angle)
    return band(data[:-overlap], 86, 12300)


def rms(data):
    return np.sqrt(np.mean(data ** 2))


def encode(ffmpeg, name, data, level):
    target = 10 ** (level / 20)
    data = data * (target / rms(data))
    command = [ffmpeg, '-nostdin', '-loglevel', 'error']
    # Measure decoded samples. Correct for codec gain by a single constant,
    # never by changing the peak shape or the internal dynamics of a gust.
    for _ in range(3):
        assert np.max(np.abs(data)) < 1
        payload = subprocess.check_output(command + [
            '-f', 'f32le', '-ar', str(RATE), '-ac', str(data.shape[1]), '-i', 'pipe:0',
            '-ar', str(OUTPUT_RATE), '-c:a', 'libvorbis', '-q:a', '5', '-bitexact',
            '-f', 'ogg', 'pipe:1'], input=data.astype('<f4').tobytes())
        pcm = subprocess.check_output(command + [
            '-i', 'pipe:0', '-f', 'f32le', 'pipe:1'], input=payload)
        decoded = np.frombuffer(pcm, '<f4').reshape(-1, data.shape[1])
        measured = rms(decoded)
        if abs(20 * np.log10(measured / target)) < .05:
            break
        data *= target / measured
    peak = np.max(np.abs(decoded))
    assert peak < .95 and abs(20 * np.log10(measured / target)) < .1
    (DEST / f'Coast{name}.ogg').write_bytes(payload)
    print(f'{name}: {len(decoded) / OUTPUT_RATE:.3f}s, {data.shape[1]}ch, '
          f'{20 * np.log10(measured):.2f} dBFS RMS, {20 * np.log10(peak):.2f} dBFS peak')


if __name__ == '__main__':
    source = Path(sys.argv[1]) / '2026-12-27-coast-sound/v01/source'
    # One movement in the 10.7–18 s rail take, one flight in the 8.3–12.4 s take.
    rail = take(source, 'music-23s-b42df425360a.wav', 12.40, 14.84)
    gull = take(source, 'music-16s-ef8226ac716d.wav', 8.96, 10.765)
    gale = take(source, 'music-36s-6e95550c81a8.wav', 19.7, 34.95)
    encode(sys.argv[2], 'Strain', call(rail, .91, 380, 7600, .43, .5), -23)
    encode(sys.argv[2], 'Passing', call(gull, .86, 520, 7200, .17, .23), -23)
    encode(sys.argv[2], 'Gale', wind(gale), -22.5)
