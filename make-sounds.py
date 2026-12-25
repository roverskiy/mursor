"""Готовит звуки кота в src/sounds. Мурчание, шипение, приветствие и крик в полёте — записи CC0 с BigSoundBank (№ 0436, 1884, 1895 и 1481), остальное синтезируется здесь.
Запуск: python make-sounds.py [мурчание.wav шипение.wav приветствие.wav крик.wav]   (нужны numpy, а для записей ещё ffmpeg)
Свои записи можно положить в src/sounds-own: группа с тем же именем (hello1.wav, fly1.wav…) заменит здешнюю."""
import subprocess, sys, wave, os
import numpy as np
OUT = os.environ.get('OUT') or os.path.join(os.path.dirname(os.path.abspath(__file__)), 'src', 'sounds')
rng = np.random.default_rng(7)

def save(name, x, rate, peak):
    x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate); w.writeframes((x * 32767).astype('<i2').tobytes())
    print(name, round(len(x) / rate, 2), 'c')

def band(x, rate, gain):
    f = np.fft.rfft(x); return np.fft.irfft(f * gain(np.fft.rfftfreq(len(x), 1 / rate)), len(x))

def purr(path):
    r = 24000
    x = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-ac', '1', '-ar', str(r), '-f', 'f32le', '-'], capture_output=True, check=True).stdout, 'f4').astype(float)
    # Ноутбучные динамики не играют ниже 200 Гц: поднимаем то, что они слышат.
    x = band(x, r, lambda f: (f > 35) * (1 + 2.2 / (1 + np.exp(-(f - 260) / 50))))
    n = int(0.7 * r); k = np.linspace(0, 1, n)
    body = x[n // 4:-n // 4].copy()
    loop = body[:-n].copy(); loop[:n] = body[:n] * np.sqrt(k) + body[-n:] * np.sqrt(1 - k)   # конец перетекает в начало
    save('purr', np.tanh(loop / np.abs(loop).max() * 1.8), r, 0.8)

def live(name, path, peak):
    r = 44100
    x = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-ac', '1', '-ar', str(r), '-f', 'f32le', '-'], capture_output=True, check=True).stdout, 'f4').astype(float)
    loud = np.flatnonzero(np.abs(x) > .02 * np.abs(x).max()); x = x[max(0, loud[0] - 200):loud[-1] + 400]
    n = len(x); t = np.arange(n) / r; save(name, x * np.minimum(1, t * 250) * np.minimum(1, (n / r - t) * 20), r, peak)

def voice(sec, pitch, formants, loud, trill=0):
    r = 44100; n = int(sec * r); u = np.linspace(0, 1, n)
    curve = lambda pts: np.interp(u, *zip(*pts))
    smooth = lambda y: np.convolve(np.pad(y, 600, 'edge'), np.hanning(1201) / np.hanning(1201).sum(), 'valid')
    f0 = smooth(curve(pitch)) * (1 + 0.006 * np.sin(2 * np.pi * 6 * u * sec) + 0.004 * smooth(rng.normal(size=n)) * 20)
    ph = 2 * np.pi * np.cumsum(f0) / r
    F = [smooth(curve([(t, v[i]) for t, v in formants])) for i in range(3)]
    out = np.zeros(n)
    for h in range(1, 26):
        f = h * f0
        a = sum(g / (1 + ((f - c) / (b)) ** 2) for c, b, g in zip(F, (170, 260, 420), (1, .75, .35))) / h ** .55
        out += np.where(f < 14000, a, 0) * np.sin(ph * h + h * h * .3)
    breath = band(rng.normal(size=n), r, lambda f: np.exp(-((f - 3200) / 1800) ** 2)); out += breath * .10 * np.abs(out).mean() / np.abs(breath).mean()
    env = smooth(curve(loud))
    if trill: env = env * (0.55 + 0.45 * np.sin(2 * np.pi * trill * u * sec))
    return out * env

M, I, A, U = (330, 1300, 2700), (560, 2500, 3700), (1050, 1900, 3500), (520, 1150, 2900)
if len(sys.argv) > 4: purr(sys.argv[1]); live('hiss1', sys.argv[2], .7); live('hello1', sys.argv[3], .7); live('fly1', sys.argv[4], .8)
save('meow1', voice(.72, [(0, 470), (.25, 700), (.55, 660), (1, 430)], [(0, M), (.12, M), (.3, I), (.55, A), (1, U)], [(0, 0), (.08, .35), (.3, .9), (.6, 1), (.85, .4), (1, 0)]), 44100, .6)
save('meow2', voice(.95, [(0, 430), (.2, 640), (.6, 690), (1, 390)], [(0, M), (.1, M), (.25, I), (.5, A), (.75, A), (1, U)], [(0, 0), (.07, .3), (.25, .8), (.6, 1), (.85, .5), (1, 0)]), 44100, .6)
save('meow3', voice(.45, [(0, 520), (.4, 760), (1, 640)], [(0, M), (.2, I), (.6, A), (1, A)], [(0, 0), (.12, .5), (.5, 1), (1, 0)]), 44100, .55)
save('chirp1', voice(.34, [(0, 380), (1, 690)], [(0, M), (.5, I), (1, I)], [(0, 0), (.15, .8), (.8, 1), (1, 0)], 27), 44100, .45)
save('chirp2', voice(.28, [(0, 430), (1, 610)], [(0, M), (.6, I), (1, I)], [(0, 0), (.15, .8), (.8, 1), (1, 0)], 30), 44100, .45)

r = 44100
for i, c in enumerate((1500, 1900, 2300)):       # мягкий стук клавиш
    n = int(.05 * r); t = np.arange(n) / r
    x = band(rng.normal(size=n), r, lambda f: np.exp(-((f - c) / 1100) ** 2)) * np.exp(-t * 170); x /= np.abs(x).max()
    save('tap%d' % (i + 1), (x + .7 * np.sin(2 * np.pi * (190 + 25 * i) * t) * np.exp(-t * 110)) * np.minimum(1, t * 3000), r, .35)
for i in range(3):                                # хруст корма
    n = int(.16 * r); t = np.arange(n) / r; x = np.zeros(n)
    for _ in range(7):
        s = int(rng.uniform(0, .1) * r); m = min(n - s, int(.02 * r)); c = rng.uniform(1400, 4200)
        b = band(rng.normal(size=int(.02 * r)), r, lambda f: np.exp(-((f - c) / 1300) ** 2))[:m]; x[s:s + m] += b / np.abs(b).max() * np.exp(-np.arange(m) / r * 260) * rng.uniform(.4, 1)
    save('crunch%d' % (i + 1), x, r, .4)
for i in range(3):                                # когти по верёвке
    q = np.random.default_rng(40 + i); n = int(.24 * r); t = np.arange(n) / r
    grit = np.interp(t, np.linspace(0, t[-1], 34), q.uniform(.15, 1, 34))
    x = band(q.normal(size=n), r, lambda f: np.exp(-((f - 2300 - 350 * i) / 1500) ** 2)) * grit * np.minimum(1, t * 60) * np.exp(-t * 7) * np.minimum(1, (t[-1] - t) * 40)
    save('scratch%d' % (i + 1), x, r, .4)
n = int(.14 * r); t = np.arange(n) / r             # лапы коснулись пола
save('land1', np.sin(2 * np.pi * (150 * t - 260 * t * t)) * np.exp(-t * 38) + .25 * band(rng.normal(size=n), r, lambda f: np.exp(-(f / 900) ** 2)) * np.exp(-t * 60), r, .4)
for i in range(2):                                # бубенчик на ошейнике
    n = int(.32 * r); t = np.arange(n) / r; x = np.zeros(n)
    for at, g in ((0, 1), (.055 + .02 * i, .6)):
        u = np.maximum(0, t - at); on = (t >= at) * np.minimum(1, u * 2500)
        for f, a, d in ((4150 + 260 * i, 1, 17), (6230 + 300 * i, .5, 26), (8900, .22, 40)): x += g * a * on * np.sin(2 * np.pi * f * u) * np.exp(-u * d)
    save('bell%d' % (i + 1), x * np.minimum(1, (t[-1] - t) * 60), r, .3)
