"""Original provisional formant voice and servo for Boris. Run with stock Python 3."""
from array import array
from math import cos, exp, sin, tau, tanh
from pathlib import Path
from random import Random
import sys
import wave

RATE = 24000
OUTPUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/WorkshopSounds"


def save(name, samples):
    peak = max(map(abs, samples))
    data = array("h", (round(27000 * x / peak) for x in samples))
    if sys.byteorder != "little":
        data.byteswap()
    with wave.open(str(OUTPUT / (name + ".wav")), "wb") as file:
        file.setparams((1, 2, RATE, len(data), "NONE", ""))
        file.writeframes(data.tobytes())


def servo():
    noise = Random(140)
    phase = 0
    for i in range(round(.64 * RATE)):
        t = i / RATE
        load = sin(tau * .5 * t / .64)
        phase += tau * (94 + 132 * load) / RATE
        motor = sin(phase) + .36 * sin(phase * 2) + .27 * sin(phase * 6)
        click = exp(-t * 70) + exp(-abs(t - .593) * 112)
        yield (motor + noise.uniform(-.24, .24)) * load + click * noise.uniform(-1.3, 1.3)


# F1, F2, F3 (Hz), voicing level, hiss level, hiss centre frequency.
PHONES = {
    "_": (440, 1300, 2450, 0, 0, 0),
    "а": (720, 1220, 2580, .85, 0, 0),
    "ъ": (490, 1330, 2440, .74, 0, 0),
    "ы": (360, 1520, 2500, .92, 0, 0),
    "у": (310, 750, 2300, 1, 0, 0),
    "о": (490, 890, 2440, .96, 0, 0),
    "й": (290, 2140, 2900, .69, 0, 0),
    "и": (340, 1990, 2800, .78, 0, 0),
    "л": (320, 920, 2520, .69, 0, 0),
    "н": (255, 1610, 2450, .72, 0, 0),
    "м": (230, 930, 2200, .68, 0, 0),
    "р": (410, 1280, 1820, .74, .03, 1400),
    "д": (250, 1510, 2650, .36, .12, 3550),
    "к": (360, 1700, 2270, 0, .46, 1920),
    "ц": (300, 1750, 2680, 0, .54, 4900),
    "с": (310, 1700, 2550, 0, .55, 5900),
    "ш": (350, 1250, 2230, 0, .43, 2080),
}

# Слышу. Рука слушается. А до окна сам дойду?
# Each tuple is a phone, its length in milliseconds and the target pitch in Hz.
LINE = [
    ("с", 137, 126), ("л", 88, 130), ("ы", 206, 145), ("ш", 158, 124), ("у", 128, 109),
    ("_", 287, 115),
    ("р", 83, 117), ("у", 108, 121), ("_", 62, 126), ("к", 37, 130), ("а", 178, 140),
    ("_", 54, 125), ("с", 103, 134), ("л", 80, 137), ("у", 178, 145),
    ("ш", 130, 125), ("ъ", 85, 117), ("й", 48, 113), ("и", 65, 110),
    ("_", 43, 104), ("ц", 106, 103), ("ъ", 99, 97),
    ("_", 313, 120),
    ("а", 122, 132), ("_", 85, 120), ("д", 32, 118), ("о", 91, 120),
    ("а", 90, 129), ("_", 61, 122), ("к", 29, 122), ("н", 109, 129),
    ("а", 138, 139), ("_", 61, 138), ("с", 113, 141), ("а", 202, 174),
    ("м", 117, 154), ("_", 77, 134), ("д", 30, 128), ("о", 99, 125),
    ("й", 78, 125), ("_", 46, 121), ("д", 32, 119), ("у", 212, 105), ("_", 70, 104),
]


class Resonator:
    """Second-order filter with unit gain at DC."""
    def __init__(self, bandwidth):
        self.r = exp(-.5 * tau * bandwidth / RATE)
        self.y = self.last = 0

    def step(self, sample, frequency):
        a = 2 * self.r * cos(tau * frequency / RATE)
        b = self.r ** 2
        self.last, self.y = self.y, sample * (1 - a + b) + a * self.y - b * self.last
        return self.y


def voice():
    noise = Random(120)
    vocal_tract = [Resonator(b) for b in (82, 102, 156, 250)]
    hiss = Resonator(1350)
    phase = previous = 0
    source = PHONES["_"]
    pitch = LINE[0][2]
    for phone, ms, target_pitch in LINE:
        target = PHONES[phone]
        count = round(RATE * ms / 1000)
        for i in range(count):
            t = i / count
            mix = min(1, max(i / (.042 * RATE), t * 1.65))
            mix = .5 - .5 * cos(mix * tau * .5)
            f1, f2, f3, level, _, _ = (a + (b - a) * mix for a, b in zip(source, target))
            step = (pitch + (target_pitch - pitch) * t) / RATE
            phase = (phase + step) % 1
            pulse = 1.0 if phase < step else 0
            for formant, freq in zip(vocal_tract, (f1, f2, f3, 3550)):
                pulse = formant.step(pulse, freq)
            if phone == "р":
                level *= .52 + .48 * sin(tau * t * 2)
            voiced = (pulse - previous) * level * 29 * (400 / f1) ** 1.6
            previous = pulse
            if phone in "мн":
                voiced += .16 * sin(tau * phase * 2) * sin(tau * .5 * t)
            fricative = hiss.step(noise.uniform(-1, 1), target[5] or 3000)
            envelope = min(1, t * 9, (1 - t) * 7)
            if phone in "кд":
                envelope *= exp(-4 * t)
            hiss_gain = .13 if phone in "сц" else .28 if phone == "ш" else 1.8
            yield tanh(voiced + target[4] * fricative * envelope * hiss_gain)
        source, pitch = target, target_pitch


if __name__ == "__main__":
    save("BorisServo", list(servo()))
    save("BorisFirstLine", list(voice()))
