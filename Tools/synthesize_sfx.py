"""Render the synthesized game cues: python Tools/synthesize_sfx.py <output folder>

Nine of the twelve are used. Hire, Catch and Block come from Tools/build_freesound_audio.py,
so they are only written when --all is given. Needs Python 3.11 and NumPy.

All delays are in seconds, oscillator frequencies in Hz. No input audio is read.
"""
from pathlib import Path
import sys
import wave

import numpy as np


RATE = 44100
RECORDED = {"Hire", "Catch", "Block"}
TAU = 2 * np.pi
PEAK = 10 ** (-2 / 20)


def times(sec):
    return np.arange(round(sec * RATE), dtype=float) / RATE


def put(dst, start, src, gain=1.0):
    i = round(start * RATE)
    n = min(len(dst) - i, len(src))
    if n > 0:
        dst[i:i + n] += gain * src[:n]


def ramp(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def unit(x):
    return x / max(1e-12, np.sqrt(np.mean(x * x)))


def pulse(t, attack, decay):
    e = -np.expm1(-t / attack) * np.exp(-t / decay)
    return e / e.max()


def band(rng, t, center, width):
    """Gaussian-shaped noise. Pad each burst to avoid any periodic seam."""
    n = 1 << (len(t) + 255).bit_length()
    f = np.fft.rfftfreq(n, 1 / RATE)
    shape = np.exp(-.5 * ((f - center) / width) ** 2)
    x = np.fft.irfft(np.fft.rfft(rng.normal(size=n)) * shape, n)
    return unit(x[128:128 + len(t)])


def stream(rng, t, center, width):
    # Move the noise band continuously, with independent amplitude and phase.
    phi = (TAU / RATE) * np.cumsum(center)
    return (band(rng, t, 0, width) * np.cos(phi)
            + band(rng, t, 0, width) * np.sin(phi))


def rustle(rng, dst, start, amp, freq, width, decay, attack=.00055):
    t = times(min(decay * 7 + attack * 3, len(dst) / RATE - start))
    if len(t):
        put(dst, start, band(rng, t, freq, width) * pulse(t, attack, decay)
            * ramp((t[-1] - t) / .004), amp)


# Relative frequency, excitation and decay time of each vibrating mode.
WOOD = ((1, 1, 1), (1.94, .38, .73), (3.16, .29, .46),
        (4.79, .13, .31), (6.53, .07, .24))
SKIN = ((1, 1, 1), (1.59, .64, .78), (2.14, .40, .49),
        (2.65, .24, .51), (3.52, .22, .34), (4.87, .15, .23))
SHELL = ((1, 1, 1), (1.46, .56, .74), (2.37, .43, .68),
         (3.8, .36, .48), (4.33, .19, .33), (5.62, .16, .25))


def knock(rng, dst, start, amp, hz, decay, modes, bend=.12, sweep=.01, attack=.0007):
    t = times(min(decay * 7, len(dst) / RATE - start))
    if not len(t):
        return
    # Integrate an exponential pitch bend caused by changing tension.
    phase = TAU * hz * (t - bend * sweep * np.expm1(-t / sweep))
    y = np.zeros_like(t)
    for ratio, gain, sustain in modes:
        y += gain * np.exp(-t / (sustain * decay)) * np.sin(
            phase * ratio * rng.uniform(.995, 1.005) + rng.uniform(-.75, .75))
    put(dst, start, amp * y * -np.expm1(-t / attack) * ramp((t[-1] - t) / .005))


def room(x, amount, scale=1.0):
    """A few quiet reflections of the rendered event, with less treble."""
    dry = np.convolve(x, np.hanning(19) / 9, mode="same")
    for delay, gain in ((.017, .62), (.031, -.48), (.046, .42), (.061, .29),
                        (.084, -.24), (.108, .20), (.131, .14), (.163, -.10)):
        put(x, delay * scale, dry, gain * amount)


def button(rng):
    x = np.zeros_like(times(.116))
    # A wood key meeting its rubber stop, with a small secondary click.
    knock(rng, x, 0, .71, 721, .014, WOOD, .19, .004)
    rustle(rng, x, 0, .31, 1910, 875, .006)
    knock(rng, x, .0084, .57, 507, .016, SHELL, .1)
    rustle(rng, x, .009, .17, 1160, 510, .009)
    knock(rng, x, .0024, .23, 1065, .008, WOOD, -.095, .003)
    return x


def denied(rng):
    x = np.zeros_like(times(.382))
    # Two muffled, falling taps. A little felt friction bridges the gap.
    for at, base, level in ((0, 421, .94), (.135, 316, .83)):
        knock(rng, x, at, level, base, .040, WOOD, .22, .019, .0024)
        knock(rng, x, at + .005, .31 * level, base * .67, .03, SKIN)
        rustle(rng, x, at, .22 * level, 958, 520, .022, .002)
    rustle(rng, x, .052, .047, 672, 295, .065, .037)
    room(x, .085, .61)
    return x


def supply(rng):
    x = np.zeros_like(times(.188))
    # The aperture opens quickly. The air column and rubber rim spring up.
    knock(rng, x, 0, .86, 570, .032, WOOD, -.54, .019, .0016)
    knock(rng, x, .002, .33, 332, .021, SKIN, .22, .012)
    rustle(rng, x, 0, .23, 1270, 690, .012)
    rustle(rng, x, .013, .12, 865, 325, .024, .004)
    return x


def throw(rng):
    t = times(.212)
    # Doppler-like pass. Two sizes of eddy move over the rotating seam.
    u = (t - .079) / np.where(t < .079, .041, .050)
    air = np.exp(-u * u)
    center = np.interp(t, [0, .047, .072, .12, .19, .231],
                       [610, 1330, 1520, 951, 476, 362])
    flutter = 1 + .105 * np.sin(TAU * (39 * t - 42 * t * t))
    x = air * flutter * (.49 * stream(rng, t, center, 288)
                         + .38 * stream(rng, t, center * .61, 152)
                         + .19 * stream(rng, t, center * 1.58, 562)
                         + .38 * stream(rng, t, center * 1.16, 86))
    rustle(rng, x, 0, .16, 920, 484, .012, .001)
    rustle(rng, x, .012, .081, 1900, 580, .016)
    return x


def catch(rng):
    x = np.zeros_like(times(.203))
    # Ball in palm, closing fingers, then the glove creases.
    knock(rng, x, 0, .72, 294, .031, SKIN, .52, .006)
    rustle(rng, x, 0, .52, 1610, 645, .012)
    rustle(rng, x, .0018, .32, 2400, 745, .0065)
    for at, a, pitch in ((.0078, .45, 1051), (.0123, .49, 743), (.018, .27, 660)):
        rustle(rng, x, at, a, pitch * 1.72, 651, .008)
        knock(rng, x, at, a * .53, pitch, .009, SHELL, .14, .003)
    rustle(rng, x, .021, .21, 875, 367, .029, .003)
    rustle(rng, x, .043, .072, 1750, 680, .019)
    knock(rng, x, .016, .36, 561, .016, SKIN, .32, .006)
    rustle(rng, x, .024, .20, 2050, 750, .011)
    return x


def fail(rng):
    x = np.zeros_like(times(.676))
    # An oval ball loses both height and pitch on the grass.
    for i, (at, hz, a) in enumerate(((0, 372, .9), (.232, 290, .71),
                                      (.392, 247, .52), (.491, 222, .35))):
        knock(rng, x, at, a, hz, .053 - .005 * i, SKIN, .46, .021)
        knock(rng, x, at + .007, a * .22, hz * 1.89, .024, WOOD, -.13)
        rustle(rng, x, at, a * .31, 1140, 535, .019)
        rustle(rng, x, at + .016, a * .093, 2040, 865, .03, .008)
    rustle(rng, x, .451, .075, 875, 365, .057, .04)
    rustle(rng, x, .515, .090, 1560, 517, .032, .009)
    rustle(rng, x, .546, .056, 1250, 694, .022, .007)
    return x


def block(rng):
    x = np.zeros_like(times(.288))
    # Chest pad compression, a second shell and two loose buckles.
    knock(rng, x, 0, .72, 201, .041, SKIN, .54, .012, .0012)
    knock(rng, x, .006, .67, 355, .036, SHELL, .17)
    rustle(rng, x, 0, .39, 613, 322, .036, .0014)
    rustle(rng, x, .003, .28, 1380, 507, .014)
    for at, amp in ((.027, .36), (.051, .175)):
        knock(rng, x, at, amp, 517, .016, SHELL)
        rustle(rng, x, at, amp * .62, 1130, 410, .009)
    rustle(rng, x, .041, .118, 740, 340, .044, .008)
    rustle(rng, x, .017, .129, 1140, 360, .024, .003)
    return x


# All scored notes use the natural keys (octave number at the end).
def pitch(note):
    semitones = (int(note[1]) - 4) * 12 + dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)[note[0]]
    return 440 * 2 ** ((semitones - 9) / 12)


