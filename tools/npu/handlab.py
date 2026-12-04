"""MediaPipe Holistic's hand tracking (what The Link runs) on a recorded box clip, driven by a pose run's landmarks:
the hand ROI from the pose's wrist, pinky and index (x 2.7), the re-crop model (hand_recrop) finding the hand in it,
tracking from the last frame's hand landmarks while they agree with the re-crop, the hand landmark model on a 224 crop.

    python tools/npu/handlab.py <clip.mjpg> <pose run .npz (f_xy, f_vis)> <out.npz> [--model full|lite] [--first N --last M]

In WSL with the RKNN venv (LiteRT); the models are Holistic's, copied from The Link's MediaPipe files to
D:/rknn/work/hand (2026-11-17: at 3-4 m in evening light the hand flag stayed ~0 on every hand checked; 2026-11-21: the
close-up check for Pikturo!'s precise way).
"""
import argparse
import math
import os
import sys
import time

import cv2
import numpy as np

sys.path.insert(0, '/mnt/d/Projects/moveit/tools/npu')
from tracklab import Clip  # noqa: E402

HAND = {0: (15, 17, 19), 1: (16, 18, 20)}   # pose wrist, pinky, index per side (the person's left, right)


def norm_angle(a):
    return a - 2 * math.pi * math.floor((a + math.pi) / (2 * math.pi))


def transform(rect, scale, shift_y, square_long=True):
    """RectTransformationCalculator on a pixel rect (cx, cy, w, h, rotation)."""
    cx, cy, w, h, r = rect
    # shift along the rect's own y axis (rotated)
    cx += -h * shift_y * math.sin(r)
    cy += h * shift_y * math.cos(r)
    if square_long:
        w = h = max(w, h)
    return (cx, cy, w * scale, h * scale, r)


def crop_matrix(rect, size):
    """2 x 3: output pixel (u, v) of a size x size crop -> picture pixel (the rotated rect, like blazepose.crop_matrix)."""
    cx, cy, w, h, r = rect
    c, s = math.cos(r), math.sin(r)
    sx, sy = w / size, h / size
    half = size / 2
    return np.array([[c * sx, -s * sy, cx - c * sx * half + s * sy * half],
                     [s * sx, c * sy, cy - s * sx * half - c * sy * half]], np.float32)


def crop(image, rect, size):
    m = crop_matrix(rect, size)
    return cv2.warpAffine(image, m, (size, size), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP,
                          borderMode=cv2.BORDER_REPLICATE)


def project(points, rect, size):
    m = crop_matrix(rect, size)
    return points @ m[:, :2].T + m[:, 2]


def roi_from_pose(wrist, pinky, index):
    middle = (2 * index + pinky) / 3
    size = 2 * float(np.linalg.norm(middle - wrist))
    r = norm_angle(math.pi / 2 - math.atan2(-(middle[1] - wrist[1]), middle[0] - wrist[0]))
    return transform((middle[0], middle[1], size, size, r), 2.7, -0.1)


def roi_from_recrop(kp):
    c, e = kp[0], kp[1]
    size = 2 * float(np.linalg.norm(e - c))
    r = norm_angle(-math.pi / 2 - math.atan2(-(e[1] - c[1]), e[0] - c[0]))
    return transform((c[0], c[1], size, size, r), 1.0, -0.1)


PARTIAL = [0, 1, 2, 3, 5, 6, 9, 10, 13, 14, 17, 18]


def roi_from_landmarks(lm, scale=2.0):
    """HandLandmarksToRectCalculator on the stable subset, then x 2 (hand_landmark_landmarks_to_roi)."""
    p = lm[PARTIAL]
    w0 = p[0]
    mid = (p[4] + p[8]) / 2          # partial 4 = index MCP (5), partial 8 = ring MCP (13)
    mid = (mid + p[6]) / 2           # partial 6 = middle MCP (9)
    r = norm_angle(math.pi / 2 - math.atan2(-(mid[1] - w0[1]), mid[0] - w0[0]))
    lo, hi = p.min(0), p.max(0)
    c0 = (lo + hi) / 2
    rev = -r
    d = p - c0
    proj = np.stack([d[:, 0] * math.cos(rev) - d[:, 1] * math.sin(rev), d[:, 0] * math.sin(rev) + d[:, 1] * math.cos(rev)], 1)
    plo, phi = proj.min(0), proj.max(0)
    pc = (plo + phi) / 2
    cx = pc[0] * math.cos(r) - pc[1] * math.sin(r) + c0[0]
    cy = pc[0] * math.sin(r) + pc[1] * math.cos(r) + c0[1]
    w, h = phi - plo
    return transform((cx, cy, w, h, r), scale, -0.1)


def rect_close(a, b, rot_deg=40, trans=0.2, scale=0.4):
    """RoiTrackingCalculator's rect requirements (approximate): rotation, centre distance relative to size, size."""
    dr = abs(norm_angle(a[4] - b[4]))
    if dr > math.radians(rot_deg):
        return False
    size = max(a[2], a[3])
    if np.hypot(a[0] - b[0], a[1] - b[1]) > trans * size:
        return False
    if abs(max(b[2], b[3]) / size - 1) > scale:
        return False
    return True


