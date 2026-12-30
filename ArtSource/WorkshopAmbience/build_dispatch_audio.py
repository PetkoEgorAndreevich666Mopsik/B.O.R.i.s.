"""04, Behind glass. Run python -B ArtSource/WorkshopAmbience/build_dispatch_audio.py.

The approved listening mix separated into mechanical contacts, moving leaves,
power transients and steady fields. All dry foley comes from the project.
PostLevel in Unity compensates the 2x PCM trim and matches the reference in game.
"""
import wave

import numpy as np

from build_freight import OUT, S, SR, bed, db, env, fade, filt, hit, peak, room, smear, soft, source, t, unit, write, zero


def bus():
    return np.zeros((2 * SR, 2))


def place(x, pan):
    return x[:, None] * np.sqrt([1 - pan, 1 + pan])


def echo(y, ms, gain, pan, cut):
    x = filt(y.mean(1), 125, cut)
    delay = round(SR * ms * .001)
    return place(np.pad(x[:-delay], (delay, 0)) * db(gain), pan)


def emit(name, y, length, booth=True):
    if booth:
        # Short early returns from glass and concrete, then a quiet hall tail.
        tap = smear(y, .45, .008, 3880, -8.1, 1008)
        tap += echo(y, 13, -15, -.67, 4020) + echo(y, 24, -18.2, .67, 3900)
        y = tap + db(-22) * np.stack(
            [room(y.mean(1), 2.48, .063, 2050, seed) for seed in (1011, 1028)], axis=1
        )
    write("Post" + name, 2 * y, length)


def door(name, y, length):
    hall = smear(y, 1.53, .022, 2420, -4.7, 71) + echo(y, 155, -15, -.38, 1430)
    emit(name, hall, length, False)


def swing(y,time,dur,vol,s,pan,wear=0,seed=.67):
    # Binding hinge at the beginning of travel
    # The hinge settles on the open stop.
    n=round(dur*SR)
    u=np.arange(n)/SR
    v=u/dur
    ratio=s*(.74+.33*np.sin(np.pi*v)+.051*np.sin(13.6*v))
    x=S['HingeMotion']
    idx=(np.cumsum(ratio)+seed*SR)%len(x)
    force=(soft(v/.16)*soft((1-v)/.20))*(.77+.23*np.sin(v*11.7)**2)
    g=unit(filt(np.interp(idx,np.arange(len(x)),x),72,1600))*force
    if wear:
        # Filter the same dry recording along the curved resistance of the hinge.
        friction=unit(filt(np.interp(idx,np.arange(len(x)),x),507,3300,peaks=((971,58,11),(1691,99,7))))
        g+=wear*friction*force*(.11+.89*np.exp(-((v-.34)/.23)**2))*(.44+.56*np.sin(v*16)**2)
    i=round(time*SR)
    y[i:i+n]+=place(g*db(vol),pan)


def cue(y,time,name,gain,s,pan=0,lo=90,hi=6600,**kw):
    hit(y,time,name,gain,s,pan,lo,hi,**kw)


def shed(y,a,gain,pitch,pan,damp=1):
    # Printed-steel shell impulse. The dry contact excites a handful of damped modes.
    u=np.arange(int(.53*SR))/SR
    n=round(a*SR)
    body=0
    for k,(hz,weight,tail) in enumerate([(161,.89,.064),(296,.64,.072),(427,.31,.092),(681,.21,.095),(1282,.14,.051),(2493,.1,.023)]):
        body+=weight*np.sin(2*np.pi*hz*pitch*u+.58*k)*np.exp(-u/(tail*damp))
    y[n:n+len(u)]+=place(peak(fade(body,.0014,.011))*db(gain),pan)


def glass(y,time,g,s,pan):
    cue(y,time,'ScrewInTray',g,s,pan,500,3600,b=.185,tail=.061)
    cue(y,time+.027,'BoardOnSupports',g-6,s*.74,pan,610,3500)



def transfer(name,seed,body,damp):
    # Shape the edge of a latch transient with short case & spring resonances.
    rng=np.random.default_rng(seed)
    u=np.arange(round(.082*SR))/SR
    edge=unit(filt(rng.standard_normal(len(u)),2010,7960))
    solid=unit(filt(rng.standard_normal(len(u)),190,1930))
    voice=np.zeros_like(u)
    for h,w,d in ((483,.41,.011),(848,.39,.009),(1272,.26,.008),(1868,.38,.006),
                  (2961,.23,.008),(3488,.09,.014),(4622,.08,.004)):
        voice+=w*np.sin(2*np.pi*h*body*u+rng.uniform(-1,1))*np.exp(-u/(d*damp))
    voice+=.72*edge*np.exp(-u/.0021)+.67*solid*np.exp(-u/(.006*damp))
    front=fade(voice,.00028,.004)
    for v,w in ((.0027,-.32),(.0062,.21),(.0136,.11)):
        k=round(SR*v)
        voice[k:]+=front[:-k]*w
    S[name]=fade(voice,.00022,.003)


