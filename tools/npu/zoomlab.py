"""Does the pose model place the hands better when it sees the upper body bigger? (2026-11-21, for Pikturo!'s precise
way; the user: "see if we can [add] another mode in the drawing game with more precise hand tracking")

    python tools/npu/zoomlab.py <clip.mjpg> <run.npz> <teacher.npz> --model full|lite [--zooms 0,3.2,2.8] [--every 2]

The landmark model always gets a 256 x 256 crop; MediaPipe's crop holds the whole body (1.25 x the circle round it), so
a hand is ~10 px of it at 3-4 m. Here the same model gets, besides the crop the engine used (`<run.npz>`, a tracklab run
of the same clip), a crop of the upper body only: a square `zoom` torso lengths wide round a point a quarter of the way
from the shoulders' middle to the hips' middle, turned like the engine's (zoom 0 = the engine's own crop, the control).
Positions come out of the model as in the engine (regression, refined on the heatmap), and are scored against the
teacher (MediaPipe's heavy model on six crops a frame): the error in torso lengths, its share over 0.15 / 0.25, the
shake (the frame-to-frame change against the teacher's), the visibility and the pose score; per joint group and per
place of the hand (in front of the body or beside it).

Runs in WSL with the RKNN venv like tracklab.py (LiteRT runs MediaPipe's original models).
"""
import argparse
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import blazepose  # noqa: E402
from tracklab import Clip, litert_runner, refine  # noqa: E402

SH, EL, WR, HIP = (11, 12), (13, 14), (15, 16), (23, 24)


def run_model(run, image, roi):
    crop = blazepose.crop(image, roi)
    out = blazepose.by_name(run('landmarks', crop))
    raw = out['landmarks'].reshape(blazepose.NUM_LANDMARKS, 5).astype(np.float32)
    heat = out['heatmap'].reshape(out['heatmap'].shape[-3:])
    if heat.shape[0] == blazepose.NUM_LANDMARKS:
        heat = heat.transpose(1, 2, 0)
    xy = refine(raw[:, :2] / blazepose.LM_SIZE, heat.astype(np.float32))
    m = blazepose.crop_matrix(roi)
    pic = (xy * blazepose.LM_SIZE) @ m[:, :2].T + m[:, 2]
    vis = 1 / (1 + np.exp(-np.clip(raw[:, 3], -30, 30)))
    score = float(np.asarray(out['flag']).reshape(-1)[0])
    return pic[:33], vis[:33], score


def zoom_roi(base, xy, zoom, down=0.25):
    sh = xy[list(SH)].mean(0)
    hp = xy[list(HIP)].mean(0)
    torso = float(np.linalg.norm(sh - hp))
    c = sh + (hp - sh) * down
    return float(c[0]), float(c[1]), zoom * torso, float(base[3])


