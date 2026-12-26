"""Rebuild the four mono cues for the powered glass leaves (python -B build_service_gate.py)."""

from math import cos, exp, sin, tau
from random import Random

from build_door import OUT, RATE, band, write


def resonator(samples, hz, width):
    """Short, damped response of a rail or panel to the carriage running over it."""
    r = exp(-tau * width / RATE)
    a = 2 * r * cos(tau * hz / RATE)
    b = r * r
    prev = older = 0.
    for sample in samples:
        value = sample + a * prev - b * older
        yield (value - older) * (1 - r)
        older, prev = prev, value


def render(opening, fast):
    # Keep the bumper and room decay at natural speed even on a repeat delivery.
    travel = .425 if fast else .85
    count = round((travel + .18) * RATE)
    seed = 7220 if opening else 7240
    rng = Random(seed)
    low = band(count, seed, 49, 480)
    tread = band(count, seed + 1, 320, 1650)
    air = band(count, seed + 2, 1400, 6100)
    mix = [0.] * count
    phase = filtered = 0.
    for i in range(round(travel * RATE)):
        t = i / RATE
        u = t / travel
        v = 4 * u * (1 - u)  # derivative of the scene's smoothstep, normalized
        x = u * u * (3 - 2 * u)
        if not opening:
            x = 1 - x
        # Two slightly different roller circumferences and uneven rail contact.
        texture = 1 + .16 * sin(tau * 9.6 * x) + .09 * sin(tau * 10.7 * x + .4)
        filtered += .23 * (.53 * low[i] + .11 * tread[i] - filtered)
        roll = filtered + .018 * air[i] * v
        phase += tau * (87 + 32 * v + .9 * sin(35 * t)) / RATE
        drive = .046 * sin(phase) + .025 * sin(phase * 2.04) + .011 * sin(phase * 4.95)
        mix[i] = v ** .74 * (texture * roll + drive)

    def contact(at, force, decay, edge):
        start = round(at * RATE)
        for i in range(start, min(count, start + round(7 * decay * RATE))):
            t = (i - start) / RATE
            cushion = .34 * sin(tau * 83 * t) + .21 * sin(tau * 139 * t)
            impact = (cushion + 1.7 * low[i]) * exp(-t / decay)
            lip = (tread[i] + .52 * air[i]) * edge * exp(-t / .006)
            mix[i] += force * (1 - exp(-t / .0012)) * (impact + lip)

    # Both rollers on a carriage pass the same shallow joint in the track.
    for u in (.29, .35):
        contact(travel * (u if opening else 1 - u), .12, .011, .46)

    if opening:
        # Gasket releases, belt takes up slack, then two separate rubber stops.
        contact(.009, .52, .019, 1.15)
        contact(.047, .34, .013, .75)
        contact(travel - .018, .46, .026, .32)
        contact(travel, .40, .022, .26)
    else:
        contact(.014, .21, .014, .83)
        # Soft meeting of the vertical seals followed by a small catch settling.
        contact(travel - .006, .86, .037, .41)
        contact(travel + .013, .31, .021, .46)
        contact(travel + .058, .24, .012, 1.55)

    # Fixed structural resonances followed by short, diffuse workshop reflections.
    dry = mix.copy()
    for hz, width, gain in [(174, 21, .87), (356, 29, 1.1), (764, 45, .88), (1373, 56, .54)]:
        for i, value in enumerate(resonator(dry, hz, width)):
            mix[i] += gain * value
    dry = mix.copy()
    for j in range(24):
        offset = round(RATE * (.004 + .0039 * j + rng.uniform(0, .002)))
        level = rng.choice([-1, 1]) * .135 * exp(-j / 9)
        for i in range(offset, count):
            mix[i] += level * dry[i - offset]
    fade = round(.008 * RATE)
    for i in range(fade):
        mix[i] *= i / fade
        mix[-1-i] *= i / fade
    name = 'ServiceGate' + ('Open' if opening else 'Close') + ('Fast' if fast else '')
    write(name, mix, .69 if opening else .78)


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    for fast in (False, True):
        for opening in (True, False):
            render(opening, fast)
