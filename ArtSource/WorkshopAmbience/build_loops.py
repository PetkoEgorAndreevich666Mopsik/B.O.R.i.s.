"""Generate the workshop ambience WAVs with Python 3 and no dependencies."""

from array import array
import math
from pathlib import Path
import random
import sys
import wave


RATE = 24000
SECONDS = 16
FRAMES = RATE * SECONDS
OUTPUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Audio/WorkshopAmbience"


def low_pass(samples, frequency):
    coefficient = 1 - math.exp(-math.tau * frequency / RATE)
    state = 0
    result = array("f", [0]) * FRAMES
    # One full warm-up uses the same input as the output cycle.
    for _ in range(2):
        for index, sample in enumerate(samples):
            state += coefficient * (sample - state)
            result[index] = state
    return result


def noise(seed, low, high):
    randomizer = random.Random(seed)
    white = array("f", (randomizer.uniform(-1, 1) for _ in range(FRAMES)))
    top = low_pass(white, high)
    bottom = low_pass(white, low)
    return array("f", (a - b for a, b in zip(top, bottom)))


def tone(time, frequency):
    return math.sin(math.tau * time * frequency)


def save(name, samples, peak, folder=OUTPUT):
    levels = array("f", samples)
    scale = peak * 32767 / max(abs(level) for level in levels)
    pcm = array("h", (round(level * scale) for level in levels))
    if sys.byteorder != "little":
        pcm.byteswap()
    with wave.open(str(folder / (name + ".wav")), "wb") as sound:
        sound.setparams((1, 2, RATE, FRAMES, "NONE", ""))
        sound.writeframes(pcm.tobytes())


def workshop_power():
    # Every oscillator completes a whole number of cycles in the buffer.
    # The gain ramps when the switch moves, never at the loop boundary.
    folder = OUTPUT.parents[1] / "Resources/WorkshopSounds"
    folder.mkdir(parents=True, exist_ok=True)
    # A second gentle roll-off leaves the upper hiss to the ventilation loop.
    bearings = low_pass(noise(707, 36, 260), 290)
    vents = low_pass(noise(712, 180, 680), 390)
    save("WorkshopPower", (
        (.82 * bearings[i] + .15 * vents[i]) * (1 + .055 * tone(i / RATE, 3 / SECONDS))
        + .026 * tone(i / RATE, 74) + .016 * tone(i / RATE, 148) + .009 * tone(i / RATE, 100)
        for i in range(FRAMES)
    ), .27, folder)
    core = low_pass(noise(718, 80, 420), 535)
    shell = low_pass(noise(719, 410, 1070), 720)
    save("BenchBallast", (
        .47 * core[i] + .076 * shell[i]
        + (.034 * tone(i / RATE, 100) + .019 * tone(i / RATE, 200) + .005 * tone(i / RATE, 300))
        * (1 + .064 * tone(i / RATE, 5 / SECONDS) + .025 * tone(i / RATE, 13 / SECONDS))
        for i in range(FRAMES)
    ), .23, folder)


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    fan = noise(61, 65, 610)
    air = noise(53, 28, 440)
    wash = noise(11, 35, 170)
    save("Ventilation", (
        .52 * sample + .044 * tone(i / RATE, 50) + .020 * tone(i / RATE, 100)
        + .012 * tone(i / RATE, 150)
        for i, sample in enumerate(fan)
    ), .25)
    save("BalconyWind", (
        sample * (.62 + .24 * tone(i / RATE, 3 / SECONDS) + .12 * tone(i / RATE, 7 / SECONDS))
        for i, sample in enumerate(air)
    ), .32)
    save("DistantTraffic", (
        sample * (.65 + .21 * tone(i / RATE, 2 / SECONDS) + .10 * tone(i / RATE, 5 / SECONDS))
        for i, sample in enumerate(wash)
    ), .23)
    workshop_power()


if __name__ == "__main__":
    main()
