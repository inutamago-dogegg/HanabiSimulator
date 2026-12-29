"""WAVの読み書きと、目で見るための図(再生はしない)。NumPyだけを使う。"""
import wave, zlib, struct, numpy as np
SR = 48000
def load(path, sr=SR):
    w = wave.open(path); n, c, s, r = w.getnframes(), w.getnchannels(), w.getsampwidth(), w.getframerate(); b = w.readframes(n)
    if s == 2: x = np.frombuffer(b, '<i2') / 32768.
    elif s == 3:
        a = np.frombuffer(b, np.uint8).reshape(-1, 3).astype(np.int32); v = a[:,0] | a[:,1] << 8 | a[:,2] << 16; x = np.where(v >= 1 << 23, v - (1 << 24), v) / (1 << 23)
    else: x = np.frombuffer(b, '<i4') / 2**31
    x = x.reshape(-1, c)
    if r != sr:
        t = np.arange(int(len(x) * sr / r)) * r / sr
        x = np.stack([np.interp(t, np.arange(len(x)), x[:, i]) for i in range(c)], 1)
    return x
def save(path, x, sr=SR):
    x = np.atleast_2d(x.T).T; d = (np.random.default_rng(1).random(x.shape) - np.random.default_rng(2).random(x.shape)) / 2**23
    v = np.clip((x + d) * (2**23 - 1), -2**23, 2**23 - 1).astype(np.int32); b = np.stack([v & 255, v >> 8 & 255, v >> 16 & 255], -1).astype(np.uint8).tobytes()
    w = wave.open(path, 'wb'); w.setnchannels(x.shape[1]); w.setsampwidth(3); w.setframerate(sr); w.writeframes(b); w.close()
def png(path, img):
    h, w, _ = img.shape; raw = b''.join(b'\0' + img[y].astype(np.uint8).tobytes() for y in range(h))
    ch = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + ch(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0)) + ch(b'IDAT', zlib.compress(raw, 6)) + ch(b'IEND', b''))
def picture(x, seconds, w=600, h=150, sr=SR):
    """上: 音量の包絡(dB)、下: 20Hz〜16kHzのスペクトログラム。左端=0秒"""
    m = x.mean(1) if x.ndim > 1 else x; n = int(seconds * sr); m = np.pad(m[:n], (0, max(0, n - len(m)))); N = 2048
    img = np.zeros((h, w, 3)); eh = h // 4; fs = np.geomspace(30, 16000, h - eh); win = np.hanning(N); pad = np.pad(m, (N//2, N))
    for i in range(w):
        a = int(i / w * n); seg = pad[a:a+N]; p = np.abs(np.fft.rfft(seg * win)); f = fs * N / sr; k = np.clip(f.astype(int), 0, N//2 - 1)
        db = 20*np.log10(p[k] / N * 4 + 1e-7); v = np.clip((db + 90) / 80, 0, 1)[::-1]
        img[eh:, i] = np.stack([v**.8*255, v**1.7*255, (np.abs(v-.35) < .3) * v * 200], 1)
        e = 20*np.log10(np.abs(m[a:a+max(1, n//w)]).max() + 1e-6); y = int(np.clip(-e / 60, 0, 1) * (eh - 1)); img[y:eh, i] = (90, 200, 160)
    for s in range(1, int(seconds) + 1): 
        X = int(s / seconds * w)
        if X < w: img[:, X] = img[:, X] * .6 + 70
    return img
def sheet(items, path, seconds, cols=3, w=600, h=150):
    rows = []; ims = [picture(x, seconds, w, h) for _, x in items]
    while len(ims) % cols: ims.append(np.zeros((h, w, 3)))
    for i in range(0, len(ims), cols): rows += [np.concatenate([np.pad(q, ((3,3),(3,3),(0,0)), constant_values=60) for q in ims[i:i+cols]], 1)]
    png(path, np.concatenate(rows, 0))
