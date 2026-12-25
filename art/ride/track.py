"""Lunapark!'s ride (2026-12-25): where it goes, how it lies in its bends, how fast the car is. Plain numpy (Blender, the PC and the game's tests read the same).

Places here: x right, y toward the sea, z up, metres (Unity's x, z, y). The car lies into its bends by itself: up is where the seat would push. After changing WAY look at it:
    python track.py --plan plan.png          (from above, from the side; needs opencv: the motion service's venv)
then the world has to be made again (README.md)."""
import math
import sys

import numpy as np

G = 9.8
STEP = 0.25                     # the way in pieces this long (m)
TOP = 25.6                      # the highest place: where the speed comes from
SLOWEST, PULL = 6.0, 0.50       # over the top; how much of the fall becomes speed
LIFT = 4.6                      # the chain
CAR = 0.0
STAND = 14.0                    # where the car waits


class Loop:
    """A loop standing on the way: its radius, how far it comes out aside (minus: on the left)."""

    def __init__(self, x, y, z, way, r, aside, on=3.0):
        self.at, self.way, self.r, self.aside, self.on = np.array((x, y, z), float), math.radians(way), r, aside, on


# (x, y, height above the sea)
WAY = [
    (62.6, 13.8, 12.6), (54.6, 8.6, 12.6), (45.4, 3.6, 12.6), (36.2, -1.0, 12.7),                                              # the station
    (27.0, -4.8, 14.2), (19.0, -9.5, 17.2), (11.0, -13.6, 20.6), (3.0, -16.4, 23.6), (-5.0, -16.6, 25.4),                     # the lift
    (-11.6, -12.4, 25.6), (-12.6, -5.0, 25.0), (-10.6, 2.4, 21.6), (-8.0, 9.6, 14.8), (-5.4, 16.8, 8.6), (-2.6, 24.4, 5.6),   # the drop toward the sea
    (2.4, 32.0, 5.6), (10.0, 37.8, 8.2), (18.6, 42.0, 11.6), (26.6, 47.6, 13.2),                                              # up and round the wheel's foot
    (29.6, 56.0, 12.2), (24.6, 63.4, 9.2), (15.8, 65.6, 6.6), (6.4, 63.2, 5.9), (-3.0, 59.8, 5.9), (-12.4, 56.6, 7.0), (-21.6, 55.4, 9.6),     # over the paths
    (-30.6, 58.6, 9.2), (-37.4, 65.6, 5.6), (-38.4, 75.4, 4.2), (-33.0, 84.4, 3.2), (-23.6, 90.4, 2.2), (-13.0, 93.4, 1.15), (-2.0, 94.4, 0.80), (8.6, 94.0, 1.25),   # to the beach, through the water
    (18.6, 92.4, 2.6), Loop(29.0, 90.2, 3.2, -8, 6.8, -6.2, 2.0),
    (48.4, 87.6, 4.2), (57.4, 82.0, 6.4), (62.0, 73.0, 9.6), (62.0, 62.6, 12.0),                                              # behind the wheel
    (57.6, 53.6, 12.2), (50.6, 46.4, 9.0), (45.0, 38.4, 6.2), (39.0, 30.2, 5.6), (30.6, 24.4, 7.4), (21.4, 20.6, 9.8), (11.6, 16.6, 9.6),    # hops under the trees
    (1.0, 9.2, 8.8), (-9.4, 5.2, 8.6), (-20.4, 7.0, 9.4), (-30.0, 13.8, 11.2), (-38.6, 21.8, 13.0), (-42.4, 32.2, 12.6),     # under the drop, through the wood
    (-39.6, 42.4, 9.6), (-31.0, 48.0, 6.8), (-20.6, 47.4, 5.8), (-11.4, 41.8, 6.2), (-8.2, 32.2, 7.6), (-12.8, 23.2, 9.6), (-22.4, 20.2, 11.6),      # round the carousel, up
    (-30.6, 25.8, 13.2), (-31.6, 35.4, 14.4), (-24.6, 42.4, 15.0), (-14.8, 42.2, 15.0), (-5.4, 37.0, 14.8), (4.4, 31.8, 14.4),    # and over it
    (15.0, 29.8, 14.0), (26.0, 31.0, 13.6), (37.0, 33.4, 13.4), (48.0, 33.6, 13.2), (58.0, 30.0, 13.0), (64.4, 22.4, 12.7),
]


