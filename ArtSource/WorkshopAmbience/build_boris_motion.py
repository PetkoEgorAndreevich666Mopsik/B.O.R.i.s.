"""Rebuild the opening sequence effects with python -B build_boris_motion.py."""
from math import cos, exp, sin, tau, tanh
from random import Random

from build_boris import RATE, save


def render(name, seconds, sound):
    # Remove subsonic energy from the impact before tapering both ends.
    n = round(seconds * RATE)
    dc = 0
    samples = []
    for i in range(n):
        x = sound(i / RATE)
        dc += .005 * (x - dc)
        gain = min(1, i / (.001 * RATE), (n - 1 - i) / (.012 * RATE))
        samples.append((x - dc) * gain)
    save(name, samples)


def ring(t, partials):
    """Damped impact modes (frequency in Hz, relative amplitude, decay in seconds)."""
    if t < 0:
        return 0
    return sum(a * exp(-t / d) * sin(tau * f * t) for f, a, d in partials)


# The rubber mat absorbs the upper modes. On the ramp a loose plate resonates
# after impact. On the floor only the sole and ankle mechanism remain audible.
SURFACES = {
    "StepBench": [(106, .65, .042), (189, .43, .021), (383, .24, .014), (581, .14, .011)],
    "StepRamp": [(158, .49, .064), (389, .25, .043), (726, .18, .048), (1279, .08, .069),
                 (1041, .10, .061), (1822, .08, .073), (1816, .05, .080), (2831, .06, .048)],
    "StepFloor": [(81, .72, .033), (233, .19, .026), (645, .10, .011), (1807, .04, .016)],
}


def step(name, modes, alternate):
    noise = Random(501 + alternate)
    toe = .042 if alternate else .031
    pitch = 1.029 if alternate else .984
    ankle = [(510, .12, .024), (1210, .13, .018), (2350, .075, .016)]
    filtered = 0

    def strike(t):
        nonlocal filtered
        body = ring(t, modes) + (.59 if alternate else .44) * ring(t - toe, modes)
        tap = ring((t - toe) * pitch, ankle)
        white = noise.uniform(-1, 1)
        filtered += .31 * (white - filtered)
        scrape = filtered * (1.45 * exp(-57 * t) + .58 * exp(-35 * abs(t - toe)))
        scrape += white * (.46 * exp(-190 * t) + .22 * exp(-140 * abs(t - toe)))
        return tanh(body + tap + scrape)

    render(name + ("Alt" if alternate else ""), .36 if name == "StepRamp" else .23, strike)


def lift():
    noise = Random(304)
    phase = 0

    def motor(t):
        nonlocal phase
        # Two efforts, transferring weight from arms to legs.
        load = exp(-((t - .27) / .16) ** 2) + 1.20 * exp(-((t - .79) / .24) ** 2)
        phase += tau * (67 + 83 * load + 3 * sin(37 * t)) / RATE
        whirr = .47 * sin(phase) + .16 * sin(2 * phase) + .046 * sin(8 * phase)
        stop = [(185, .54, .032), (473, .26, .038), (1524, .18, .016)]
        return .67 * load * (whirr + noise.uniform(-.18, .18)) + ring(t, stop) + ring(t - 1.072, stop)

    render("BorisLift", 1.22, motor)


def arc():
    noise = Random(934)
    length = round(2.4 * RATE)
    overlap = round(.04 * RATE)
    samples = []
    spark = low = 0
    for i in range(length + overlap):
        t = i / RATE
        white = noise.uniform(-1, 1)
        low += .32 * (white - low)
        if noise.random() < 77 / RATE:
            spark = noise.uniform(.10, .80)
        spark *= .976
        hum = sin(tau * 100 * t) + .43 * sin(tau * 300 * t)
        hiss = .056 + .015 * sin(tau * 5 * t) + spark
        samples.append(tanh(.028 * hum + (white - .68 * low) * hiss))
    # Crossfade the extra tail into the beginning instead of fading to silence.
    for i in range(overlap):
        gain = .5 - .5 * cos(.5 * tau * i / overlap)
        samples[i] = samples[i] * gain + samples[length + i] * (1 - gain)
    # Start near a zero crossing so tapping the trigger has a soft attack.
    cut = min(range(1, overlap), key=lambda i: abs(samples[i]) + abs(samples[i - 1]))
    save("WeldLoop", samples[cut:length] + samples[:cut])


def finish():
    noise = Random(432)
    bead = [(345, .27, .046), (927, .21, .051), (1822, .12, .036), (1935, .08, .043)]
    latch = [(214, .42, .023), (680, .28, .012), (1650, .26, .011), (2480, .12, .008)]

    def cool(t):
        return noise.uniform(-.5, .5) * exp(-19 * t) + ring(t - .037, bead) + .41 * ring(t - .138, bead)

    def switch(t):
        clicks = ring(t, latch) + .83 * ring(t - .093, latch) + .19 * ring(t - .109, latch)
        return clicks + noise.uniform(-.61, .61) * (exp(-117 * t) + exp(-98 * abs(t - .093)))

    render("WeldDone", .39, cool)
    render("OpenSign", .26, switch)


if __name__ == "__main__":
    for surface, modes in SURFACES.items():
        for alternate in (False, True):
            step(surface, modes, alternate)
    lift()
    arc()
    finish()
