"""花火の音の設計図。sound-effects スキルの sfxkit で project.json を書く。
合成(雑音・落ちる正弦波・風)を主体に、火花や生き物だけ FSD50K の CC0 録音を重ねる。
使い方は README.md の「音を作り直す」。"""
import sys
sys.path.insert(0, sys.argv[1])
from sfxkit import *

D, E = 'fsd50k-dev', 'fsd50k-eval'
FAR = {'room': {'size': 3, 'decay': 2.6, 'mix': .3}}          # 山に囲まれた湖の残響
FARX = {'room': {'size': 3, 'decay': 4, 'mix': .4}, 'saturation': {'drive': .6, 'mix': .65}, 'eq': {'low_cut_hz': 26}}
db = lambda a, l: [[0, 0], [a, 1, 'db'], [l, 0]]

def boom(size):
    """0=小玉 1=5号 2=尺玉 3=四尺玉。大きいほど低く、長く、遅れて山が返す。"""
    hi, lo, ln, cut, tail = [(190, 80, .5, 2600, 1.0), (125, 48, 1.1, 1700, 2.4), (92, 34, 1.9, 1200, 4.2), (74, 24, 3.4, 950, 8.5)][size]
    L = [crack(0, gain=[-6, -3, 2, 6][size], cutoff=cut * 1.5, length=.02 + .014 * size),
         noise(0, tail * .5, 'pink', env=db(.003, tail * .5), filt={'type': 'lowpass', 'cutoff': [[0, cut * [1.6, 1.9, 2.6, 3.4][size]], [tail * .45, 180]], 'q': .7}, gain=[4, 7, 12, 16][size]),
         noise(0, .32 + .22 * size, 'pink', env=db(.002, .32 + .22 * size), filt=bp(330 - 45 * size, .7), gain=[2, 8, 15, 19][size], ),
         thump(.004, hi, lo, ln, gain=2 + size), rumble(.02, 170 - size * 15, tail, gain=5 + size, attack=.02)]
    if size >= 1: L.append(thump(.03, hi * .62, max(lo * .8, 22), ln * 1.4, gain=0))
    for i in range(size + 1):   # 山びこ
        t = .55 + i * .75 + size * .18
        L.append(noise(t, 1.1 + size * .5, 'brown', env=db(.12, 1.1 + size * .5), filt=lp(420 - 60 * i), gain=-3 - 4 * i + size))
    if size == 3:
        L += [thump(.16, 62, 24, 4.2, gain=1), rumble(.9, 95, 8.5, gain=6, attack=1.1), rumble(3.2, 130, 6, gain=2, attack=1.6)]
    return L

def pops(ts, gain=0, f=2600): return [noise(t, .05, 'white', env=db(.001, .05), filt=bp(f * (1 + .35 * ((i * 7) % 5 - 2) / 2), 1.1), gain=gain - (i * 5) % 9) for i, t in enumerate(ts)]
def hashes(n, a, b, p=1.0, k=0): return sorted(a + (b - a) * (((i * .6180339 + k * .137) % 1) ** p) for i in range(n))

S = []
def add(id, cat, note, layers, chain=None, **k): S.append(sound(id, cat, note, layers, chain=chain, **k))

# 打ち上げ
for i, (h, l, n) in enumerate([(210, 95, .28), (150, 62, .5), (112, 44, .85), (86, 32, 1.5)]):
    add(f'lift_{i}', 'impact', '筒から出る音。ぼっ、という低い一撃と、噴き出す息。', [thump(0, h, l, n, gain=2 + i), noise(0, n * .9, 'pink', env=db(.004, n * .9), filt=lp(900 - 130 * i), gain=2), rumble(.01, 130, n * 1.8, gain=2 + 2 * i)] + ([whoosh(.05, 1.6 + .6 * i, 260, 900, gain=-4)] if i else []), FAR, variants=2 if i < 3 else 1, vary={'pitch_cents': 60}, trim_db=[-11, -8, -5, -1.5][i])
