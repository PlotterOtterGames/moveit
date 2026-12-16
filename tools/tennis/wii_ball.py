"""Tenis!'s ball after Wii Sports' tennis (2026-12-06), in Python: the reference for BallPhysics and LaunchSpeed.

Three things, one per command:

  wii        Wii Sports' own ball step (240 steps a second, decimetres; numbers in docs/wii-tennis.md) on a few of its
             rally shots hit from its baseline: how fast, how high, where they land and when they reach the far baseline.
  shots      Tenis!'s shots with the new flight (a mirror of TennisBall.cs: keep the two in step) against the old flight:
             launch, apex, when and how high the other player meets the ball, at a few paces.
  calibrate  Fits TennisMatch.LaunchSpeed: for each kind of shot, from where it is usually hit, the launch speed under the
             new flight that reaches the other player when the old flight's nominal speed did (at pace 1), as
             launch = a * nominal + b (LaunchSpeed multiplies that by TennisMatch.Quicker).

  motion-service-py/.venv/Scripts/python tools/tennis/wii_ball.py shots
"""
import math
import sys

R = 0.033            # the ball's radius (m)
STEP = 1 / 120       # BallPhysics.Step
HOME = 12.6          # TennisMatch.HomeDepth


def net_height(x):
    k = min(1.0, abs(x) / (5.485 + 0.914))
    return 0.914 + (1.07 - 0.914) * k * k


# ------------------------------------------------------------------------------------------------ the new flight (C#)

class New:
    """A mirror of BallPhysics (TennisBall.cs) since 2026-12-06."""
    name = "new"
    G = 12.44                    # Gravity
    DRAG = 0.336                 # Drag
    SPIN_DECAY = 1.2             # SpinDecay
    LIFT = 0.72                  # Lift
    LIFT_REACH = 12.5            # LiftReach
    BACKSPIN_TURN = math.radians(75.0)
    E = 0.68                     # Restitution
    MU = 0.2                     # Friction

    @staticmethod
    def accel(p, v, s, ts):
        a = [0.0, -New.G * ts * ts, 0.0]
        speed = math.sqrt(v[0] ** 2 + v[1] ** 2 + v[2] ** 2)
        along = math.hypot(v[0], v[2])
        if s == 0 or speed < 0.05 or along < 1e-3:
            return a
        push = New.LIFT * ts * abs(s) * speed
        if v[2] * p[2] < 0:
            k = 1 - min(1.0, abs(p[2]) / New.LIFT_REACH)
            push *= k * k
        down = [v[1] * v[0] / along / speed, -along / speed, v[1] * v[2] / along / speed]
        if s > 0:
            return [a[i] + down[i] * push for i in range(3)]
        lift, on = math.cos(New.BACKSPIN_TURN), math.sin(New.BACKSPIN_TURN)
        return [a[i] - down[i] * push * lift + v[i] * push * on / speed for i in range(3)]

    @staticmethod
    def drift(p, v, a, k, t):
        e = math.exp(-k * t)
        f = (1 - e) / k
        return ([p[i] + a[i] / k * t + (v[i] - a[i] / k) * f for i in range(3)],
                [a[i] / k + (v[i] - a[i] / k) * e for i in range(3)])

    @staticmethod
    def step(p, v, s, pace=1.0):
        """One step: (position, velocity, spin, bounced)."""
        ts = min(1.0, pace)
        k = New.DRAG * ts
        a = New.accel(p, v, s, ts)
        q, w = New.drift(p, v, a, k, STEP)
        s2 = s * math.exp(-New.SPIN_DECAY * ts * STEP)
        if q[1] < R and w[1] < 0:
            lo, hi = 0.0, STEP
            for _ in range(16):
                m = (lo + hi) / 2
                if New.drift(p, v, a, k, m)[0][1] > R:
                    lo = m
                else:
                    hi = m
            q, w = New.drift(p, v, a, k, hi)
            q[1] = R
            fall, along = -w[1], math.hypot(w[0], w[2])
            loss = min(along, New.MU * fall * (1 - 0.6 * max(-1.0, min(1.0, s2))))
            keep = (along - loss) / along if along > 1e-5 else 0.0
            w = [w[0] * keep, fall * New.E, w[2] * keep]
            s2 *= 0.4
            if w[1] < 0.6 * ts:
                w = [w[0] * 0.9, 0.0, w[2] * 0.9]
            return q, w, s2, True
        return q, w, s2, False