def place(xy, k):
    """1 = the wrist in front of the torso or the head, 0 = beside (as tools/motion/paint_body.py, in picture px)."""
    sh, hp = xy[list(SH)], xy[list(HIP)]
    u = float(np.linalg.norm(sh.mean(0) - hp.mean(0)))
    w = xy[WR[k]]
    lo, hi = min(sh[:, 0].min(), hp[:, 0].min()) - 0.1 * u, max(sh[:, 0].max(), hp[:, 0].max()) + 0.1 * u
    sy, hy = sh[:, 1].mean(), hp[:, 1].mean()     # picture y down: the hips below (bigger y)
    torso = lo < w[0] < hi and sy < w[1] < hy + 0.1 * u
    head = abs(w[0] - sh[:, 0].mean()) < 0.35 * u and sy - 0.8 * u < w[1] <= sy
    return int(torso or head), u


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('clip')
    ap.add_argument('run', help="a tracklab run of the clip (its crops are the control)")
    ap.add_argument('teacher')
    ap.add_argument('--model', default='full')
    ap.add_argument('--models', default='/mnt/d/rknn/work')
    ap.add_argument('--zooms', default='0,3.4,3.0,2.6')
    ap.add_argument('--down', type=float, default=0.25)
    ap.add_argument('--every', type=int, default=1)
    ap.add_argument('--out')
    a = ap.parse_args()
    run = litert_runner(os.path.join(a.models, a.model), 4)
    clip = Clip(a.clip)
    base = np.load(a.run)
    teacher = np.load(a.teacher)
    ref = teacher['tta_xy']
    spread = teacher['tta_spread']
    zooms = [float(z) for z in a.zooms.split(',')]
    n = min(len(clip), len(base['t']), len(ref))
    res = {z: dict(xy=np.full((n, 33, 2), np.nan), vis=np.full((n, 33), np.nan), score=np.full(n, np.nan)) for z in zooms}
    where = np.full((n, 2), -1)
    unit = np.full(n, np.nan)
    size_t = []
    for f in range(0, n, a.every):
        if not base['found'][f] or not np.all(np.isfinite(base['roi'][f])) or not np.all(np.isfinite(ref[f, :25])):
            continue
        image = clip.rgb(f)
        rx = base['xy'][f, :33]
        for k in range(2):
            where[f, k], unit[f] = place(ref[f], k)
        size_t.append(base['roi'][f, 2] / unit[f])
        for z in zooms:
            roi = tuple(float(v) for v in base['roi'][f]) if z == 0 else zoom_roi(base['roi'][f], rx, z, a.down)
            pic, vis, score = run_model(run, image, roi)
            res[z]['xy'][f], res[z]['vis'][f], res[z]['score'][f] = pic, vis, score
        if f % 300 == 0:
            print(f'  frame {f}/{n}', flush=True)
    print(f'{os.path.basename(a.clip)} {a.model}: the engine\'s crop is {np.median(size_t):.2f} torso lengths wide (median)')
    groups = (('wrists', WR), ('elbows', EL), ('shoulders', SH))
    idx = np.arange(0, n, a.every)
    where_s, unit_s, ref_s = where[idx], unit[idx], ref[idx, :33]
    for z in zooms:
        r = {k: v[idx] for k, v in res[z].items()}
        e = np.linalg.norm(r['xy'] - ref_s, axis=-1) / unit_s[:, None]
        sure = spread[idx, :33] / unit_s[:, None] < 0.08
        # shake: the step from one scored frame to the next against the teacher's step
        step = np.linalg.norm(np.diff(r['xy'] - ref_s, axis=0), axis=-1) / unit_s[1:, None]
        line = f'  zoom {z if z else "engine":>6}  score<0.5 {100 * np.nanmean(r["score"] < 0.5):4.1f}%'
        print(line)
        for name, js in groups:
            for c, cname in ((None, 'all'), (0, 'beside'), (1, 'body')):
                vals, steps, vis = [], [], []
                for k, j in enumerate(js):
                    m = np.isfinite(e[:, j]) & sure[:, j]
                    if c is not None:
                        m &= where_s[:, k] == c
                    vals.append(e[m, j])
                    vis.append(r['vis'][m, j])
                    ms = m[1:] & m[:-1] & np.isfinite(step[:, j])
                    steps.append(step[ms, j])
                v, s, vv = np.concatenate(vals), np.concatenate(steps), np.concatenate(vis)
                if len(v) < 10 or (name != 'wrists' and c is not None):
                    continue
                print(f'    {name:9s} {cname:6s} n={len(v):5d} err med {np.median(v):.3f} p90 {np.percentile(v, 90):.3f} '
                      f'>0.15 {100 * np.mean(v > 0.15):4.1f}% >0.25 {100 * np.mean(v > 0.25):4.1f}%  '
                      f'shake med {np.median(s):.4f} p90 {np.percentile(s, 90):.4f}  vis<0.5 {100 * np.mean(vv < 0.5):4.1f}%')
    if a.out:
        np.savez_compressed(a.out, zooms=np.array(zooms), where=where, unit=unit,
                            **{f'xy_{i}': res[z]['xy'] for i, z in enumerate(zooms)},
                            **{f'vis_{i}': res[z]['vis'] for i, z in enumerate(zooms)},
                            **{f'score_{i}': res[z]['score'] for i, z in enumerate(zooms)})


if __name__ == '__main__':
    main()
