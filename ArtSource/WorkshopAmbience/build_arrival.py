"""Original lift, paper and tablet foley. Run with stock Python 3."""
from array import array
from math import exp, sin, tau, pi
from pathlib import Path
import random
import sys
import wave

RATE = 24000
OUT = Path(__file__).resolve().parents[2] / 'Assets/_Project/Resources/WorkshopSounds'


def render(name, seconds, sample):
    noise = random.Random(707)
    data = array('h')
    filtered = 0
    for i in range(round(RATE * seconds)):
        t = i / RATE
        filtered += (.43 if name == 'PaperLift' else .09) * (noise.uniform(-1, 1) - filtered)
        value = sample(t, filtered)
        data.append(round(30000 * max(-1, min(1, value))))
    if sys.byteorder != "little":
        data.byteswap()
    with wave.open(str(OUT / (name + '.wav')), 'wb') as clip:
        clip.setparams((1, 2, RATE, len(data), 'NONE', ''))
        clip.writeframes(data.tobytes())


def tap(t, fall):
    return 0 if t < 0 else min(1, t * 700) * exp(-t * fall)


def lift(t, n):
    # Integer periods over six seconds. Slightly uneven passage of the guides.
    p = tau * 69 * t + .53 * sin(pi * t)
    motor = .34 * sin(p) + .13 * sin(2*p) + .036 * sin(5*p) + .055 * sin(p + tau*t)
    guide = sum(tap(t-i, 18) + .46*tap(t-i-.074, 22) for i in (.36, 1.82, 3.31, 4.85))
    return motor + .061*n + guide * (.091*sin(t*tau*121) + .14*n)


def brake(t, n):
    stop = 1.10
    s = min(t, stop)
    fall = .21 * sin(tau * (69*s - 13*s*s)) * sin(pi * s / stop)
    shoe = tap(t-stop, 14) * (.45*sin((t-stop)*tau*84) + .26*n)
    bell = tap(t-1.32, 3) * (.127*sin(tau*659*t) + .029*sin(tau*1321*t))
    rail = (.15*n + .053*sin(tau*119*t + 4*sin(tau*2*t))) * max(0, sin(pi * (t-1.45) / 1.47))**2 if t > 1.45 else 0
    return fall + shoe + bell + rail + tap(t-2.87, 25) * (.36*sin(tau*94*t) + .14*n)


def buzz(t, n):
    envelope = min(1, 35 * max(0, .13-abs(t-.13), .18-abs(t-.54)))
    phase = tau * 133 * t + .35 * sin(tau * 21 * t)
    return envelope * (.37*sin(phase) + .15*sin(2*phase) + .068*sin(4*phase) + .04*n)


def paper(t, n):
    wavelet = .026 + .026 * sin(208*t + sin(120*t))
    texture = .67 + .21*sin(1730*t) + .12*sin(4825*t)
    return (wavelet + .39*tap(t-.09, 25) + .27*tap(t-.215, 17)) * n * texture * sin(pi*t/.38)


def sticker_press(t, n):
    # Short fingertip contact, followed by a softer rub along the paper edge.
    pad = tap(t, 44) * (.45*sin(tau*(223*t - 508*t*t)) + .56*n)
    wipe = sin(pi*t/.21)**2 * (.42 + .15*sin(165*t)) * n
    return pad + wipe + .34*tap(t-.081, 76)*n


if __name__ == '__main__':
    render('FreightLift', 6, lift)
    render('LiftBrake', 3.26, brake)
    render('TabletBuzz', .74, buzz)
    render('PaperLift', .38, paper)
    render('StickerPress', .21, sticker_press)
