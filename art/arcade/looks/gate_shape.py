"""The opening of the ride's gate as one line (cv2; run with the motion service's python): a body in a shape, big-headed as the riders are. -> gate_shape.json"""
import json
import os

import cv2
import numpy as np

S = 200           # dots a metre
W, H = 6.0, 3.6


def body(im, x, arms, grow=0.10):
    """arms: ((elbow, hand) left, (elbow, hand) right), from the middle of the shoulders."""
    p = lambda q: (int((x + q[0] * 1.12 + W / 2) * S), int((H - 0.45 - (q[1] - 0.45) * 1.12) * S))
    sh = 1.32
    cv2.circle(im, p((0, sh + 0.36)), int((0.265 + grow) * 1.12 * S), 255, -1)
    cv2.line(im, p((0, sh - 0.06)), p((0, 0.45)), 255, int(2 * (0.17 + grow) * 1.12 * S))
    for s, (e, h) in zip((-1, 1), arms):
        a, b, c = p((s * 0.13, sh - 0.02)), p((e[0], sh + e[1])), p((h[0], sh + h[1]))
        t = int(2 * (0.055 + grow) * 1.12 * S)
        cv2.line(im, a, b, 255, t)
        cv2.line(im, b, c, 255, t)
        cv2.circle(im, c, int((0.085 + grow) * 1.12 * S), 255, -1)


im = np.zeros((int(H * S), int(W * S)), np.uint8)
body(im, -1.12, (((-0.38, 0.16), (-0.70, 0.44)), ((0.38, 0.16), (0.70, 0.44))), 0.040)
body(im, 1.12, (((-0.38, 0.16), (-0.70, 0.44)), ((0.38, 0.16), (0.70, 0.44))), 0.040)
# where the car goes through
cv2.rectangle(im, (int((W / 2 - 1.50) * S), int((H - 0.80) * S)), (int((W / 2 + 1.50) * S), int((H + 0.2) * S)), 255, -1)
im = cv2.GaussianBlur(im, (0, 0), 9)
im = ((im > 127) * 255).astype(np.uint8)
im[-3:] = 0
cs, _ = cv2.findContours(im, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
out = []
for c in cs:
    c = c[:, 0, :].astype(float)
    if len(c) < 200:
        continue
    k = np.exp(-0.5 * (np.arange(-12, 13) / 5.0) ** 2)
    k /= k.sum()
    q = np.stack([np.convolve(np.r_[c[-12:, i], c[:, i], c[:12, i]], k, "valid") for i in (0, 1)], 1)[::7]
    out.append([[round(x / S - W / 2, 4), round(H - y / S, 4)] for x, y in q])
json.dump(out, open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "gate_shape.json"), "w"))
print(len(out), [len(o) for o in out])
