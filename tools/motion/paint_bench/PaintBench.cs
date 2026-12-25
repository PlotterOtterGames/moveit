// Pikturo!'s brush measured on real drawing (2026-12-24): the game's own HandInterpolator, CursorRope, PaintPen, StrokeRecorder and StrokeShaper
// replayed at 60 frames a second on what the box's model said about a recorded person, against where the heavy teacher saw the hand. bench.sh runs it.
//   lag     how late the drawn brush is behind the hand while it moves (ms, from the camera's picture to the game's frame)
//   still   how far it moves a frame while the hand is held still (px, median); jumps  steps the hand didn't make, > 40 px, a minute
//   uneven  a moving brush's step against the hand's own steps round then (%, median and 90th)
//   strokes the strokes the pen rules cut out, false rests a minute (the hand was moving), and how far the settled lines lie from the way the hand
//           really went (px: median and 90th percentile over all their length), and the hand's way from them (what a line cut off or missed)
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
using MoveIt.Games.Paint; using MoveIt.Motion; using NUnit.Framework; using UnityEngine;

public sealed class PaintBench
{
    const float U = 480f, Latency = 0.05f, Frame = 1f / 60f;
    struct S { public double T; public Vector2 P; public float Vis; public bool Rest; }
    struct R { public double T; public Vector2 P; public bool On; public int Body; }

    sealed class Way
    {
        public string Name; public Func<HandInterpolator> Shown; public float Rope = 6f, Ahead; public string Record = "cursor"; public float Heal = 0.3f;
    }

    static readonly Way[] Ways =
    {
        new Way { Name = "as it was", Shown = () => new HandInterpolator(2f, 1.4f, 2f) { Margin = 1f, FitWindow = 0.25f } },
        new Way { Name = "as it was, raw strokes", Shown = () => new HandInterpolator(2f, 1.4f, 2f) { Margin = 1f, FitWindow = 0.25f }, Record = "raw" },
        new Way { Name = "margin 0.5", Shown = () => new HandInterpolator(1f, 4f, 2f) { Margin = 0.5f, MaxExtrapolation = 0.08f }, Rope = 3f, Ahead = 0f, Record = "raw" },
        new Way { Name = "gloves", Shown = () => new HandInterpolator(1.2f, 3f, 3f) { Margin = 0f, MaxExtrapolation = 0.06f }, Rope = 3f, Ahead = 0f, Record = "raw" },
        new Way { Name = "gloves, ahead 20", Shown = () => new HandInterpolator(1.2f, 3f, 3f) { Margin = 0f, MaxExtrapolation = 0.06f, AheadUnit = 1f }, Rope = 3f, Ahead = 0.02f, Record = "raw" },
        new Way { Name = "gloves, ahead 30", Shown = () => new HandInterpolator(1.2f, 3f, 3f) { Margin = 0f, MaxExtrapolation = 0.06f, AheadUnit = 1f }, Rope = 3f, Ahead = 0.03f, Record = "raw" },
        new Way { Name = "gloves, ahead 40", Shown = () => new HandInterpolator(1.2f, 3f, 3f) { Margin = 0f, MaxExtrapolation = 0.06f, AheadUnit = 1f }, Rope = 3f, Ahead = 0.04f, Record = "raw" },
        new Way { Name = "fit .25 margin .5", Shown = () => new HandInterpolator(2f, 3f, 2f) { Margin = 0.5f, FitWindow = 0.25f }, Rope = 3f, Ahead = 0f, Record = "raw" },
        new Way { Name = "fit .2 margin 0", Shown = () => new HandInterpolator(2f, 3f, 2f) { Margin = 0f, FitWindow = 0.2f }, Rope = 3f, Ahead = 0f, Record = "raw" },
        new Way { Name = "fit .2 margin 0 quick", Shown = () => new HandInterpolator(3f, 6f, 3f) { Margin = 0f, FitWindow = 0.2f }, Rope = 3f, Ahead = 0f, Record = "raw" },
        new Way { Name = "fit .15 margin 0 quick", Shown = () => new HandInterpolator(3f, 6f, 3f) { Margin = 0f, FitWindow = 0.15f }, Rope = 3f, Ahead = 0f, Record = "raw" },
        new Way { Name = "fit .15 margin .5 quick", Shown = () => new HandInterpolator(3f, 6f, 3f) { Margin = 0.5f, FitWindow = 0.15f }, Rope = 3f, Ahead = 0f, Record = "raw" },
    };

