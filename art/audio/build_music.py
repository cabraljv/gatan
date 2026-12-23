"""Compose the background music (standard library only, deterministic): a slow, warm loop of electric piano, bass and
kalimba. Nothing in it is made of noise, so it never hisses.

Usage: python art/audio/build_music.py. Writes com.camitan.content/Audio/music.wav; afterwards run
Camitan/Content/Rebuild Sound Theme in Unity.
"""
from array import array
from functools import lru_cache
from math import exp, pi, sin
from pathlib import Path
import random
import wave

RATE = 22050
BEAT = 60 / 72
BARS = 32
OUTPUT = Path(__file__).resolve().parents[2] / "Packages/com.camitan.content/Audio/music.wav"
LENGTH = int(BARS * 4 * BEAT * RATE)

# Instrument: seconds, attack, then partials as (ratio, level, decay per second). Decay grows upward: a mellow tone.
PIANO = (4.2, 0.012, ((1, 1.0, 0.95), (2, 0.24, 1.7), (3, 0.07, 2.6), (4, 0.035, 4.0)))
BASS = (2.6, 0.018, ((1, 1.0, 1.2), (2, 0.30, 2.2), (3, 0.06, 4.0)))
KALIMBA = (2.4, 0.004, ((1, 1.0, 2.2), (2, 0.10, 4.0), (5.4, 0.05, 14.0)))
VIBES = (3.6, 0.010, ((1, 1.0, 1.3), (4, 0.10, 4.5)))
THUMP = (0.35, 0.006, ((1, 1.0, 14.0),))

# Chord: bass note and voicing, as MIDI numbers
C, AM, F, G, EM, DM = ((36, (55, 59, 62, 64)), (45, (55, 59, 60, 64)), (41, (57, 60, 64, 67)), (43, (57, 60, 62, 65)),
                       (40, (55, 59, 62, 67)), (38, (53, 57, 60, 64)))
VERSE = (C, AM, F, G, EM, AM, DM, G)
BRIDGE = (F, EM, DM, C, F, EM, DM, G)
# Melodies: per bar, (beat, note)
CALM = (((0, 76), (1.5, 79), (2.5, 76)), ((0, 72), (1.5, 74), (2.5, 76)), ((0.5, 72), (1.5, 69), (3, 72)), ((0, 74),),
        ((0, 71), (1.5, 74), (2.5, 79)), ((0, 76), (2, 72)), ((0.5, 69), (1.5, 72), (2.5, 76), (3.5, 74)), ((1, 74), (2.5, 67)))
HIGH = (((0, 81), (2, 79), (3.5, 76)), ((0, 79), (2.5, 74)), ((0, 77), (1.5, 76), (2.5, 72)), ((0, 74), (1, 76)),
        ((0, 81), (1.5, 84), (2.5, 81)), ((0, 79), (1.5, 76), (3, 74)), ((0.5, 72), (1.5, 74), (2.5, 77)), ((0, 74),))
CLOSE = CALM[:4] + (((0, 79), (2, 74)), ((0, 76), (1.5, 72)), ((0.5, 69), (2, 72)), ((0, 74),))
HINT = ((), ((2.5, 76),), (), ((2, 74), (3, 79)), (), ((2.5, 72),), (), ((2, 67), (3, 74)))

left, right = [0.0] * LENGTH, [0.0] * LENGTH
human = random.Random(5)


@lru_cache(maxsize=None)
def note(instrument, midi):
    seconds, attack, partials = instrument
    freq, count = 440 * 2 ** ((midi - 69) / 12), int(seconds * RATE)
    data = [0.0] * count
    for ratio, level, decay in partials:
        step, fall, amount = 2 * pi * freq * ratio / RATE, exp(-decay / RATE), level
        for i in range(count):
            data[i] += sin(step * i) * amount
            amount *= fall
    rise, release = int(attack * RATE), int(0.25 * count)
    for i in range(rise):
        data[i] *= i / rise
    for i in range(release):
        data[count - 1 - i] *= i / release
    return data


def play(instrument, bar, beat, midi, gain, pan=0.0, late=0.0):
    """Adds a note; whatever rings past the last bar continues in the first one, so the loop has no seam."""
    # Off-beats lean back a little, and nobody plays exactly on the grid.
    swing = 0.07 if beat % 1 else 0.0
    start = int(((bar * 4 + beat + swing) * BEAT + late + human.uniform(0, 0.012)) * RATE)
    gain *= human.uniform(0.88, 1.0)
    to_left, to_right = gain * (1 - pan) / 2, gain * (1 + pan) / 2
    for i, value in enumerate(note(instrument, midi)):
        at = (start + i) % LENGTH
        left[at] += value * to_left
        right[at] += value * to_right


def compose():
    sections = ((VERSE, HINT, KALIMBA), (VERSE, CALM, KALIMBA), (BRIDGE, HIGH, VIBES), (VERSE, CLOSE, KALIMBA))
    for section, (chords, tune, lead) in enumerate(sections):
        for index, (root, voicing) in enumerate(chords):
            bar, resting = section * 8 + index, section == 3 and index == 7
            for order, midi in enumerate(voicing):
                pan = -0.35 + order * 0.2
                play(PIANO, bar, 0, midi, 0.30, pan, order * 0.022)
                if not resting:
                    play(PIANO, bar, 2.5, midi, 0.15, pan, order * 0.012)
            play(BASS, bar, 0, root, 0.55)
            if section and not resting:
                play(BASS, bar, 2.5, root + (12 if index % 2 else 7), 0.26)
                play(THUMP, bar, 0, 33, 0.40)
                play(THUMP, bar, 2, 33, 0.24)
            for beat, midi in tune[index]:
                play(lead, bar, beat, midi, 0.34 if lead is KALIMBA else 0.27, 0.22)


def room(channel, delays):
    """Soft, dark echoes instead of a hissy reverb; circular like the notes."""
    wet, smooth = [0.0] * LENGTH, 0.0
    for delay, gain in delays:
        shift = int(delay * RATE)
        for i in range(LENGTH):
            wet[i] += channel[i - shift] * gain
    for i in range(LENGTH):
        smooth += 0.30 * (wet[i] - smooth)
        wet[i] = smooth
    return wet


def main():
    compose()
    echo = BEAT * 0.75
    from_left = room(left, ((0.031, 0.16), (0.071, 0.12), (echo, 0.20), (echo * 2, 0.08)))
    from_right = room(right, ((0.037, 0.16), (0.083, 0.12), (echo * 1.01, 0.20), (echo * 2.02, 0.08)))
    # Each echo answers from the other side.
    out = [[dry + wet for dry, wet in zip(left, from_right)], [dry + wet for dry, wet in zip(right, from_left)]]
    peak = max(max(map(abs, channel)) for channel in out)
    samples = array("h", (int(value / peak * 0.8 * 32767) for pair in zip(*out) for value in pair))
    with wave.open(str(OUTPUT), "wb") as target:
        target.setnchannels(2)
        target.setsampwidth(2)
        target.setframerate(RATE)
        target.writeframes(samples.tobytes())
    rms = (sum(value * value for value in samples) / len(samples)) ** 0.5 / 32768
    print(f"music {LENGTH / RATE:.1f} s  rms {rms:.3f}")


main()