add('rise_big', 'impact', '大きな玉が空気を割って昇る。だんだん細く、遠くなる。', [whoosh(0, 6.4, 170, 760, gain=8, q=1.1, peak=.3), wind(0, 6.4, band_hz=300, turbulence=.35, gust_hz=2, env=[[0, 0], [.5, 1], [6.4, 0]], gain=4), tone(.2, 5.8, [[0, 190], [5.8, 96]], env=[[0, 0], [1, .16], [5.8, 0]], gain=-10, tremolo={'rate_hz': 17, 'depth': .6})], FAR, variants=1, trim_db=-13)
add('whistle', 'impact', '笛。まっすぐ昇って細くなる。', [tone(0, 2.7, [[0, 1650], [.5, 2550], [2.7, 1500]], env=[[0, 0], [.12, .5], [1.7, .35], [2.7, 0]], vibrato={'rate_hz': 19, 'depth_cents': 28}), tone(0, 2.7, [[0, 3310], [.5, 5080], [2.7, 3020]], env=[[0, 0], [.12, .12], [2.7, 0]]), noise(0, 2.6, 'white', env=[[0, 0], [.2, .4], [2.6, 0]], filt=bp(3300, 1.4), gain=-10)], FAR, variants=2, vary={'pitch_cents': 130}, trim_db=-15)
add('whistle_bad', 'impact', 'ひょろひょろの笛。音程が頼りない。', [tone(0, 3.9, [[0, 900], [.6, 1500], [1.2, 1050], [1.9, 1620], [2.6, 930], [3.2, 1180], [3.9, 520]], env=[[0, 0], [.1, .5], [1.1, .16], [1.8, .5], [2.5, .14], [3.1, .4], [3.9, 0]], vibrato={'rate_hz': 8, 'depth_cents': 70}), noise(0, 3.6, 'pink', env=[[0, 0], [.2, .5], [3.6, 0]], filt=bp(1300, 1.2), gain=-7)], FAR, variants=2, vary={'pitch_cents': 160}, trim_db=-14)

# 破裂
for i in range(4): add(f'burst_{i}', 'impact', ['小玉。', '5号玉。腹に届く。', '尺玉。山が返す。', '四尺玉。低音が遅れて押してきて、長く唸る。'][i], boom(i), FARX if i == 3 else FAR, variants=[3, 4, 3, 2][i], channels=2 if i >= 2 else 1, vary={'pitch_cents': 70, 'gain_db': 1}, trim_db=[-8, -3, 1, 5][i])
add('pop', 'impact', 'ぽん。紙袋のような情けなさ。', [thump(0, 420, 190, .1, gain=2), noise(0, .09, 'pink', env=db(.001, .09), filt=bp(900, 1), gain=5)], {'room': {'size': 2.6, 'decay': 1.2, 'mix': .16}}, variants=4, vary={'pitch_cents': 160}, trim_db=-11)
add('pop_small', 'impact', '小割の一輪。', [thump(0, 260, 105, .13, gain=0), noise(0, .12, 'white', env=db(.001, .12), filt=lp(2600), gain=1), crack(0, gain=-8, cutoff=3400)], FAR, variants=6, vary={'pitch_cents': 220, 'gain_db': 2}, trim_db=-11)
add('burst_water', 'impact', '水面での開き。水柱の重さが混じる。', boom(1) + [noise(.05, 1.8, 'white', env=[[0, 0], [.12, .7, 'db'], [1.8, 0]], filt=lp(3200), gain=0), {'source': {'type': 'drops', 'rate': 900, 'r_max_mm': 5, 'size_slope': 3}, 'start': .4, 'length': 1.8, 'env': [[0, 0], [.3, 1], [1.8, 0]], 'gain_db': -3}], FAR, variants=3, vary={'pitch_cents': 80}, trim_db=-3, crackle=True)

