"""The baked garments (baked/*.npz) -> the game: a picture each (Assets/Games/Dress/Art/Wardrobe/<item>.png), all meshes in one file (wardrobe.bytes)
and what's in it (wardrobe.json). Blender's x, y (away), z (up) become Unity's x, z, y."""
import glob
import json
import os
import struct

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Dress", "Art", "Wardrobe")


def fill(p):
    """Colours spread into the empty places between the patches: a smaller copy of the picture never mixes black into an edge."""
    a = p.astype(np.float32)
    on = (a.max(2) > 0).astype(np.float32)[:, :, None]
    levels = [(a * on, on)]
    while levels[-1][0].shape[0] > 1:
        c, w = levels[-1]
        n = c.shape[0] // 2
        levels.append((c.reshape(n, 2, n, 2, 4).sum((1, 3)), w.reshape(n, 2, n, 2, 1).sum((1, 3))))
        c, w = levels[-1]
        levels[-1] = (c / np.maximum(w, 1e-6), (w > 0).astype(np.float32))
    c = levels[-1][0]
    for q, w in levels[-2::-1]:
        c = np.repeat(np.repeat(c, 2, 0), 2, 1)
        c = q * w + c * (1 - w)
    return (c + 0.5).astype(np.uint8)


def lit(name, p):
    """Hair, feathers and thin skirts let light through: the inside of a lock is a deep shade of its colour, never black, a white wing never grey, the
    place under a waistband no dark stripe."""
    more = 0.30 if name.startswith("hair_") or name == "dollhair" else 0.60 if name == "back_angel" else 0.28 if name.startswith("bottom_") else 0.0
    if not more:
        return p
    a = p.astype(np.float32) / 255
    l = np.where(a[:, :, 0] <= 0.04045, a[:, :, 0] / 12.92, ((a[:, :, 0] + 0.055) / 1.055) ** 2.4) * 1.6
    l = (l + more * np.maximum(0, 1 - l) ** 2) / 1.6
    r = np.where(l <= 0.0031308, l * 12.92, 1.055 * np.maximum(l, 1e-6) ** (1 / 2.4) - 0.055)
    a[:, :, 0] = np.where((a[:, :, 3] > 0.5) & (p.max(2) > 0), r, a[:, :, 0])        # (alpha 1: red is the light on the chosen colour)
    return (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)


def one_colour(p, uv, tri):
    """Dark lenses are one colour: all their corners read the same spot (a lens is a fan of thin slivers, and a sliver reads a blurred, smaller copy
    of the picture, with the frame's pink in it)."""
    h, w = p.shape[:2]
    c = uv[tri].mean(1)
    q = p[np.clip(((1 - c[:, 1]) * h).astype(int), 0, h - 1), np.clip((c[:, 0] * w).astype(int), 0, w - 1)].astype(int)
    lens = (q[:, 3] < 128) & (q[:, :3].max(1) < 110)
    a, b, d = uv[tri[:, 0]], uv[tri[:, 1]], uv[tri[:, 2]]
    size = np.abs((b - a)[:, 0] * (d - a)[:, 1] - (b - a)[:, 1] * (d - a)[:, 0]) * lens
    uv = uv.copy()
    uv[np.unique(tri[lens])] = c[size.argmax()]
    return uv


def half(a):
    return np.asarray(a, np.float16)


def measures(P, tie):
    """A top's own: how far down its hem is, half its width there, how far along the arm the sleeve goes (OutfitRenderer shows the player from there on)."""
    import ties
    names = list(ties.TIES)
    on = np.isin(tie, [names.index("arm"), names.index("frill")])
    body, arm = P[~on], P[on]
    hem = -float(np.percentile(body[:, 2], 1))
    along = [ties._arm(p, -1 if p[0] < 0 else 1) for p in arm]
    return dict(hem=round(hem, 3), wide=round(float(np.abs(body[body[:, 2] < 0.10 - hem][:, 0]).max()), 3), sleeve=round(float(np.percentile(along, 99)), 3) if len(along) else 0.0,
                frill=bool((tie == names.index("frill")).any()))


