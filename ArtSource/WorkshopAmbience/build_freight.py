"""Render the approved 04 mix as interactive cues. Python 3 + NumPy.

Run python -B ArtSource/WorkshopAmbience/build_freight.py from the project.
The original dry motor and bell come from build_arrival, so rebuilding never
resamples the rendered game assets. Other workshop foley is read-only.
"""

import wave

import build_arrival
import numpy as np

OUT = build_arrival.OUT
SR = 48000
N = round(20.8 * SR)
t = np.arange(N) / SR
zero = np.zeros((N, 2))
# Six alternate openings form a whole number of left/right pairs. Match
# FirstArrival.Freight.Well.cs (six bays of 2.12 m between lights).
INTERVAL = 6 * 2.12 / 5.13
PERIOD = round(6 * INTERVAL * SR / 2) * 2


def source(name):
    if name == 'FreightLift':
        raw = build_arrival.samples(6, build_arrival.lift)
        rate = build_arrival.RATE
    elif name == 'LiftBrake':
        raw = build_arrival.samples(3.26, build_arrival.brake)
        rate = build_arrival.RATE
    else:
        file = OUT / (name + '.wav')
        if name == 'Ventilation':
            file = OUT.parents[1] / 'Audio/WorkshopAmbience/Ventilation.wav'
        with wave.open(str(file), 'rb') as sound:
            assert sound.getnchannels() == 1 and sound.getsampwidth() == 2
            raw = np.frombuffer(sound.readframes(sound.getnframes()), dtype='<i2')
            rate = sound.getframerate()
    values = np.asarray(raw, dtype=float) / 32768
    return np.interp(np.arange(int(len(values) * SR / rate)) * rate / SR, np.arange(len(values)), values)


S = {
    name: source(name)
    for name in (
        'FreightLift',
        'LiftBrake',
        'SectorDuct',
        'WorkshopPower',
        'BenchBallast',
        'FrameCatch',
        'LeverPress',
        'ModuleOnMat',
        'HingeMotion',
        'LatchSnap',
        'LidInTray',
        'BoardOnSupports',
        'ServiceGateClose',
        'ServiceGateOpen',
        'Ventilation',
        'CurtainMotor',
        'ScrewInTray',
    )
}


def rms(x):
    return float(np.sqrt(np.mean(x * x)))


def unit(x):
    return x / (rms(x) + 1.0e-15)


def peak(x):
    return x / (np.max(abs(x)) + 1.0e-15)


def db(x):
    return 10 ** (x / 20)


def soft(v):
    u = np.clip(v, 0, 1)
    return u * u * (3 - 2 * u)


def env(x, start, attack, stop, release):
    return soft((x - start) / attack) * soft((stop + release - x) / release)


def fade(x, l=0.002, h=0.005):
    a = np.arange(len(x)) / SR
    return x * soft(a / l) * soft((a[-1] - a) / h)


def filt(x, lo=22, hi=10000, q=2, peaks=()):
    m = len(x)
    freq = np.fft.rfftfreq(m, 1 / SR)
    freq[0] = 0.001
    f = (1 + (lo / freq) ** (2 * q)) ** -0.5 * (1 + (freq / hi) ** (2 * q)) ** -0.5
    for at, width, gain in peaks:
        f *= 1 + (db(gain) - 1) / (1 + ((freq - at) / width) ** 2)
    return np.fft.irfft(np.fft.rfft(x) * f, n=m)


def room(x, rt, pre, cut, seed):  # filtered diffuse convolution
    rr = np.random.default_rng(seed)
    u = np.arange(int(rt * SR)) / SR
    ir = rr.normal(0, 1, len(u)) * np.exp(-6.91 * u / rt) * soft((u - pre) / (0.007 + pre * 0.4))
    for d in (pre * 1.14, pre * 1.60, pre * 2.4, pre * 4.1):
        ir[int(d * SR)] += 7
    ir /= np.linalg.norm(ir)
    size = 1 << (len(x) + len(ir) - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(ir, size) * np.fft.rfft(filt(x, 93, cut), size), size)[: len(x)]


def crop(name, a, b):
    return S[name][round(a * SR) : None if b is None else round(b * SR)]


def speed(x, s):
    return np.interp(np.arange(0, len(x) - 1, s), np.arange(len(x)), x)


