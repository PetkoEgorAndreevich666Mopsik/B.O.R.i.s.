"""Rebuild C-07 'Empty span' cues. Run after build_freight.py with Python 3 and NumPy.

Same 48 kHz sources and impulse responses as the 01 audition. Never bake the
camera route or the lift itself into the room. Unity applies the 1/2.25 relative
level of the hall and compensates the 4x PCM gain below.
"""
import wave

import numpy as np

from build_freight import OUT, S, SR, bed, db, fade, filt, hit, room, smear, soft, source, t, unit, zero


def print_cue(name, y, length, loop=False):
    if y.ndim == 1:
        y = y[:, None]
    # Leave room on both ends for the low-pass and for the diffuse field to form.
    n = round(length * SR)
    start = SR if loop else 0
    x = np.stack([filt(ch, 32, 9800, 8) for ch in y.T], axis=1)
    data = x[start:start + n].copy()
    if loop:
        overlap = int(.57 * SR)
        angle = soft(np.arange(overlap) / overlap)[:, None] * np.pi / 2
        data[:overlap] = (data[:overlap] * np.sin(angle)
                          + x[start + n:start + n + overlap] * np.cos(angle))
    else:
        data *= (soft(np.arange(n) / 48) * soft(np.arange(n)[::-1] / 1920))[:, None]
    pcm = data[::2] * 4
    assert np.max(abs(pcm)) < .999, name
    with wave.open(str(OUT / ('Hall' + name + '.wav')), 'wb') as dest:
        dest.setparams((pcm.shape[1], 2, SR // 2, 0, 'NONE', ''))
        dest.writeframes(np.rint(pcm * 32767).astype('<i2').tobytes())


def diffuse(x, rt, pre, cut, seed):
    return np.stack([room(x, rt, pre, cut, seed + 17 * e) for e in range(2)], axis=1)


def reflection(x, ms, gain, cut):
    offset = round(SR * ms / 1000)
    return np.pad(filt(x, 125, cut)[:-offset], (offset, 0)) * db(gain)


def air():
    # Periods intentionally differ so the standing listener never hears
    # the whole room return to the same point at a loop boundary.
    foundation = zero.copy()
    bed(foundation, 'WorkshopPower', -39.2, .803, 31, 169, 1 + .092*np.sin(t*.85),
        pk=((74, 12, 4),), at=1.2)
    bed(foundation, 'Ventilation', -42.2, .494, 48, 510, .81 + .098*np.sin(1.57*t), -.28, at=2.7)
    bed(foundation, 'SectorDuct', -45.2, .781, 172, 986, .89 + .11*np.sin(t*.89), .23, at=4.3)
    foundation = smear(foundation, 2.45, .025, 1200, -3.1, 33)
    bed(foundation, 'BenchBallast', -51, .982, 170, 1820, .88 + .12*np.cos(t*1.9), at=5)
    print_cue('Span', foundation, 18.31, True)

    west = zero.copy()
    bed(west, 'Ventilation', -35.5, .413, 180, 1170, .76 + .19*np.sin(t*.74),
        pk=((346, 66, 4),), at=6.6)
    bed(west, 'SectorDuct', -37, .636, 65, 422, 1 + .2*np.cos(t*.93), at=4.2)
    print_cue('West', west + 1.23*diffuse(west[:, 0], 3.75, .053, 1550, 24), 16.73, True)

    well = zero.copy()
    bed(well, 'Ventilation', -42, .689, 48, 760, 1, at=.55)
    print_cue('Well', well[:, 0], 12.47, True)
    grille = zero.copy()
    bed(grille, 'SectorDuct', -45, 1.18, 222, 1780, 1, at=3.5)
    print_cue('Grille', grille[:, 0], 9.83, True)


def metal():
    # The west bay carries the longer, lower return. No motors or valves.
    for i, pitch in enumerate((.43, .51, .464)):
        y = zero[:SR * 4].copy()
        for at, shift, gain in [(.003, pitch, 0)] + ([(.233, .334, -10)] if i == 1 else []):
            hit(y, at, 'FrameCatch', gain - 20.8, shift, 0, 60, 1070)
            hit(y, at, 'StepRampAlt', gain - 20, shift*.78, 0, 145, 1340)
            hit(y, at+.091, 'ScrewInTray', gain - 30, shift*.73, 0, 206, 1740)
        x = y[:, 0]
        y = .68 * (y + 1.43*diffuse(x, 4.51, .054, 1840, 186))
        print_cue('Bay' + str(i), y + reflection(x, 260, -10, 1180)[:, None], 3.35)
    for i, pitch in enumerate((.89, .742)):
        y = zero[:SR * 2].copy()
        hit(y, .003, 'FrameCatch', -27, pitch, 0, 158, 3200)
        hit(y, .096, 'LidInTray', -35, pitch*1.44, 0, 380, 2750)
        x = y[:, 0]
        y += .86*diffuse(x, 2.13, .016, 3100, 63)
        print_cue('Riser' + str(i), y + reflection(x, 201, -14, 1900)[:, None], 1.78)


def boots():
    rng = np.random.default_rng(870)
    for i in range(10):
        steel = i < 4
        y = zero[:SR].copy()
        side = (-1)**i
        u = np.arange(round(SR*rng.uniform(.215, .265))) / SR
        grain = unit(filt(rng.normal(0, 1, len(u)), 75, 1310 if steel else 960, 2, ((340, 85, 4),)))
        heel = np.sin(2*np.pi*(rng.uniform(96, 113)-183*u)*u)*np.exp(-36*u)
        toe = np.exp(-abs(u-rng.uniform(.047, .083))*48)
        S['sole'] = fade(heel*.73 + grain*(.34*np.exp(-40*u)+.17*toe), .004, .035)
        level = -18.75 + rng.uniform(-1.5, 1.1)
        hit(y, .023, 'sole', level, rng.uniform(.94, 1.06), side*.105, 48, 2450)
        hit(y, .057, 'StepFloor' if side == 1 else 'StepFloorAlt', level-9.8,
            .55+rng.uniform(-.09, .1), side*.18, 210, 1980, attack=.005)
        hit(y, .001, 'PaperLift', level-rng.uniform(12, 17), rng.uniform(.75, 1.02),
            side*.12, 605, 4820, a=.06, b=.27, attack=.036, tail=.098)
        if steel:
            hit(y, .029, 'StepRamp' if side == 1 else 'StepRampAlt', level-7.6,
                .66+rng.uniform(-.07, .08), side*.15, 106, 2680)
        if i in (3, 7):
            hit(y, .103, 'LeverPress', level-14, .91, .32, 308, 4360)
        print_cue('Steel'+str(i) if steel else 'Slab'+str(i-4), y, .69)
        # Separate the return from the boot so it can keep ringing after
        # the player stops, with less send from behind the car sill.
        if i in (4, 5):
            print_cue('Echo'+str(i-4), returns(np.pad(y.mean(1), (0, 2*SR))), 2.33)


def returns(x):
    wet = .32*diffuse(x, .66, .011, 4200, 94) + .968*diffuse(x, 3.09, .049, 2450, 61)
    for ms, gain, cut, pan in ((28, -17, 3490, .07), (94, -10, 2210, .4), (214, -6, 1790, -.58)):
        wet += reflection(x, ms, gain, cut)[:, None]*np.sqrt([1-pan, 1+pan])
    return wet


def doorway():
    # Wet only. LiftBrake still supplies the moving leaves and bell.
    with wave.open(str(OUT / 'LiftBrake.wav'), 'rb') as audio:
        assert audio.getframerate() == SR//2 and audio.getnchannels() == 2
        raw = np.frombuffer(audio.readframes(audio.getnframes()), '<i2').reshape(-1, 2)
    x = np.interp(t[:4*SR]+1.45, np.arange(len(raw))*2/SR, raw.mean(1)/32768, right=0)
    x *= soft((t[:len(x)]-.08)/.4) * soft((1.78-t[:len(x)])/.4)
    print_cue('DoorReturn', returns(x)*.24, 3.83)


if __name__ == '__main__':
    for name in ('StepFloor', 'StepFloorAlt', 'StepRamp', 'StepRampAlt', 'PaperLift'):
        S[name] = source(name)
    air()
    metal()
    boots()
    doorway()