# The bell's paired modes beat gently. The wooden bars lose their high
# partials quickly, and the plucked strings have a small stiffness term.
BELL = ((1, 1, 1), (1.0043, .34, .71), (2.002, .37, .67), (2.68, .19, .25),
        (3.029, .24, .32), (4.15, .16, .19), (5.47, .1, .12))
BAR = ((1, 1, 1), (2, .32, .51), (3.01, .13, .32), (3.985, .32, .27),
       (5.31, .075, .15), (7.84, .10, .17))
STRING = tuple((k * (1 + .00012 * (k * k - 1)),
                np.sin(.81 * k) / k ** 1.14, k ** -.56) for k in range(1, 12))


def strike(rng, dst, at, note, amp, decay, modes=BAR):
    f = pitch(note)
    t = times(min(decay * 7, len(dst) / RATE - at))
    y = np.zeros_like(t)
    coins = modes is BELL
    attack = .0011 if coins else .0022
    phase = TAU * f * (t - .00010 * np.expm1(-t / .007))
    for r, g, d in modes:
        if f * r < 10400:
            y += g * np.sin(r * phase + rng.uniform(-.8, .8)) * np.exp(-t / (decay * d))
    put(dst, at, y * -np.expm1(-t / attack) * ramp((t[-1] - t) / .016), amp)
    rustle(rng, dst, at, amp * (.21 if coins else .14),
           2560 if coins else 1440, 825, .008 if coins else .012)
    if modes is BAR:
        knock(rng, dst, at, .24 * amp, min(815, f * 1.38), .012, WOOD)