def entrance():
    y = bus()
    cue(y, 0, "PaperLift", -36, .92, -.1, 480, 3800, a=.13, b=.24, attack=.009, tail=.046)
    cue(y, 0, "LeverPress", -19, .915, -.135, 76, 5430)
    cue(y, .104, "FrameCatch", -22, 1.28, -.16, 111, 2130)
    door("Handle", y, .87)

    y = bus()
    swing(y, .012, .571, -35, .78, .07, .49)
    cue(y, .102, "BoardOnSupports", -28, .92, .02)
    door("DoorSwing", y, .83)

    y = bus()
    cue(y, 0, "FrameCatch", -20, .896, .27, 66, 2140)
    glass(y, .029, -30, .738, .27)
    cue(y, .07, "LidInTray", -28, .695, .34, 380, 2200)
    door("DoorStop", y, 1.16)

    y = bus()
    cue(y, 0, "FrameCatch", -18, .93, -.12, 72, 2380)
    glass(y, .037, -31, .755, -.12)
    cue(y, .102, "LatchSnap", -21, 1.08, -.11)
    door("DoorCatch", y, 1.15)


def cabinet():
    # The quarter turn occupies 24% of the travel. Stops and latch are
    # separate so a blocked door cannot make the end-of-travel sound.
    g, s = -20.4, .966
    y = bus()
    cue(y, 0, "PaperLift", -33, .909, -.24, 630, 4130, a=.13, b=.244, attack=.008, tail=.036)
    cue(y, 0, "LatchSnap", -19.1, s*1.13, -.25, 230, 6840)
    cue(y, .026, "LeverPress", g-3.6, s*1.13, -.21, 150, 3990)
    cue(y, .079, "Cam", -27, .67, -.22, 700, 4750)
    cue(y, .124, "LidInTray", g-2.4, s, -.21, 130, 3700, b=.112, tail=.073)
    cue(y, .141, "ModuleOnMat", g+1, s, -.19, 83, 1680)
    shed(y, .14, g-4, s, -.13, .69)
    emit("Unlock", y, .87)

    y = bus()
    swing(y, .001, .445, -37, 1.47*s, .18, .91, .13)
    cue(y, .027, "StickerLift", g-10, .82, -.12, 586, 5100, tail=.08)
    cue(y, .164, "BoardOnSupports", -31, .75, .21, 360, 3050)
    emit("SwingOut", y, .69)

    y = bus()
    cue(y, 0, "FrameCatch", g+.1, 1.51*s, .405, 97, 2070)
    cue(y, .023, "LidInTray", g-5, 1.03*s, .45, 191, 3710, b=.124, tail=.062)
    shed(y, .033, g-7.3, 1.055*s, .44)
    glass(y, .071, g-15, .938, .46)
    emit("OpenStop", y, .84)

    y = bus()
    cue(y, 0, "PaperLift", -33, .928, .48, 370, 4820, a=.08, b=.227, attack=.011, tail=.034)
    cue(y, 0, "BoardOnSupports", g-6, .82, .44)
    swing(y, .018, .41, -37, 1.25*s, .158, .85, .37)
    emit("SwingIn", y, .72)

    y = bus()
    cue(y, 0, "FrameCatch", g+2, s*1.23, .025, 61, 1990)
    cue(y, .013, "LidInTray", g-2.6, s, .074, 153, 4220, b=.121, tail=.071)
    shed(y, .024, g-1, s, .063, .99)
    glass(y, .049, g-9, .725, .034)
    emit("Gasket", y, .81)
    y = bus()
    cue(y, .059, "LeverPress", g-.7, 1.25*s, -.215, 135, 3800)
    cue(y, .129, "LatchSnap", g, 1.14*s, -.212, 163, 6120)
    emit("Lock", y, .69)


def toggles():
    for i, (p, size, weight) in enumerate([(-.106, 1.02, 0), (-.076, .955, -.9), (-.068, 1.061, .3)]):
        y = bus()
        g, s = -16.3 + weight, .889 * size
        cue(y, 0, "PaperLift", g-18, .96, p, 571, 3600, a=.125, b=.215, attack=.01, tail=.044)
        cue(y, .001, "BoardOnSupports", g-8.5, s, p, 220, 4890)
        cue(y, .01, "Cam", g-9, s*.88, p, 340, 4870)
        cue(y, .021, "LeverPress", g-9.2, s*1.37, p, 228, 4000)
        cue(y, .047, "LatchSnap", g, s*1.19, p, 216, 7750)
        cue(y, .058, "DIN", g-.6, s*1.12, p, 320, 7760)
        cue(y, .063, "ModuleOnMat", g-4.4, s*1.68, p, 95, 1430)
        cue(y, .084, "BoardOnSupports", g-7.4, s*.84, p+.041, 270, 4950)
        cue(y, .077, "Shoe", g-3.2, 1.11*size, .13, 165, 4280)
        cue(y, .115, "DIN", g-10, .85*size, -.17, 190, 5350)
        shed(y, .064, g-10, 1.13*s, p, .66)
        emit("Toggle" + str(i), y, .82)