# 火花
add('crackle', 'impact', '終わり際のパチパチ。録音の火花の束を遠くへ置く。', [rec(D, '140717', t, .95, cents=c, gain=g, filt=lp(5200)) for t, c, g in [(0, -300, -9), (.5, 0, -3), (.95, -180, 0), (1.5, 120, -2), (2.1, -420, -6), (2.7, -100, -11)]] + pops(hashes(46, .1, 3.7, 1, 1), 0), FAR, variants=3, vary={'pitch_cents': 140}, trim_db=-10, crackle=True)
add('crackle_soft', 'impact', '点滅星の、乾いた遠い音。', pops(hashes(64, 0, 4.8, 1, 2), -2, 3600) + [rec(D, '140717', .7, .9, cents=300, gain=-13, filt=hp(1500))], FAR, variants=2, vary={'pitch_cents': 120}, trim_db=-15, crackle=True)
add('fizz', 'impact', 'ぷす。火が消えただけの音。', [noise(0, .12, 'pink', env=db(.004, .12), filt=bp(620, 1.2), gain=8), noise(.09, 1.5, 'white', env=db(.03, 1.5), filt={'type': 'bandpass', 'cutoff': [[0, 4200], [1.5, 1300]], 'q': .8}, gain=-5)], {'room': {'size': 2.6, 'decay': 1.2, 'mix': .15}}, variants=3, vary={'pitch_cents': 200}, trim_db=-14)
add('senko', 'impact', '線香花火。じじ、ぱちぱち、だんだん間が空く。', [noise(0, 7.2, 'white', env=[[0, 0], [.4, .3], [5, .22], [7.2, 0]], filt=bp(5200, 1), gain=-17)] + pops(hashes(80, .5, 6.6, 1.25, 3), 0, 4300), {'room': {'size': 1.6, 'decay': .8, 'mix': .12}}, variants=1, trim_db=-14, crackle=True)
add('nezumi', 'impact', '水の上を走る花火。しゅるしゅると向きを変える。', [noise(0, 4.4, 'white', env=[[0, 0], [.1, .8], [4.1, .7], [4.4, 0]], filt={'type': 'bandpass', 'cutoff': [[0, 1800], [.6, 4200], [1.1, 1500], [1.9, 5000], [2.5, 1900], [3.2, 4600], [4.4, 2200]], 'q': 2.2}, gain=2), tone(0, 4.4, [[0, 700], [.6, 1500], [1.1, 620], [1.9, 1700], [2.5, 760], [3.2, 1600], [4.4, 800]], 'saw', env=[[0, 0], [.1, .07], [4.4, 0]], tremolo={'rate_hz': 34, 'depth': .8})], {'room': {'size': 2, 'decay': 1, 'mix': .12}}, variants=2, vary={'pitch_cents': 200}, trim_db=-13)
add('bees', 'impact', '蜂。羽音がいくつも交差する。', [tone(.15 + i * .07, 3.7 - i * .1, [[0, f], [.8, f * 1.5], [1.6, f * .85], [2.6, f * 1.35], [3.7 - i * .1, f * .7]], 'saw', env=[[0, 0], [.3, .13], [2.6, .1], [3.7 - i * .1, 0]], filt=bp(f * 4, .9), vibrato={'rate_hz': 23 + 3 * i, 'depth_cents': 90}, tremolo={'rate_hz': 5 + i * 1.7, 'depth': .7}) for i, f in enumerate([310, 420, 265, 520, 375])] + [noise(.1, 3.6, 'white', env=[[0, 0], [.3, .3], [3.6, 0]], filt=bp(3800, 1), gain=-9)], FAR, variants=2, vary={'pitch_cents': 160}, trim_db=-13)
add('niagara', 'ambience', '火の滝。ざあ、と降り続けて、細って消える。', [noise(0, 13, 'pink', env=[[0, 0], [1.3, .7], [8.6, .6], [13, 0]], filt=bp(2300, .5), gain=5), noise(0, 13, 'brown', env=[[0, 0], [1.6, .6], [9, .5], [13, 0]], filt=lp(320), gain=2)] + pops(hashes(110, .3, 11.8, 1, 5), -5, 3100), {'room': {'size': 3, 'decay': 2, 'mix': .22}}, variants=1, channels=2, trim_db=-11, crackle=True)
add('hiss_water', 'foley', '星が水に落ちて、じゅっ。', [noise(t, .9, 'white', env=db(.012, .9), filt={'type': 'bandpass', 'cutoff': [[0, 5200], [.9, 1500]], 'q': .8}, gain=g) for t, g in [(0, -1), (.35, -5), (.8, -3), (1.5, -7), (2.3, -9)]], {'room': {'size': 2, 'decay': 1, 'mix': .12}}, variants=3, vary={'pitch_cents': 150}, trim_db=-16)