def inside(points, rect, margin=-0.2):
    """Every point within the rect grown by margin (negative = shrunk)."""
    cx, cy, w, h, r = rect
    c, s = math.cos(-r), math.sin(-r)
    d = points - [cx, cy]
    u = d[:, 0] * c - d[:, 1] * s
    v = d[:, 0] * s + d[:, 1] * c
    hw, hh = w / 2 * (1 + margin), h / 2 * (1 + margin)
    return bool(np.all(np.abs(u) <= hw) and np.all(np.abs(v) <= hh))


class Models:
    def __init__(self, folder, model='full', threads=4):
        from ai_edge_litert.interpreter import Interpreter
        self.recrop = Interpreter(model_path=os.path.join(folder, 'hand_recrop.tflite'), num_threads=threads)
        self.recrop.allocate_tensors()
        self.lm = Interpreter(model_path=os.path.join(folder, f'hand_landmark_{model}.tflite'), num_threads=threads)
        self.lm.allocate_tensors()
        outs = self.lm.get_output_details()
        self.lm_out = {d['name']: d['index'] for d in outs}

    def run_recrop(self, image):
        it = self.recrop
        it.set_tensor(it.get_input_details()[0]['index'], (image.astype(np.float32) / 255.0)[None])
        it.invoke()
        return it.get_tensor(it.get_output_details()[0]['index']).reshape(2, 2)

    def run_landmarks(self, image):
        it = self.lm
        it.set_tensor(it.get_input_details()[0]['index'], (image.astype(np.float32) / 255.0)[None])
        it.invoke()
        lm = it.get_tensor(self.lm_out['Identity']).reshape(21, 3)
        flag = float(it.get_tensor(self.lm_out['Identity_1']).reshape(-1)[0])
        hand = float(it.get_tensor(self.lm_out['Identity_2']).reshape(-1)[0])
        world = it.get_tensor(self.lm_out['Identity_3']).reshape(21, 3)
        return lm, flag, hand, world


class HandTracker:
    def __init__(self, models, min_flag=0.5, min_wrist_vis=0.1, track=True):
        self.m = models
        self.min_flag = min_flag
        self.min_wrist_vis = min_wrist_vis
        self.track = track
        self.prev = None          # previous frame's landmarks (pixels) when found

    def step(self, image, wrist, pinky, index, wrist_vis):
        out = dict(found=False, flag=0.0, lm=None, roi=None, source='none', recrop=None, pose_roi=None)
        if wrist_vis < self.min_wrist_vis or not np.all(np.isfinite([wrist, pinky, index])):
            self.prev = None
            return out
        pose_roi = roi_from_pose(wrist, pinky, index)
        out['pose_roi'] = pose_roi
        kp = self.m.run_recrop(crop(image, pose_roi, 256))
        kp = project(kp, pose_roi, 256)
        rec = roi_from_recrop(kp)
        out['recrop'] = rec
        roi, source = rec, 'recrop'
        if self.track and self.prev is not None:
            prev_roi = roi_from_landmarks(self.prev)
            if rect_close(prev_roi, rec) and inside(self.prev, rec, -0.2):
                roi, source = prev_roi, 'track'
        lm, flag, hand, world = self.m.run_landmarks(crop(image, roi, 224))
        pts = project(lm[:, :2], roi, 224)
        out.update(flag=flag, roi=roi, source=source, handed=hand)
        if flag >= self.min_flag:
            out.update(found=True, lm=pts)
            self.prev = pts
        else:
            self.prev = None
        return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('clip')
    ap.add_argument('pose')
    ap.add_argument('out')
    ap.add_argument('--model', default='full')
    ap.add_argument('--first', type=int, default=0)
    ap.add_argument('--last', type=int, default=None)
    ap.add_argument('--no-track', action='store_true')
    a = ap.parse_args()
    clip = Clip(a.clip)
    pose = np.load(a.pose)
    xy, vis = pose['f_xy'], pose['f_vis']
    n = len(clip) if a.last is None else min(len(clip), a.last)
    models = Models('/mnt/d/rknn/work/hand', a.model)
    trackers = [HandTracker(models, track=not a.no_track), HandTracker(models, track=not a.no_track)]
    lm = np.full((n, 2, 21, 2), np.nan, np.float32)
    flag = np.zeros((n, 2), np.float32)
    found = np.zeros((n, 2), bool)
    source = np.zeros((n, 2), np.int8)
    rois = np.full((n, 2, 5), np.nan, np.float32)
    t0 = time.time()
    for f in range(a.first, n):
        image = clip.rgb(f)
        for side in (0, 1):
            w, p, i = HAND[side]
            r = trackers[side].step(image, xy[f, w], xy[f, p], xy[f, i], vis[f, w])
            flag[f, side] = r['flag']
            found[f, side] = r['found']
            source[f, side] = {'none': 0, 'recrop': 1, 'track': 2}[r['source']]
            if r['roi'] is not None:
                rois[f, side] = r['roi']
            if r['found']:
                lm[f, side] = r['lm']
        if f % 300 == 0:
            print(f'{f}/{n} {time.time() - t0:.0f} s', flush=True)
    np.savez_compressed(a.out, lm=lm, flag=flag, found=found, source=source, roi=rois, t=clip.times[:n])
    print('found', found[a.first:].mean(0), 'tracked', (source[a.first:] == 2).mean(0))


if __name__ == '__main__':
    main()