def horn(rng, dst, at, note, amp, length):
    """Breath, lip attack, a little vibrato, and a brighter open bell at forte."""
    t = times(length)
    f = pitch(note) * rng.uniform(.998, 1.002)
    breath = -np.expm1(-t / .013) * ramp((t[-1] - t) / min(.16, length * .42))
    breath *= (.80 + .20 * np.exp(-((t - .045) / .047) ** 2))
    vibrato = np.sin(TAU * rng.uniform(4.7, 5.7) * t + rng.uniform(0, TAU))
    speed = 1 - .036 * np.exp(-t / .011) + .004 * ramp(t / .18) * vibrato
    phase = TAU * f / RATE * np.cumsum(speed) + rng.uniform(0, TAU)
    y = np.zeros_like(t)
    for i, gain in enumerate((.89, .53, .34, .195, .165, .103, .06, .045, .027), 1):
        y += gain * breath ** (1 + .24 * i) * np.sin(i * phase + .14 * i * i)
    y += .043 * band(rng, t, 1280, 600) * breath
    put(dst, at, y, amp)


def hire(rng):
    x = np.zeros_like(times(.875))
    # Two coins strike each other, land in a pouch, then a happy strum.
    for at, note, amp, decay in ((0, "G5", .66, .068), (.027, "E6", .44, .053),
                                 (.092, "C6", .56, .082), (.111, "G5", .25, .065)):
        strike(rng, x, at, note, amp, decay, BELL)
    knock(rng, x, .158, .56, 312, .035, SKIN)
    rustle(rng, x, .134, .16, 1070, 545, .031, .006)
    for i, note in enumerate(("G4", "C5", "E5", "G5")):
        strike(rng, x, .217 + i * .019, note, .59, .102, STRING)
    strike(rng, x, .287, "C6", .38, .107, BELL)
    room(x, .17)
    return x


