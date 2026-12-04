"""Pikturo!'s brush with the hand in front of the body against beside it, on real box recordings (2026-11-21; the user:
"the painting works great if I stand on the left and draw on the right side; it doesn't work great where the hand is on
top of my body").

    python tools/motion/paint_body.py <teacher.npz> <run.jsonl|run.npz> ... [--point arm0.1] [--vis 0.3,0.5]

hand_replay.py's mirror of the brush (PaintGame.HandHud on the paper, HandPresence, HandInterpolator with the 0.25 s fit,
CursorRope) on the box engine's output for a recorded clip, against MediaPipe's heavy model on six crops a frame (the
teacher). Each game frame is put in a class by where the teacher's wrist is:

- body: in front of the torso (between the shoulders' and hips' outer x, widened by 0.1 torso lengths, from 0.1 below the
  hips up to the shoulders) or of the head (within 0.35 torso lengths of the shoulders' middle in x, up to 0.8 above them);
- beside: anywhere else on the paper.

Per class: the share of the hand's time on the paper, how often the brush is gone (the hand lost: no usable sample for
0.3 s), jumps a minute (as hand_replay), the error (median, 90th percentile, share over a quarter torso = 120 px), and
false rests a minute: StrokeRecorder's rest (the cursor within 0.05 torso lengths for 0.3 s: the stroke ends and settles)
where the reference moved more than 0.1 torso lengths in the same 0.3 s (a stroke cut in two by the camera, not by the
hand). `--vis` replays HandPresence's thresholds (found, kept) differently.
"""
import argparse
import os

import numpy as np

from hand_replay import Interp, Tracks, at, hand_points, paint_map, reference
from wand_replay import GAME_FPS, HIP, LATENCY, SH, WR, load_run

U = 480.0   # HUD px per torso length on the paper


class Presence:
    def __init__(self, found=0.5, keep=0.3, grace=0.3):
        self.found, self.keep, self.grace = found, keep, grace
        self.seen, self.last = False, -10.0

    def tracked(self, now):
        return self.seen and now - self.last <= self.grace

    def sample(self, vis, now):
        if vis < (self.keep if self.tracked(now) else self.found):
            return False
        self.seen, self.last = True, now
        return True


def brush(run, tracks, kind, gate=True, found=0.5, keep=0.3, grace=0.3, hold=None):
    """The brush every game frame per hand: (moment, HUD px) or None (lost). `hold` = the engine's samples replaced: a
    callable (i, k, q) -> q or None (skip)."""
    t, vis = run['t'], run['vis']
    pts = hand_points(run, tracks, kind)
    cur = [Interp((2.0, 1.4, 2.0), 1.0, 0.0, 0.25) for _ in range(2)]
    pres = [Presence(found, keep, grace), Presence(found, keep, grace)]
    rope = [None, None]
    frames = [[], []]
    valid = np.isfinite(t)
    now, end = t[valid][0] + LATENCY, t[valid][-1] + LATENCY
    i = 0
    while now <= end:
        while i < len(t) and (not valid[i] or t[i] + LATENCY <= now):
            if valid[i] and np.isfinite(tracks.unit[i]):
                for k in range(2):
                    q = pts[i, k]
                    if not np.all(np.isfinite(q)):
                        continue
                    if gate and not pres[k].sample(vis[i, WR[k]], t[i] + LATENCY):
                        continue
                    if not gate:
                        pres[k].sample(1.0, t[i] + LATENCY)
                    cur[k].sample(t[i], paint_map(q, tracks, i) / U, t[i] + LATENCY)
            i += 1
        for k in range(2):
            if not pres[k].tracked(now):
                cur[k].reset()
                rope[k] = None
            if not cur[k].times:
                frames[k].append(None)
                continue
            p = cur[k].evaluate(now, 1 / GAME_FPS) * U
            if rope[k] is None:
                rope[k] = p.copy()
            else:
                d = p - rope[k]
                length = float(np.linalg.norm(d))
                if length > 6.0:
                    rope[k] = rope[k] + d * (1 - 6.0 / length)
            frames[k].append((cur[k].moment(now), rope[k].copy()))
        now += 1 / GAME_FPS
    return frames


def classes(teacher, tracks):
    """(n, 2) 0 = beside the body, 1 = in front of it (torso or head), from the teacher's raw joints."""
    p = tracks.raw
    n = len(p)
    out = np.zeros((n, 2), int)
    u = tracks.unit
    for k in range(2):
        w = p[:, WR[k]]
        sx = p[:, list(SH), 0]
        hx = p[:, list(HIP), 0]
        lo_x = np.minimum(sx.min(1), hx.min(1)) - 0.1 * u
        hi_x = np.maximum(sx.max(1), hx.max(1)) + 0.1 * u
        sy = p[:, list(SH), 1].mean(1)
        hy = p[:, list(HIP), 1].mean(1)
        torso = (w[:, 0] > lo_x) & (w[:, 0] < hi_x) & (w[:, 1] > hy - 0.1 * u) & (w[:, 1] < sy)
        scx = p[:, list(SH), 0].mean(1)
        head = (np.abs(w[:, 0] - scx) < 0.35 * u) & (w[:, 1] >= sy) & (w[:, 1] < sy + 0.8 * u)
        out[:, k] = (torso | head).astype(int)
    return out


