"""手元のCC0録音から花火の音を測る。再生はしない。使い方: python measure_real.py LIB OUT.md"""
import sys, wave, glob, os, numpy as np
LIB, OUT = sys.argv[1], sys.argv[2]
IDS = "198345 198342 198338 198327 198332 198339 167242 368586 179987 202927 434205 394175 232285 388206 321785 140723 140725 349794 393581 132861 264031 414064".split()
BANDS = [(20,60),(60,120),(120,250),(250,500),(500,1000),(1000,2000),(2000,4000),(4000,8000),(8000,16000)]
def load(p):
    w = wave.open(p); n, c, s, r = w.getnframes(), w.getnchannels(), w.getsampwidth(), w.getframerate(); b = w.readframes(n)
    if s == 2: x = np.frombuffer(b, '<i2') / 32768.
    elif s == 3:
        a = np.frombuffer(b, np.uint8).reshape(-1, 3).astype(np.int32); v = a[:,0] | a[:,1] << 8 | a[:,2] << 16; x = np.where(v >= 1 << 23, v - (1 << 24), v) / (1 << 23)
    else: x = np.frombuffer(b, '<i4') / 2**31
    return x.reshape(-1, c).mean(1), r
def spec(x, r):
    if len(x) < 64: return [-99]*len(BANDS)
    p = np.abs(np.fft.rfft(x * np.hanning(len(x))))**2; f = np.fft.rfftfreq(len(x), 1/r); t = p.sum() + 1e-20
    return [10*np.log10(p[(f>=a)&(f<b)].sum()/t + 1e-9) for a, b in BANDS]
rows = []
for i in IDS:
    fs = glob.glob(f"{LIB}/**/{i}.wav", recursive=True)
    if not fs: rows.append(f"| {i} | なし |"); continue
    x, r = load(fs[0]); h = r//200
    e = np.sqrt(np.convolve(x**2, np.ones(h)/h, 'same')); k = int(e.argmax()); pk = e[k]
    s = k
    while s > 0 and e[s] > pk*.1 and k - s < r: s -= 1
    def t60(d):
        m = np.nonzero(e[k:] < pk*10**(-d/20))[0]; return f"{m[0]/r*1000:.0f}" if len(m) else ">端"
    a = spec(x[s:s+int(.06*r)], r); b = spec(x[k+int(.15*r):k+int(.65*r)], r); c = spec(x[k+int(.8*r):k+int(2*r)], r)
    row = f"| {i} | {(k-s)/r*1000:.0f} | {t60(10)} / {t60(20)} / {t60(30)} |"
    for v in (a, b, c): row += " " + " ".join(f"{q:.0f}" if q > -60 else "–" for q in v) + " |"
    rows.append(row)
open(OUT, 'w', encoding='utf-8').write("| 録音 | 立ち上がりms | -10/-20/-30dBまでms | 最初60ms 帯域別dB(20-60,60-120,120-250,250-500,500-1k,1k-2k,2k-4k,4k-8k,8k-16k) | 0.15〜0.65秒 | 0.8〜2秒 |\n|---|---|---|---|---|---|\n" + "\n".join(rows))
print(open(OUT, encoding='utf-8').read())
