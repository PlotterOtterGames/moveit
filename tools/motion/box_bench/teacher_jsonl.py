"""The heavy teacher of a box clip (tools/npu/tracklab.py's .npz: MediaPipe's heavy pose model on six crops a frame) as
a recording in the box's .jsonl format, COCO's 17 joints, so the C# benches can read it beside the box's own run:

    motion-service-py/.venv/Scripts/python tools/motion/box_bench/teacher_jsonl.py D:/rknn/bench/routine-20261101.heavy.teacher.npz out.jsonl

A joint's visibility is 1 where the six crops agree (their spread under 0.08 of a torso), 0.2 where they don't, 0 on
frames without the person; "t" counts from the box run's first frame (1800000000000 ms), frame by frame as the clip.
"""
import json
import sys

import numpy as np

COCO = [0, 2, 5, 7, 8, 11, 12, 13, 14, 15, 16, 23, 24, 25, 26, 27, 28]


def main(src, dst):
    d = np.load(src)
    xy, t, w, h = d['tta_xy'], d['t'] - d['t'][0], int(d['size'][0]), int(d['size'][1])
    spread = d['tta_spread'] if 'tta_spread' in d.files else np.zeros(xy.shape[:2])
    found = d['found'] if 'found' in d.files else np.ones(len(t), bool)
    with open(dst, 'w') as f:
        for i in range(len(t)):
            line = {'v': 1, 'src': 'teacher', 't': 1800000000000 + int(round(t[i] * 1000)), 'f': i, 'w': w, 'h': h, 'people': []}
            p = xy[i]
            if found[i] and np.all(np.isfinite(p[[11, 12, 23, 24]])):
                torso = np.linalg.norm((p[11] + p[12]) / 2 - (p[23] + p[24]) / 2)
                k = []
                for j in COCO:
                    vis = 1.0 if spread[i, j] < 0.08 * torso else 0.2
                    k += [round(float(p[j, 0]) / w, 5), round(float(p[j, 1]) / h, 5), 0.0, vis]
                line['people'].append({'id': 0, 'score': 1.0, 'k': k})
            f.write(json.dumps(line, separators=(',', ':')) + '\n')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
