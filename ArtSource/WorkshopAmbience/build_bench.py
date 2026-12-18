"""Original workshop contact sounds. Rebuild with stock Python 3."""
from array import array
from math import exp, sin, tau
from pathlib import Path
from random import Random
import sys
import wave

RATE = 24000
OUT = Path(__file__).resolve().parents[2] / 'Assets/_Project/Resources/WorkshopSounds'


def render(name, seconds, modes, hits, grit, softness):
    """Excite a set of damped resonances with a short filtered impact."""
    rng = Random(name)
    samples = [0.] * round(seconds * RATE)
    for offset, force, pitch in hits:
        start = round(offset * RATE)
        # A different corner touches first on each bounce.
        tones = [(tau * f * pitch, decay, amp * rng.uniform(.65, 1.1), rng.uniform(-.6, .6))
                 for f, decay, amp in modes]
        low = smooth = 0.
        for i in range(start, len(samples)):
            t = (i - start) / RATE
            low += (rng.uniform(-1, 1) - low) * softness
            smooth += (low - smooth) * .033
            noise = grit * (low - smooth) * exp(-t * 92)
            body = sum(a * sin(w * t + phase) * exp(-t * k) for w, k, a, phase in tones)
            samples[i] += force * min(1, t * 2800) * (noise + body)

    # A couple of quiet, close reflections from the table and metal housing.
    dry = samples.copy()
    for delay, amount in ((.0067, .13), (.0131, -.072), (.0247, .048)):
        n = round(RATE * delay)
        for i in range(n, len(samples)):
            samples[i] += amount * dry[i - n]
    fade = round(RATE * .005)
    for i in range(fade):
        samples[i] *= i / fade
        samples[-1-i] *= i / fade
    scale = 24000 / max(map(abs, samples))
    pcm = array('h', (round(value * scale) for value in samples))
    if sys.byteorder != 'little':
        pcm.byteswap()
    with wave.open(str(OUT / (name + '.wav')), 'wb') as clip:
        clip.setparams((1, 2, RATE, len(pcm), 'NONE', ''))
        clip.writeframes(pcm.tobytes())


if __name__ == '__main__':
    # Frequencies (Hz), damping (/s), relative amplitude. Hits give time, force, pitch.
    # Small steel screw hitting a tray, bouncing twice, then rolling on the threads.
    render('ScrewInTray', .39,
           [(614, 64, .32), (1389, 39, .46), (2718, 29, .49), (2841, 52, .24),
            (3993, 43, .38), (5836, 71, .28), (7901, 99, .16)],
           [(0, 1, 1), (.057, .50, 1.013), (.091, .28, .994), (.112, .16, 1.02),
            (.124, .10, 1), (.138, .091, .99), (.155, .083, 1), (.174, .071, 1.02),
            (.196, .062, 1), (.223, .048, .996), (.256, .034, .991)], 1.15, .81)

    # Laminate seating on supports. The other edge follows a few milliseconds later.
    render('BoardOnSupports', .127,
           [(376, 167, .38), (857, 119, .46), (1431, 127, .50), (2329, 149, .24),
            (3728, 204, .13)], [(0, 1, 1), (.012, .47, .96)], .92, .32)

    # The felt pad absorbs the attack. A short internal rattle follows the low knock.
    render('ModuleOnMat', .211,
           [(91, 39, .44), (151, 57, .78), (237, 83, .53), (391, 88, .27),
            (573, 95, .105), (1131, 191, .056)],
           [(0, 1, 1), (.019, .30, 1.10), (.032, .055, 2.6)], 1.95, .085)

    # Hollow sheet-metal lid, one corner first and a quieter rim impact.
    render('LidInTray', .356,
           [(162, 45, .48), (304, 31, .55), (447, 25, .32), (651, 28, .26),
            (1037, 33, .22), (1481, 56, .24), (1921, 41, .18), (3277, 84, .15)],
           [(0, 1, 1), (.027, .56, 1.008), (.044, .21, .996)], 1.62, .48)

    # Spring tongue crossing the detent, followed by the catch and rebound.
    render('LatchSnap', .117,
           [(534, 123, .57), (997, 97, .42), (2044, 103, .29), (3365, 86, .44),
            (4812, 142, .31), (6132, 220, .21)],
           [(0, .41, .81), (.009, 1, 1), (.016, .25, 1.12)], 1.31, .92)