def upgrade(rng):
    t = times(.958)
    x = .112 * stream(rng, t, 395 + 1360 * ramp(t / .48), 280)
    x *= ramp(t / .34) * ramp((.58 - t) / .18)
    for at, note, a in ((0, "C4", 1), (.105, "E4", .82), (.194, "G4", .83),
                        (.267, "C5", .76), (.327, "E5", .68)):
        strike(rng, x, at, note, a, .066)
        strike(rng, x, at + .005, note, .32 * a, .092, STRING)
    for i, note in enumerate(("C5", "E5", "G5")):
        strike(rng, x, .402 + .012 * i, note, .58, .106, BELL)
    strike(rng, x, .415, "C4", .70, .093, STRING)
    strike(rng, x, .508, "C6", .30, .072, BELL)
    room(x, .15)
    return x


def drum(rng, x, at, a, snare=False):
    if snare:
        knock(rng, x, at, a * .62, 345, .033, SKIN, .24)
        rustle(rng, x, at, a * .34, 1630, 843, .032)
        rustle(rng, x, at + .006, a * .22, 2590, 1230, .046)
    else:
        knock(rng, x, at, a, 174, .056, SKIN, .75, .014)
        rustle(rng, x, at, a * .29, 800, 360, .022)


def promote(rng):
    x = np.zeros_like(times(1.715))
    # Pickup, two staccato steps, dominant, then the whole little brass section.
    for at, length, notes in ((0, .137, ("G4",)), (.161, .120, ("C5", "E4")),
                              (.303, .225, ("E5", "G4")), (.583, .176, ("D5", "G4")),
                              (.79, .627, ("G5", "E5", "C5", "C4"))):
        drum(rng, x, at, .80 if at in (0, .79) else .46)
        for i, note in enumerate(notes):
            horn(rng, x, at + i * .004, note, (.57, .38, .34, .41)[i], length)
        strike(rng, x, at, notes[0], .38, .082)
    for i, at in enumerate((.509, .573, .635, .694, .741)):
        drum(rng, x, at, .19 + i * .066, True)
    rustle(rng, x, .795, .16, 3380, 1760, .185, .006)
    strike(rng, x, .812, "C6", .33, .151, BELL)
    strike(rng, x, 1.013, "G5", .27, .119, BELL)
    room(x, .235, 1.25)
    return x


def shout(rng, sec, whoop=False):
    """A single cheer. Move the mouth from 'ah' toward 'oo'."""
    t = times(sec)
    u = t / sec
    f0 = rng.uniform(171, 331)
    high = rng.uniform(.16, .49)
    if whoop:
        f0 = rng.uniform(268, 302)
        pitch_arc = .81 * np.sin(np.pi * u ** .72)
    else:
        pitch_arc = high * np.sin(np.pi * u ** rng.uniform(.55, 1.12))
    vibrato = np.sin(TAU * rng.uniform(4, 7) * t + rng.uniform(0, TAU))
    wobble = np.interp(u, np.linspace(0, 1, 15), rng.normal(0, .017, 15))
    freq = f0 * (1 + pitch_arc + .024 * vibrato + wobble + rng.uniform(-.19, .06) * u)
    ph = TAU / RATE * np.cumsum(freq) + rng.uniform(0, TAU)
    size = rng.uniform(.89, 1.19)
    opening = ramp((u - .13) / .57) * rng.uniform(.25, 1.0)
    if whoop:
        opening = .58 + .38 * ramp(u / .48)
    a = size * (755 - 335 * opening)
    b = size * (1260 - 390 * opening)
    y = np.zeros_like(t)
    for k in range(1, min(15, int(3100 / f0) + 1)):
        f = freq * k
        weight = (.10 + np.exp(-.5 * ((f - a) / 134) ** 2)
                  + .64 * np.exp(-.5 * ((f - b) / 175) ** 2)
                  + .25 * np.exp(-.5 * ((f - size * 2340) / 255) ** 2))
        y += np.sin(k * ph + .13 * k * k) * (weight / k ** .65)
    y += .094 * band(rng, t, 1210, 685)
    return unit(y) * ramp(u / .17) * ramp((1 - u) / .38) * (1 + .10 * vibrato)