# 変な花火
add('rewind', 'scifi', '巻き戻し。吸い込まれるように速くなって、ぷつりと切れる。', [noise(0, 2.0, 'pink', env=[[0, 0], [1.8, 1, 'db'], [1.98, 0]], filt={'type': 'bandpass', 'cutoff': [[0, 260], [1.9, 3800]], 'q': 1}, gain=6), tone(0, 2.0, [[0, 46], [1.9, 330]], env=[[0, 0], [1.8, .6, 'db'], [1.98, 0]], tremolo={'rate_hz': 13, 'depth': .7}), rec(D, '140717', .6, 1.0, reverse=True, gain=-7)], None, variants=1, trim_db=-7, crackle=True)
add('kurage', 'magic', 'くらげ。水の中のような、まるい脈。', [thump(0, 150, 62, .7, gain=0)] + [tone(.5 + i * 2.33, 2.1, [[0, 196], [.5, 294], [2.1, 220]], env=[[0, 0], [.55, .32], [2.1, 0]], filt=lp(900)) for i in range(4)] + [tone(.55 + i * 2.33, 2.4, [[0, 588], [.5, 882], [2.4, 660]], env=[[0, 0], [.6, .07], [2.4, 0]]) for i in range(4)], {'room': {'size': 3, 'decay': 3.4, 'mix': .4}}, variants=1, trim_db=-11)
add('ufo', 'scifi', '未確認。ひゅわひゅわ回り、急に遠くへ抜ける。', [tone(0, 6.4, [[0, 380], [3, 440], [4.6, 700], [6.4, 1900]], env=[[0, 0], [.6, .3], [5, .3], [6.4, 0]], vibrato={'rate_hz': 5.4, 'depth_cents': 260}), tone(0, 6.4, [[0, 571], [3, 662], [4.6, 1052], [6.4, 2860]], env=[[0, 0], [.8, .12], [5, .12], [6.4, 0]], vibrato={'rate_hz': 5.4, 'depth_cents': 260}), thump(0, 180, 80, .4, gain=-4)], {'room': {'size': 3, 'decay': 3, 'mix': .35}}, variants=1, trim_db=-13)
add('duck', 'foley', 'ゴムのあひる。空から大きく響く。', [rec(D, '201285', 0, .52, offset=.10, cents=-500, gain=0), rec(D, '201285', .75, .9, offset=.69, cents=-650, gain=2)], {'room': {'size': 3, 'decay': 2.8, 'mix': .34}}, variants=1, trim_db=-8)
add('morning_bird', 'foley', '夜明け玉にだまされた鶏。対岸の遠さ。', [rec(D, '391313', 0, 2.4, filt=bp(1500, .5))], {'room': {'size': 3, 'decay': 2.4, 'mix': .45}}, variants=1, trim_db=-16)

# 予兆と肩透かし
add('omen_drone', 'ambience', '予兆の唸り。耳より胸で感じる。', [tone(0, 16, 41, gain=-3, tremolo={'rate_hz': .5, 'depth': .35}), tone(0, 16, 61.6, gain=-12, tremolo={'rate_hz': .3125, 'depth': .5}), tone(0, 16, 82.6, gain=-14, tremolo={'rate_hz': .8125, 'depth': .4}), noise(0, 16, 'brown', filt=lp(110), gain=-2)], use='loop', loop={'seconds': 16}, channels=2, variants=1, trim_db=-14)
add('click_fail', 'foley', 'かちっ。点かなかった。', [modal(0, .09, 900, 12, hardness=.85, gain=0), modal(.23, .12, 700, 12, hardness=.8, gain=-4), noise(.24, .5, 'white', env=db(.02, .5), filt=bp(3000, 1), gain=-15)], {'room': {'size': 2.6, 'decay': 1.4, 'mix': .22}}, variants=3, vary={'pitch_cents': 150}, trim_db=-19)
add('far_boom', 'impact', '山の向こう、よその花火。', [thump(0, 75, 34, .9, gain=2), rumble(0, 95, 2.8, gain=6, attack=.08), rumble(.9, 70, 2.6, gain=1, attack=.4)], {'room': {'size': 3, 'decay': 3.4, 'mix': .5}, 'eq': {'high_cut_hz': 260}}, variants=3, vary={'pitch_cents': 150}, trim_db=-14)

