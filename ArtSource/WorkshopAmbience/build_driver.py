"""Hand screwdriver: reproduce both mono contact clips with stock Python 3."""
from array import array
from math import cos, exp, pi, sin, tau
from pathlib import Path
from random import Random
import sys
import wave

RATE = 24000
OUT = Path(__file__).resolve().parents[2] / 'Assets/_Project/Audio/Repair'


def tap(samples, start, strength, modes, rng):
    # Short impacts excite the steel shaft as well as the damped handle.
    for hz, decay, level in modes:
        w = tau * hz * rng.uniform(.97, 1.03) / RATE
        first = round(RATE * start)
        for j in range(min(len(samples) - first, round(RATE * 7 / decay))):
            samples[first + j] += strength * level * exp(-decay * j / RATE) * sin(j * w)


def drag(samples, start, duration, strength, rng):
    # Irregular asperities on the thread catch and slip as the hand rolls.
    # The grip rub is broader and softer than the metallic contact.
    first = round(RATE * start)
    count = round(RATE * duration)
    grip = body = steel = force = 0.
    for j in range(count):
        phase = j / count
        if rng.random() < .014:
            force += rng.uniform(.05, 1.0)
        force *= .976
        noise = rng.uniform(-1, 1)
        grip += .095 * (noise - grip)
        body += .028 * (grip - body)
        steel += .39 * (noise - steel)
        rub = .52 * (grip - body) + (.035 + force * .37) * (steel - grip)
        samples[first + j] += strength * sin(phase * pi) ** .85 * rub


def write(name, samples, peak):
    dry = samples.copy()
    for delay, gain in ((.005, .16), (.0091, -.09), (.0174, .065)):
        offset = round(RATE * delay)
        for i in range(offset, len(samples)):
            samples[i] += dry[i - offset] * gain
    fade = round(.005 * RATE)
    for i in range(fade):
        k = .5 - .5 * cos(pi * i / fade)
        samples[i] *= k
        samples[-1-i] *= k
    scale = 32767 * peak / max(map(abs, samples))
    pcm = array('h', (round(x * scale) for x in samples))
    if sys.byteorder != 'little':
        pcm.byteswap()
    with wave.open(str(OUT / (name + '.wav')), 'wb') as clip:
        clip.setparams((1, 2, RATE, len(pcm), 'NONE', ''))
        clip.writeframes(pcm.tobytes())


if __name__ == '__main__':
    rng = Random('BORis hand driver')
    shaft = [(420, 174, .45), (928, 164, .38), (2210, 132, .27), (4200, 218, .20)]
    handle = [(178, 156, .32), (341, 99, .48), (672, 135, .28), (1930, 224, .18)]

    # Two turns at 900 degrees/s. Four changes of grip over a full stroke.
    turn = [0.] * round(.8 * RATE)
    tap(turn, .005, 1, shaft, rng)
    tap(turn, .014, .38, handle, rng)
    for start, length, level in ((.012, .151, .9), (.134, .146, .78),
                                 (.286, .165, .67), (.424, .187, .76),
                                 (.607, .171, .56)):
        drag(turn, start, length, level, rng)
        tap(turn, start + length * .79, level * .48, handle, rng)
        for _ in range(11):
            t = start + length * rng.triangular(.04, .98, .38)
            tap(turn, t, level * rng.uniform(.09, .43), shaft, rng)
        # A short creak in the grip at peak pressure.
        t = start + length * rng.uniform(.22, .48)
        for _ in range(6):
            tap(turn, t, level * .19, handle, rng)
            t += rng.uniform(.0021, .0049)
    write('ScrewTurn', turn, .29)

    # A short stop in the palm. The tray impact is a separate physical event.
    stop = [0.] * round(.119 * RATE)
    tap(stop, .005, .68, shaft, rng)
    tap(stop, .007, 1.2, handle, rng)
    tap(stop, .022, .26, shaft, rng)
    drag(stop, .008, .055, .36, rng)
    write('DriverStop', stop, .19)