def stands(rng, sec, big=False):
    t = times(sec)
    u = t / sec
    y = np.zeros_like(t)
    n = 76 if big else 32
    for i in range(n):
        late = big and i >= 42
        start = rng.uniform(.29, .72) if late else rng.uniform(0, .24)
        length = rng.uniform(.19, .47) if big else rng.uniform(.28, .71)
        put(y, sec * start, shout(rng, sec * min(length, 1 - start)), rng.uniform(.5, 1))
    # Distant spectators create a continuous breath behind the nearer voices.
    bed = (.56 * band(rng, t, 684, 258) + .53 * band(rng, t, 1280, 417)
           + .35 * band(rng, t, 2180, 631))
    # The nearest row answers together, slightly out of step.
    front = np.zeros_like(t)
    groups = [(.18, .57), (1.70, .68), (2.48, .75)] if big else [(.143, .347)]
    for at, length in groups:
        for _ in range(5):
            put(front, at + rng.uniform(0, .062),
                shout(rng, length * rng.uniform(.87, 1.10), whoop=True),
                rng.uniform(.13, .23))
    shape = np.interp(u, [0, .10, .21, .34, .59, .76, .91, 1],
                      [0, 1, .92, .54, 1.12, .83, .34, 0] if big
                      else [0, 1, 1, .91, .60, .38, .17, 0])
    y = (.71 * unit(y) + .77 * bed + front) * shape
    # Irregular clusters of palms with two to four finger strikes each.
    hands = np.zeros_like(t)
    for _ in range(115 if big else 17):
        at = sec * rng.uniform(.075, .95)
        level = rng.uniform(.13, .51)
        for k in range(rng.integers(2, 5)):
            rustle(rng, hands, at + .0038 * k, level, rng.uniform(950, 2370),
                   rng.uniform(390, 820), rng.uniform(.007, .019))
    y += hands * (1.26 if big else .89) * ramp((1 - u) / .32)
    room(y, .34, 1.4)
    return unit(y) * ramp((1 - u) / .085)


def td(rng):
    x = np.zeros_like(times(1.205))
    # Quick musical accent. The diffuse crowd takes over the tail, so a
    # differently pitched follow-up score will have little sustained harmony.
    drum(rng, x, 0, .83)
    strike(rng, x, .001, "G4", .82, .068)
    strike(rng, x, .038, "C5", .83, .086)
    strike(rng, x, .059, "E5", .65, .079)
    strike(rng, x, .077, "G5", .46, .075, BELL)
    strike(rng, x, .086, "C4", .82, .077, STRING)
    strike(rng, x, .124, "C6", .215, .050, BELL)
    room(x, .13)
    put(x, .034, stands(rng, 1.166), .187)
    return x


def champion(rng):
    x = np.zeros_like(times(4.32))
    # Two waves of cheering around a C - F - G - C cadence.
    for at, length, chord in ((0, .43, ("C4", "G4", "E5")),
                              (.485, .30, ("F4", "A4", "C5")),
                              (.823, .31, ("G4", "B4", "D5")),
                              (1.206, .94, ("C4", "C5", "E5", "G5"))):
        drum(rng, x, at, .95)
        for i, note in enumerate(chord):
            horn(rng, x, at + .008 * i, note, .43, length)
            strike(rng, x, at + .015 * i, note, .44, .135, STRING)
    for at, a in ((.287, .55), (.355, .40), (.684, .53), (.991, .42),
                  (1.043, .47), (1.095, .56), (1.147, .64), (1.204, .83)):
        drum(rng, x, at, a, True)
    for at, a in ((.008, .17), (1.211, .21)):
        rustle(rng, x, at, a, 3780, 1840, .28, .004)
    for i, note in enumerate(("C5", "E5", "G5", "C6", "G5", "E5", "G5", "C6")):
        strike(rng, x, 1.23 + .112 * i, note, .52 - .026 * i, .173, BELL)
    for at, note in ((2.50, "C5"), (2.658, "G5"), (2.83, "C6")):
        strike(rng, x, at, note, .39, .224, BELL)
    room(x, .27, 1.62)
    put(x, .017, stands(rng, 4.297, True), .42)
    return x


