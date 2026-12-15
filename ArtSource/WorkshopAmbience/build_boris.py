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
    "BorisFirstLine": "Связь восстановлена.",
    "BorisRecognition": "Мастер?.. Это вы?",
    "BorisLegs": "Приделайте мне ноги, пожалуйста.",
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

# Separate calibration for the small startup speaker. Preserve the original
# counter recordings and give soft consonants their own formant targets.
BOOT_PHONES = {
    **PHONES,
    "а": (808, 1315, 2670, .91, 0, 0),
    "я": (760, 1470, 2740, .89, 0, 0),
    "э": (561, 1810, 2540, .85, 0, 0),
    "е": (459, 1960, 2540, .80, 0, 0),
    "ы": (334, 1490, 2310, .82, 0, 0),
    "и": (270, 2210, 2930, .74, 0, 0),
    "в": (202, 1190, 2380, .23, .044, 2290),
    "вь": (200, 1700, 2430, .24, .037, 2250),
    "л": (333, 1075, 2620, .44, 0, 0),
    "ль": (287, 1830, 2780, .51, 0, 0),
    "м": (224, 926, 2330, .41, 0, 0),
    "н": (234, 1650, 2540, .32, 0, 0),
    "нь": (242, 1910, 2610, .36, 0, 0),
    "дь": (290, 2120, 2760, .25, .28, 3600),
    "г": (260, 1640, 2420, .23, .39, 1860),
    "п": (290, 945, 2040, 0, .49, 1590),
    "т": (290, 1720, 2700, 0, .29, 3830),
    "ть": (290, 2040, 2820, 0, .24, 4400),
    "р": (390, 1410, 1750, .77, .037, 1290),
    "ж": (337, 1380, 2420, .56, .22, 2080),
    "сь": (315, 1910, 2690, 0, .42, 4900),
}

# Each tuple is a phone, its length in milliseconds and the target pitch in Hz.
# Stepped pitches for the boot status, with a wider question on recognition.
CONNECTED = [
    ("с", 110, 131), ("вь", 76, 131), ("й", 26, 131), ("я", 147, 131),
    ("сь", 144, 131), ("_", 88, 117), ("в", 84, 117), ("ъ", 82, 117),
    ("с", 148, 117), ("_", 33, 117), ("т", 30, 117), ("а", 84, 117),
    ("н", 77, 131), ("о", 188, 131), ("в", 64, 131), ("ль", 75, 117),
    ("е", 98, 117), ("н", 76, 110), ("а", 110, 110), ("_", 104, 110),
]
RECOGNITION = [
    ("м", 107, 117), ("а", 181, 147), ("с", 104, 147), ("_", 38, 147),
    ("ть", 42, 147), ("е", 113, 165), ("р", 69, 165), ("_", 465, 131),
    ("э", 128, 131), ("_", 44, 131), ("т", 39, 131), ("о", 92, 117),
    ("_", 50, 117), ("в", 101, 131), ("ы", 187, 165), ("ы", 85, 147),
    ("_", 97, 147),
]
LEGS = [
    ("п", 45, 117), ("р", 47, 117), ("и", 88, 117), ("_", 46, 117),
    ("дь", 35, 147), ("е", 160, 147), ("л", 80, 131), ("а", 74, 131),
    ("й", 81, 131), ("_", 43, 131), ("ть", 43, 117), ("е", 91, 117),
    ("_", 51, 117), ("м", 71, 117), ("нь", 83, 131), ("е", 137, 131),
    ("_", 56, 131), ("н", 96, 147), ("о", 172, 147), ("_", 47, 117),
    ("г", 48, 117), ("и", 138, 117), ("_", 407, 117),
    ("п", 37, 117), ("а", 76, 117), ("ж", 128, 131), ("а", 167, 147),
    ("л", 76, 131), ("у", 61, 131), ("й", 27, 131), ("с", 104, 117),
    ("_", 40, 117), ("т", 34, 110), ("а", 102, 110), ("_", 107, 110),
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

BOOT = {"BorisFirstLine": CONNECTED, "BorisRecognition": RECOGNITION, "BorisLegs": LEGS}
TAKES = {**BOOT, "BorisAtCounter": AT_COUNTER, "BorisStay": STAY}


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


def voice(line, boot=False):
    noise = Random(120)
    phones = BOOT_PHONES if boot else PHONES
    widths = (95, 135, 180, 340) if boot else (82, 102, 156, 250)
    transition = (.032 if boot else .042) * RATE
    gain, tilt = (21, .85) if boot else (29, 1.6)
    sibilant, rustle, burst = (.084, .32, 1.28) if boot else (.13, .28, 1.8)
    vocal_tract = [Resonator(b) for b in widths]
    hiss = Resonator(1350)
    phase = previous = ring = 0
    source = phones["_"]
    pitch = line[0][2]
    for phone, ms, target_pitch in line:
        target = phones[phone]
        hiss_gain = sibilant if phone[0] in "сцз" else rustle if phone[0] in "шж" else burst
        count = round(RATE * ms / 1000)
        for i in range(count):
            t = i / count
            mix = min(1, max(i / transition, t * 1.65))
            mix = .5 - .5 * cos(mix * tau * .5)
            f1, f2, f3, level, _, _ = (a + (b - a) * mix for a, b in zip(source, target))
            glide = min(1, t * 5) if boot else t
            step = (pitch + (target_pitch - pitch) * glide) / RATE
            phase = (phase + step) % 1
            pulse = 1.0 if phase < step else 0
            for formant, freq in zip(vocal_tract, (f1, f2, f3, 3550)):
                pulse = formant.step(pulse, freq)
            if phone == "р":
                level *= .52 + .48 * sin(tau * t * 2)
            voiced = (pulse - previous) * level * gain * (400 / f1) ** tilt
            previous = pulse
            if phone[0] in "мн":
                nasal = .134 * sin(tau * phase) + .144 * sin(tau * phase * 2) if boot else .16 * sin(tau * phase * 2)
                voiced += nasal * sin(tau * .5 * t)
            if boot:
                # Modulate pitched vowels only. Leave the consonants clear.
                ring = (ring + 46 / RATE) % 1
                voiced *= 1 + .48 * sin(tau * ring)
            fricative = hiss.step(noise.uniform(-1, 1), target[5] or 3000)
            envelope = min(1, t * 9, (1 - t) * 7)
            if phone[0] in "кдгпт":
                envelope *= exp(-4 * t)
            yield tanh(voiced + target[4] * fricative * envelope * hiss_gain)
        source, pitch = target, target_pitch


def speaker(samples):
    """Soften the top end and add two short reflections inside the metal head."""
    echo = [0.] * 273
    cabinet = 0
    for i, sample in enumerate(samples):
        cabinet += .62 * (sample - cabinet)
        pos = i % len(echo)
        echo[pos] = cabinet + .36 * echo[pos] - .22 * echo[(pos + 108) % len(echo)]
        yield tanh(echo[pos] * 1.6)


if __name__ == "__main__":
    save("BorisServo", list(servo()))
    for cue, line in TAKES.items():
        take = speaker(voice(line, boot=True)) if cue in BOOT else voice(line)
        save(cue, list(take))
