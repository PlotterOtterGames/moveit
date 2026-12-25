// Zana!'s wand on real hands (2026-12-24): the drawn wand against where the heavy teacher saw the hand, on the user's own recordings
// (paint_bench/prep.py's csv: 480 px a torso length round the shoulders). bench.sh runs it.
//   lag     how late the drawn wand is behind the moving hand (ms, from the camera's picture to the game's frame; the camera and the AI are 50 of them)
//   slow    the same for slow, careful moves (0.4 .. 1.2 torso lengths a second)
//   still   how far it wanders a second on the screen while the hand is held still (px, median)
//   jumps   steps the hand didn't make, > 40 px on the screen, a minute;  uneven: a moving wand's step against the hand's own (%, median, 90th)
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
using MoveIt.Motion; using NUnit.Framework; using UnityEngine;

public sealed class WandBench
{
    const float U = 480f, Latency = 0.05f;
    struct S { public double T; public Vector2 P; public float Vis; }
    struct R { public double T; public Vector2 P; }

    sealed class Way { public string Name; public Func<HandInterpolator> Track; public Vector2 Px = new Vector2(560, 560); public float Fps = 60, Ahead, Rope, Vis = 0.45f; public Vector2 Unit = Vector2.one; }

    static readonly Way[] Ways =
    {
        // the wand until now: screens (768 x 654 px a torso length), a camera frame behind, 30 frames a second
        new Way { Name = "today's wand", Track = () => new HandInterpolator(1f, 4f, 4f) { Margin = 1f, MaxExtrapolation = 0.08f }, Px = new Vector2(768, 654.5f), Unit = new Vector2(0.4f, 0.606f), Fps = 30 },
        new Way { Name = "today's, 60 fps", Track = () => new HandInterpolator(1f, 4f, 4f) { Margin = 1f, MaxExtrapolation = 0.08f }, Px = new Vector2(768, 654.5f), Unit = new Vector2(0.4f, 0.606f) },
        new Way { Name = "gloves", Track = () => new HandInterpolator(1.2f, 3f, 3f) { Margin = 0f, MaxExtrapolation = 0.06f } },
        new Way { Name = "quick rope 4", Track = () => new HandInterpolator(2f, 6f, 3f) { Margin = 0f, MaxExtrapolation = 0.05f }, Rope = 4 },
        new Way { Name = "quick rope 4 sure", Track = () => new HandInterpolator(2f, 6f, 3f) { Margin = 0f, MaxExtrapolation = 0.05f }, Rope = 4, Vis = 0.6f },
        new Way { Name = "quick ahead 15 rope 5", Track = () => new HandInterpolator(2f, 6f, 3f) { Margin = 0f, MaxExtrapolation = 0.05f, AheadUnit = 1f }, Ahead = 0.015f, Rope = 5, Vis = 0.6f },
        new Way { Name = "quick ahead 25 rope 5", Track = () => new HandInterpolator(2f, 6f, 3f) { Margin = 0f, MaxExtrapolation = 0.05f, AheadUnit = 1f }, Ahead = 0.025f, Rope = 5, Vis = 0.6f },
        new Way { Name = "quicker rope 5 sure", Track = () => new HandInterpolator(3f, 8f, 4f) { Margin = 0f, MaxExtrapolation = 0.05f }, Rope = 5, Vis = 0.6f },
        new Way { Name = "quicker glide .07 rope 6", Track = () => new HandInterpolator(4f, 10f, 4f) { Margin = 0f, MaxExtrapolation = 0.07f }, Rope = 6, Vis = 0.6f },
        new Way { Name = "margin -.5 rope 6", Track = () => new HandInterpolator(3f, 8f, 4f) { Margin = -0.5f, MaxExtrapolation = 0.07f }, Rope = 6, Vis = 0.6f },
    };

    static float Med(List<float> v, float q = 0.5f) { if (v.Count == 0) return float.NaN; v.Sort(); return v[Math.Min(v.Count - 1, (int)(q * v.Count))]; }

    static Vector2? At(List<R> r, double t)
    {
        int lo = 0, hi = r.Count - 1; if (hi < 1 || t < r[0].T || t > r[hi].T) return null;
        while (hi - lo > 1) { int m = (lo + hi) / 2; if (r[m].T <= t) lo = m; else hi = m; }
        if (r[hi].T - r[lo].T > 0.12) return null;
        return Vector2.Lerp(r[lo].P, r[hi].P, (float)((t - r[lo].T) / (r[hi].T - r[lo].T)));
    }

