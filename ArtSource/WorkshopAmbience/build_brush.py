"""Mira's bristles, filter, dry sand and sticker. Build with stock Python 3.
Use --contacts-only to leave BrushFolds.wav unchanged.

Bristle layer from BrushScrub.wav, Vrymaa, Paintbrush Hairbrush - Soft brush,
CC0. See Assets/_Project/Audio/Sources/CREDITS.md. New contact layers are
synthesized here. The shared PaperLift (menu and parcel) stays independent.
"""
import argparse
from array import array
from math import exp, pi, sin, sqrt, tau
from pathlib import Path
from random import Random
import sys
import wave

PROJECT = Path(__file__).resolve().parents[2] / 'Assets/_Project'
TOOLS = PROJECT / 'Audio/Repair'
CUES = PROJECT / 'Resources/WorkshopSounds'
RATE = 24000


def folds():
    rng = Random('BrushFolds')
    N = RATE * 2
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
        # The folds catch the bristles in short uneven groups.
        pressure *= 1 + .23 * sin(34*t + sin(5*t)) + .1 * sin(61*t)
        samples[i] = pressure * (.82 * (mid - bass) + .24 * bass)

    for _ in range(155):
        start = rng.randrange(N)
        hz = rng.uniform(280, 1100)
        decay = rng.uniform(110, 240)
        strength = rng.uniform(.09, .26)
        for j in range(round(6 * RATE / decay)):
            t = j / RATE
            grains = sin(tau * hz * t) + rng.uniform(-.32, .32)
            samples[(start + j) % N] += strength * exp(-decay*t) * grains
    return samples


def load_brush():
    with wave.open(str(TOOLS / 'BrushScrub.wav'), 'rb') as source:
        assert (source.getnchannels(), source.getsampwidth()) == (1, 2)
        pcm = array('h', source.readframes(source.getnframes()))
        if sys.byteorder != 'little':
            pcm.byteswap()
        return source.getframerate(), pcm


def stroke(samples, brush, start, duration, offset, speed, strength):
    # Natural bristle texture with a smooth pressure envelope. Wrap any swipe
    # that crosses the loop boundary without a cut through the source audio.
    rate, pcm = brush
    first = round(start * RATE)
    count = round(duration * RATE)
    for i in range(count):
        x = (offset + speed * i / RATE) * rate
        j = int(x)
        v = pcm[j] + (pcm[j + 1] - pcm[j]) * (x - j)
        samples[(first + i) % len(samples)] += strength * sin(pi*i/count)**.9 * v/32768


def scuff(samples, rng, start, duration, strength, low, high):
    # A small cluster of asperities catch, slip and relax. Broad friction
    # bands avoid resonant grains that sound like running water.
    count = round(duration * RATE)
    first = round(start * RATE)
    a, b = 1 - exp(-tau*low/RATE), 1 - exp(-tau*high/RATE)
    base = tip = 0.
    for i in range(count):
        tip += b * (rng.uniform(-1, 1) - tip)
        base += a * (tip - base)
        env = min(1, i / (.15 * count)) * (1 - i/count)**1.3
        samples[(first + i) % len(samples)] += strength * env * (tip - base)


def sand(brush):
    samples = [0.] * (2 * RATE)
    rng = Random('Mira dry grit')
    for start, length, source, speed, level in (
        (-.165, .698, .747, .91, .97), (.334, .577, 2.085, .81, 1.32),
        (.768, .73, 2.75, 1.07, 1.18), (1.25, .38, .13, 1.12, 1.17),
        (1.54, .46, 3.165, .88, 1.37)):
        stroke(samples, brush, start, length, source, speed, level)

    # Grit dragged by the tips in clumps. Larger grains leave a short scratch
    # before slipping loose, scattered grains leave a much briefer sound.
    for _ in range(56):
        start = rng.random() * 2
        size = rng.uniform(.26, .78)
        for _ in range(rng.randrange(2, 8)):
            t = start + rng.random()**1.6 * .04
            scuff(samples, rng, t, rng.uniform(.013, .048), size * rng.uniform(.056, .186),
                  rng.uniform(520, 1360), rng.uniform(2450, 4250))
        scuff(samples, rng, start, .0041, size * .26, 800, 5900)
    return samples


def curl(samples, rng, start, strength):
    # A tiny area flexes at each release. A few very short, inharmonic modes
    # of the free paper edge are damped by the bristles.
    first = round(start * RATE)
    for hz, decay, gain in ((688, 175, .48), (1353, 283, .8), (2731, 424, .68), (4721, 768, .52)):
        w = tau * hz * rng.uniform(.9, 1.1)/RATE
        for i in range(min(len(samples)-first, round(6*RATE/decay))):
            samples[first+i] += strength * gain * exp(-decay*i/RATE) * sin(w*i)


def sticker_lift(brush):
    # A 116 mm printed paper label. The corner bends in 1/7 second.
    samples = [0.] * round(.193 * RATE)
    rng = Random('Mira paper lip')
    stroke(samples, brush, .0, .193, .871, .82, .93)
    # The brush catches the loose edge, then several tiny adhesive contacts
    # break as the paper curls toward the handle.
    for start, length, level in ((.022, .026, .33), (.048, .016, .71),
                                 (.073, .028, .53), (.118, .021, .28)):
        scuff(samples, rng, start, length, level * .46, 740, 3600)
        curl(samples, rng, start+.002, .33 * level)
        for _ in range(4):
            t = start + rng.random()*.014
            scuff(samples, rng, t, .0024, .39 * level, 1200, 5300)
    return samples


def sticker_press(brush):
    samples = [0.] * round(.210 * RATE)
    rng = Random('Mira smooth paper')
    # A single finger stroke across coated paper, softer and lower than the
    # brush. Friction ridges get closer together as the fingertip moves.
    stroke(samples, brush, .0, .21, .775, .46, 1.14)
    t = .003
    while t < .182:
        weight = sin(pi * t / .182)**1.2
        scuff(samples, rng, t, .011, weight * .16, 340, 940)
        t += rng.uniform(.0021, .005)/(weight + .31)
    curl(samples, rng, .118, .043)
    scuff(samples, rng, .112, .037, .096, 820, 2520)
    scuff(samples, rng, .125, .018, .13, 450, 1800)
    return samples


def write(path, samples, rms, peak=.48, fade_time=.002):
    edge = round(fade_time * RATE)
    for i in range(edge):
        fade = sin(.5*pi*i / edge)**2
        samples[i] *= fade
        samples[-1-i] *= fade
    gain = min(rms / sqrt(sum(v*v for v in samples) / len(samples)), peak / max(map(abs, samples)))
    pcm = array('h', (round(v * gain * 32767) for v in samples))
    if sys.byteorder != 'little':
        pcm.byteswap()
    with wave.open(str(path), 'wb') as out:
        out.setparams((1, 2, RATE, len(pcm), 'NONE', ''))
        out.writeframes(pcm.tobytes())


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--contacts-only', action='store_true')
    args = parser.parse_args()
    brush = load_brush()
    if not args.contacts_only:
        write(TOOLS / 'BrushFolds.wav', folds(), .048, peak=.61, fade_time=0)
    write(TOOLS / 'BrushSand.wav', sand(brush), .048)
    write(CUES / 'StickerLift.wav', sticker_lift(brush), .045)
    write(CUES / 'StickerPress.wav', sticker_press(brush), .043)