def spline(P, n=24):
    """Through all of them and round again, even where they stand unevenly (centripetal)."""
    P = np.asarray(P, float)
    out, m = [], len(P)
    for i in range(m):
        a, b, c, d = (P[(i + k) % m] for k in (-1, 0, 1, 2))
        t0 = 0.0
        t1 = t0 + max(1e-3, np.linalg.norm(b - a)) ** 0.5
        t2 = t1 + max(1e-3, np.linalg.norm(c - b)) ** 0.5
        t3 = t2 + max(1e-3, np.linalg.norm(d - c)) ** 0.5
        t = np.linspace(t1, t2, n, endpoint=False)[:, None]
        A1, A2, A3 = (t1 - t) / (t1 - t0) * a + (t - t0) / (t1 - t0) * b, (t2 - t) / (t2 - t1) * b + (t - t1) / (t2 - t1) * c, (t3 - t) / (t3 - t2) * c + (t - t2) / (t3 - t2) * d
        B1, B2 = (t2 - t) / (t2 - t0) * A1 + (t - t0) / (t2 - t0) * A2, (t3 - t) / (t3 - t1) * A2 + (t - t1) / (t3 - t1) * A3
        out.append((t2 - t) / (t2 - t1) * B1 + (t - t1) / (t2 - t1) * B2)
    return np.concatenate(out)


def even(P, step, loop=None):
    d = np.linalg.norm(np.roll(P, -1, 0) - P, axis=1)
    s = np.concatenate([[0], np.cumsum(d)])
    n = int(round(s[-1] / step))
    t = np.arange(n) * s[-1] / n
    Q = np.concatenate([P, P[:1]])
    out = np.stack([np.interp(t, s, Q[:, k]) for k in range(3)], 1)
    return (out, s[-1] / n) if loop is None else (out, s[-1] / n, np.interp(t, s, np.concatenate([loop, loop[:1]])))


def soft(a, sigma):
    """A closed row smoothed; sigma in pieces."""
    n = int(sigma * 3.5)
    k = np.exp(-0.5 * (np.arange(-n, n + 1) / sigma) ** 2)
    k /= k.sum()
    a = np.asarray(a, float)
    one = a.ndim == 1
    if one:
        a = a[:, None]
    q = np.concatenate([a[-n:], a, a[:n]])
    out = np.stack([np.convolve(q[:, j], k, "valid") for j in range(a.shape[1])], 1)
    return out[:, 0] if one else out


