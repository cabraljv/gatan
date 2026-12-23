"""Synthesize every sound effect of the game (standard library only, deterministic).

Usage: python art/audio/build_sounds.py [name ...]. Files go to com.camitan.content/Audio; numbered files are
interchangeable variants. Afterwards run Camitan/Content/Rebuild Sound Theme in Unity.
"""
from array import array
from math import exp, pi, sin
from pathlib import Path
import random
import sys
import wave

RATE = 44100
OUTPUT = Path(__file__).resolve().parents[2] / "Packages/com.camitan.content/Audio"


class Track:
    def __init__(self, seconds, seed=1):
        self.data = [0.0] * int(seconds * RATE)
        self.random = random.Random(seed)

    def tone(self, start, freq, length, gain=1.0, decay=5.0, partials=((1, 1.0),), slide=1.0, attack=0.004):
        """Decaying partials; `slide` multiplies the pitch over the note."""
        first, count = int(start * RATE), int(length * RATE)
        for ratio, level in partials:
            phase = 0.0
            for i in range(min(count, len(self.data) - first)):
                t = i / count
                phase += 2 * pi * freq * ratio * slide ** t / RATE
                fade = min(1.0, i / (attack * RATE)) * exp(-decay * ratio ** 0.5 * t) * min(1.0, (1 - t) * 12)
                self.data[first + i] += sin(phase) * level * gain * fade
        return self

    def noise(self, start, length, gain=1.0, decay=6.0, low=0.2, high=0.0, attack=0.001, shape=None):
        """Filtered noise; `low` is the low-pass and `high` the high-pass coefficient (0..1)."""
        first, count, smooth, floor = int(start * RATE), int(length * RATE), 0.0, 0.0
        for i in range(min(count, len(self.data) - first)):
            t = i / count
            cut = low if shape is None else low * shape(t)
            smooth += cut * (self.random.uniform(-1, 1) - smooth)
            floor += high * (smooth - floor)
            level = shape(t) if shape else exp(-decay * t)
            self.data[first + i] += (smooth - floor) * gain * level * min(1.0, i / (attack * RATE)) * min(1.0, (1 - t) * 20)
        return self

    def echo(self, delay, gain, repeats=2):
        step = int(delay * RATE)
        for _ in range(repeats):
            for i in range(len(self.data) - 1, step - 1, -1):
                self.data[i] += self.data[i - step] * gain
        return self


MARIMBA = ((1, 1.0), (3.93, 0.28), (9.2, 0.07))
BELL = ((1, 0.8), (2.0, 0.45), (2.76, 0.3), (5.4, 0.14))
COIN = ((1, 0.6), (1.48, 0.5), (2.63, 0.4), (3.9, 0.2))
PLUCK = ((1, 1.0), (2, 0.4), (3, 0.18), (4, 0.08))
C4, D4, E4, G4, A4, C5, D5, E5, G5, A5, C6, E6, G6 = 261.6, 293.7, 329.6, 392.0, 440.0, 523.3, 587.3, 659.3, 784.0, 880.0, 1046.5, 1318.5, 1568.0


def melody(track, notes, gap, length, partials, gain=0.6, decay=6.0):
    for index, note in enumerate(notes):
        track.tone(index * gap, note, length, gain, decay, partials)
    return track


def knock(seed, body, seconds=0.22):
    pitch = 1 + (seed - 2) * 0.09
    return (Track(seconds, seed).noise(0, 0.02, 1.4, 5, 0.6, 0.1).tone(0, body * pitch, 0.16, 0.9, 7)
            .tone(0, body * 2.31 * pitch, 0.09, 0.5, 7).tone(0, body * 3.62 * pitch, 0.05, 0.3, 7))


def dice():
    track, when, gap = Track(2.1, 7), 0.0, 0.05
    while when < 1.7:
        level = 0.9 * exp(-when * 0.7)
        pitch = track.random.uniform(1500, 2600)
        track.noise(when, 0.012, level * 1.5, 5, 0.7, 0.2).tone(when, pitch, 0.035, level * 0.5, 6).tone(when, pitch * 0.42, 0.05, level * 0.5, 6)
        gap *= 1.13
        when += gap * track.random.uniform(0.6, 1.3)
    return track