    [Test] public void Bench()
    {
        var C = CultureInfo.InvariantCulture; string only = Environment.GetEnvironmentVariable("WAND_ONLY") ?? "";
        foreach (var file in Environment.GetEnvironmentVariable("WAND_BENCH").Split(';'))
        {
            var s = new[] { new List<S>(), new List<S>() }; var r = new[] { new List<R>(), new List<R>() };
            foreach (var line in File.ReadLines(file))
            {
                var a = line.Split(','); int k = int.Parse(a[1]); var p = new Vector2((float.Parse(a[3], C) - 960f) / U, (578f - float.Parse(a[4], C)) / U); double t = double.Parse(a[2], C);
                if (a[0] == "S") s[k].Add(new S { T = t, P = p, Vis = float.Parse(a[5], C) }); else r[k].Add(new R { T = t, P = p });
            }
            Console.WriteLine($"\n{Path.GetFileName(file)}\n  {"",-22} {"lag",5} {"slow",5} {"still",6} {"jumps",6} {"une",4} {"ven%",4}");
            foreach (var w in Ways) if (w.Name.Contains(only)) Run(w, s, r);
        }
    }

    static void Run(Way w, List<S>[] s, List<R>[] r)
    {
        HandInterpolator.LookAhead = w.Ahead;
        const int N = 32;
        var fast = Enumerable.Range(0, N).Select(_ => new List<float>()).ToArray(); var slow = Enumerable.Range(0, N).Select(_ => new List<float>()).ToArray();
        var still = new List<float>(); var uneven = new List<float>(); int jumps = 0, frames = 0; float Frame = 1f / w.Fps;
        for (int k = 0; k < 2; k++)
        {
            if (s[k].Count < 10 || r[k].Count < 10) continue;
            var track = w.Track(); int i = 0; Vector2 cur = default; bool has = false; double seen = -9; var rope = new CursorRope(w.Rope);
            for (double now = s[k][0].T + Latency; now < s[k][s[k].Count - 1].T + Latency; now += Frame)
            {
                while (i < s[k].Count && s[k][i].T + Latency <= now)
                {
                    var q = s[k][i++]; if (q.Vis < w.Vis) continue;
                    seen = now; track.Sample(q.T, Vector2.Scale(q.P, w.Unit), false, now);
                }
                if (now - seen > 0.35 || !track.HasSample) { track.Reset(); rope.Reset(); has = false; continue; }
                Vector2 p = track.Evaluate(now, Frame, out _); p = new Vector2(p.x / w.Unit.x, p.y / w.Unit.y);
                if (w.Rope > 0) p = rope.Follow(p * w.Px.x) / w.Px.x;
                var at = At(r[k], now - 0.1); var was = At(r[k], now - 0.1 - Frame);
                // only a raised hand: over the belly
                if (has && at.HasValue && was.HasValue && at.Value.y > -0.7f)
                {
                    frames++; float speed = Vector2.Distance(at.Value, was.Value) / Frame; var step = p - cur; float px = Vector2.Scale(step, w.Px).magnitude;
                    if (speed < 0.12f) still.Add(px / Frame);
                    float best = 1e9f; for (int d = -8; d <= 12; d++) { var x = At(r[k], now - 0.1 + d / 120.0); var y = At(r[k], now - 0.1 + d / 120.0 - Frame); if (x.HasValue && y.HasValue) best = Mathf.Min(best, Vector2.Scale(step - (x.Value - y.Value), w.Px).magnitude); }
                    if (best > 40f) jumps++;
                    if (speed > 0.8f) uneven.Add(best / Mathf.Max(1f, speed * w.Px.x * Frame));
                    var into = speed > 1.2f ? fast : speed > 0.4f ? slow : null;
                    if (into != null) for (int d = 0; d < N; d++) { var x = At(r[k], now - d * 0.01); if (x.HasValue) into[d].Add(Vector2.Distance(p, x.Value)); }
                }
                cur = p; has = true;
            }
        }
        int Lag(List<float>[] e) { int b = 0; float m = 1e9f; for (int d = 0; d < N; d++) { float v = Med(e[d]); if (v < m) { m = v; b = d * 10; } } return b; }
        Console.WriteLine(FormattableString.Invariant($"  {w.Name,-22} {Lag(fast),5} {Lag(slow),5} {Med(still),6:0} {jumps / (frames * Frame / 60f),6:0.0} {100 * Med(uneven),4:0} {100 * Med(uneven, 0.9f),4:0}"));
        HandInterpolator.LookAhead = 0f;
    }
}
