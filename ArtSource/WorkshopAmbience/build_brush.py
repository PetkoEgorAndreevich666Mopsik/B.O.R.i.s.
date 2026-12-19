"""Two seamless mono brush loops for A-001. Run with stock Python 3."""
from array import array
from math import exp, sin, tau, sqrt
from pathlib import Path
from random import Random
import sys
import wave

OUT = Path(__file__).resolve().parents[2] / 'Assets/_Project/Audio/Repair'
RATE = 24000
N = RATE * 2


def make_loop(name, sand):
    rng = Random(name)
    samples = [0.] * N
    # Reuse the same noise through the wrap so the filtered signal is periodic.
    noise = [rng.uniform(-1, 1) for _ in samples]
    bass = mid = treble = 0.
    for i in range(-1024, N):
        treble += .64 * (noise[i] - treble)
        mid += .23 * (treble - mid)
        bass += .056 * (mid - bass)
        t = tau * i / N
        pressure = .76 + .10 * sin(5*t) + .09 * sin(11*t) + .05 * sin(32*t)
        if sand:
            samples[i] = pressure * (.18 * (treble - mid) + .32 * (mid - bass))
        else:
            # The folds catch the bristles in short uneven groups.
            pressure *= 1 + .23 * sin(34*t + sin(5*t)) + .1 * sin(61*t)
            samples[i] = pressure * (.82 * (mid - bass) + .24 * bass)

    for _ in range(940 if sand else 155):
        start = rng.randrange(N)
        hz = rng.uniform(2100, 6300) if sand else rng.uniform(280, 1100)
        decay = rng.uniform(520, 1750) if sand else rng.uniform(110, 240)
        strength = rng.uniform(.09, .68 if sand else .26)
        for j in range(round(6 * RATE / decay)):
            t = j / RATE
            grains = sin(tau * hz * t) + rng.uniform(-.32, .32)
            samples[(start + j) % N] += strength * exp(-decay*t) * grains

    gain = min(.048 / sqrt(sum(v*v for v in samples) / N), .61 / max(map(abs, samples)))
    pcm = array('h', (round(v * gain * 32767) for v in samples))
    if sys.byteorder != 'little':
        pcm.byteswap()
    with wave.open(str(OUT / (name + '.wav')), 'wb') as out:
        out.setparams((1, 2, RATE, N, 'NONE', ''))
        out.writeframes(pcm.tobytes())


if __name__ == '__main__':
    make_loop('BrushSand', True)
    make_loop('BrushFolds', False)