def hit(
    y, time, name, gain, s=1, pan=0, lo=40, hi=8000, a=0, b=None, pk=(), attack=0.001, tail=0.007, zoom=0
):
    o = crop(name, a, b)
    if zoom:
        pos = np.cumsum(s * (1 + zoom * np.linspace(-0.5, 0.5, int(len(o) / s))))
        o = np.interp(pos, np.arange(len(o)), o, left=0, right=0)
    else:
        o = speed(o, s)
    o = peak(fade(filt(o, lo, hi, peaks=pk), attack, tail)) * db(gain)
    idx = round(SR * time)
    for ear in (0, 1):
        v = 1 - 2 * ear
        i = idx + round(0.00048 * SR * max(0, v * pan))
        n = min(N - i, len(o))
        if n > 0:
            y[max(0, i) : i + n, ear] += o[max(0, -i) : n] * np.sqrt(1 - v * pan)


def bed(y, name, gain, pitch, lo, hi, amp, pan=0, pk=(), at=0):
    data = S[name]
    if np.isscalar(pitch):
        pos = np.arange(N) * pitch
    else:
        pos = np.cumsum(pitch)
    h = (
        unit(filt(np.interp((pos + at * SR) % len(data), np.arange(len(data)), data), lo, hi, peaks=pk))
        * amp
        * db(gain)
    )
    y[:, 0] += h * np.sqrt(1 - pan)
    y[:, 1] += h * np.sqrt(1 + pan)


def smear(y, rt, delay, fc, wet, seed):
    x = y.mean(axis=1)
    return y + db(wet) * np.stack([room(x, rt, delay, fc, seed + 11 * e) for e in range(2)], axis=1)