class Track:
    def __init__(self, way=None):
        pts, mark = [], []
        for w in way or WAY:
            if isinstance(w, Loop):
                d, side = np.array((math.cos(w.way), math.sin(w.way), 0)), np.array((math.sin(w.way), -math.cos(w.way), 0))
                for k in range(1, 24):
                    a = 2 * math.pi * k / 24
                    pts.append(w.at + d * (w.r * math.sin(a) + w.on * (a / math.pi - 1)) + np.array((0, 0, w.r * (1 - math.cos(a)))) + side * w.aside * (a / (2 * math.pi)))
                    mark.append(1.0)
            else:
                pts.append(np.array(w, float))
                mark.append(0.0)
        n = 24
        P = spline(pts, n)
        inside = np.repeat(mark, n)
        P, _, inside = even(P, STEP, inside)
        P = soft(P, 1.3 / STEP)
        self.P, self.step, self.inside = even(P, STEP, inside)
        self.length = self.step * len(self.P)
        n = len(self.P)
        self.T = np.roll(self.P, -1, 0) - np.roll(self.P, 1, 0)
        self.T /= np.linalg.norm(self.T, axis=1, keepdims=True)
        # how fast: by how far it has fallen; the chain up the lift
        h = self.P[:, 2]
        v = np.sqrt(SLOWEST ** 2 + 2 * G * PULL * np.maximum(0, TOP - h))
        top = int(np.argmax(h))
        self.top = top * self.step
        s = np.arange(n) * self.step
        self.s = s
        self.lift0, self.lift1 = 24.0, self.top - 3.0
        v = np.where(s < self.lift1, LIFT, v)
        self.v = np.maximum(3.0, soft(v, 2.2 / STEP))
        self.curve = (np.roll(self.T, -3, 0) - np.roll(self.T, 3, 0)) / (6 * self.step)
        # up: where the seat pushes. On the way only as far as it bends aside, in the loop all of it
        z = np.array((0, 0, 1.0))
        w = np.clip(soft(np.maximum(0, self.inside), 2.0 / STEP) * 1.6 - 0.3, 0, 1)[:, None]
        aside = self.curve * np.array((1, 1, 0))
        lean = aside * (self.v[:, None] ** 2) * 0.85
        m = np.linalg.norm(lean, axis=1, keepdims=True)
        lean = lean * np.minimum(1, 1.25 * G / np.maximum(1e-6, m))      # (at most ~51 degrees)
        whole = self.curve * (self.v[:, None] ** 2) * 1.6
        up = (lean * (1 - w) + whole * w) + G * z
        up = soft(up / np.linalg.norm(up, axis=1, keepdims=True), 3.0 / STEP)
        up -= self.T * (up * self.T).sum(1, keepdims=True)
        self.U = up / np.linalg.norm(up, axis=1, keepdims=True)
        self.R = np.cross(self.T, self.U)
        self.t = np.concatenate([[0], np.cumsum(self.step / self.v)])

    def at(self, s):
        """(place, right, ahead, up) s metres along."""
        f = (s % self.length) / self.step
        i = int(f) % len(self.P)
        j, f = (i + 1) % len(self.P), f - int(f)
        q = lambda a: a[i] * (1 - f) + a[j] * f
        p, t, u = q(self.P), q(self.T), q(self.U)
        t = t / np.linalg.norm(t)
        r = np.cross(t, u)
        r /= np.linalg.norm(r)
        return p, r, t, np.cross(r, t)

    def view(self, s, behind=4.15, over=2.62, ahead=7.0, high=1.55):
        """Where the game's camera is as the car is at s, what it looks at, which way is up in the picture (RideTrack.View in the game is the same).
        It looks ahead, but never so far off that the two in the car leave their place in the lower half (the loop, the foot of a climb); it leans into a bend a third as much as the car."""
        p, _, _, u = self.at(s - behind)
        q, _, _, w = self.at(s + ahead)
        o, _, t, c = self.at(s)
        z = np.array((0, 0, 1.0))
        unit = lambda b: b / np.linalg.norm(b)
        k = 1 - 0.45 * float(np.clip((c[2] - 0.35) / 0.45, 0, 1))
        e = p + unit(u * k + z * (1 - k)) * over
        far, near = unit(q + unit(w * k + z * (1 - k)) * high - e), unit(o + c * 1.25 - t * 0.42 - e)
        a = math.degrees(math.acos(float(np.clip(far @ near, -1, 1))))
        if a > 0.01:
            b = (a - 2 * math.log(1 + math.exp((a - 16.5) / 2))) / a
            r = math.radians(a)
            far = unit((near * math.sin((1 - b) * r) + far * math.sin(b * r)) / math.sin(r))
        k = 1 - 0.66 * float(np.clip((c[2] - 0.05) / 0.45, 0, 1))
        return e, e + far * 10, unit(c * k + z * (1 - k))

    def title(self, k):
        """The title's camera (from, to, field of view): before the car on the hill's side, the big wheel and the sea behind the two in it; it drifts a little (k 0..1). RideTrack.Title is the same."""
        c, r, t, _ = self.at(STAND)
        z = np.array((0, 0, 1.0))
        f = np.array((r[0], r[1], 0)) / np.hypot(r[0], r[1])
        return c + t * (6.0 + 0.5 * k) - f * (4.2 * (1 - 0.10 * k)) + z * (2.4 + 0.25 * k), c + t * 0.99 + f * 0.62 + z * 1.58, 48.0

    def report(self, land=None):
        P, n = self.P, len(self.P)
        k = np.linalg.norm(self.curve, axis=1)
        bank = np.degrees(np.arcsin(np.clip(self.R[:, 2], -1, 1)))
        print(f"length {self.length:.0f} m, a round {self.t[-1]:.0f} s, top at {self.top:.0f} m ({self.P[:, 2].max():.1f}), lowest {P[:, 2].min():.1f}, v {self.v.min():.1f}..{self.v.max():.1f}, tightest {1 / k.max():.1f} m at {k.argmax() * self.step:.0f}, bank {bank.min():.0f}..{bank.max():.0f}")
        tight = [(int(i * self.step), round(1 / k[i], 1)) for i in range(0, n, 20) if k[i] > 1 / 7.5]
        print("tight", tight)
        # does it pass itself too close? (the camera is 2.8 m over it)
        q = P[::4]
        m = len(q)
        d = q[:, None] - q[None]
        flat, up = np.hypot(d[..., 0], d[..., 1]), np.abs(d[..., 2])
        i, j = np.nonzero((flat < 3.6) & (up < 6.0))
        near = {}
        for a, b in zip(i, j):
            apart = min((a - b) % m, (b - a) % m) * 4 * self.step
            if a < b and apart > 24:
                key = (round(a * 4 * self.step / 6), round(b * 4 * self.step / 6))
                near[key] = min(near.get(key, 99), up[a, b])
        print("over itself", {(k[0] * 6, k[1] * 6): round(float(v), 1) for k, v in near.items()})
        if land is not None:
            g = land(P[:, 0], P[:, 1])
            c = P[:, 2] - g
            low = [(int(i * self.step), round(float(c[i]), 1)) for i in range(0, n, 16) if c[i] < 1.7]
            print("clearance least", round(float(c.min()), 2), low)