class Old:
    """BallPhysics before 2026-12-06: no drag, gravity changed by the spin, half the fall kept at a bounce, the pace a
    time scale at every pace."""
    name = "old"

    @staticmethod
    def g(s):
        return 9.81 * (1 + (0.45 if s >= 0 else 0.22) * s)

    @staticmethod
    def step(p, v, s, pace=1.0):
        g = Old.g(s) * pace * pace
        q = [p[0] + v[0] * STEP, p[1] + v[1] * STEP - 0.5 * g * STEP * STEP, p[2] + v[2] * STEP]
        w = [v[0], v[1] - g * STEP, v[2]]
        if q[1] < R and w[1] < 0:
            q[1] = R
            up = 0.44 + 0.08 * s if s < 0 else 0.5 + 0.04 * s
            keep = 0.76 + 0.06 * s if s < 0 else 0.8 + 0.08 * s
            return q, [w[0] * keep, -w[1] * up, w[2] * keep], s * 0.4, True
        return q, w, s, False


def fly(model, start, v, s, pace=1.0, bounces=2, seconds=8.0):
    """The path as (time, position, velocity, bounces so far)."""
    p, v, t, n = list(start), list(v), 0.0, 0
    path = [(0.0, p, v, 0)]
    while t < seconds:
        p, v, s, bounced = model.step(p, v, s, pace)
        t += STEP
        n += bounced
        path.append((t, p, v, n))
        if n >= bounces:
            break
    return path


def land(model, start, v, s):
    """Where and when it first lands, and how high it crosses the net (None if it doesn't)."""
    net = None
    prev = start
    for t, p, w, n in fly(model, start, v, s, bounces=1):
        if net is None and (prev[2] < 0) != (p[2] < 0):
            k = -prev[2] / (p[2] - prev[2])
            net = (prev[1] + (p[1] - prev[1]) * k, prev[0] + (p[0] - prev[0]) * k)
        prev = p
        if n >= 1:
            return t, p, net
    return None, prev, net


def aim(model, start, to, speed, s, clearance):
    """BallPhysics.Aim: the launch at `speed` along the court that lands on `to`, slowed until it clears the net."""
    dx, dz = to[0] - start[0], to[2] - start[2]
    dist = max(0.5, math.hypot(dx, dz))
    ux, uz = dx / dist, dz / dist
    crosses = (start[2] < 0) != (to[2] < 0)
    speed = max(2.0, speed)
    v = None
    for _ in range(60):
        lo, hi = -15.0, 40.0
        for _ in range(40):
            vy = (lo + hi) / 2
            t, p, net = land(model, start, (ux * speed, vy, uz * speed), s)
            if (p[0] - start[0]) * ux + (p[2] - start[2]) * uz < dist:
                lo = vy
            else:
                hi = vy
        v = (ux * speed, (lo + hi) / 2, uz * speed)
        t, p, net = land(model, start, v, s)
        if not crosses or net is None or net[0] - R >= net_height(net[1]) + clearance:
            return v
        speed *= 0.96
    return v


def contact(path, side):
    """TennisMatch.ContactAt with the player's home depth: where the receiver meets the ball after its bounce."""
    for t, p, v, n in path:
        if n == 0:
            continue
        if n >= 2:
            break
        deep = p[2] * side
        if (deep >= HOME - 0.2 and 0.3 <= p[1] <= 1.7) or (v[1] <= 0 and p[1] <= 1.05) or deep >= 15.5:
            return t, p, v
    return None


# --------------------------------------------------------------------------------------------------- the commands

def wii():
    """Wii's own step on its rally shots (launch per step, up per step) from 11.8 m behind the net at 1 m."""
    for name, speed, up, spin in (("weak drive", 0.91, 0.19, 0.0), ("medium drive", 1.15, 0.16, 0.0),
                                  ("strong drive", 1.40, 0.15, 0.0), ("medium, topspin", 1.15, 0.16, 0.35),
                                  ("lob", 0.60, 0.50, 0.0)):
        p, v, w = [0.0, 10.0, 118.0], [0.0, up, -speed], spin
        t, bounced, apex, out = 0, 0, 10.0, {}
        while t < 2400:
            v = [c * 0.9986 for c in v]
            v[1] -= 0.00216
            sp = math.sqrt(sum(c * c for c in v))
            if w:
                k = 5.73 * w * sp / 1000
                if v[2] * p[2] < 0:
                    k *= (1 - min(1.0, abs(p[2]) / 125)) ** 2
                h = math.hypot(v[0], v[2])
                d = [v[1] * v[0] / h / sp, -h / sp, v[1] * v[2] / h / sp]
                v = [v[i] + k * d[i] for i in range(3)]
                w *= 0.995
            p = [p[i] + v[i] for i in range(3)]
            t += 1
            if not bounced:
                apex = max(apex, p[1])
            if p[1] < 0.33 and v[1] < 0:
                if bounced:
                    break
                fall, h = -v[1], math.hypot(v[0], v[2])
                loss = min(h, 0.2 * fall)
                v = [v[0] * (h - loss) / h, fall * 0.75, v[2] * (h - loss) / h]
                bounced, w = 1, w * 0.4
                out["bounce"] = (t / 240, -p[2] / 10)
            if bounced and p[2] <= -118 and "base" not in out:
                out["base"] = (t / 240, p[1] / 10, math.hypot(v[0], v[2]) * 24)
        b = out["bounce"]
        line = f"{name:16s} launch {speed * 24:4.1f} m/s, up {up * 24:4.1f}: apex {apex / 10:.2f} m, bounces {b[1]:+.1f} m at {b[0]:.2f} s"
        if "base" in out:
            base = out["base"]
            line += f", at the far baseline {base[0]:.2f} s, {base[1]:.2f} m high, {base[2]:.1f} m/s"
        print(line)


