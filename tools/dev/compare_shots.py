"""Before/after screenshots of the PlayMode tests: the difference per picture, and side-by-side sheets to look at.

    python compare_shots.py <before dir> <after dir> <out dir> [name prefixes...]
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

before, after, out = (Path(p) for p in sys.argv[1:4])
prefixes = sys.argv[4:] or [""]
out.mkdir(parents=True, exist_ok=True)
rows = []
for b in sorted(before.glob("*.png")):
    if not any(b.name.startswith(p) for p in prefixes):
        continue
    a = after / b.name
    if not a.exists():
        print(f"{b.name}: no after")
        continue
    x = np.asarray(Image.open(b).convert("RGB"), dtype=np.int16)
    y = np.asarray(Image.open(a).convert("RGB"), dtype=np.int16)
    if x.shape != y.shape:
        print(f"{b.name}: sizes differ {x.shape} {y.shape}")
        continue
    d = np.abs(x - y).max(axis=2)
    changed = float((d > 24).mean() * 100)
    print(f"{b.name:40s} mean diff {float(np.abs(x - y).mean()):5.2f}, pixels changed {changed:5.1f} %")
    rows.append((b.name, x, y, d))

# sheets: before | after | the difference (white where a pixel changed by more than 24 levels), 4 rows a sheet
for s in range(0, len(rows), 4):
    chunk = rows[s:s + 4]
    w = 620
    h = int(chunk[0][1].shape[0] * w / chunk[0][1].shape[1])
    sheet = Image.new("RGB", (w * 3, (h + 18) * len(chunk)), (20, 20, 20))
    draw = ImageDraw.Draw(sheet)
    for i, (name, x, y, d) in enumerate(chunk):
        top = i * (h + 18)
        draw.text((4, top + 2), f"{name}: before | after | changed", fill=(255, 255, 255))
        for j, img in enumerate((x, y, np.repeat(((d > 24) * 255)[:, :, None], 3, axis=2))):
            pic = Image.fromarray(img.astype(np.uint8)).resize((w, h))
            sheet.paste(pic, (j * w, top + 18))
    sheet.save(out / f"sheet_{s // 4:02d}.png")
print(f"{len(rows)} compared, sheets in {out}")