    static float Med(List<float> v, float q = 0.5f) { if (v.Count == 0) return float.NaN; v.Sort(); return v[Math.Min(v.Count - 1, (int)(q * v.Count))]; }

    static Vector2? At(List<R> r, double t)
    {
        int lo = 0, hi = r.Count - 1; if (hi < 1 || t < r[0].T || t > r[hi].T) return null;
        while (hi - lo > 1) { int m = (lo + hi) / 2; if (r[m].T <= t) lo = m; else hi = m; }
        if (r[hi].T - r[lo].T > 0.12) return null;
        return Vector2.Lerp(r[lo].P, r[hi].P, (float)((t - r[lo].T) / (r[hi].T - r[lo].T)));
    }

    static int Near(List<R> r, double t) { int i = r.FindIndex(x => x.T >= t); return i < 0 ? r.Count - 1 : i; }

    [Test] public void Bench()
    {
        var C = CultureInfo.InvariantCulture;
        string only = Environment.GetEnvironmentVariable("PAINT_ONLY") ?? "";
        foreach (var file in Environment.GetEnvironmentVariable("PAINT_BENCH").Split(';'))
        {
            var s = new[] { new List<S>(), new List<S>() }; var r = new[] { new List<R>(), new List<R>() };
            foreach (var line in File.ReadLines(file))
            {
                var a = line.Split(','); int k = int.Parse(a[1]); var p = new Vector2(float.Parse(a[3], C), float.Parse(a[4], C)); double t = double.Parse(a[2], C);
                if (a[0] == "S") s[k].Add(new S { T = t, P = p, Vis = float.Parse(a[5], C), Rest = a[6] == "1" }); else r[k].Add(new R { T = t, P = p, On = a[5] == "1", Body = int.Parse(a[6]) });
            }
            Console.WriteLine($"\n{Path.GetFileName(file)}\n  {"",-26} {"lag",5} {"still",6} {"jumps",6} {"une",4} {"ven%",4} | {"strokes",7} {"px",6} {"false rests",11} | {"line off",8} {"p90",5} | {"hand off",8} {"p90",5}");
            foreach (var w in Ways) if (only.StartsWith("=") ? w.Name == only.Substring(1) : w.Name.Contains(only)) Run(w, s, r);
        }
    }