SHOTS = {
    # kind: (from, target (x, z), spin, clearance, nominal speeds)  (from TennisMatch: SpeedFor, DepthFor, SpinFor,
    # ClearanceFor and the serves' numbers)
    "Flat": ((0.5, 1.0, -12.6), (0.0, 8.2), (0.0, 10.4), 0.15, 0.45, (13, 21)),
    "Topspin": ((0.5, 1.0, -12.6), (0.0, 8.8), (0.0, 10.6), 0.75, 0.9, (12, 20)),
    "Slice": ((0.5, 1.0, -12.6), (0.0, 7.0), (0.0, 9.0), -0.7, 0.25, (10.5, 15.5)),
    "Volley": ((0.5, 1.2, -4.6), (0.0, 6.5), (0.0, 9.5), 0.0, 0.3, (12, 18)),
    "Smash": ((0.5, 2.4, -6.0), (0.0, 6.0), (0.0, 8.0), 0.1, 0.1, (23, 26)),
    "Serve": ((0.5, 1.9, -12.4), (2.0, 5.5), (2.0, 5.5), 0.3, 0.4, (14, 20)),
    "PowerServe": ((0.5, 1.9, -12.4), (2.0, 5.5), (2.0, 5.5), 0.05, 0.15, (20, 23)),
}
FIT = {"Flat": (0.922, 6.0), "Topspin": (0.669, 11.17), "Slice": (0.618, 9.06), "Volley": (0.968, 3.07),
       "Smash": (0.989, 2.62), "Serve": (0.842, 8.14), "PowerServe": (0.987, 4.77)}
QUICKER = 1.05   # TennisMatch.Quicker


def meet(model, start, target, speed, spin, clearance, pace=1.0):
    """Launch (TennisMatch.Launch), then where the other player meets it."""
    harder = max(1.0, pace) if model is New else 1.0
    v = aim(model, start, (target[0], 0.0, target[1]), speed * harder, spin, clearance)
    if model is New:
        v = [c * min(1.0, pace) for c in v]
    else:
        v = [c * pace for c in v]
    path = fly(model, start, v, spin, pace)
    apex = max(p[1] for t, p, w, n in path if n == 0)
    return v, apex, contact(path, 1.0 if target[1] > 0 else -1.0)


def shots():
    for kind, (start, t0, t1, spin, clearance, noms) in SHOTS.items():
        for target, nominal in ((t0, noms[0]), (t1, noms[1])):
            for pace in (0.85, 1.0, 1.35):
                row = []
                for model in (Old, New):
                    speed = nominal if model is Old else QUICKER * (FIT[kind][0] * nominal + FIT[kind][1])
                    v, apex, c = meet(model, start, target, speed, spin, clearance, pace)
                    met = f"met {c[0]:.2f} s, {c[1][1]:.2f} m high, {math.hypot(c[2][0], c[2][2]):4.1f} m/s" if c else "not met"
                    row.append(f"{model.name}: {math.hypot(v[0], v[2]):4.1f} m/s, apex {apex:.2f} m, {met}")
                print(f"{kind:10s} {nominal:4.1f} pace {pace:.2f} | " + " | ".join(row))


def calibrate():
    for kind, (start, t0, t1, spin, clearance, noms) in SHOTS.items():
        fitted = []
        for target, nominal in ((t0, noms[0]), (t1, noms[1])):
            old = meet(Old, start, target, nominal, spin, clearance)[2][0]
            lo, hi = nominal * 0.8, nominal * 2.6
            for _ in range(22):
                mid = (lo + hi) / 2
                c = meet(New, start, target, mid, spin, clearance)[2]
                if c is None or c[0] > old:
                    lo = mid
                else:
                    hi = mid
            fitted.append((nominal, hi))
            print(f"{kind:10s} nominal {nominal:4.1f}: the old flight meets it at {old:.2f} s; the new one launched at {hi:.1f} m/s")
        (n0, l0), (n1, l1) = fitted
        a = (l1 - l0) / (n1 - n0)
        print(f"   -> launch = {a:.3f} * nominal + {l0 - a * n0:.2f}")


if __name__ == "__main__":
    {"wii": wii, "shots": shots, "calibrate": calibrate}[sys.argv[1] if len(sys.argv) > 1 else "shots"]()
