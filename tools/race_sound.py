from pathlib import Path

import numpy as np


rate = 24000
output = Path(__file__).resolve().parents[1] / "Sounds"
output.mkdir(exist_ok=True)


def write(name, notes):
    mix = np.zeros(round(rate * max(start + length for start, length, _ in notes)))
    for start, length, hz in notes:
        i = round(rate * start)
        samples = mix[i:round(rate * (start + length))]
        t = np.arange(len(samples)) / rate
        phase = 2 * np.pi * hz * t
        tone = np.sin(phase) + .24 * np.sin(2 * phase) + .12 * np.sin(3 * phase)
        attack = np.minimum(t / .004, 1)
        release = np.minimum((length - t) / .035, 1)
        samples += tone * attack * release * (.25 + .75 * np.exp(-3 * t / length))
    mix *= .44 / np.max(np.abs(mix))
    np.rint(mix * 32767).astype("<i2").tofile(output / f"{name}.pcm")


write("Countdown", [(0, .16, 523.25)])
write("RaceStart", [(0, .54, 1046.50)])
write("Checkpoint", [(0, .16, 783.99), (.085, .26, 1174.66)])
write("Goal", [
    (0, .21, 523.25), (.11, .21, 659.26), (.22, .21, 783.99),
    (.36, .34, 1046.50), (.64, .22, 783.99),
    (.81, .86, 659.26), (.81, .86, 783.99), (.81, .86, 1046.50),
])
