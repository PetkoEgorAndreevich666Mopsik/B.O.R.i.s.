"""Original provisional formant voice and servo for Boris. Run with stock Python 3."""
from array import array
from math import cos, exp, sin, tau, tanh
from pathlib import Path
from random import Random
import sys
import wave

RATE = 24000
OUTPUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/WorkshopSounds"


# The recording sheet uses the same IDs as Unity's Resources/WorkshopSounds.
# Only entries with a performance in TAKES below produce placeholder WAVs.
LINES = {
    "BorisFirstLine": "Слышу. Рука слушается. А до окна сам дойду?",
    "BorisAtCounter": "До окна дошёл. Можно останусь? Один у верстака, другой на приёме.",
    "BorisStay": "Договорились. Позови, если нужно второе мнение.",
    "BorisFirstClient": "У окна Мира. Кажется, я уже знаю, как ей помочь.",
    "BorisFirstDelivery": "Первый заказ вместе. Лента свободна.",
    # Room conversations.
    "BorisRoomWindow": "Отсюда море видно. Можно я побуду здесь ещё немного?",
    "BorisRoomShelf": "Пересчитал винты. Все на месте.",
    "BorisRoomCounter": "Я у окна. Если кто придёт, дам знать.",
    "BorisRoomRain": "Слышишь, как по стеклу стучит? Это дождь.",
    "BorisRoomWalk": "До стойки уже дохожу без остановки.",
    "BorisRoomArm": "Помнишь, рука не двигалась? Теперь могу и помахать.",
    # Workbench responses.
    "BorisBenchReady": "Я здесь. Что посмотрим?",
    "BorisBenchBusy": "Отсюда тоже видно. Слушаю.",
    "BorisBenchPower": "Разъём подключён. Можно проверить руку.",
    "BorisBenchDone": "Всё, отойду. Зови, если что.",
    # Advice by stage. Keep the shared observation and test diagnosis-neutral.
    "BorisDustObserve": "На светлой крышке остались тёмные пятна.",
    "BorisDustTest": "Переверни крышку и посмотри на края.",
    "BorisDustSolve": "Пройдись щёткой по внутренней стороне крышки.",
    "BorisTrayObserve": "Обрати внимание, как рука держит поднос.",
    "BorisTrayTest": "Сравни, что будет с пустым и с полным подносом.",
    "BorisDriveSolve": "Замени привод. Сначала отключи разъём.",
    "BorisContactSolve": "Сначала отключи питание. Потом восстанови контакт.",
}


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
    "е": (485, 1860, 2630, .81, 0, 0),
    "ж": (350, 1350, 2320, .50, .32, 2190),
    "з": (335, 1680, 2610, .45, .34, 5330),
    "в": (290, 1120, 2480, .53, .048, 2340),
    "ф": (310, 1270, 2560, 0, .079, 2480),
    "г": (355, 1680, 2360, .38, .25, 1730),
    "п": (360, 950, 2170, 0, .38, 1040),
    "т": (290, 1720, 2700, 0, .18, 3830),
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


# Short rests before stops close the vocal tract. Leave the counter question
# room to rise and settle before the more matter-of-fact second sentence.
AT_COUNTER = [
    ("_", 35, 122), ("д", 35, 122), ("ъ", 75, 122), ("а", 85, 126),
    ("_", 49, 126), ("к", 34, 128), ("н", 77, 134), ("а", 150, 143),
    ("_", 63, 135), ("д", 34, 129), ("а", 78, 123), ("ш", 119, 113),
    ("о", 186, 108), ("л", 91, 98), ("_", 280, 116),
    ("м", 83, 123), ("о", 148, 135), ("ж", 100, 133), ("н", 70, 127),
    ("ъ", 71, 124), ("_", 48, 123), ("а", 90, 119), ("с", 104, 119),
    ("_", 39, 121), ("т", 32, 138), ("а", 176, 184), ("н", 83, 161),
    ("у", 120, 122), ("й", 24, 114), ("с", 110, 108), ("_", 324, 122),
    ("а", 96, 123), ("_", 44, 125), ("д", 32, 129), ("и", 154, 143),
    ("н", 71, 136), ("у", 79, 132), ("в", 62, 126), ("и", 69, 122),
    ("р", 55, 119), ("с", 100, 116), ("_", 36, 116), ("т", 33, 118),
    ("а", 84, 121), ("_", 50, 124), ("к", 35, 129), ("а", 157, 145),
    ("_", 190, 131), ("д", 32, 126), ("р", 61, 122), ("у", 77, 120),
    ("_", 50, 126), ("г", 40, 134), ("о", 147, 149), ("й", 65, 138),
    ("н", 66, 131), ("а", 66, 124), ("_", 54, 118), ("п", 39, 117),
    ("р", 57, 118), ("и", 91, 121), ("й", 49, 124), ("о", 168, 113),
    ("м", 89, 106), ("и", 100, 96), ("_", 85, 96),
]

STAY = [
    ("_", 38, 118), ("д", 35, 118), ("ъ", 72, 119), ("_", 45, 122),
    ("г", 39, 125), ("а", 88, 125), ("в", 75, 123), ("а", 83, 124),
    ("р", 60, 128), ("и", 158, 143), ("л", 76, 122), ("и", 110, 106),
    ("с", 130, 100), ("_", 256, 116),
    ("п", 39, 116), ("ъ", 69, 118), ("з", 82, 124), ("а", 90, 129),
    ("в", 78, 132), ("и", 163, 147), ("_", 142, 131), ("й", 54, 127),
    ("е", 125, 130), ("с", 98, 125), ("л", 62, 122), ("и", 70, 122),
    ("н", 82, 124), ("у", 152, 136), ("ж", 113, 127), ("н", 65, 118),
    ("ъ", 67, 117), ("_", 65, 116), ("ф", 67, 116), ("_", 34, 117),
    ("т", 33, 118), ("а", 84, 121), ("р", 68, 128), ("о", 161, 137),
    ("й", 58, 128), ("и", 79, 121), ("_", 53, 117), ("м", 84, 115),
    ("н", 63, 114), ("е", 157, 108), ("н", 68, 103), ("и", 70, 99),
    ("й", 48, 97), ("и", 96, 94), ("_", 92, 94),
]

TAKES = {"BorisFirstLine": LINE, "BorisAtCounter": AT_COUNTER, "BorisStay": STAY}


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


def voice(line):
    noise = Random(120)
    vocal_tract = [Resonator(b) for b in (82, 102, 156, 250)]
    hiss = Resonator(1350)
    phase = previous = 0
    source = PHONES["_"]
    pitch = line[0][2]
    for phone, ms, target_pitch in line:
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
            if phone in "кдгпт":
                envelope *= exp(-4 * t)
            hiss_gain = .13 if phone in "сцз" else .28 if phone in "шж" else 1.8
            yield tanh(voiced + target[4] * fricative * envelope * hiss_gain)
        source, pitch = target, target_pitch


if __name__ == "__main__":
    save("BorisServo", list(servo()))
    for cue, line in TAKES.items():
        save(cue, list(voice(line)))