# Independent seeds keep one cue reproducible even when another is revised.
# The last two parameters set soft saturation and the treble corner.
# Matches the loudness of the recordings these replaced, so the mix with Hire, Catch and Block holds.
LEVEL = {"Button": 1.07, "Denied": 1.6, "Upgrade": 1.4, "Supply": 1.5, "Throw": .78,
         "Fail": 1.2, "TD": 1.33, "Promote": 1.09, "Champion": 1.2}
CUES = {
    "Button":   (button,   1701, .86, 3720),
    "Denied":   (denied,   1702, .81, 3570),
    "Hire":     (hire,     1703, .93, 5110),
    "Upgrade":  (upgrade,  1704, .81, 4780),
    "Supply":   (supply,   1705, .70, 2980),
    "Throw":    (throw,    1706, .65, 2930),
    "Catch":    (catch,    1707, 1.29, 3170),
    "Fail":     (fail,     1708, 1.14, 3710),
    "Block":    (block,    1709, 1.37, 2870),
    "TD":       (td,       1710, .80, 2770),
    "Promote":  (promote,  1711, .89, 4730),
    "Champion": (champion, 1712, .98, 4960),
}


def limit(x):
    """Soft knee above 70% of the peak; everything below it is untouched."""
    knee, size = .7 * PEAK, np.abs(x)
    over = size > knee
    x = x.copy()
    x[over] = np.sign(x[over]) * (knee + (PEAK - knee) * np.tanh((size[over] - knee) / (PEAK - knee)))
    return x


def finish(x, drive, corner, level=1.0):
    x = np.tanh(x * (drive / np.abs(x).max()))
    # Broad, smooth zero-phase rolloffs, with padding at both ends.
    n = 1 << (len(x) + 2048).bit_length()
    f = np.fft.rfftfreq(n, 1 / RATE)
    hp = f ** 4 / (f ** 4 + 125 ** 4)
    lp = 1 / np.sqrt(1 + (f / corner) ** 8)
    x = np.fft.irfft(np.fft.rfft(x, n) * hp * lp, n)[:len(x)]
    x *= PEAK * level / np.max(np.abs(x))
    if level > 1:
        x = limit(x)
    t = np.arange(len(x)) / RATE
    window = ramp(t / .00072) * ramp((t[-1] - t) / min(.036, t[-1] * .10))
    x = window * (x - (x * window).sum() / window.sum())
    x *= 32768 * min(1, PEAK / np.max(np.abs(x)))
    pcm = np.rint(x).astype(np.int64)
    # Constrained rounding: distribute any residual to the least costly
    # interior samples so even the integer PCM has exactly zero mean.
    error = int(pcm.sum())
    if error:
        eligible = np.flatnonzero((window == 1) & (np.abs(pcm) > 3)
                                  & (np.abs(pcm) < 26026))
        cost = np.sign(error) * (x[eligible] - pcm[eligible])
        order = np.argsort(cost, kind="stable")[:abs(error)]
        pcm[eligible[order]] -= np.sign(error)
    assert pcm.sum() == 0 and pcm[0] == pcm[-1] == 0
    assert np.max(np.abs(pcm)) <= .82 * 32768
    return pcm.astype("<i2")


def main():
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    for name, (generate, seed, drive, corner) in CUES.items():
        if name in RECORDED and "--all" not in sys.argv:
            continue
        samples = finish(generate(np.random.default_rng(seed)), drive, corner, LEVEL.get(name, 1))
        with wave.open(str(out / (name + ".wav")), "wb") as wav:
            wav.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
            wav.writeframes(samples.tobytes())
        print(f"{name:10s} {len(samples) / RATE:.3f} s")


if __name__ == "__main__":
    main()
