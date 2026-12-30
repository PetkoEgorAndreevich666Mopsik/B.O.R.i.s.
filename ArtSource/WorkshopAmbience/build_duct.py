"""Distant fan and return air in sector C. Standalone Python, no sample library."""
from array import array
from math import pi, sin, tau
from pathlib import Path
from random import Random
import sys
import wave

rate = 24000
duration = 12
count = rate * duration
blend = rate // 2


def duct():
    noise = Random(703)
    slow = mid = fast = room = 0.
    stream = []
    for i in range(count+blend):
        s = noise.uniform(-1,1)
        slow += .022*(s-slow)
        mid += .079*(s-mid)
        fast += .29*(s-fast)
        room += .012*(mid-room)
        stream.append(1.02*(slow-room)+.57*(mid-slow)+.081*(fast-mid))

    data = array('h')
    for i in range(count):
        t = i/rate
        air = stream[i]
        if i<blend:
            a = pi*.5*i/blend
            air = stream[i+count]*sin(pi*.5-a) + air*sin(a)
        phase = tau*48.75*t+.36*sin(tau*t/duration)
        fan = (.065*sin(phase)+.042*sin(2*phase)+.023*sin(4*phase))
        flutter = 1+.11*sin(phase/5)+.09*sin(tau*t/4)
        data.append(round(26700*(air*flutter+fan)))
    if sys.byteorder != 'little':
        data.byteswap()
    return data.tobytes()


if __name__ == '__main__':
    folder = Path(__file__).resolve().parents[2]/'Assets/_Project/Resources/WorkshopSounds'
    with wave.open(str(folder/'SectorDuct.wav'),'wb') as dest:
        dest.setparams((1,2,rate,count,'NONE',''))
        dest.writeframes(duct())