# 待っている夜
suzu = [tone(t, .95, f, env=[[0, 0], [.35, .2], [.75, .16], [.95, 0]], tremolo={'rate_hz': 26, 'depth': .95}, gain=3 - i % 3 * 3) for i, (t, f) in enumerate([(1.2, 4120), (2.5, 4120), (3.8, 4120), (7.4, 3890), (8.8, 3890), (12.1, 4120), (13.4, 4120), (14.7, 4120), (16.8, 3890), (18.2, 3890)])]
add('amb_insects', 'ambience', '虫。録音の秋の虫に、鈴虫のような細い震えを重ねる。', looped(D, '134772', 20, 1.5, (.4, 10.6), filt=hp(1400), pan=-.35, gain=2) + looped(D, '134772', 20, 1.5, (10.2, .8), cents=-90, filt=hp(1400), pan=.45, gain=0) + suzu, use='loop', loop={'seconds': 20}, channels=2, variants=1, trim_db=-12)
add('amb_wind', 'ambience', '湖の風と、葦のこすれる音。', [wind(0, 24, band_hz=170, turbulence=.3, gust_hz=.18, gain=0, spread=.8), noise(0, 24, 'pink', env=[[0, .2], [4, .55], [8, .16], [13, .7], [18, .22], [24, .2]], filt=bp(3100, .6), gain=-12, spread=1)], use='loop', loop={'seconds': 24}, channels=2, variants=1, trim_db=-12)
lap = [{'source': {'type': 'drops', 'rate': 170, 'r_min_mm': 1.2, 'r_max_mm': 9, 'size_slope': 1.6}, 'start': t, 'length': 1.1, 'env': [[0, 0], [.18, 1], [1.1, 0]], 'gain_db': g, 'pan': p} for t, g, p in [(.8, -2, -.5), (3.1, -6, .4), (5.0, -3, 0), (7.7, -7, .6), (9.4, -1, -.3), (12.2, -5, .2), (14.1, -3, -.6), (16.9, -4, .5)]]
add('amb_water', 'ambience', '桟橋の杭に当たる水。', lap + [noise(0, 18, 'pink', env=[[0, .3], [3, .5], [6.5, .22], [11, .55], [15, .25], [18, .3]], filt=lp(620), gain=-9, spread=.9)], use='loop', loop={'seconds': 18}, channels=2, variants=1, trim_db=-13, crackle=True)
add('fish', 'foley', '魚が跳ねる。', [rec(D, ['164594', '164596', '164595'], 0, 1.5, gain=0, filt=lp(4200))], {'room': {'size': 2, 'decay': .9, 'mix': .12}}, variants=3, vary={'pitch_cents': 200}, trim_db=-16)
add('plop', 'foley', '不発の玉が水に落ちる。とぷん。', [thump(0, 260, 120, .16, gain=2), {'source': {'type': 'drops', 'rate': 300, 'r_min_mm': 2, 'r_max_mm': 10, 'size_slope': 1.5}, 'start': .05, 'length': .7, 'env': db(.02, .7), 'gain_db': 0}, rec(D, '164595', .02, 1.2, gain=-7, cents=-500)], {'room': {'size': 2.6, 'decay': 1.2, 'mix': .18}}, variants=2, vary={'pitch_cents': 200}, trim_db=-13, crackle=True)
add('frog', 'foley', '岸の蛙が一声。', [rec(D, [take('149092', .18), take('149092', 1.02, gain=4), take('377109', .5, gain=2)], 0, .6, filt=hp(250))], {'room': {'size': 1.8, 'decay': .8, 'mix': .14}}, variants=3, vary={'pitch_cents': 120}, trim_db=-18)
add('train_far', 'ambience', '対岸の鉄橋を渡る電車。', [noise(0, 24, 'brown', env=[[0, 0], [7, .7], [15, .7], [24, 0]], filt=bp(230, .7), gain=8)] + [x for i in range(22) for x in (thump(4 + i * .74, 170, 92, .09, gain=-9 - abs(i - 11) * .7), thump(4.17 + i * .74, 160, 88, .09, gain=-12 - abs(i - 11) * .7))], {'room': {'size': 3, 'decay': 2.4, 'mix': .4}, 'eq': {'high_cut_hz': 900}}, variants=1, trim_db=-21)

save(sys.argv[2], 'Hanabi Simulator', S, variants=1, seed=20261, level={'mode': 'match', 'ceiling_dbtp': -1, 'limit_db': 6, 'target_lufs': -19})
