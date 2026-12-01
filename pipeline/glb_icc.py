"""GLB icindeki JPEG'lerden ICC profil bolumlerini (APP2) atar: Godot 4.7 Blender'in ICC'li JPEG'ini cozemiyor
(yaratik_rig.py'deki duzeltmenin ayni, baska betikler icin modul)."""
import json, struct


def strip_icc(jpeg):
    out = bytearray(jpeg[:2])
    i = 2
    while i < len(jpeg) - 4:
        if jpeg[i] != 0xFF:
            out += jpeg[i:]
            break
        m = jpeg[i + 1]
        if m == 0xDA:
            out += jpeg[i:]
            break
        ln = int.from_bytes(jpeg[i + 2:i + 4], "big")
        seg = jpeg[i:i + 2 + ln]
        if not (m == 0xE2 and jpeg[i + 4:i + 15] == b"ICC_PROFILE"):
            out += seg
        i += 2 + ln
    return bytes(out)


def repack(path):
    raw = open(path, "rb").read()
    jl = struct.unpack("<I", raw[12:16])[0]
    j = json.loads(raw[20:20 + jl])
    bin_data = raw[20 + jl + 8:]
    img_views = {im["bufferView"] for im in j.get("images", []) if "bufferView" in im and im.get("mimeType") == "image/jpeg"}
    new_bin = bytearray()
    for bi, bv in enumerate(j["bufferViews"]):
        off, ln = bv.get("byteOffset", 0), bv["byteLength"]
        chunk = bin_data[off:off + ln]
        if bi in img_views:
            chunk = strip_icc(chunk)
        while len(new_bin) % 4:
            new_bin.append(0)
        bv["byteOffset"] = len(new_bin)
        bv["byteLength"] = len(chunk)
        new_bin += chunk
    while len(new_bin) % 4:
        new_bin.append(0)
    j["buffers"][0]["byteLength"] = len(new_bin)
    js = json.dumps(j, separators=(",", ":")).encode()
    js += b" " * ((4 - len(js) % 4) % 4)
    total = 12 + 8 + len(js) + 8 + len(new_bin)
    open(path, "wb").write(b"glTF" + struct.pack("<II", 2, total) + struct.pack("<I", len(js)) + b"JSON" + js
                           + struct.pack("<I", len(new_bin)) + b"BIN\x00" + bytes(new_bin))
