"""Rebuild the three mono swing-door cues. Run with Python 3."""

from array import array
from math import exp, sin, tau
from pathlib import Path
from random import Random
import sys
import wave


RATE = 24000
OUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/WorkshopSounds"


def band(count, seed, low, high):
    rng = Random(seed)
    air = [rng.uniform(-1, 1) for _ in range(count)]
    a, b = [1 - exp(-tau * hz / RATE) for hz in (low, high)]
    slow = fast = 0
    # Warm up on the entire cycle so the friction loop wraps continuously.
    for _ in range(2):
        result = []
        for sample in air:
            slow += a * (sample - slow)
            fast += b * (sample - fast)
            result.append(fast - slow)
    return result


def write(name, samples, peak):
    scale = peak * 32767 / max(map(abs, samples))
    pcm = array("h", (round(x * scale) for x in samples))
    if sys.byteorder != "little":
        pcm.byteswap()
    with wave.open(str(OUT / (name + ".wav")), "wb") as clip:
        clip.setparams((1, 2, RATE, len(pcm), "NONE", ""))
        clip.writeframes(pcm.tobytes())


def strikes(name, duration, peak, seed, events):
    count = round(duration * RATE)
    body = band(count, seed, 55, 430)
    edge = band(count, seed + 1, 700, 4300)
    mix = [0.] * count
    for delay, level, decay, brightness, modes in events:
        start = round(delay * RATE)
        for i in range(start, count):
            t = (i - start) / RATE
            attack = 1 - exp(-t / .0006)
            contact = brightness * edge[i] * exp(-t / .005)
            shell = sum(gain * sin(tau * hz * t) for hz, gain in modes)
            mix[i] += level * attack * (contact + (body[i] * 2 + shell) * exp(-t / decay))
    write(name, mix, peak)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    metal = [(426, .23), (823, .27), (1361, .16), (2267, .09)]
    leaf = [(84, .44), (127, .34), (213, .15), (376, .08)]
    strikes("LeverPress", .23, .72, 703, [
        (0, .62, .016, .78, metal),
        (.056, 1, .021, 1.38, metal),
        (.062, .38, .027, .22, leaf),
        (.103, .25, .012, .77, metal),
    ])
    strikes("FrameCatch", .52, .8, 704, [
        (0, .97, .065, .22, leaf),
        (.012, .56, .029, .28, leaf),
        (.033, .53, .019, 1.2, metal),
        (.063, .14, .014, .82, metal),
    ])
    # A soft, uneven bearing rumble. Unity follows the actual motion of the leaf.
    low = band(RATE, 7120, 59, 156)
    high = band(RATE, 7121, 238, 810)
    mix = []
    for i, base in enumerate(low):
        phase = tau * i / RATE
        rub = 127 * phase + 4 * sin(3 * phase) + .23 * sin(19 * phase)
        resonances = .042 * sin(rub) + .016 * sin(2.17 * rub + .41 * phase)
        mix.append((base + .08 * high[i] + resonances) * (.74 + .13 * sin(7 * phase) + .09 * sin(22 * phase)))
    # Grease damps the sharp edge of the friction, with no hard start at the seam.
    smooth = 0
    for _ in range(2):
        result = []
        for sample in mix:
            smooth += .096 * (sample - smooth)
            result.append(smooth)
    write("HingeMotion", result, .32)


if __name__ == "__main__":
    main()
