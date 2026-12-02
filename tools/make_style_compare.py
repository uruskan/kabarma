"""4'lu gorsel stil + FPS kiyaslama gridi (progress/polish/style_ab/compare_4way.png)."""
import json
import os
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
OUT_DIR = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "progress" / "polish" / "style_ab"
FONT_BOLD = ROOT / "game" / "assets" / "fonts" / "Barlow" / "BarlowCondensed-Bold.ttf"
FONT_REG = ROOT / "game" / "assets" / "fonts" / "Barlow" / "Barlow-SemiBold.ttf"


def tr_upper(s: str) -> str:
    # Turkce i->İ cevirisi, Ingilizce teknik terimlerdeki (Outline, Painterly) I'yi noktasiz birakir.
    out = s.replace("i", "İ").replace("ı", "I").upper()
    return out.replace("OUTLİNE", "OUTLINE").replace("PAİNTERLY", "PAINTERLY")


def load_font(path: Path, size: int):
    if path.exists():
        return ImageFont.truetype(str(path), size)
    return ImageFont.load_default()


def main():
    metrics_path = OUT_DIR / "metrics.json"
    if not metrics_path.exists():
        print(f"ERROR: {metrics_path} bulunamadi", file=sys.stderr)
        sys.exit(1)

    meta = json.loads(metrics_path.read_text(encoding="utf-8"))
    modes = meta["modes"]
    gpu = meta.get("gpu", "")
    res = meta.get("resolution", "")

    tile_w, tile_h = 1200, 675
    bar_h = 46
    pad = 8
    header_h = 54
    canvas_w = tile_w * 2 + pad * 3
    canvas_h = header_h + (tile_h + bar_h) * 2 + pad * 3

    canvas = Image.new("RGB", (canvas_w, canvas_h), (18, 20, 22))
    draw = ImageDraw.Draw(canvas)

    f_top = load_font(FONT_BOLD, 30)
    f_sub = load_font(FONT_REG, 19)
    f_title = load_font(FONT_BOLD, 25)
    f_stat = load_font(FONT_REG, 20)

    # Ust baslik
    draw.rectangle([0, 0, canvas_w, header_h], fill=(24, 27, 30))
    draw.text((18, 10), "KABARMA — 4'LÜ GÖRSEL STİL + FPS KARŞILAŞTIRMASI", fill=(244, 240, 232), font=f_top)
    info = f"{gpu}   ·   {res}   ·   VSync Kapalı (120 kare ort.)"
    bbox = draw.textbbox((0, 0), info, font=f_sub)
    draw.text((canvas_w - (bbox[2] - bbox[0]) - 18, 16), info, fill=(176, 184, 190), font=f_sub)

    for idx, m in enumerate(modes[:4]):
        col = idx % 2
        row = idx // 2
        x0 = pad + col * (tile_w + pad)
        y0 = header_h + pad + row * (tile_h + bar_h + pad)

        # Baslik seridi
        bar_bg = (32, 38, 44) if idx == 0 else (36, 33, 30)
        draw.rectangle([x0, y0, x0 + tile_w, y0 + bar_h], fill=bar_bg)
        accent = (86, 168, 230) if idx == 0 else (218, 146, 78) if idx == 1 else (186, 118, 214) if idx == 2 else (112, 198, 128)
        draw.rectangle([x0, y0, x0 + 6, y0 + bar_h], fill=accent)

        draw.text((x0 + 16, y0 + 9), tr_upper(m["Label"]), fill=(246, 242, 234), font=f_title)

        delta = m.get("DeltaMs", 0.0)
        delta_str = "taban" if idx == 0 else f"{delta:+.2f} ms"
        stat = f"{m['Fps']:.1f} FPS   ·   {m['AvgMs']:.2f} ms  (p95 {m['P95Ms']:.2f} ms)   ·   {delta_str}"
        sb = draw.textbbox((0, 0), stat, font=f_stat)
        draw.text((x0 + tile_w - (sb[2] - sb[0]) - 14, y0 + 12), stat, fill=accent, font=f_stat)

        # Goruntu
        img_path = OUT_DIR / m["Image"]
        if img_path.exists():
            im = Image.open(img_path).convert("RGB").resize((tile_w, tile_h), Image.Resampling.LANCZOS)
            canvas.paste(im, (x0, y0 + bar_h))

        # Ince cerceve
        draw.rectangle([x0, y0, x0 + tile_w - 1, y0 + bar_h + tile_h - 1], outline=(58, 64, 70), width=1)

    out_path = OUT_DIR / "compare_4way.png"
    canvas.save(out_path, optimize=True)
    print(f"WROTE {out_path} ({canvas_w}x{canvas_h})")


if __name__ == "__main__":
    main()
