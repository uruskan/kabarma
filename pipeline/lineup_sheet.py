"""canli: tek tek cizimlerden etiketli dizi sayfalari (sayfa basina en cok 8, yaratik basina 480 px).

  python pipeline/lineup_sheet.py <liste.json> <cikti_klasoru>

Liste lineup_render.py'nin listesidir; her ogede id, name, model (H3.1 metin / H3.5 metin / H3.5 gorsel), h (oyun boyu, m), group, out.
Gruplar sayfa sinirinda bolunur (sayfa gruba gore dolar). Cikti: dizi_<n>.png.
"""
import json, os, sys
from PIL import Image, ImageDraw, ImageFont

items = json.load(open(sys.argv[1], encoding="utf-8-sig"))
out_dir = sys.argv[2]
CELL, COLS, LABEL = 480, 4, 70
try:
    font = ImageFont.truetype("arial.ttf", 26); small = ImageFont.truetype("arial.ttf", 20)
except OSError:
    font = small = ImageFont.load_default()

pages, cur, grp = [], [], None
for it in items:
    if not os.path.exists(it["out"]):
        continue
    if cur and (len(cur) == 8 or it["group"] != grp):
        pages.append(cur); cur = []
    cur.append(it); grp = it["group"]
if cur:
    pages.append(cur)

for n, page in enumerate(pages, 1):
    rows = (len(page) + COLS - 1) // COLS
    sheet = Image.new("RGB", (COLS * CELL, rows * (CELL + LABEL)), (235, 235, 238))
    d = ImageDraw.Draw(sheet)
    for i, it in enumerate(page):
        x, y = (i % COLS) * CELL, (i // COLS) * (CELL + LABEL)
        sheet.paste(Image.open(it["out"]).convert("RGB").resize((CELL, CELL)), (x, y))
        h = f" · {it['h']:.2f} m" if it.get("h") else ""
        d.text((x + 12, y + CELL + 6), it["name"], fill=(20, 20, 20), font=font)
        d.text((x + 12, y + CELL + 38), f"{it['model']}{h}", fill=(90, 90, 90), font=small)
    p = os.path.join(out_dir, f"dizi_{n}.png")
    sheet.save(p, optimize=True)
    print(p, len(page))