def clock():
    y = bus()
    for i in range(2):
        cue(y, i+.414, "BoardOnSupports", -38 if i else -41, 1.335 if i else 1.64,
            0, 589, 4420, b=.054, tail=.022)
        cue(y, i+.437, "LeverPress", -45, 1.45 if i else 1.75, 0, 771, 3160, b=.047)
    x = y[:, 0]
    emit("Clock", y + .44*np.stack([room(x, .58, .012, 2400, seed) for seed in (78, 95)], axis=1), 2, False)


def loop(name, y, length):
    # Bake only what travels back through the service wall. The actual
    # lamps and fan already have local emitters inside the workshop.
    n = round(SR * length)
    data = filt(y[:, 0], 32, 9600, 6)
    overlap = int(.48 * SR)
    a = soft(np.arange(overlap) / overlap) * np.pi / 2
    data[:overlap] = data[:overlap]*np.sin(a) + data[n:n+overlap]*np.cos(a)
    samples = data[:n:2] * 2
    assert np.max(abs(samples)) < .999
    with wave.open(str(OUT / ("Post" + name + ".wav")), "wb") as w:
        w.setparams((1, 2, SR//2, 0, "NONE", ""))
        w.writeframes(np.rint(samples*32767).astype("<i2").tobytes())


def feeds():
    g = -25.5

    def contactor(y, at, gain, k, pan):
        cue(y, at, "FrameCatch", gain, k*1.32, pan, 68, 1300, b=.31, tail=.106)
        cue(y, at+.008, "Shoe", gain-2, k*.64, pan, 143, 2150)
        cue(y, at+.045, "BoardOnSupports", gain-6, k*.68, pan, 161, 1640)

    def through_wall(y):
        y = smear(y, .911, .018, 2160, -2.9, 731)
        return y + echo(y, 59, -10, -.16, 1270)

    y = bus()
    contactor(y, .126, g, .968, .43)
    for k, (lag, shift) in enumerate([(.224, 1.11), (.38, .918)]):
        cue(y, lag, "LeverPress", g-4-k*.8, shift, .49-.28*k, 220, 2450)
        cue(y, lag+.03, "LidInTray", g-8, shift, .44-.28*k, 182, 1800)
    y = through_wall(y)
    arc = env(t, .133, .056, .295, .42) + .42*env(t, .533, .025, .585, .36)
    start = zero.copy()
    bed(start, "BenchBallast", -42, 1, 88, 884, 1.32*arc, .28, at=1.7)
    emit("LightOn", y + start[:len(y)], 1.46, False)
    steady = zero.copy()
    bed(steady, "BenchBallast", -42, 1, 88, 884, .47, at=1.7)
    bed(steady, "WorkshopPower", -41.7, 1.008, 55, 432, .58, at=3.5)
    loop("Lights", steady, 8.81)

    # Power supply only. Boris starts the terminal separately.
    y = bus()
    cue(y, .134, "Cam", g+.6, .64, .23, 181, 2400)
    cue(y, .145, "ModuleOnMat", g+1.5, 1.1, .24, 64, 1100)
    cue(y, .203, "LatchSnap", g-4, .691, .23, 260, 1930)
    y = through_wall(y)
    field = env(t, .12, .083, .28, .718)
    start = zero.copy()
    bed(start, "WorkshopPower", -41.7, 1.008, 55, 432, 1.83*field, .14, at=3.5)
    bed(start, "BenchBallast", -40.5, .828, 184, 1440, field, .25, at=2.1)
    emit("SupplyOn", y + start[:len(y)], 1.32, False)
    steady = zero.copy()
    bed(steady, "WorkshopPower", -41.7, 1.008, 55, 432, .38, at=2.8)
    loop("Supply", steady, 7.63)

    y = bus()
    contactor(y, .133, g-.65, .799, .30)
    cue(y, .288, "StepRamp", g-5, .732, .11, 97, 897)
    start = zero.copy()
    start[:len(y)] = through_wall(y)
    fan = env(t, .198, 1.74, 12, 1)
    bed(start, "Ventilation", -40.05, .39+.61*fan, 64, 818,
        fan * (1-soft((t-1.52)/.69)), .37, at=1.8)
    bed(start, "SectorDuct", -40, .78+.12*fan, 198, 1318, env(t, .28, .55, .96, 1.84), .42, at=7)
    emit("FanOn", start[:3*SR], 2.95, False)
    steady = zero.copy()
    bed(steady, "Ventilation", -40.05, 1, 64, 818, 1+.075*np.sin(t*2.4), at=1.8)
    loop("Fan", steady, 10.47)


if __name__ == "__main__":
    for clip in ("StickerLift", "PaperLift", "StepRamp"):
        S[clip] = source(clip)
    transfer("DIN", 4107, 1.08, .71)
    transfer("Shoe", 4149, .687, .887)
    transfer("Cam", 2047, .539, 1.41)
    entrance()
    cabinet()
    toggles()
    clock()
    feeds()