def waves():
    seconds, overlap = 14, 2
    track = Track(seconds + overlap, 11)
    swell = lambda period, offset: (lambda t: 0.35 + 0.65 * (0.5 + 0.5 * sin(2 * pi * (t * (seconds + overlap) / period + offset))) ** 2)
    track.noise(0, seconds + overlap, 1.0, 0, 0.05, 0.002, 0.5, swell(7.0, 0.0)).noise(0, seconds + overlap, 0.5, 0, 0.16, 0.02, 0.5, swell(4.6667, 0.3))
    # Cross-fade the tail into the head so the loop has no seam.
    fade, body = overlap * RATE, seconds * RATE
    for i in range(fade):
        mix = i / fade
        track.data[i] = track.data[i] * mix + track.data[body + i] * (1 - mix)
    del track.data[body:]
    return track


SOUNDS = {
    "click": (0.45, lambda: Track(0.09).tone(0, 720, 0.07, 1, 6, slide=0.6).noise(0, 0.008, 0.4, 5, 0.5)),
    "open": (0.45, lambda: Track(0.2).tone(0, 300, 0.13, 1, 3, slide=2.4).tone(0.05, 620, 0.12, 0.4, 5, slide=1.5)),
    "whoosh": (0.4, lambda: Track(0.75, 3).noise(0, 0.72, 1, 0, 0.22, 0.03, 0.05, lambda t: sin(pi * t) ** 2)),
    **{f"strike_{i}": (0.7, lambda i=i: knock(i, 430)) for i in (1, 2, 3)},
    **{f"plank_{i}": (0.6, lambda i=i: knock(i, 250, 0.26)) for i in (1, 2, 3)},
    "village_done": (0.7, lambda: melody(Track(1.3), (C5, E5, G5, C6), 0.09, 0.8, MARIMBA).echo(0.14, 0.22)),
    "town_done": (0.75, lambda: melody(melody(Track(2.0), (C5, E5, G5, C6, E6, G6), 0.085, 1.0, MARIMBA), (0.01, 0.01, 0.01, C5, G5, C6), 0.12, 1.3, BELL, 0.3, 4).echo(0.16, 0.25)),
    "road_done": (0.6, lambda: melody(Track(0.8), (G5, C6), 0.1, 0.6, MARIMBA).echo(0.12, 0.2)),
    "dice": (0.7, dice),
    "gain": (0.5, lambda: Track(0.5).tone(0, E6, 0.42, 0.7, 7, PLUCK).tone(0.03, E6 * 1.5, 0.3, 0.25, 8, PLUCK)),
    "trade": (0.55, lambda: Track(0.8).tone(0, 2100, 0.4, 0.7, 7, COIN).tone(0.11, 2550, 0.6, 0.8, 7, COIN)),
    "card": (0.55, lambda: Track(0.32, 5).noise(0, 0.12, 1, 4, 0.45, 0.12, 0.02).noise(0.11, 0.16, 1.2, 7, 0.6, 0.2, 0.004)),
    "bandit": (0.65, lambda: melody(Track(1.4), (146.8, 174.6, 207.7, 196.0), 0.17, 0.5, PLUCK, 0.8, 6).echo(0.17, 0.2)),
    "steal": (0.6, lambda: Track(0.6).tone(0, G5, 0.3, 0.6, 3, PLUCK, 0.5).tone(0.24, C5, 0.32, 0.6, 5, PLUCK, 0.6)),
    "turn": (0.6, lambda: melody(Track(1.3), (G5, C6), 0.15, 1.0, BELL, 0.6, 5)),
    "win": (0.8, lambda: melody(melody(Track(3.0), (C5, C5, C5, G5, E5, G5, C6), 0.15, 0.9, MARIMBA), (C4, C4, C4, G4, E4, G4, C5), 0.15, 1.2, BELL, 0.35, 4).tone(1.05, E6, 1.6, 0.35, 4, BELL).echo(0.18, 0.25)),
    "lose": (0.6, lambda: melody(Track(1.8), (E5, D5, C5, G4), 0.2, 0.9, MARIMBA, 0.6, 5).echo(0.2, 0.2)),
    "waves": (0.5, waves),
}


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for name, (level, build) in SOUNDS.items():
        if sys.argv[1:] and name not in sys.argv[1:]:
            continue
        data = build().data
        peak = max(max(data), -min(data))
        samples = array("h", (int(value / peak * level * 32767) for value in data))
        with wave.open(str(OUTPUT / (name + ".wav")), "wb") as target:
            target.setnchannels(1)
            target.setsampwidth(2)
            target.setframerate(RATE)
            target.writeframes(samples.tobytes())
        rms = (sum(value * value for value in samples) / len(samples)) ** 0.5 / 32768
        print(f"{name:14} {len(data) / RATE:5.2f} s  peak {level:.2f}  rms {rms:.3f}")


main()
