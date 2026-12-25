"""A box recording of somebody drawing, and the heavy teacher on the same pictures, as one text file for PaintBench.cs (Pikturo!'s own code runs on it).
    python prep.py <teacher.npz> <run.jsonl> <out.csv>
S,hand,capture time,x,y,visibility,resting    what the box's model said (px on the paper, 480 a torso length)
R,hand,capture time,x,y,on paper,over body    where the hand really was (the teacher, smoothed both ways)"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from hand_replay import Tracks, hand_points, paint_map, reference  # noqa: E402
from paint_body import classes  # noqa: E402
from wand_replay import EL, SH, WR, load_run  # noqa: E402


def resting(tr, i, k):
    f = tr.fast[i]
    s, e, w = f[SH[k]], f[EL[k]], f[WR[k]]
    if not np.all(np.isfinite([s, e, w])):
        return False
    ang = lambda v: np.degrees(np.arccos(np.clip(-v[1] / max(np.linalg.norm(v), 1e-9), -1, 1)))
    return ang(e - s) < 35 and ang(w - e) < 35 and np.linalg.norm(w - s) >= 0.85 * tr.unit[i]


def main():
    teacher_all, run = load_run(sys.argv[1]), load_run(sys.argv[2])
    n = min(len(run['t']), len(teacher_all['t']))
    run = dict(run, xy=run['xy'][:n], vis=run['vis'][:n], t=run['t'][:n])
    teacher = dict(teacher_all, xy=teacher_all['xy'][:n], vis=np.ones((n, 33)), t=run['t'].copy())
    rt, tt = Tracks(run), Tracks(teacher)
    sure = teacher_all['spread'][:n, list(WR)] < 0.08 * tt.unit[:, None] * teacher['size'][1]
    ref = reference(teacher, tt, 'arm0.1', 'paint')
    on = sure & (ref[..., 0] > 432) & (ref[..., 0] < 1488) & (ref[..., 1] > 182) & (ref[..., 1] < 952)
    cls = classes(teacher, tt)
    pts = hand_points(run, rt, 'arm0.1')
    t = run['t']
    with open(sys.argv[3], 'w') as o:
        for i in range(n):
            if not np.isfinite(t[i]):
                continue
            for k in range(2):
                if np.isfinite(rt.unit[i]) and np.all(np.isfinite(pts[i, k])):
                    q = paint_map(pts[i, k], rt, i)
                    o.write(f"S,{k},{t[i]:.5f},{q[0]:.2f},{q[1]:.2f},{run['vis'][i, WR[k]]:.3f},{int(resting(rt, i, k))}\n")
                if np.all(np.isfinite(ref[i, k])):
                    o.write(f"R,{k},{t[i]:.5f},{ref[i, k, 0]:.2f},{ref[i, k, 1]:.2f},{int(on[i, k])},{int(cls[i, k])}\n")


if __name__ == '__main__':
    main()
