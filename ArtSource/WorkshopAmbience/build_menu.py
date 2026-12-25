"""C-07, «До первой смены». Rebuild with Python 3 and NumPy 2, python -B build_menu.py."""
import wave
from math import tau

import numpy as np

from build_boris import OUTPUT, RATE


# 3/4, quarter = 60. Bass, two inner voices, then (beat, melody key, touch).
# A question, an answer above the harbour, and the question in a lower register.
SCORE = [
    ((38, 57, 64), ((.14, 66, .85), (1.54, 69, .72), (2.08, 71, .79))),
    ((37, 52, 57), ((.04, 69, .88), (1.98, 64, .58))),
    ((35, 54, 62), ((.12, 66, .78), (1.10, 64, .63), (1.58, 62, .59))),
    ((31, 50, 59), ((.08, 59, .67), (2.43, 62, .46))),
    ((42, 57, 62), ((.07, 64, .60), (.54, 66, .75), (1.94, 69, .78))),
    ((40, 55, 62), ((.18, 67, .77), (1.53, 66, .58), (2.09, 64, .54))),
    ((33, 55, 59), ((.07, 62, .65), (1.54, 64, .60))),
    ((33, 52, 61), ((.03, 61, .54), (2.07, 57, .38), (2.55, 62, .47))),

    ((31, 50, 59), ((.11, 69, .82), (1.01, 71, .78), (2.10, 74, .84))),
    ((42, 57, 62), ((.15, 69, .77), (2.04, 66, .57))),
    ((40, 55, 62), ((.11, 67, .76), (.64, 69, .54), (1.49, 71, .70))),
    ((35, 54, 62), ((.08, 66, .65), (1.97, 64, .55), (2.51, 62, .53))),
    ((31, 50, 59), ((.12, 66, .64), (1.12, 67, .65), (2.05, 71, .76))),
    ((42, 52, 61), ((.02, 69, .79), (1.48, 64, .56))),
    ((40, 55, 59), ((.16, 62, .68), (1.08, 64, .70), (1.61, 66, .58))),
    ((33, 52, 62), ((.09, 64, .67), (1.57, 61, .45))),

    ((38, 54, 61), ((.14, 66, .73), (1.54, 69, .67), (2.07, 71, .77))),
    ((42, 52, 61), ((.10, 69, .76), (1.91, 66, .61), (2.49, 64, .48))),
    ((31, 50, 59), ((.13, 62, .61), (1.47, 59, .53))),
    ((33, 52, 61), ((.08, 57, .57), (1.99, 61, .54))),
    ((35, 54, 57), ((.11, 62, .72), (.56, 64, .49), (1.11, 66, .68))),
    ((40, 55, 59), ((.15, 64, .65), (2.04, 62, .46))),
    ((31, 50, 59), ((.08, 57, .59), (1.54, 59, .47))),
    ((33, 52, 57), ((.13, 61, .54), (2.43, 64, .40))),
]


def render():
    rng = np.random.default_rng(707)
    length = len(SCORE) * 3 * RATE
    mix = np.zeros((length, 2))

    def note(at, key, level, pan, voice="felt"):
        t = np.arange(5 * RATE) / RATE
        phase = tau * 440 * 2 ** ((key - 69) / 12) * t
        if voice == "bow":
            v = phase + .08 * np.sin(tau * 4.2 * t)
            tone = np.sin(v) + .41 * np.sin(2 * v) + .13 * np.sin(3 * v)
            tone *= np.sin(np.pi * t / 5) ** 2 * (.95 + .05 * np.cos(t * 5.7))
        elif voice == "glass":
            tone = np.sin(phase) + .13 * np.sin(phase * 3.96) * np.exp(-t * 6)
            tone *= (1 - np.exp(-t * 37)) * np.exp(-t * 1.36)
        else:
            # Unison beating, slightly stretched partials and the felt hammer's soft attack.
            tone = np.sin(phase) + .54 * np.sin(phase * 1.0013)
            tone += (.3 * np.sin(phase * 2.0006) + .12 * np.sin(phase * 3.0019)) * np.exp(-t * 1.5)
            tone += (.14 * np.sin(phase * 4.005) + .07 * np.sin(phase * 6.012)) * np.exp(-t * 6)
            tone += .056 * np.sin(phase * 5.009 + .6) * np.exp(-t * 2)
            tone *= (1 - np.exp(-t * 94)) * np.exp(-t * (.52 + key * .006))
        tone *= np.clip((5 - t) * 3, 0, 1)
        start = round(at * RATE) % length
        end = min(length - start, len(tone))
        stereo = tone[:, None] * np.sqrt([1 - pan, pan]) * level
        mix[start:start + end] += stereo[:end]
        mix[:len(tone) - end] += stereo[end:]

    for bar, ((bass, mid, high), melody) in enumerate(SCORE):
        start = 3 * bar
        note(start, bass, .345, .44)
        note(start + .51, mid, .25, .30)
        note(start + (1.03 if bar % 4 != 3 else 1.54), high, .22, .65)
        if bar % 4 in (1, 2):
            note(start + 2.47, mid, .15, .34)
        note(start - .9, bass + 12, .099, .32, "bow")
        note(start - .8, mid, .070, .73, "bow")
        for beat, key, velocity in melody:
            note(start + beat, key, velocity, .53 + (key - 66) * .012)
        if bar in (3, 7, 9, 11, 13, 15, 19, 22):
            note(start + 1.10, melody[0][1] + 12, .135, .67 if bar % 4 == 3 else .29, "glass")

    # A circular impulse response lets the room tail cross the loop point at full level.
    dry = mix.mean(axis=1)
    t = np.arange(4 * RATE) / RATE
    for ch in range(2):
        room = rng.normal(size=len(t)) * np.exp(-2.1 * t) * (1 - np.exp(-22 * t))
        room = np.convolve(room, np.hanning(13), mode="same")
        room[:round(.026 * RATE)] = 0
        wet = np.fft.irfft(np.fft.rfft(dry) * np.fft.rfft(room, n=length))
        mix[:, ch] += wet * (.355 * dry.std() / wet.std())
    mix *= .94 / np.max(np.abs(mix))
    return np.rint(27500 * np.tanh(mix)).astype("<i2")


if __name__ == "__main__":
    audio = render()
    with wave.open(str(OUTPUT / "BeforeTheShift.wav"), "wb") as track:
        track.setparams((2, 2, RATE, len(audio), "NONE", ""))
        track.writeframes(audio.tobytes())