    static void Run(Way w, List<S>[] s, List<R>[] r)
    {
        HandInterpolator.LookAhead = w.Ahead;
        var lagErr = Enumerable.Range(0, 24).Select(_ => new List<float>()).ToArray();
        var still = new List<float>(); var uneven = new List<float>(); int jumps = 0, frames = 0, strokes = 0, falseRests = 0; float drawn = 0;
        var off = new List<float>(); var miss = new List<float>(); var shaped = new ShapedStroke(); var kinds = new SortedDictionary<StrokeKind, int>();
        var shownAt = new[] { new List<(double, Vector2)>(), new List<(double, Vector2)>() };
        for (int k = 0; k < 2; k++)
        {
            if (s[k].Count < 10 || r[k].Count < 10) continue;
            var track = w.Shown(); var rope = new CursorRope(w.Rope); var presence = new HandPresence(); var pen = new PaintPen(); var rec = new StrokeRecorder { HealSeconds = w.Heal };
            var hist = new List<PenTrace>(); double lastSure = -9; int i = 0; Vector2 cur = default, vel = default; bool has = false, rest = false;
            var late = new List<S>(); var last = new List<Vector2>(); var live = new List<Vector2>();
            string dump = Environment.GetEnvironmentVariable("PAINT_LIVE");
            void Finish(bool lifted)
            {
                if (lifted) rec.End();
                IReadOnlyList<Vector2> way = w.Record == "raw" ? StrokeShaper.Even(rec.Points, rec.Times, U) : rec.Points;
                if (rec.FromRest && StrokeShaper.Length(way) < (lifted ? 0.22f : 0.1f) * U) return;
                StrokeShaper.Shape(way, U, shaped);
                if (Environment.GetEnvironmentVariable("PAINT_ODD") != null && shaped.Kind != StrokeKind.Circle && shaped.Kind != StrokeKind.Line)
                    Console.WriteLine(FormattableString.Invariant($"odd {shaped.Kind} {(lifted ? "lifted" : "a rest")}{(rec.FromRest ? ", from a rest" : "")}, {pen.LastArrival}: ") + string.Join(" ", rec.Points.Select((q, j) => (j, q)).Where(x => x.j < 14).Select(x => FormattableString.Invariant($"{x.q.x:0},{x.q.y:0}"))));
                // (PAINT_ENDS=1: where each stroke began and ended, and where the settled line does)
                if (Environment.GetEnvironmentVariable("PAINT_ENDS") != null && shaped.Points.Count > 0)
                {
                    if (Environment.GetEnvironmentVariable("PAINT_SAMPLES") is string to) File.AppendAllText(to, $"{shaped.Kind}|" + string.Join(" ", rec.Points.Select((x, j) => FormattableString.Invariant($"{x.x:0.0},{x.y:0.0},{rec.Times[j]:0.0000}"))) + "\n");
                    Vector2 q0 = rec.Points[0], q1 = rec.Points[rec.Points.Count - 1], a0 = shaped.Points[0], a1 = shaped.Points[shaped.Points.Count - 1];
                    Console.WriteLine(FormattableString.Invariant($"ends {shaped.Kind} began {q0.x:0},{q0.y:0} settled {a0.x:0},{a0.y:0} lost {Vector2.Distance(q0, a0):0} | ended {q1.x:0},{q1.y:0} settled {a1.x:0},{a1.y:0} lost {Vector2.Distance(q1, a1):0}"));
                }
                 kinds[shaped.Kind] = kinds.TryGetValue(shaped.Kind, out int had) ? had + 1 : 1; if (shaped.Kind == StrokeKind.Dot) return;
                double a = rec.Times[0] - Latency, b = rec.Times[rec.Times.Count - 1] - Latency;
                var refs = r[k].Where(x => x.T >= a - 0.2 && x.T <= b + 0.05).Select(x => x.P).ToList(); if (refs.Count < 4) return;
                if (r[k].Where(x => x.T >= a && x.T <= b).Count(x => x.On) < 0.6 * refs.Count) return;   // (only where the teacher is sure)
                strokes++; float len = StrokeShaper.Length(shaped.Points); drawn += len;
                int n = Math.Max(4, (int)(len / 8f));
                for (int j = 0; j <= n; j++) off.Add(ToLine(StrokeShaper.At(shaped.Points, j / (float)n), refs));
                foreach (var x in r[k]) if (x.T >= a + 0.05 && x.T <= b - 0.1) miss.Add(ToLine(x.P, shaped.Points));
            }
            for (double now = s[k][0].T + Latency; now < s[k][s[k].Count - 1].T + Latency; now += Frame)
            {
                late.Clear();
                while (i < s[k].Count && s[k][i].T + Latency <= now)
                {
                    var q = s[k][i++]; rest = q.Rest;
                    if (!presence.Sample(q.Vis, now)) continue;
                    if (q.Vis >= 0.6f) lastSure = now;
                    track.Sample(q.T, q.P / U, false, now); late.Add(q);
                }
                bool tracked = presence.Tracked(now, pen.State == PenState.Painting ? 0.6 : HandPresence.Grace) && track.HasSample, sure = now - lastSure <= 0.12;
                if (!tracked) { track.Reset(); rope.Reset(); vel = default; has = false; last.Clear(); }
                else
                {
                    var p = rope.Follow((Vector2)track.Evaluate(now, Frame, out _) * U);
                    vel = has ? Vector2.Lerp(vel, (p - cur) / Frame, 1f - Mathf.Exp(-Frame / 0.05f)) : default;
                    var at = At(r[k], now - 0.1); var was = At(r[k], now - 0.1 - Frame); int ri = Near(r[k], now - 0.1);
                    if (has && at.HasValue && was.HasValue && r[k][ri].On)
                    {
                        frames++; float speed = Vector2.Distance(at.Value, was.Value) / Frame / U;
                        var step = p - cur;
                        if (speed < 0.12f) still.Add(step.magnitude);
                        // (a jump: a step the hand made at no time round now)
                        float best = 1e9f; for (int d = -4; d <= 6; d++) { var x = At(r[k], now - 0.1 + d * Frame); var y = At(r[k], now - 0.1 + (d - 1) * Frame); if (x.HasValue && y.HasValue) best = Mathf.Min(best, Vector2.Distance(step, x.Value - y.Value)); }
                        if (best > 25f) jumps++; if (speed > 0.8f) uneven.Add(best / Mathf.Max(1f, speed * U * Frame));
                        if (speed > 0.8f) for (int d = 0; d < 24; d++) { var x = At(r[k], now - d * 0.01); if (x.HasValue) lagErr[d].Add(Vector2.Distance(p, x.Value)); }
                    }
                    cur = p; has = true;
                }
                float inside = Mathf.Min(Mathf.Min(cur.x - 432f, 1488f - cur.x), Mathf.Min(cur.y - 160f, 952f - cur.y));
                int change = pen.UpdateEasy(now, tracked, cur, inside, tracked && rest, U, sure);
                if (change > 0) { hist.Clear(); rec.Begin(cur, (float)now, U); }
                else if (change < 0)
                {
                    if (rec.Recording)
                    {
                        float since = PaintPen.LeavingSince(hist, (float)now, 2f * U, 0.5f * U, pen.LastLift != PenLift.OffPaper || cur.y > 952f - 0.05f * U);
                        if (!float.IsPositiveInfinity(since)) rec.TrimFrom(since);
                        Finish(true);
                    }
                    rec.Clear();
                }
                if (pen.State != PenState.Painting) continue;
                hist.Add(new PenTrace { Time = (float)now, Speed = vel.magnitude, Down = vel.y }); if (hist.Count > 240) hist.RemoveAt(0);
                void Got(StrokeEvent e, double t)
                {
                    if (e == StrokeEvent.Resumed) hist.Clear();
                    if (e != StrokeEvent.Paused) return;
                    if (Environment.GetEnvironmentVariable("PAINT_ARRIVED") != null) Console.WriteLine(FormattableString.Invariant($"rest {w.Name} {now:0.0} s: {rec.Length:0} px in {rec.Times[rec.Times.Count - 1] - rec.StartTime:0.00} s{(rec.FromRest ? " (from a rest)" : "")}{(rec.JustArrived ? " ARRIVED" : "")}"));
                    if (rec.JustArrived) return;
                    var a = At(r[k], t - Latency - 0.3); float far = 0; if (a.HasValue) for (double x = t - Latency - 0.3; x < t - Latency; x += 0.03) { var b = At(r[k], x); if (b.HasValue) far = Mathf.Max(far, Vector2.Distance(a.Value, b.Value)); }
                    if (far > 0.1f * U) falseRests++;
                    Finish(false);
                }
                if (w.Record == "cursor") Got(rec.Add(cur, (float)now, sure), now);
                else foreach (var q in late)
                {
                    var p = q.P;
                    if (w.Record == "raw3") { last.Add(p); if (last.Count > 3) last.RemoveAt(0); if (last.Count == 3) p = new Vector2(M(last[0].x, last[1].x, last[2].x), M(last[0].y, last[1].y, last[2].y)); }
                    Got(rec.Add(p, (float)(q.T + Latency), q.Vis >= 0.6f), now);
                }
                // (PAINT_LIVE=<file>: the line as it's shown while it's drawn, four times a second, for live.py)
                if (dump != null && rec.Recording && (int)(now * 4) != (int)((now - Frame) * 4) && rec.Length > 0.4f * U)
                {
                    rec.Live((float)now, live); live.Add(cur);
                    File.AppendAllText(dump, FormattableString.Invariant($"{w.Name}|{now:0.00}|") + string.Join(" ", live.Select(x => FormattableString.Invariant($"{x.x:0.0},{x.y:0.0}"))) + "\n");
                }
            }
        }
        int bestLag = 0; float bestErr = 1e9f; for (int d = 0; d < 24; d++) { float e = Med(lagErr[d]); if (e < bestErr) { bestErr = e; bestLag = d * 10; } }
        float minutes = Math.Max(1, frames) * Frame / 60f;
        Console.WriteLine(FormattableString.Invariant($"  {w.Name,-26} {bestLag,5} {Med(still),6:0.00} {jumps / minutes,6:0.0} {100 * Med(uneven),4:0} {100 * Med(uneven, 0.9f),4:0} | {strokes,7} {drawn,6:0} {falseRests / minutes,11:0.0} | {Med(off),8:0.0} {Med(off, 0.9f),5:0} | {Med(miss),8:0.0} {Med(miss, 0.9f),5:0} | ") + string.Join(" ", kinds.Select(x => $"{x.Key} {x.Value}")));
        HandInterpolator.LookAhead = 0f;
    }

    static float M(float a, float b, float c) => Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));

    static float ToLine(Vector2 p, IReadOnlyList<Vector2> line)
    {
        float best = float.MaxValue;
        for (int i = 1; i < line.Count; i++)
        {
            Vector2 a = line[i - 1], d = line[i] - a; float l = d.sqrMagnitude, t = l > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, d) / l) : 0f;
            best = Mathf.Min(best, Vector2.Distance(p, a + d * t));
        }
        return best;
    }
}