def plan(track, path, land=None, spots=()):
    import cv2
    k = 9
    W, H = int(170 * k), int(140 * k)
    img = np.full((H + 420, W, 3), 245, np.uint8)
    X = lambda x: int((x + 85) * k)
    Y = lambda y: int(H - (y + 28) * k)
    if land is not None:
        xs, ys = np.meshgrid((np.arange(W) / k) - 85, (H - np.arange(H)) / k - 28)
        z = land(xs, ys)
        c = np.stack([200 - z * 6, 225 - z * 4, 200 - z * 5], -1)
        c[z < 0.05] = (240, 215, 170)
        img[:H] = np.clip(c, 0, 255)
    for x in range(-80, 81, 20):
        cv2.line(img, (X(x), 0), (X(x), H), (210, 210, 210), 1)
        cv2.putText(img, str(x), (X(x) + 3, H - 6), 0, 0.5, (120, 120, 120), 1)
    for y in range(-20, 111, 20):
        cv2.line(img, (0, Y(y)), (W, Y(y)), (210, 210, 210), 1)
        cv2.putText(img, str(y), (3, Y(y) - 3), 0, 0.5, (120, 120, 120), 1)
    for name, x, y, r in spots:
        cv2.circle(img, (X(x), Y(y)), int(r * k), (90, 160, 90), 2)
        cv2.putText(img, name, (X(x) - 20, Y(y)), 0, 0.5, (40, 110, 40), 1)
    P = track.P
    for i in range(0, len(P) - 1, 2):
        h = P[i, 2] / 26
        c = (int(255 * (1 - h)), 60, int(255 * h))
        cv2.line(img, (X(P[i, 0]), Y(P[i, 1])), (X(P[(i + 2) % len(P), 0]), Y(P[(i + 2) % len(P), 1])), c, 4)
    for s in range(0, int(track.length), 25):
        p, r, t, u = track.at(s)
        cv2.circle(img, (X(p[0]), Y(p[1])), 5, (0, 0, 0), -1)
        cv2.putText(img, f"{s}", (X(p[0]) + 8, Y(p[1]) + 5), 0, 0.5, (0, 0, 0), 1)
    kx = W / track.length
    for i in range(0, len(P) - 1):
        a = (int(i * track.step * kx), H + 400 - int(P[i, 2] * 12))
        cv2.circle(img, a, 1, (40, 40, 200), -1)
        cv2.circle(img, (a[0], H + 400 - int(track.v[i] * 12)), 1, (60, 160, 60), -1)
        if land is not None:
            cv2.circle(img, (a[0], H + 400 - int(max(0, land(P[i, 0], P[i, 1])) * 12)), 1, (90, 120, 90), -1)
    for s in range(0, int(track.length), 50):
        cv2.putText(img, str(s), (int(s * kx), H + 416), 0, 0.45, (0, 0, 0), 1)
    cv2.imwrite(path, img)


if __name__ == "__main__":
    import world_plan
    t = Track()
    t.report(world_plan.land)
    if "--plan" in sys.argv:
        plan(t, sys.argv[sys.argv.index("--plan") + 1], world_plan.land, [(n, x, y, r) for n, x, y, r in world_plan.SPOTS])
