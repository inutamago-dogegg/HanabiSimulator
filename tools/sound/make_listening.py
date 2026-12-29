"""聴き比べの短い音を作る(再生はしない)。使い方: python make_listening.py LIB SND OUT"""
import sys; LIB, SND, DEST = sys.argv[1:4]; sys.argv = [sys.argv[0], LIB, SND]
import os; sys.path.insert(0, os.path.dirname(__file__)); from make_fireworks import *
OUT = DEST; os.makedirs(OUT, exist_ok=True)
def L(n): return load(f'{SND}/{n}.wav')
def mix(sec, items):
    o = np.zeros((int(sec * SR), 2))
    for at, x, db in items:
        i = int(at * SR); e = min(len(o), i + len(x)); o[i:e] += x[:e-i] * 10**(db / 20)
    return limit(o, -1.5)
bed = lambda sec, fade_at=None: sum(np.tile(L(f'amb_{n}_1'), (3, 1))[:int(sec * SR)] for n in ['river', 'air', 'insect_a', 'insect_b', 'insect_c', 'insect_d'])
# 1. しょぼい → 定番 → 超大玉
save(f'{OUT}/1_syoboi_futsu_chootama.wav', mix(26, [(0, bed(26), 0), (1, L('lift_small_1'), 0), (3.6, L('burst_tiny_1'), 0), (6, L('lift_mid_1'), 0), (10, L('burst_mid_1'), 0), (15.5, L('burst_giant_1'), 0)]))
# 2. 同じ定番を 合成だけ → 録音だけ → 両方
v = [finish(burst(.42, 400, 101, 4.2, use_rec=r, use_syn=s), -22) for r, s in ((False, True), (True, False), (True, True))]
save(f'{OUT}/2_gousei_rokuon_ryouhou.wav', mix(14, [(.3 + i * 4.6, x, 0) for i, x in enumerate(v)]))
# 3. 静けさ → 溜め → 四尺玉 → 虫が戻る
sec = 52; o = np.zeros((sec * SR, 2)); t = np.arange(sec * SR) / SR; ev = lambda pts: 10**(np.interp(t, [p[0] for p in pts], [p[1] for p in pts]) / 20)[:, None]
for n, off, on in [('insect_d', 4, 46), ('insect_c', 6.5, 43), ('insect_b', 9, 40), ('insect_a', 11.5, 36)]: o += np.tile(L(f'amb_{n}_1'), (3, 1))[:len(o)] * ev([(0, 0), (off, 0), (off + 1.5, -70), (on, -70), (on + 3, 0)])
o += np.tile(L('amb_river_1'), (3, 1))[:len(o)] * ev([(0, 0), (10, 0), (14, -14), (20.8, -14), (21.6, -34), (28, -34), (38, 0)]); o += np.tile(L('amb_air_1'), (3, 1))[:len(o)]
save(f'{OUT}/3_tame_yonshaku.wav', mix(sec, [(0, o, 0), (15.5, L('lift_giant_1'), 0), (15.8, L('rise_big_1'), 0), (15.5 + 5.2 + 3.6 + 2.4, L('burst_giant_1'), 0), (30.5, L('sizzle_rain_1'), -2)]))
