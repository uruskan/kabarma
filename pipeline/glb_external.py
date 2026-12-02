"""GLB'ye gomulu dokulari yanindaki dosyalara cikarir, GLB'de uri ile anar (doku repoda bir kez durur).

Godot 'Extract Textures' (gltf/embedded_image_handling=1) gomulu goruntuyu <glb adi>_<goruntu adi>.<uzanti> olarak
yanina yazar; ayni goruntu GLB'de de kalinca repoda iki kez durur. Bu betik goruntu baytlarini ayni adla yazar
(var olan .import ve uid korunur), GLB'den bufferView'i atar ve ikili parcayi sikistirir.

Kullanim: python pipeline/glb_external.py <dosya.glb> [...]
"""
import json
import os
import struct
import sys

EXT = {"image/jpeg": ".jpg", "image/png": ".png", "image/webp": ".webp"}


def _read(path):
    raw = open(path, "rb").read()
    assert raw[:4] == b"glTF", path
    jl = struct.unpack("<I", raw[12:16])[0]
    j = json.loads(raw[20:20 + jl])
    o = 20 + jl
    binc = b""
    if o < len(raw):
        bl = struct.unpack("<I", raw[o:o + 4])[0]
        binc = raw[o + 8:o + 8 + bl]
    return j, binc


def _write(path, j, binc):
    js = json.dumps(j, separators=(",", ":")).encode()
    js += b" " * ((4 - len(js) % 4) % 4)
    binc += b"\0" * ((4 - len(binc) % 4) % 4)
    chunks = struct.pack("<I", len(js)) + b"JSON" + js
    if binc:
        chunks += struct.pack("<I", len(binc)) + b"BIN\0" + binc
    open(path, "wb").write(b"glTF" + struct.pack("<II", 2, 12 + len(chunks)) + chunks)


def externalize(path):
    j, binc = _read(path)
    images = j.get("images", [])
    if not any("bufferView" in im for im in images):
        return 0
    d, stem = os.path.dirname(path), os.path.splitext(os.path.basename(path))[0]
    views = j["bufferViews"]
    drop = set()
    for i, im in enumerate(images):
        if "bufferView" not in im:
            continue
        bv = views[im["bufferView"]]
        o = bv.get("byteOffset", 0)
        data = binc[o:o + bv["byteLength"]]
        mime = im.get("mimeType") or "image/png"
        name = f"{stem}_{im.get('name') or i}{EXT.get(mime, '.png')}"
        open(os.path.join(d, name), "wb").write(data)
        drop.add(im.pop("bufferView"))
        im["mimeType"] = mime
        im["uri"] = name
    # Kalan bufferView'leri yeni ikili parcaya sikistir, dizinleri yeniden esle.
    remap, nviews, nbin = {}, [], bytearray()
    for k, bv in enumerate(views):
        if k in drop:
            continue
        o = bv.get("byteOffset", 0)
        nbin += b"\0" * ((4 - len(nbin) % 4) % 4)
        nb = dict(bv, byteOffset=len(nbin))
        nbin += binc[o:o + bv["byteLength"]]
        remap[k] = len(nviews)
        nviews.append(nb)
    j["bufferViews"] = nviews
    for a in j.get("accessors", []):
        if "bufferView" in a:
            a["bufferView"] = remap[a["bufferView"]]
        sp = a.get("sparse")
        if sp:
            sp["indices"]["bufferView"] = remap[sp["indices"]["bufferView"]]
            sp["values"]["bufferView"] = remap[sp["values"]["bufferView"]]
    j["buffers"] = [{"byteLength": len(nbin)}] if nbin else []
    _write(path, j, bytes(nbin))
    return len(drop)


if __name__ == "__main__":
    for p in sys.argv[1:]:
        before = os.path.getsize(p)
        n = externalize(p)
        print(f"{p}: {n} goruntu disari, {before // 1024} KB -> {os.path.getsize(p) // 1024} KB")
