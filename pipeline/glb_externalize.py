"""GLB'deki gomulu gorselleri yanina dosya olarak cikarir ve GLB'yi bu dosyalara (uri) baglanacak sekilde yeniden paketler.

Ana oturum karari (1 Aralik 2026): her doku repoda tek kopya, GLB'nin yaninda harici dosya; Godot onu VRAM sikistirmali,
mipmapli ice aktarir. GLB ayni gorseli bir daha tasimaz.

  python -I pipeline/glb_externalize.py yol/model.glb [...]
Gorsel adi: <glb adi>_<gorsel adi ya da sirasi>.<jpg|png>. Zaten harici olan gorseller oldugu gibi kalir.
"""
import json, os, struct, sys

EXT = {"image/jpeg": ".jpg", "image/png": ".png", "image/webp": ".webp"}


def _pad(b, ch=b"\x00"):
    return b + ch * ((4 - len(b) % 4) % 4)


def has_embedded(path):
    data = open(path, "rb").read(20 + 4 * 1024 * 1024)
    ln = struct.unpack_from("<I", data, 12)[0]
    js = json.loads(data[20:20 + ln].decode("utf-8"))
    return any("bufferView" in im for im in js.get("images", []))


def externalize(path, reuse_existing=False):
    data = open(path, "rb").read()
    magic, ver, _ = struct.unpack_from("<III", data, 0)
    assert magic == 0x46546C67, path
    off, js, binc = 12, None, b""
    while off < len(data):
        ln, typ = struct.unpack_from("<II", data, off)
        chunk = data[off + 8: off + 8 + ln]
        if typ == 0x4E4F534A:
            js = json.loads(chunk.decode("utf-8"))
        elif typ == 0x004E4942:
            binc = chunk
        off += 8 + ln
    imgs = js.get("images", [])
    if not any("bufferView" in im for im in imgs):
        return 0
    stem = os.path.splitext(os.path.basename(path))[0]
    d = os.path.dirname(path)
    views = js["bufferViews"]
    textures = js.get("textures", [])
    normal_imgs = set()
    for mat in js.get("materials", []):
        nt = mat.get("normalTexture")
        if isinstance(nt, dict) and "index" in nt:
            ti = nt["index"]
            if 0 <= ti < len(textures) and "source" in textures[ti]:
                normal_imgs.add(textures[ti]["source"])
    existing_files = set(os.listdir(d)) if reuse_existing else set()
    drop = set()
    used = set()
    for i, im in enumerate(imgs):
        if "bufferView" not in im:
            continue
        bv = views[im["bufferView"]]
        raw = binc[bv.get("byteOffset", 0): bv.get("byteOffset", 0) + bv["byteLength"]]
        ext = EXT.get(im.get("mimeType", ""), ".png")
        raw_nm = im.get("name") or str(i)
        nm = "".join(c if c.isalnum() or c in "_-" else "_" for c in raw_nm)
        reused = None
        if reuse_existing:
            for cand_nm in (raw_nm, nm):
                for cand_ext in (ext, ".png", ".jpg", ".jpeg", ".webp"):
                    cand = f"{stem}_{cand_nm}{cand_ext}"
                    if cand in existing_files and cand not in used:
                        reused = (cand, cand_ext)
                        break
                if reused:
                    break
        if reused:
            fn, ext = reused
            used.add(fn)
        else:
            is_normal = i in normal_imgs or any(tok in nm.lower() for tok in ("normal", "nor_gl", "_nrm"))
            pil = None
            has_alpha = False
            if ext == ".png":
                import io
                from PIL import Image
                pil = Image.open(io.BytesIO(raw))
                if pil.mode == "P" and "transparency" in pil.info:
                    pil = pil.convert("RGBA")
                if pil.mode in ("RGBA", "LA", "PA"):
                    has_alpha = pil.getchannel("A").getextrema()[0] < 255
            # Opak renk ve puruzluluk/metal haritalari JPG (kayipli, ~4-10 kat kucuk); normal haritasi ve gercek alfali dokular (yaprak) kayipsiz PNG kalir.
            to_jpg = ext == ".png" and not is_normal and not has_alpha
            if to_jpg:
                ext = ".jpg"
            fn = f"{stem}_{nm}{ext}"
            while fn in used:
                fn = f"{stem}_{nm}_{i}{ext}"
            used.add(fn)
            out_p = os.path.join(d, fn)
            if to_jpg:
                pil.convert("RGB").save(out_p, "JPEG", quality=90, optimize=True)
            elif pil is not None:
                pil.convert("RGBA" if has_alpha else "RGB").save(out_p, "PNG", optimize=True)
            else:
                open(out_p, "wb").write(raw)
        drop.add(im["bufferView"])
        imgs[i] = {k: v for k, v in im.items() if k not in ("bufferView", "mimeType")}
        imgs[i]["uri"] = fn
        imgs[i]["mimeType"] = "image/jpeg" if ext in (".jpg", ".jpeg") else ("image/webp" if ext == ".webp" else "image/png")
    # BIN'i kalan bufferView'larla yeniden kur
    remap, newbin, newviews = {}, b"", []
    for i, bv in enumerate(views):
        if i in drop:
            continue
        raw = binc[bv.get("byteOffset", 0): bv.get("byteOffset", 0) + bv["byteLength"]]
        newbin = _pad(newbin)
        nbv = dict(bv)
        nbv["byteOffset"] = len(newbin)
        newbin += raw
        remap[i] = len(newviews)
        newviews.append(nbv)
    js["bufferViews"] = newviews
    for acc in js.get("accessors", []):
        if "bufferView" in acc:
            acc["bufferView"] = remap[acc["bufferView"]]
        sp = acc.get("sparse")
        if sp:
            sp["indices"]["bufferView"] = remap[sp["indices"]["bufferView"]]
            sp["values"]["bufferView"] = remap[sp["values"]["bufferView"]]
    newbin = _pad(newbin)
    js["buffers"] = [{"byteLength": len(newbin)}] if newbin else []
    jb = _pad(json.dumps(js, separators=(",", ":")).encode("utf-8"), b" ")
    out = struct.pack("<II", len(jb), 0x4E4F534A) + jb
    if newbin:
        out += struct.pack("<II", len(newbin), 0x004E4942) + newbin
    open(path, "wb").write(struct.pack("<III", 0x46546C67, 2, 12 + len(out)) + out)
    return len(drop)


if __name__ == "__main__":
    for p in sys.argv[1:]:
        print(f"{p}: {externalize(p)} gorsel disari")
