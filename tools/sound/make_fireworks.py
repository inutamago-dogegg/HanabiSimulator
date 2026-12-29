"""花火と夜の音を作る。CC0の録音(手元のFSD50K)と合成を重ねる。再生はしない。
使い方: python make_fireworks.py LIB OUT [音の名前 ...]     設計は docs/sound-spec.md
距離による高域の減り・反射は、ここで焼き込む。鳴らす側は時刻と音量だけを扱う。"""
import sys, os, json, glob, numpy as np
sys.path.insert(0, os.path.dirname(__file__)); from snd import *
LIB, OUT = sys.argv[1], sys.argv[2]; ONLY = sys.argv[3:]
R = np.random.default_rng
_c = {}
def rec(i):
    if i not in _c: _c[i] = load(glob.glob(f'{LIB}/*/{i}.wav')[0]).mean(1)
    return _c[i]
def T(sec): return np.arange(int(sec * SR)) / SR
def fft_gain(x, f_gain):
    n = len(x); m = int(2**np.ceil(np.log2(n + SR // 4))); X = np.fft.rfft(x, m); f = np.fft.rfftfreq(m, 1 / SR); return np.fft.irfft(X * f_gain(f), m)[:n]
def band(x, lo=None, hi=None, order=4):
    def g(f):
        f = np.maximum(f, 1e-3); h = np.ones_like(f)
        if lo: h = h / np.sqrt(1 + (lo / f)**(2 * order))
        if hi: h = h / np.sqrt(1 + (f / hi)**(2 * order))
        return h
    return fft_gain(x, g)
def air(x, d):
    """100mごとに 1k -0.5dB, 4k -2.5dB, 8k -7dB"""
    fs = [20, 500, 1000, 2000, 4000, 8000, 12000, 24000]; db = [0, -.2, -.5, -1.2, -2.5, -7, -13, -30]
    return fft_gain(x, lambda f: 10**(np.interp(f, fs, db) * d / 100 / 20))
def noise(n, seed): return R(seed).standard_normal(n)
def fade(x, a=.002, b=.05):
    x = x.copy(); n, m = max(1, int(a * SR)), min(len(x), max(1, int(b * SR))); x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.cos(np.linspace(0, np.pi / 2, m))**2; return x
def pitch(x, r): return np.interp(np.arange(int(len(x) / r)) * r, np.arange(len(x)), x)
def put(dst, x, at, g=1.):
    i = int(at * SR); n = min(len(x), len(dst) - i)
    if n > 0: dst[i:i+n] += x[:n] * g
def norm(x): return x / (np.abs(x).max() + 1e-9)
def pan(x, p, width_seed=None):
    a = (p + 1) * np.pi / 4; return np.stack([x * np.cos(a), x * np.sin(a)], 1) * 1.414
def kweight(x):
    f_g = lambda f: np.sqrt(1 / (1 + (60 / np.maximum(f, 1e-3))**4)) * 10**(np.interp(f, [0, 1000, 2500, 24000], [0, 0, 4, 4]) / 20)
    return np.stack([fft_gain(x[:, c], f_g) for c in range(x.shape[1])], 1)
def momentary(x):
    """最大の400ms音量(LUFS相当)"""
    k = kweight(x); p = (k**2).sum(1); w = int(.4 * SR); p = np.pad(p, (0, w)); c = np.cumsum(p); return -.691 + 10 * np.log10(((c[w:] - c[:-w]) / w).max() + 1e-12)
def limit(x, ceil=-2.):
    g = 10**(ceil / 20); w = int(.0015 * SR); pk = np.abs(x).max(1); need = np.minimum(1, g / np.maximum(pk, 1e-9))
    m = np.array([need]); s = need.copy()
    for k in range(1, 5): s = np.minimum(s, np.minimum(np.roll(need, k * w // 4), np.roll(need, -k * w // 4)))
    n = np.lib.stride_tricks.sliding_window_view(np.pad(s, (w, w), constant_values=1), 2 * w + 1).min(1); h = np.hanning(2 * w + 1); n = np.convolve(np.pad(n, (w, w), mode='edge'), h / h.sum(), 'valid')
    rel = np.copy(n); a = np.exp(-1 / (.12 * SR)); v = 1.
    for b in range(0, len(n), 64):                      # ゆっくり戻す
        v = min(n[b:b+64].min(), 1 - (1 - v) * a**64); rel[b:b+64] = v
    rel = np.minimum(n, np.convolve(np.pad(rel, (64, 64), mode='edge'), np.ones(129) / 129, 'valid')); return x * rel[:, None]
def finish(x, lufs, ceil=-2.): x = x * 10**((lufs - momentary(x)) / 20); return limit(x, ceil)
def takes(i, a, b): return norm(rec(i)[int(a * SR):int(b * SR)])

# ---- 録音から切り出した単発(余韻ごと)。開始は onset() で合わせる ----
def onset(x, back=.004):
    e = np.abs(x); e = np.convolve(e, np.ones(48) / 48, 'same'); k = np.argmax(e > .25 * e[:int(1.2 * SR)].max()); return x[max(0, k - int(back * SR)):]
SHOTS = [(368586, 0, 5.6), (368586, 5.6, 10.0), (368586, 10.1, 14.2), (368586, 14.1, 19.6), (393581, 1.75, 5.2), (202927, .3, 3.8), (232285, 17.2, 20.6)]
def shot(k): i, a, b = SHOTS[k % len(SHOTS)]; return fade(norm(band(onset(takes(i, a, b)), 38, None, 2)), .0008, .5)

def blast(ms, seed):
    """破裂の圧力波。正の山→長い負の谷。玉が大きいほど長い"""
    t = T(ms * 8 / 1000); tau = ms / 1000; w = (1 - t / tau) * np.exp(-1.15 * t / tau); w *= 1 + .25 * band(noise(len(t), seed), 300, 5000) ; return fade(norm(w), .00015, .01)

def burst(size, dist, seed, seconds, r=.0, use_rec=True, use_syn=True):
    """size 0..1。戻り値はステレオ"""
    g = R(seed); n = int(seconds * SR); dry = np.zeros(n); lerp = lambda a, b: a + (b - a) * size
    if use_syn:
        put(dry, blast(lerp(2.0, 5.2), seed), .001, lerp(.9, 1.5))
        f0, f1 = lerp(210, 150), lerp(95, 58); d = lerp(.055, .24); t = T(d * 5); ph = 2 * np.pi * np.cumsum(f1 + (f0 - f1) * np.exp(-t / lerp(.02, .07))) / SR
        body = np.sin(ph) * np.exp(-t / d) * (1 - np.exp(-t / .006)); body = np.tanh(body * lerp(1.2, 3.2)) # 倍音を足し、小さいスピーカーでも分かるようにする
        put(dry, fade(body, .001, .1), .004, lerp(.35, .5))
        nn = band(noise(int(d * 11 * SR), seed + 1), 55, lerp(1500, 520), 2); nt = np.arange(len(nn)) / SR; put(dry, norm(nn) * np.exp(-nt / (d * 1.7)), .003, lerp(.42, .55))
    if use_rec:
        for q in range(1 if size < .45 else 2 if size < .8 else 3):
            s = pitch(shot(int(g.integers(7))), lerp(1.12, .74) * (1 + .12 * q) * g.uniform(.96, 1.04)); put(dry, s, .001 + q * g.uniform(.012, .03), [1.05, .85, .7][q] * lerp(1, 1.35))
    dry = air(dry, dist * lerp(1, .62)); out = np.zeros((n, 2)); out += pan(dry, r)
    # 反射: 対岸・鉄橋・山。後ろほど暗く広い
    for q, (dt, db, p, hi) in enumerate([(.17, -11, -.55, 1500), (.46, -14, .6, 900), (lerp(.7, 1.35), -15 + 4 * size, -.3, 480)]):
        e = band(dry, 60, hi, 2); sm = noise(int(.09 * (q + 1) * SR), seed + 9 + q) * np.exp(-np.arange(int(.09 * (q + 1) * SR)) / (.03 * (q + 1) * SR)); m = int(2**np.ceil(np.log2(len(e) + len(sm))))
        e = .5 * e + .5 * norm(np.fft.irfft(np.fft.rfft(e, m) * np.fft.rfft(sm, m), m)[:n]) * np.abs(e).max(); at = dt * g.uniform(.88, 1.12); z = np.zeros(n); put(z, e, at, 10**((db + 6 * size) / 20) * .8); out += pan(z, p)
    # 転がる余韻
    if size > .2:
        L = lerp(1.2, 9.); t = np.arange(n) / SR; at = np.clip(t / .25, 0, 1)
        for c in (0, 1):
            w = band(noise(n, seed + 20 + c), 48, lerp(260, 230), 2); lump = 1 + .7 * band(noise(n, seed + 30 + c), None, 2.2, 2) / .012 * .3; w = norm(w) * np.clip(lump, .1, 2.2) * at * np.exp(-t / (L / 4.2)); out[:, c] += w * lerp(.05, .34)
    return np.stack([fade(out[:, c], .0004, min(.8, seconds * .3)) for c in (0, 1)], 1)

def grains(seconds, rate, env, seed, lo, hi, src=None, dist=0, spread=.8):
    g = R(seed); n = int(seconds * SR); out = np.zeros((n, 2)); k = 0; t = 0.
    pops = [onset(takes(164471, a, a + .05)) for a in (.4, 2.0, 3.1, 7.6, 9.1)] if src is None else src
    while t < seconds - .06:
        t += g.exponential(1 / rate); 
        if t >= seconds - .06: break
        if g.random() > env(t / seconds): continue
        ln = g.uniform(.0012, .009); m = int(ln * 7 * SR); s = band(noise(m, int(g.integers(1 << 30))), lo * g.uniform(.7, 1.3), hi, 2) * np.exp(-np.arange(m) / (ln * SR)); s = norm(s)
        if g.random() < .4: p = pitch(pops[int(g.integers(len(pops)))], g.uniform(.7, 1.5)); s = norm(np.pad(s, (0, max(0, len(p) - len(s))))[:len(p)] + p)
        p = g.uniform(-spread, spread); a = g.random()**2.2 + .08; i = int(t * SR); e = min(n, i + len(s)); q = pan(s, p) * a; out[i:e] += q[:e-i]
    return np.stack([air(out[:, c], dist) for c in (0, 1)], 1) if dist else out

def lift(size, seed):
    n = int((.9 + size) * SR); x = np.zeros(n); lerp = lambda a, b: a + (b - a) * size
    f = lerp(150, 72); t = T(.5 + .4 * size); put(x, np.tanh(2 * np.sin(2 * np.pi * np.cumsum(f * (.62 + .5 * np.exp(-t / .03))) / SR) * np.exp(-t / lerp(.05, .17))), .001, .7)
    put(x, blast(lerp(3, 10), seed), 0, .55); s = pitch(shot(seed), lerp(.8, .46)); put(x, band(s, 45, lerp(1500, 900), 2), 0, .85)
    m = int(.7 * SR); w = norm(band(noise(m, seed + 3), 300, 2600, 2)) * np.exp(-np.arange(m) / (.12 * SR)); put(x, w, .015, .16)
    x = air(x, 120 + 200 * size); out = pan(fade(x, .0005, .25), 0); z = np.zeros(n); put(z, band(x, 60, 700, 2), .21, .3); out += pan(z, -.5) * .6; put(z, z.copy(), .13); out += pan(z, .6) * .3; return out

def whistle(seconds, seed, bad=False):
    g = R(seed); t = T(seconds); n = len(t); w = band(noise(n, seed), None, 7 if not bad else 4, 2); w /= np.abs(w).max()
    f = 3350 * np.exp(-t / seconds * .42) * (1 + .012 * np.sin(2 * np.pi * (17 * t + .8 * np.sin(2 * np.pi * 1.3 * t))) + (.02 if not bad else .22) * w); f *= (1 if not bad else .62)
    ph = 2 * np.pi * np.cumsum(f) / SR; x = np.sin(ph) + .33 * np.sin(2 * ph + .4) + .16 * np.sin(3 * ph); br = band(noise(n, seed + 1), 1800, 7500, 2); br /= br.std() * 3; am = .78 + .22 * band(noise(n, seed + 2), 20, 90, 2) / .03 * .1
    if bad: am = am * (.35 + .65 * (band(noise(n, seed + 5), None, 6, 2) > -.002))
    x = (x * .6 + br * .55) * am * np.clip(t / .05, 0, 1) * np.clip((seconds - t) / (.35 * seconds), 0, 1)**1.4 * np.exp(-t / seconds * 1.1); return pan(air(x, 260), 0)

def loop(x, cross=2.5):
    m = int(cross * SR); a = x[:-m].copy(); k = np.linspace(0, 1, m)[:, None]; a[:m] = a[:m] * np.sqrt(k) + x[-m:] * np.sqrt(1 - k); return a
def tile(i, a, b, seconds, seed, lo, hi=None):
    """録音の良い所を、長めの重なりでつなぎ直す"""
    x = band(rec(i), lo, hi, 4); g = R(seed); n = int((seconds + 2.5) * SR); out = np.zeros(n); seg = int((b - a) * SR); cr = int(.8 * SR); at = 0
    while at < n:
        s = int(a * SR); L = seg - int(g.uniform(0, .25) * seg); q = x[s:s+L].copy(); k = np.linspace(0, 1, cr); q[:cr] *= np.sqrt(k); q[-cr:] *= np.sqrt(k[::-1]); e = min(n, at + L); out[at:e] += q[:e-at]; at += L - cr
    return out / (np.sqrt((out**2).mean()) + 1e-9)

C = {}
def cue(name, count, lufs, fn, ceil=-2.): C[name] = (count, lufs, fn, ceil)
# 破裂。距離は種別ごとの代表値。音の大きさの差は sound-spec 6章
cue('burst_tiny', 4, -37, lambda s: burst(.0, 130, s, .9) * .9)
cue('burst_small', 6, -30, lambda s: burst(.12, 220, s, 1.6))
cue('burst_mid', 6, -22, lambda s: burst(.42, 400, s, 4.2))
cue('burst_big', 4, -17, lambda s: burst(.75, 620, s, 8))
cue('burst_giant', 3, -13, lambda s: burst(1., 820, s, 12), -1.6)
cue('underwater_burst', 2, -24, lambda s: (lambda b, bub: np.stack([band(b[:, c], 40, 340, 3) for c in (0, 1)], 1) + bub)(burst(.6, 300, s, 6), bubbles(6, s) * .25))
cue('pop', 6, -33, lambda s: pan(air(fade(norm(pitch(shot(s), 1.5)[:int(.28 * SR)]), .0004, .15) + np.pad(blast(1.6, s), (0, int(.28 * SR)))[:int(.28 * SR)] * .6, 180), 0))
cue('puff', 3, -38, lambda s: pan(fade(norm(band(noise(int(.7 * SR), s), 180, 1100, 2)) * (T(.7) / .02) * np.exp(-T(.7) / .09), .004, .2), 0))
cue('fizz', 3, -40, lambda s: grains(1.6, 260, lambda u: (1 - u)**2, s, 2500, 9000, dist=150) + pan(band(noise(int(1.6 * SR), s), 2500, 7000, 2) * np.exp(-T(1.6) / .35) * .25, 0))
cue('lift_small', 3, -33, lambda s: lift(.1, s)); cue('lift_mid', 4, -28, lambda s: lift(.4, s)); cue('lift_big', 3, -24, lambda s: lift(.75, s)); cue('lift_giant', 2, -20, lambda s: lift(1., s))
cue('whistle', 4, -33, lambda s: whistle(R(s).uniform(2.5, 3.1), s)); cue('whistle_bad', 3, -33, lambda s: whistle(3.4, s, True))
def rise(s):
    t = T(5); u = t / 5; x = norm(band(noise(len(t), s), 90, 900, 2)) * (.25 + .75 * u) ; y = norm(band(noise(len(t), s + 1), 900, 3600, 2)) * .3 * (1 - u); return pan(air((x + y) * np.clip(t / .2, 0, 1) * np.clip((5 - t) / .5, 0, 1)**2 * (1 + .25 * np.sin(2 * np.pi * (11 + 9 * u) * t)), 300), 0)
cue('rise_big', 2, -32, rise)
cue('crackle', 4, -29, lambda s: grains(3.4, 170, lambda u: np.sin(np.pi * min(1, u * 1.5 + .02))**1.2 if u < .67 else (1 - u) * 1.6, s, 1500, 9000, dist=380))
cue('crackle_sparse', 3, -36, lambda s: grains(4.5, 26, lambda u: 1 - u * .8, s, 1500, 9000, dist=300))
cue('senko', 2, -36, lambda s: grains(5, 60, lambda u: [.12, .5, 1, .8, .25, .06][min(5, int(u * 6))], s, 2600, 13000, dist=30, spread=.25) + pan(band(noise(5 * SR, s), 3000, 9000, 2) * .02 * np.sin(np.pi * T(5) / 5), 0))
cue('sizzle_rain', 2, -33, lambda s: (lambda t: grains(9, 420, lambda u: min(1, u * 6) * (1 - u)**1.2, s, 1800, 8000, dist=420, spread=1) + np.stack([band(noise(9 * SR, s + c), 900, 5000, 2) for c in (0, 1)], 1) * .11 * (np.minimum(1, t / 1.5) * np.exp(-t / 3.4))[:, None])(T(9)))
def spin(s, sec=4.6):
    t = T(sec); f = 9 + 5 * np.sin(t * 1.7 + s); am = .5 + .5 * np.sin(2 * np.pi * np.cumsum(f) / SR); x = norm(band(noise(len(t), s), 1100, 5200, 2)) * (.3 + .7 * am**2) * np.clip(t / .15, 0, 1) * np.clip((sec - t) / .5, 0, 1); return pan(air(x, 90), 0)
cue('spin', 2, -34, spin)
def buzz(s):
    out = np.zeros((int(3.6 * SR), 2)); t = T(3.6)
    for q in range(7):
        g = R(s * 10 + q); f = g.uniform(140, 330) * (1 + .22 * band(noise(len(t), s * 10 + q), None, 3, 2) / .008 * .3); ph = 2 * np.pi * np.cumsum(f) / SR; x = np.tanh(2.5 * np.sin(ph)) * .4 + norm(band(noise(len(t), s + q), 1500, 6000, 2)) * .6 * (.5 + .5 * np.sin(ph / 7)); out += pan(x * np.clip((t - .15 * q) / .1, 0, 1) * np.clip((3.6 - .2 * q - t) / .4, 0, 1), g.uniform(-.9, .9))
    return np.stack([air(out[:, c], 250) for c in (0, 1)], 1)
cue('buzz', 2, -31, buzz)
def bubbles(sec, s, rate=14):
    g = R(s); out = np.zeros((int(sec * SR), 2)); t = 0
    while t < sec - .3:
        t += g.exponential(1 / rate)
        if t > sec - .3: break
        L = g.uniform(.03, .12); u = T(L); f = g.uniform(260, 1100); x = np.sin(2 * np.pi * np.cumsum(f * (1 + 1.2 * u / L)) / SR) * np.exp(-u / (L / 4)); i = int(t * SR); out[i:i+len(x)] += pan(fade(x, .002, .01), g.uniform(-.7, .7)) * g.random() * np.exp(-t / sec * 2)
    return out
def plop(s): 
    t = T(.7); x = np.sin(2 * np.pi * np.cumsum(240 + 520 * np.clip((t - .05) / .12, 0, 1)) / SR) * np.exp(-((t - .12) / .06)**2); w = band(noise(len(t), s), 500, 3500, 2); return pan(fade(x * .7 + norm(w) * np.exp(-t / .05) * .5, .001, .2), 0) + bubbles(.7, s, 22) * .3
cue('plop', 3, -35, plop)
cue('squeak', 1, -31, lambda s: pan(air(fade(takes(11567, 0, .6), .002, .1), 120), 0))
cue('blink', 2, -37, lambda s: pan(fade(norm(band(noise(int(.12 * SR), s), 350, 1900, 2)) * np.exp(-T(.12) / .018) + np.sin(2 * np.pi * 210 * T(.12)) * np.exp(-T(.12) / .03), .001, .03), 0))
def bell(s):
    t = T(3.2); x = sum(a * np.sin(2 * np.pi * f * t + p) * np.exp(-t / d) for f, a, d, p in [(2093, 1, .9, 0), (2101, .5, .8, 1), (5480, .4, .35, 2), (8900, .2, .15, 0), (3960, .18, .5, 1)]); return pan(fade(x, .002, .4), .2)
cue('bell', 1, -38, bell)
def knock(s):
    t = T(.3); g = R(s); f = g.uniform(360, 470); x = sum(a * np.sin(2 * np.pi * f * r * t) * np.exp(-t / d) for r, a, d in [(1, 1, .035), (2.43, .5, .02), (4.1, .25, .01)]) + norm(band(noise(len(t), s), 900, 4000, 2)) * np.exp(-t / .004) * .5; return pan(fade(x, .0004, .05), 0)
cue('knock', 6, -34, knock)
cue('rewind', 2, -25, lambda s: (lambda b: b[::-1] * np.clip(np.arange(len(b)) / (.5 * SR), 0, 1)[:, None])(burst(.5, 350, s, 2.2)[:int(2.0 * SR)]))
# 環境音。虫は1匹ずつ別の音にして、前兆で1匹ずつ止める
cue('amb_insect_a', 1, -43, lambda s: loop(pan(tile(134772, .2, 18, 34, 1, 2200, 9000), -.55)))
cue('amb_insect_b', 1, -45, lambda s: loop(pan(tile(253645, .8, 19.8, 37, 2, 2000, 11000), .6)))
cue('amb_insect_c', 1, -48, lambda s: loop(pan(tile(220281, 1, 25, 41, 3, 1400, 7000), .2)))
cue('amb_insect_d', 1, -46, lambda s: loop(pan(tile(112339, 3, 27, 43, 4, 2500, 11000), -.15)))
cue('amb_frog', 1, -50, lambda s: loop(pan(air(tile(149092, 1, 26, 39, 5, 500, 3000), 250), .75)))
def river(s):
    a, b = tile(180731, .5, 18, 47, 6, 180, 5200), tile(180731, 1.5, 17.5, 47, 7, 180, 5200); low = [norm(band(noise(len(a), 8 + c), 90, 420, 2)) * 1.4 for c in (0, 1)]; return loop(np.stack([a + low[0], b + low[1]], 1))
cue('amb_river', 1, -43, river)
def wind(s):
    n = int(53 * SR); o = []
    for c in (0, 1): q = 1 + .8 * band(noise(n, 40), None, .18, 2) / .0035 * .4; o.append(norm(band(noise(n, 50 + c), 110, 620, 2)) * np.clip(q, .15, 2.4))
    return loop(np.stack(o, 1))
cue('amb_air', 1, -50, wind)
cue('birds', 1, -34, lambda s: (lambda x: pan(x, -.4) + pan(np.roll(x, int(4.1 * SR)) * .5, .6))(fade(tile(392635, .2, 21, 12, 9, 1200, 11000)[:12 * SR], 1.5, 3)))

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True); rep = []
    for name, (count, lufs, fn, ceil) in C.items():
        if ONLY and name not in ONLY: continue
        for v in range(count):
            x = fn(101 + v * 37); x = finish(x, lufs, ceil); p = f'{OUT}/{name}_{v+1}.wav'; save(p, x); hp = np.stack([band(x[:, c], 200, None, 4) for c in (0, 1)], 1)
            rep.append(dict(cue=name, v=v + 1, sec=round(len(x) / SR, 2), lufs=round(momentary(x), 1), small=round(momentary(hp), 1), peak=round(20 * np.log10(np.abs(x).max() + 1e-9), 1)))
        r = [q for q in rep if q['cue'] == name]; print(name, count, r[0], flush=True)
    json.dump(rep, open(f'{OUT}/report_{ONLY[0] if ONLY else "all"}.json', 'w'), indent=0)
