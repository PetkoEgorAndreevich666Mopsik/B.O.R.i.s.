"""Rebuild the C-07 curtain motor, score and level chime with python -B build_coast.py."""
from array import array
from math import cos, exp, sin, sqrt, tau
from random import Random
import sys
import wave

from build_boris import OUTPUT, RATE, save


def motor():
    """A relay, a geared spool and runners moving on the track for 2.6 seconds."""
    noise = Random(7)
    samples = []
    phase = cloth = rail = 0
    for i in range(round(2.94 * RATE)):
        t = i / RATE
        speed = max(0, sin(tau * .5 * min(1, t / 2.6)))
        phase += tau * (78 + 82 * speed + 1.7 * sin(36 * t)) / RATE
        cloth += .17 * (noise.uniform(-1, 1) - cloth)
        rail += .034 * (cloth - rail)
        rattle = .55 + .45 * cos(phase * .08)
        tone = sin(phase) + .41 * sin(phase * 2) + .12 * sin(phase * 6)
        track = .13 * tone + .67 * (cloth - rail) * rattle + .6 * rail
        clack = 0
        for delay, scale in ((.026, .86), (2.51, 1), (2.555, .74)):
            u = t - delay
            if u >= 0:
                clack += scale * (exp(-u * 38) * (.46 * sin(994 * u) + .14 * sin(3530 * u))
                                  + noise.uniform(-.58, .58) * exp(-u * 104))
        samples.append(track * sqrt(speed) + clack)
    save("CurtainMotor", samples)


def theme():
    """A felt keyboard in the foreground with a soft bowed fifth underneath."""
    length = round(14.8 * RATE)
    left, right = [0.] * length, [0.] * length

    def tone(start, midi, level, pan, bowed=False):
        f = 440 * 2 ** ((midi - 69) / 12)
        offset = round(RATE * start)
        for i in range(min(round((6 if bowed else 4.5) * RATE), length - offset)):
            t = i / RATE
            p = tau * t * f
            if bowed:
                v = p + .094 * sin(tau * 4.28 * t)
                sound = sin(v) + .52 * sin(2 * v) + .19 * sin(3 * v) + .09 * sin(4 * v)
                sound *= sin(tau / 12 * t) ** 2 * (.88 + .12 * sin(9 * t))
            else:
                sound = sin(p) + .57 * sin(p * 1.0016) + .32 * sin(p * 2.0004)
                sound += exp(-t * 3.8) * (.29 * sin(p * 3.003) + .14 * sin(p * 5.007))
                sound *= (1 - exp(-t * 96)) * exp(-t * 1.39) * min(1, (4.5 - t) * 8)
            left[i + offset] += level * sound * sqrt(1 - pan)
            right[i + offset] += level * sound * sqrt(pan)

    for start, keys in ((.1, (38, 45, 54)), (2.71, (31, 43, 50)), (5.1, (38, 45, 52))):
        for key, offset, pan in zip(keys, (0, .15, .23), (.46, .24, .76)):
            tone(start + offset, key, .146, pan, True)

    # D add9 — G maj7 — D. The credit comes in on the returning D chord.
    for start, notes in (
            (.61, (50, 57, 64)), (1.51, (66,)), (2.47, (69,)), (3.35, (73,)),
            (4.04, (43, 50, 59, 74)), (5.27, (69,)), (5.99, (66,)),
            (6.46, (64,)), (7.28, (50, 57, 66)), (8.01, (69,))):
        for i, note in enumerate(notes):
            tone(start + i * .065, note, .44 if note < 61 else .58, .28 + .012 * (note - 43))

    # Answer the opening E–F#–A with A–F#–E–D, then leave a quiet open fifth.
    tone(8.31, 38, .096, .46, True)
    tone(8.46, 45, .096, .24, True)
    tone(8.54, 54, .096, .76, True)
    for start, note, level in ((8.92, 66, .44), (9.72, 64, .39), (10.51, 50, .31),
                               (10.58, 57, .29), (10.66, 62, .41), (11.56, 69, .22)):
        tone(start, note, level, .28 + .012 * (note - 43))

    for channel, taps in ((left, (.069, .137, .235)), (right, (.073, .126, .217))):
        for delay, amount in zip(taps, (.26, .19, .16)):
            lag = round(RATE * delay)
            for i in range(lag, length):
                channel[i] += amount * channel[i - lag]
    gain = 25400 / max(max(map(abs, left)), max(map(abs, right)))
    data = array("h")
    for i, pair in enumerate(zip(left, right)):
        tail = min(1, (length - i - 1) / RATE)
        data.extend(round(sample * gain * tail) for sample in pair)
    if sys.byteorder != "little":
        data.byteswap()
    with wave.open(str(OUTPUT / "FirstLight.wav"), "wb") as track:
        track.setparams((2, 2, RATE, length, "NONE", ""))
        track.writeframes(data.tobytes())


def level_chime():
    """Two felt strikes on steel tines, tuned to the opening D and A of FirstLight."""
    data = [0.] * round(1.20 * RATE)
    for delay, hz, gain in ((.012, 293.66, 1.), (.215, 440., .69)):
        offset = round(delay * RATE)
        for i in range(offset, len(data)):
            t = (i - offset) / RATE
            p = tau * hz * t
            body = .39 * sin(.5 * p) + sin(p) + .38 * sin(1.0031 * p)
            ring = .36 * sin(2.003 * p) + .18 * sin(3.922 * p) + .086 * sin(6.33 * p)
            attack = 1 - exp(-230 * t)
            sound = body * exp(-4.6 * t) + ring * exp(-12 * t)
            data[i] += gain * attack * sound * min(1, (len(data) - i - 1) / (.18 * RATE))
    save("LevelChime", data)


if __name__ == "__main__":
    motor()
    theme()
    level_chime()