def write(name, y, length=None, at=0):
    # Low-pass before 2:1 decimation. The source foley is almost entirely 24 kHz.
    data = np.stack([filt(c, 31, 9800, 12) for c in y.T], axis=1)
    if length is None:
        # Equal-power overlap with the rendered continuation, without
        # shortening the loop or moving the first impact on the guide rail.
        count = int(0.164 * SR)
        alpha = soft(np.arange(count) / count)[:, None] * np.pi / 2
        data[:count] = data[:count] * np.sin(alpha) + data[PERIOD : PERIOD + count] * np.cos(alpha)
        data = data[:PERIOD:2]
    else:
        pos = round(at * SR)
        data = data[pos : pos + round(length * SR) : 2]
        data *= env(np.arange(len(data)) * 2 / SR, 0, 0.001, length - 0.04, 0.039)[:, None]
    assert np.max(np.abs(data)) < 0.999, name
    with wave.open(str(OUT / (name + '.wav')), 'wb') as dest:
        dest.setparams((2, 2, SR // 2, 0, 'NONE', ''))
        dest.writeframes(np.rint(32767 * data).astype('<i2').tobytes())


def inside(cabin, gear):
    return smear(gear, 0.34, 0.005, 5900, -11, 3) + smear(cabin, 0.53, 0.008, 3900, -10, 2)


def shaft(well):
    return smear(well, 3.25, 0.039, 2050, -3, 21)


def machinery(plant):
    return smear(plant, 2.10, 0.039, 2050, -5, 21)


def press(plant, at, gain):
    hit(plant, at, 'FrameCatch', gain, 0.424, -0.37, 73, 840)
    hit(plant, at + 0.138, 'ModuleOnMat', gain - 2, 0.84, 0.12, 68, 653)
    hit(plant, at + 0.22, 'LidInTray', gain - 6, 0.461, -0.5, 90, 1398)


def travel():
    rng = np.random.default_rng(704)
    y, well, cabin, gear, plant = (zero.copy() for _ in range(5))
    depth = np.clip(t / 13.45, 0, 1)
    speedctrl = 1 - 0.075 * depth
    speedctrl += 0.0025 * np.sin(2.43 * t + 0.36 * np.sin(t * 3)) + 0.0019 * np.sin(t * 14.16)
    bed(y, 'FreightLift', -23, speedctrl * 1.01, 47, 380, 1, pk=((139, 12, 2),))
    bed(y, 'SectorDuct', -26, 0.883 * speedctrl, 40, 152, (0.65 + 0.46 * depth), at=0.27)
    bed(
        cabin,
        'BenchBallast',
        -34,
        1.54 * speedctrl,
        169,
        625,
        (1 + 0.095 * np.sin(18.74 * t)),
        0.05,
        pk=((307, 15, 6), (233, 10, 7)),
    )
    bed(y, 'WorkshopPower', -35, 2.53 * speedctrl, 369, 1370, 1, pk=((378, 8, 12), (678, 23, 4)))
    bed(cabin, 'SectorDuct', -41, 1.847, 900, 4500, 1, -0.17, at=2)
    bed(y, 'Ventilation', -43, 0.83, 52, 460, 0.91 + 0.46 * depth)
    bed(y, 'WorkshopPower', -49, 1.61, 170, 580, 0.95 - 0.45 * depth, 0.36, at=1.85)
    # Vertical travel. Repeated bolted rail joints pass paired roller shoes.
    for j in range(12):
        at = 0.20 + j * INTERVAL / 2
        pan = (-1) ** j * 0.43
        level = -15.9 + rng.uniform(-1.7, 1.7)
        s = 0.85 * rng.uniform(0.89, 1.08)
        for delay, offset in [(0, 0), (0.084, -4.9)]:
            hit(cabin, at + delay, 'ModuleOnMat', level + offset, s, pan, 63, 1240)
            hit(cabin, at + delay + 0.008, 'LidInTray', level + offset - 5, s * 0.66, pan, 110, 2470)
            hit(gear, at + delay + 0.016, 'LeverPress', level + offset - 13, s * 0.97, -pan, 140, 3600)
        hit(
            cabin,
            at + 0.13,
            'HingeMotion',
            -29,
            s * 1.35,
            -pan,
            180,
            1550,
            0.19,
            0.49,
            attack=0.026,
            tail=0.084,
        )
    # Shaft acoustics follow the lamp positions, including the bay
    # edited out of the original reference video.
    for j in range(6):
        at = 1.08 + j * INTERVAL
        z = t - at
        side = 1 - 2 * (j % 2)
        width = 0.40 * (1 + depth * 0.14)
        prof = (1 + (z / width) ** 2) ** -1.19
        gain = -23.2 + (j % 3 - 1) * 1.7
        doppler = 1 - 0.157 * np.tanh(z / 0.29)
        src = 'SectorDuct'
        bed(
            well,
            src,
            gain,
            doppler * 1.21,
            86,
            590,
            prof,
            side * 0.57,
            pk=((162, 22, 6), (349, 26, 5)),
            at=j * 1.181,
        )
        bed(
            well,
            'Ventilation',
            gain - 6,
            doppler * 2.73,
            531,
            3450,
            prof**1.56,
            side * 0.69,
            pk=((705, 110, 4),),
            at=j * 2.33,
        )
        bed(
            well, 'BenchBallast', gain - 9, doppler * 0.96, 66, 238, prof**0.83, -side * 0.46, at=j + 0.13
        )
        hit(
            well,
            at - 0.256,
            'HingeMotion',
            -23,
            0.86,
            side * 0.55,
            175,
            1230,
            0.12,
            0.684,
            pk=((348, 19, 9),),
            attack=0.225,
            tail=0.258,
            zoom=-0.25,
        )
        hit(well, at + 0.044, 'ModuleOnMat', -26, 0.64, side * 0.25, 60, 740)
    # The air column behind the cabin builds up as the upper service levels recede.
    for side in [-1, 1]:
        bed(
            well,
            'SectorDuct',
            -31,
            0.734 - 0.072 * depth + 0.009 * side,
            38,
            246,
            (0.45 + 0.74 * depth),
            0.73 * side,
            at=6.81 + side * 2,
        )
        bed(
            well,
            'Ventilation',
            -37,
            2.19 - 0.17 * depth,
            420,
            1680,
            (1 - 0.39 * depth),
            0.57 * side,
            pk=((550, 23, 9),),
            at=2.96 + side * 2,
        )
    # Nearby machine bay, rail shunt, then a compressor and a distant press.
    for n, at in enumerate([0.12, 0.45, 0.64, 0.98, 1.17, 1.51, 1.69, 2.04, 2.23, 2.53, 2.72, 3.07]):
        gain = -14.8 - abs(at - 1.51) * 6 - (n % 2) * 4
        hit(plant, at, 'FrameCatch', gain, 0.56 - 0.045 * at, 0.49, 88, 1530)
        hit(plant, at + 0.045, 'LidInTray', gain - 3, 0.86 - 0.025 * at, 0.38, 130, 2100)
    hit(plant, 2.54, 'ServiceGateClose', -18, 0.59, -0.65, 83, 1650, zoom=-0.25)
    bed(
        plant,
        'BenchBallast',
        -23,
        2.09 - 0.19 * soft((t - 2.2) / 1.5),
        118,
        756,
        env(t, 1.42, 1.21, 3.28, 1.375),
        -0.4,
    )
    bed(
        plant,
        'SectorDuct',
        -28,
        2.67 - 0.61 * soft((t - 5.1) / 1.7),
        476,
        3940,
        env(t, 4.63, 1.1, 6.14, 1.27),
        0.56,
        pk=((1390, 222, 6),),
    )
    for at, gain in [
        (5.14, -23.58),
        (6.43, -20.72),
        (9.22, -20.72),
        (10.64, -23.58),
        (12.08, -26.44),
        (13.51, -29.3),
    ]:
        press(plant, at, gain)
    hit(plant, 8.79, 'ServiceGateOpen', -17, 0.68, -0.49, 91, 1930, zoom=-0.19)
    bed(
        plant,
        'WorkshopPower',
        -25,
        1.07 - 0.22 * soft((t - 10.62) / 2.17),
        60,
        487,
        env(t, 9.59, 1.314, 12.47, 1.3),
        0.19,
    )
    for j, at in enumerate([10.47, 11.08, 11.69, 12.30, 12.91, 13.53]):
        hit(
            plant,
            at,
            'HingeMotion',
            -21 + 3 * np.cos(j - 2.3),
            1.16,
            0.41,
            154,
            1158,
            0.09,
            0.58,
            attack=0.049,
            tail=0.135,
        )
    write('FreightLift', y + inside(cabin, gear))
    write('FreightShaft', shaft(well) + db(-3.4) * machinery(plant))


def outage():
    # Lead-in contacts before the actual cut. Separate the brake, press
    # and reset so grabbing the case during the outage cancels the reset.
    T = 0.24
    well, gear, cabin, stop, plant = (zero.copy() for _ in range(5))
    # Outage, sudden loss of traction, independent car suspension and shoe
    hit(gear, T - 0.025, 'LeverPress', -12, 1.02, 0.54)
    hit(gear, T + 0.003, 'LatchSnap', -12, 1.15, 0.56)
    hit(
        stop,
        T - 0.09,
        'ServiceGateClose',
        -18,
        0.8,
        -0.23,
        236,
        2800,
        0.51,
        0.718,
        pk=((583, 24, 13), (854, 33, 9)),
        attack=0.09,
        tail=0.042,
        zoom=-0.44,
    )
    hit(stop, T + 0.012, 'FrameCatch', -11, 0.485, -0.12, 44, 2250)
    hit(stop, T + 0.033, 'ModuleOnMat', -10, 0.57, 0.12, 39, 602)
    hit(stop, T + 0.064, 'LidInTray', -17, 0.71, -0.28, 105, 3000)
    hit(stop, T + 0.108, 'LiftBrake', -12, 0.77, -0.05, 39, 930, 1.091, 1.303)
    hit(
        cabin,
        T - 0.128,
        'CurtainMotor',
        -15,
        0.683,
        -0.22,
        240,
        3015,
        0.246,
        0.412,
        pk=((588, 25, 14), (833, 36, 9)),
        attack=0.087,
        tail=0.079,
        zoom=-0.51,
    )
    hit(cabin, T + 0.185, 'ScrewInTray', -27, 0.37, -0.64, 221, 3300, 0.0, 0.146)
    for at, s, g in [(0.154, 0.77, -17), (0.234, 0.84, -24), (0.308, 0.76, -29), (0.374, 0.9, -34)]:
        hit(cabin, T + at, 'BoardOnSupports', g, s, -0.56, 100, 3598)
        hit(cabin, T + at + 0.014, 'LidInTray', g - 3, s * 0.9, -0.43, 180, 2200)
    hit(
        well,
        T - 0.225,
        'HingeMotion',
        -23,
        0.657,
        -0.49,
        118,
        1700,
        0.14,
        0.52,
        pk=((240, 9, 17), (432, 7, 10)),
        attack=0.224,
        tail=0.287,
        zoom=-0.56,
    )
    hit(well, T + 0.155, 'LidInTray', -24, 0.462, 0.56, 80, 1150)
    hit(well, T + 0.396, 'FrameCatch', -30, 0.457, -0.57, 80, 820)
    hit(well, T + 0.742, 'FrameCatch', -36, 0.515, 0.51, 122, 530)
    hit(gear, T - 0.222, 'LatchSnap', -20, 1.29, 0.49)
    hit(gear, T - 0.107, 'LeverPress', -17, 1.04, 0.45)

    tail = smear(stop, 3.46, 0.066, 1350, -3.7, 33) - stop
    write(
        'FreightTrip',
        inside(cabin, gear) + shaft(well) + smear(stop, 0.47, 0.007, 3810, -10, 5) + tail,
        2.55,
    )
    bed(plant, 'Ventilation', -43, 0.83, 52, 460, 1.17)
    bed(plant, 'WorkshopPower', -49, 1.61, 170, 580, 0.7, 0.36, at=1.85)
    press(plant, 1.497, -19.5)
    write('FreightFactory', machinery(plant), 2.75)


def restart():
    cabin, gear, well = (zero.copy() for _ in range(3))
    R = 0.38
    hit(gear, R - 0.364, 'LeverPress', -20, 0.78, 0.58)
    hit(gear, R - 0.265, 'LatchSnap', -23, 0.951, 0.49)

    # Contactor and release before speed recovers
    hit(gear, R - 0.031, 'LeverPress', -16, 0.84, 0.52)
    hit(gear, R + 0.008, 'LatchSnap', -17, 1.11, 0.41)
    hit(cabin, R + 0.063, 'FrameCatch', -14, 0.65, 0.11, 51, 1621)
    hit(cabin, R + 0.112, 'ModuleOnMat', -17, 0.73, 0.08)
    hit(cabin, R + 0.156, 'LidInTray', -24, 0.87, -0.29)
    hit(
        cabin,
        R + 0.113,
        'HingeMotion',
        -23,
        1.07,
        0.21,
        160,
        1820,
        0.05,
        0.60,
        attack=0.079,
        tail=0.22,
        zoom=0.57,
    )
    hit(cabin, R + 0.339, 'ModuleOnMat', -22, 1.13, -0.52)

    hit(
        cabin,
        R + 0.192,
        'HingeMotion',
        -19,
        0.9,
        0.21,
        130,
        1460,
        0.16,
        0.64,
        attack=0.09,
        tail=0.23,
        zoom=0.64,
    )
    hit(
        well,
        R + 0.255,
        'ServiceGateOpen',
        -25,
        0.79,
        -0.41,
        85,
        1030,
        0.078,
        0.78,
        attack=0.39,
        tail=0.32,
    )

    write('FreightRestart', inside(cabin, gear) + shaft(well), 1.86)
    gear = zero.copy()
    F = 0.015
    hit(gear, F - 0.014, 'LatchSnap', -24, 1.27, -0.17)
    hit(gear, F + 0.032, 'LeverPress', -32, 1.36, -0.08)

    write('FreightTorch', smear(gear, 0.34, 0.005, 5900, -11, 3), 0.29)


def landing():
    y, cabin = zero.copy(), zero.copy()
    B, E = 0, 1.065
    # Keep the familiar arrival note, powered doors and ambience of Sector C.
    hit(y, B, 'LiftBrake', -22, 1, 0, 39, 204, 0, 1.094, tail=0.023)
    hit(cabin, E + 0.019, 'LiftBrake', -15, 1, 0, 40, 1673, 1.086, 1.29)
    hit(cabin, E + 0.065, 'LidInTray', -26, 0.667, 0.26)
    hit(cabin, E + 0.239, 'LiftBrake', -26, 1, -0.05, 546, 1758, 1.308, 2.212, tail=0.11)
    hit(cabin, E + 0.332, 'ServiceGateOpen', -19, 0.58, 0.04, 43, 2800)
    hit(cabin, E + 0.375, 'ServiceGateOpen', -25, 0.591, -0.33, 60, 3000)
    hit(cabin, E + 1.83, 'ModuleOnMat', -22, 0.907, -0.22)

    # The hall has its own duct source that fades in with the actual gates.
    write('LiftBrake', y + smear(cabin, 0.53, 0.008, 3900, -10, 2), 3.41)


if __name__ == '__main__':
    travel()
    outage()
    restart()
    landing()
