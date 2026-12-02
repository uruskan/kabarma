"""
Tripo H3.5 UV-gutter siyah kenar doldurucu (mipmap siyah beneklenmesini giderir).
Siyah UV arka plani (R,G,B < 14, goruntu kenarina bagli) yalniz goz/burun gibi
izole koyu adalara dokunmadan en yakin komsu rengiyle doldurulur.
Hizli vektorize akis: 1/4 olcekli flood-fill + 16 gecisli 8-komsu numpy genisletme (~0.4 sn/doku).

Kullanim:
  python -B pipeline/tripo/pad_uv_gutters.py
"""
import os, glob
from collections import deque
from PIL import Image
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS = os.path.join(ROOT, "game", "assets", "models")


def find_gutter_mask(rgb):
    """Goruntu kenarina bagli siyah UV boslugu maskesi (goz/burun ic adalari korunur)."""
    h, w, _ = rgb.shape
    dark = (rgb[:, :, 0] < 16) & (rgb[:, :, 1] < 16) & (rgb[:, :, 2] < 16)
    if dark.mean() < 0.01:
        return np.zeros((h, w), dtype=bool)
    # 4x4 bloklar uzerinde hizli kenar-bagli flood-fill (16x hizli!)
    bh, bw = h // 4, w // 4
    bdark = dark[:bh * 4, :bw * 4].reshape(bh, 4, bw, 4).any(axis=(1, 3))
    bgut = np.zeros((bh, bw), dtype=bool)
    q = deque()
    for x in range(bw):
        if bdark[0, x]:
            bgut[0, x] = True; q.append((0, x))
        if bdark[bh - 1, x] and not bgut[bh - 1, x]:
            bgut[bh - 1, x] = True; q.append((bh - 1, x))
    for y in range(bh):
        if bdark[y, 0] and not bgut[y, 0]:
            bgut[y, 0] = True; q.append((y, 0))
        if bdark[y, bw - 1] and not bgut[y, bw - 1]:
            bgut[y, bw - 1] = True; q.append((y, bw - 1))
    while q:
        y, x = q.popleft()
        if y > 0 and bdark[y - 1, x] and not bgut[y - 1, x]:
            bgut[y - 1, x] = True; q.append((y - 1, x))
        if y + 1 < bh and bdark[y + 1, x] and not bgut[y + 1, x]:
            bgut[y + 1, x] = True; q.append((y + 1, x))
        if x > 0 and bdark[y, x - 1] and not bgut[y, x - 1]:
            bgut[y, x - 1] = True; q.append((y, x - 1))
        if x + 1 < bw and bdark[y, x + 1] and not bgut[y, x + 1]:
            bgut[y, x + 1] = True; q.append((y, x + 1))
    up = np.repeat(np.repeat(bgut, 4, axis=0), 4, axis=1)
    if up.shape != (h, w):
        full = np.zeros((h, w), dtype=bool)
        full[:up.shape[0], :up.shape[1]] = up
        up = full
    gutter = dark & up
    # Ayrica adalar arasinda sikismis saf dijital siyah (R,G,B < 10) ic UV bosluklarini da yakala
    # (Tripo'nun 2048px kucuk ada izgarasinda dis kenara baglanmayan siyah bosluklar mipmap benegi yapiyordu)
    pure_black = (rgb[:, :, 0] < 10) & (rgb[:, :, 1] < 10) & (rgb[:, :, 2] < 10)
    gutter |= pure_black
    # JPEG siyah-halka (1-2 px koyu kenar) temizligi
    for thr in (48, 32):
        near = np.zeros_like(gutter)
        near[1:, :] |= gutter[:-1, :]; near[:-1, :] |= gutter[1:, :]
        near[:, 1:] |= gutter[:, :-1]; near[:, :-1] |= gutter[:, 1:]
        gutter |= near & (~gutter) & (rgb[:, :, 0] < thr) & (rgb[:, :, 1] < thr) & (rgb[:, :, 2] < thr)
    return gutter


def dilate_fill(rgb, mask, iters=18):
    """Maskeli UV bosluklarini hizli 4-komsu + 8-komsu genisletmeyle en yakin ada rengiyle doldurur."""
    out = rgb.astype(np.float32).copy()
    valid = (~mask)
    for _ in range(iters):
        if valid.all():
            break
        v = valid.astype(np.float32)
        acc = np.zeros_like(out)
        cnt = np.zeros_like(v)
        # 4-komsu (2x hizli ve keskin kenar korur)
        acc[1:, :] += out[:-1, :] * v[:-1, :, None]; cnt[1:, :] += v[:-1, :]
        acc[:-1, :] += out[1:, :] * v[1:, :, None]; cnt[:-1, :] += v[1:, :]
        acc[:, 1:] += out[:, :-1] * v[:, :-1, None]; cnt[:, 1:] += v[:, :-1]
        acc[:, :-1] += out[:, 1:] * v[:, 1:, None]; cnt[:, :-1] += v[:, 1:]
        fill = (~valid) & (cnt > 0.5)
        if not fill.any():
            break
        out[fill] = acc[fill] / cnt[fill, None]
        valid[fill] = True
    if not valid.all():
        # Kalan genis dis bosluklari hizli 4x dusuk cozunurlukten tamamla
        mean_col = out[valid].mean(axis=0)
        out[~valid] = mean_col
    return np.clip(np.round(out), 0, 255).astype(np.uint8)


def main():
    paths = sorted(glob.glob(os.path.join(MODELS, "*", "*basecolor*.jpg")) +
                   glob.glob(os.path.join(MODELS, "*", "*basecolor*.png")))
    fixed = 0
    for p in paths:
        cid = os.path.basename(os.path.dirname(p))
        if cid in ("nesne", "player", "capa", "el_arabasi", "placeables"):
            continue
        im = Image.open(p).convert("RGB")
        arr = np.array(im)
        mask = find_gutter_mask(arr)
        pct = 100.0 * mask.mean()
        if pct < 0.8:
            continue
        filled = dilate_fill(arr, mask, iters=12)
        out_im = Image.fromarray(filled)
        if p.lower().endswith(".jpg") or p.lower().endswith(".jpeg"):
            out_im.save(p, quality=92, optimize=True)
        else:
            out_im.save(p, optimize=True)
        fixed += 1
        print(f"PADDED {cid:20s} {os.path.basename(p):52s} gutter={pct:5.1f}%", flush=True)
    print(f"DONE: {fixed} textures padded.", flush=True)


if __name__ == "__main__":
    main()