def rests(frames, k, radius=0.05 * U, secs=0.3):
    """StrokeRecorder's rests on a hand's frames: the index of each frame where one is found (anchor logic)."""
    found = []
    anchor = None
    a_i = 0
    resting = False
    for j, fr in enumerate(frames[k]):
        if fr is None:
            anchor, resting = None, False
            continue
        pos = fr[1]
        if resting:
            if np.linalg.norm(pos - anchor) > radius:
                resting = False
                anchor, a_i = pos, j
            continue
        if anchor is None or np.linalg.norm(pos - anchor) > radius:
            anchor, a_i = pos, j
        elif (j - a_i) / GAME_FPS >= secs:
            found.append((a_i, j))
            resting = True
    return found


def score(run, teacher, frames, ref, cls, on_paper, t):
    """Per class: hand time on the paper (s), lost share, jumps/min > 40 / 80, err median / p90 / % > 120, false rests/min."""
    res = {c: dict(time=0, lost=0, err=[], steps=[], false_rests=0) for c in (0, 1)}
    for k in range(2):
        prev = None
        for j, fr in enumerate(frames[k]):
            now = t[np.isfinite(t)][0] + LATENCY + j / GAME_FPS
            moment = fr[0] if fr is not None else now - LATENCY - 1 / 30
            i = min(int(np.searchsorted(t, moment)), len(t) - 1)
            if not on_paper[i, k]:
                prev = None
                continue
            c = cls[i, k]
            r = res[c]
            r['time'] += 1
            if fr is None:
                r['lost'] += 1
                prev = None
                continue
            ref_p = at(ref, t, k, moment)
            if ref_p is None:
                prev = None
                continue
            r['err'].append(np.linalg.norm(fr[1] - ref_p))
            if prev is not None:
                r['steps'].append(np.linalg.norm((fr[1] - prev[0]) - (ref_p - prev[1])))
            prev = (fr[1], ref_p)
        for a_i, j in rests(frames, k):
            fa, fj = frames[k][a_i], frames[k][j]
            ra, rj = at(ref, t, k, fa[0]), at(ref, t, k, fj[0])
            if ra is None or rj is None:
                continue
            i = min(int(np.searchsorted(t, fj[0])), len(t) - 1)
            if not on_paper[i, k]:
                continue
            # the reference moved: the hand didn't rest (its farthest point from where the rest began)
            moved = max(np.linalg.norm(at(ref, t, k, frames[k][m][0]) - ra) if frames[k][m] is not None and
                        at(ref, t, k, frames[k][m][0]) is not None else 0 for m in range(a_i, j + 1))
            if moved > 0.1 * U:
                res[cls[i, k]]['false_rests'] += 1
    out = {}
    for c, r in res.items():
        minutes = max(r['time'], 1) / GAME_FPS / 60
        e = np.array(r['err']) if r['err'] else np.array([np.nan])
        s = np.array(r['steps']) if r['steps'] else np.array([0.0])
        out[c] = dict(secs=r['time'] / GAME_FPS, lost=100 * r['lost'] / max(r['time'], 1),
                      j40=np.sum(s > 40) / minutes, j80=np.sum(s > 80) / minutes,
                      err=np.nanmedian(e), p90=np.nanpercentile(e, 90), bad=100 * np.nanmean(e > 120),
                      fr=r['false_rests'] / minutes)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('teacher')
    ap.add_argument('runs', nargs='+')
    ap.add_argument('--point', default='arm0.1')
    ap.add_argument('--vis', default='0.5,0.3', help='HandPresence found,keep; several pairs separated by ;')
    a = ap.parse_args()
    teacher_all = load_run(a.teacher)
    for path in a.runs:
        run = load_run(path)
        n = min(len(run['t']), len(teacher_all['t']))
        run = dict(run, xy=run['xy'][:n], vis=run['vis'][:n], t=run['t'][:n])
        teacher = dict(teacher_all, xy=teacher_all['xy'][:n], vis=np.ones((n, 33)), t=run['t'].copy())
        rt, tt = Tracks(run), Tracks(teacher)
        sure = teacher_all['spread'][:n, list(WR)] < 0.08 * tt.unit[:, None] * teacher['size'][1]
        ref = reference(teacher, tt, a.point, 'paint')
        # the hand raised onto the paper (the paper of PaintGame: 1056 x 792 round the shoulders)
        on_paper = sure & (ref[..., 0] > 432) & (ref[..., 0] < 1488) & (ref[..., 1] > 182) & (ref[..., 1] < 952)
        cls = classes(teacher, tt)
        floor = score(teacher, teacher, brush(teacher, tt, a.point, gate=False), ref, cls, on_paper, run['t'])
        print(f'\n{os.path.basename(path)}  (point {a.point})')
        print(f'  {"":16s} {"where":7s} {"secs":>5s} {"lost%":>6s} {"j>40/min":>9s} {"j>80":>5s} {"err":>5s} {"p90":>5s} '
              f'{"%>120":>6s} {"falseRest/min":>14s}')
        for pair in a.vis.split(';'):
            found, keep = (float(v) for v in pair.split(','))
            s = score(run, teacher, brush(run, rt, a.point, found=found, keep=keep), ref, cls, on_paper, run['t'])
            for c, name in ((0, 'beside'), (1, 'body')):
                r, f = s[c], floor[c]
                print(f'  vis {found:.2f}/{keep:.2f}    {name:7s} {r["secs"]:5.0f} {r["lost"]:6.1f} {r["j40"]:9.1f} '
                      f'{r["j80"]:5.1f} {r["err"]:5.0f} {r["p90"]:5.0f} {r["bad"]:6.1f} {r["fr"]:14.1f}   '
                      f'(floor j40 {f["j40"]:.1f}, rests {f["fr"]:.1f})')


if __name__ == '__main__':
    main()
