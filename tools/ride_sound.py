"""Freesound の HQ MP3 を 24 kHz モノラルのゲーム用音源に変換する。"""
import subprocess
import sys
from pathlib import Path

import numpy as np


rate = 24000
source = Path(sys.argv[1])
output = Path(__file__).resolve().parents[1] / "Sounds"
output.mkdir(exist_ok=True)


def cut(sound, start, end, filters):
    data = subprocess.check_output([
        "ffmpeg", "-v", "error", "-i", str(source / f"{sound}.mp3"),
        "-af", f"atrim=start={start}:end={end},asetpts=PTS-STARTPTS,{filters}",
        "-ac", "1", "-ar", str(rate), "-f", "f32le", "-"
    ])
    return np.frombuffer(data, dtype="<f4").copy()


def normalize(x, rms):
    return x * (rms / np.sqrt(np.mean(x * x)))


def loop(x, overlap):
    n = round(rate * overlap)
    phase = np.linspace(0, np.pi / 2, n)
    x[:n] = x[-n:] * np.cos(phase) + x[:n] * np.sin(phase)
    return x[:-n]


def write(name, x):
    x = x / max(1, np.max(np.abs(x)) / .92)
    np.rint(x * 32767).astype("<i2").tofile(output / f"{name}.pcm")


def impact(name, x, release=.1):
    x[:48] *= np.linspace(0, 1, 48)
    n = round(rate * release)
    x[-n:] *= np.linspace(1, 0, n)
    write(name, .9 * np.tanh(normalize(x, .14)))


def air_jump():
    t = np.arange(round(rate * .45)) / rate

    def play(name, pitch, delay=0):
        pcm = np.fromfile(output / f"{name}.pcm", dtype="<i2") / 32768
        return np.interp((t - delay) * rate * pitch, np.arange(len(pcm)), pcm, left=0, right=0)

    def ring(hz, sweep, decay, delay=0):
        u = np.maximum(t - delay, 0)
        phase = 2 * np.pi * (hz * u + sweep * u * u / 2)
        return (1 - np.exp(-1250 * u)) * np.exp(-u / decay) * np.sin(phase)

    noise = np.random.default_rng(100).normal(size=rate + len(t) + 74)

    def blur(width):
        window = np.hanning(width)
        return np.convolve(noise, window / window.sum(), "same")[rate:rate + len(t)]

    def level(x):
        attack = x[:rate // 5]
        return x * (.052 / np.sqrt(np.mean(attack ** 2)))

    pop = (.42 * play("Grip", 1.32) + .17 * play("Jump", 1.62, .035)
           + .12 * ring(320, 1450, .062) + .057 * ring(674, 2550, .048, .012)
           + .021 * ring(1190, 420, .077))
    air = (.63 * (blur(12) - blur(74)) * (1 - np.exp(-150 * t)) * np.exp(-14 * t)
           + .20 * ring(166, -380, .055) + .1 * play("SkidStart", 1.3))
    delay = round(.021 * rate)
    mix = level(pop)
    mix[delay:] += .62 * level(air)[:-delay]
    write("AirJump", .65 * np.tanh(level(mix) / .65) * np.clip((.45 - t) * 20, 0, 1))


motor = cut(697379, 13.85, 16.25, "highpass=f=65,lowpass=f=4700")
write("Motor", normalize(loop(motor, .24), .10))

tire = cut(688733, .015, 1.53, "highpass=f=90,lowpass=f=6400,acompressor=threshold=0.012:ratio=4")
write("Tire", normalize(loop(tire, .12), .15))

scrape = cut(688733, .03, 1.48, "highpass=f=850,lowpass=f=7100,acompressor=threshold=0.002:ratio=5")
write("Scrape", normalize(loop(scrape, .13), .13))

impact("SkidStart", cut(688733, .787, .94, "highpass=f=550,lowpass=f=7400"), .095)
impact("Grip", cut(196705, .845, .975, "highpass=f=180,lowpass=f=5500"), .09)

rub = "highpass=f=200,lowpass=f=4200,atempo=0.65"
a = normalize(cut(774264, .145, .37, rub), .12)
b = normalize(cut(774265, .074, .30, rub), .12)
fade = np.linspace(0, np.pi / 2, 960)
b[:960] = a[-960:] * np.cos(fade) + b[:960] * np.sin(fade)
write("Skid", loop(np.concatenate([a[:-960], b]), .04))

impact("Jump", cut(196705, .414, .65, "highpass=f=100,bass=g=4:f=320,lowpass=f=7400"), .13)
air_jump()
impact("Landing", cut(196705, .802, 1.16, "volume=0.5,highpass=f=80,lowpass=f=6500"))
