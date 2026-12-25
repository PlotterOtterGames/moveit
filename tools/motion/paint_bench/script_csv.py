"""fake_sender's scripted painter, cycle after cycle without waiting, as a text file for PaintBench.cs: how often are its circle and its line read as a circle and a line?
    python script_csv.py <out.csv> [cycles, default 30] [seed] [noise, share of the picture's width, default 0.003 as fake_sender's]
bench.sh <out.csv> then prints the kinds (30 cycles = 30 Circle 30 Line)."""
import os
import random
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, '..'), os.path.join(HERE, '..', '..', '..', 'motion-service-py')]
import fake_sender as fs  # noqa: E402
from hand_replay import Tracks, hand_points, paint_map  # noqa: E402
from prep import resting  # noqa: E402
from wand_replay import COCO, WR  # noqa: E402

W, H, FPS = 1280, 720, 30.0


def people(cycles, noise):
    """The script's 17 joints (picture px) at every camera picture."""
    t0, prev, out = 0.0, {}, []
    for _ in range(cycles):
        for _, seconds, target in fs.PAINT:
            n0, n1 = int(np.ceil(t0 * FPS)), int(np.ceil((t0 + seconds) * FPS))
            for n in range(n0, n1):
                joints, near = fs.frame_joints(prev, target, n / FPS - t0)
                k = np.array([j[:4] for j in fs.to_person(joints, noise=noise, near=near).joints], np.float64)
                out.append((n / FPS, k))
            t0, prev = t0 + seconds, fs.end_state(target)
    return out


def main():
    cycles = int(sys.argv[2]) if len(sys.argv) > 2 else 30
    random.seed(int(sys.argv[3]) if len(sys.argv) > 3 else 1)
    frames = people(cycles, float(sys.argv[4]) if len(sys.argv) > 4 else 0.003)
    n = len(frames)
    xy, vis, t = np.full((n, 33, 2), np.nan), np.zeros((n, 33), np.float32), np.array([f[0] for f in frames])
    for i, (_, k) in enumerate(frames):
        xy[i, COCO, 0], xy[i, COCO, 1], vis[i, COCO] = k[:, 0] * W, k[:, 1] * H, k[:, 3]
    run = dict(xy=xy, vis=vis, t=t, size=(W, H))
    tr = Tracks(run)
    pts = hand_points(run, tr, 'arm0.1')
    with open(sys.argv[1], 'w') as o:
        for i in range(n):
            for k in range(2):
                if np.isfinite(tr.unit[i]) and np.all(np.isfinite(pts[i, k])):
                    q = paint_map(pts[i, k], tr, i)
                    o.write(f"S,{k},{t[i]:.5f},{q[0]:.2f},{q[1]:.2f},{vis[i, WR[k]]:.3f},{int(resting(tr, i, k))}\n")
                    o.write(f"R,{k},{t[i]:.5f},{q[0]:.2f},{q[1]:.2f},1,0\n")


main()