def under_band(P, uv):
    """The hand's breadth of a skirt under its waistband takes its light from just below: the gathers there are dark creases, and a dark dash showed
    wherever the band moved off one."""
    top, src = np.nonzero(P[:, 2] > -0.875)[0], np.nonzero((P[:, 2] <= -0.875) & (P[:, 2] > -0.97))[0]
    if not len(src):
        return uv
    a = np.arctan2(P[:, 0], P[:, 1])
    out = uv.copy()
    for i in top:                       # (the nearest place round the waist, on the same side of the seam)
        d = np.abs((a[src] - a[i] + np.pi) % (2 * np.pi) - np.pi) + 0.6 * np.linalg.norm(uv[src] - uv[i], axis=1)
        out[i] = uv[src[d.argmin()]]
    return out


def skirt(P):
    """A skirt's: down to where it covers the legs all round (its shortest place), half its width there."""
    a = ((np.arctan2(P[:, 0], P[:, 1]) / (2 * np.pi) + 0.5) * 36).astype(int) % 36
    hem = -max(float(P[a == k][:, 2].min()) for k in range(36) if (a == k).any())
    return dict(hem=round(hem, 3), wide=round(float(np.abs(P[np.abs(P[:, 2] + hem) < 0.08][:, 0]).max()), 3), sleeve=0.0)


def main():
    import sys
    sys.path.insert(0, HERE)
    os.makedirs(OUT, exist_ok=True)
    blob, items = bytearray(), []
    files = sorted(glob.glob(os.path.join(HERE, "baked", "*.npz")))
    tris = 0
    for f in files:
        d = np.load(f)
        name = os.path.basename(f)[:-4]
        png = os.path.join(OUT, name + ".png")
        im = Image.fromarray(fill(lit(name, d["picture"])))
        if not os.path.exists(png) or np.any(np.asarray(Image.open(png)) != np.asarray(im)):
            im.save(png)
        it = dict(id=name, pieces=[], shade=-1)
        for n in d["pieces"]:
            g = lambda k: d[n + "/" + k]
            layer, tie, both, alpha, mode, tip = [str(x) for x in g("info")]
            P, N, uv, tri, sway = g("P"), g("N"), g("uv"), g("tri"), g("sway")
            if str(n).endswith(".skirt") and any(str(m).endswith(".band") for m in d["pieces"]):
                uv = under_band(P, uv)
            if name == "face_sunglasses":
                uv = one_colour(d["picture"], uv, tri)
            v = np.zeros(len(P), dtype=[("p", "<f4", 3), ("uv", "<f2", 2), ("s", "<f2", 2), ("b", "u1", 4), ("w", "<f2", 4)])
            v["p"] = P[:, [0, 2, 1]]
            v["uv"] = half(uv)
            v["s"][:, 0] = half(sway)
            v["s"][:, 1] = half(-N[:, 1])               # how much it faces the viewer
            v["b"] = g("bone")
            v["w"] = half(g("weight"))
            assert v.itemsize == 32
            t = tri[:, [0, 2, 1]].astype("<u2")         # Unity shows the side whose corners go round clockwise
            assert len(P) < 65536
            weight = g("weight")
            top = np.bincount(g("bone")[:, 0], weights=np.abs(weight[:, 0]), minlength=32).argmax()
            c = (P.min(0) + P.max(0)) / 2
            it["pieces"].append(dict(name=str(n), layer=layer, ties=tie, both=both == "1", alpha=float(alpha), mode=mode, tip=[float(x) for x in tip.split(",") if x],
                                     corners=len(P), at=len(blob), triangles=len(t), tat=len(blob) + v.nbytes, bone=int(top), middle=[round(float(x), 4) for x in (c[0], c[2], c[1])]))
            if layer == "top":
                it["pieces"][-1].update(measures(P, g("tie")))
            elif layer == "bottom":
                it["pieces"][-1].update(skirt(P))
            if "hem" in it["pieces"][-1]:
                print(n, {k: it["pieces"][-1].get(k) for k in ("hem", "wide", "sleeve", "frill")})
            blob += v.tobytes() + t.tobytes()
            blob += b"\0" * (-len(blob) % 16)
            tris += len(t)
        if "shade" in d:
            it["shade"] = len(blob)
            blob += d["shade"].tobytes()
            blob += b"\0" * (-len(blob) % 16)
        items.append(it)
    with open(os.path.join(OUT, "wardrobe.bytes"), "wb") as f:
        f.write(blob)
    import ties
    with open(os.path.join(OUT, "wardrobe.json"), "w", newline="\n") as f:
        json.dump(dict(bones=ties.BONES, items=items), f, separators=(",", ":"))
    print(len(items), "items,", tris, "triangles,", round(len(blob) / 1e6, 2), "MB of meshes")


main()
