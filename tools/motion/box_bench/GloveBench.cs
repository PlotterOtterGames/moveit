// Superboks!'s gloves on a real box recording, with the box's timing: how the hero's gloves are drawn and what the rules
// see, for the 2026-12-12 way (each glove at the hand's point, HandInterpolator on the camera's clock) and the Wii way of
// 2026-12-14 (GloveTracker: moves a hand can make, holds, a spring), against the heavy teacher on the same frames (the
// truth: MediaPipe's heavy pose model on six crops a frame; tools/motion/box_bench/teacher_jsonl.py). Engine-free; run
// with the quick runner:
//
//   B=unity/MoveItGames/Assets/Games/Boxing; M=unity/MoveItGames/Assets/MoveSDK/Runtime
//   GLOVE_BENCH=D:/rknn/bench/box/routine-20261101.full-new.jsonl GLOVE_TEACHER=D:/rknn/bench/routine-20261101.teacher.jsonl \
//     tools/logic-tests/quick/run.sh GloveBench -- $B/Scripts/{Campaign,BoxingLevel,Bout,Bout.Brain,BoutMoves,GloveTracker}.cs \
//     $M/{PunchDetector,OneEuroFilter,Body,Joint,JointTimeline,HandInterpolator}.cs tools/motion/box_bench/GloveBench.cs
//
// Measured per game frame (30 a second; a pose reaches the game 70 ms after its capture) on the chibi (its gloves in cm
// at the hero's size; ~10 px a cm on the TV): shake (the drawn glove's frame-to-frame acceleration, against the
// reference's own), jumps a minute (a frame's step more than 3 / 6 cm off the reference's), the error at the best lag and
// that lag; and the rules: how often each glove's face guard switched a minute and on how many frames it disagreed with
// the teacher's hand (frames near a zone's border and while a glove is out punching aside).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MoveIt.Games.Boxing;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;

public class GloveBench
{
    sealed class Sample
    {
        public double T;
        public bool Person;
        public readonly Vector3[] Raw = new Vector3[17], World = new Vector3[17];
        public readonly float[] Vis = new float[17];
        public bool HasWorld;
    }

    static List<Sample> Load(string path)
    {
        var list = new List<Sample>();
        string num = @"-?[0-9.eE+-]+";
        foreach (var line in File.ReadLines(path))
        {
            if (line.Length < 10) continue;
            var s = new Sample();
            s.T = double.Parse(Regex.Match(line, "\"t\":(" + num + ")").Groups[1].Value, CultureInfo.InvariantCulture) / 1000.0;
            float w = float.Parse(Regex.Match(line, "\"w\":(" + num + ")").Groups[1].Value, CultureInfo.InvariantCulture);
            float h = float.Parse(Regex.Match(line, "\"h\":(" + num + ")").Groups[1].Value, CultureInfo.InvariantCulture);
            float aspect = w / h;
            var k = Regex.Match(line, "\"k\":\\[([^\\]]*)\\]");
            if (k.Success)
            {
                var v = k.Groups[1].Value.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                for (int i = 0; i < 17; i++)
                {
                    s.Raw[i] = new Vector3((1f - v[i * 4]) * aspect, 1f - v[i * 4 + 1], v[i * 4 + 2] * aspect);
                    s.Vis[i] = v[i * 4 + 3];
                }
                s.Person = true;
                var wk = Regex.Match(line, "\"wk\":\\[([^\\]]*)\\]");
                if (wk.Success)
                {
                    var u = wk.Groups[1].Value.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                    for (int i = 0; i < 17; i++) s.World[i] = new Vector3(-u[i * 3], -u[i * 3 + 1], u[i * 3 + 2]);
                    s.HasWorld = true;
                }
            }
            list.Add(s);
        }
        return list;
    }

    // ------------------------------------------------------------------ the chibi's mapping (BoxerView's)

    const float Size = 0.88f;

    /// <summary>A hand's metres onto the hero chibi's body frame (cm), as BoxerView.FollowHero maps them.</summary>
    static Vector2 Map(Vector2 h)
    {
        float y = h.y >= HeroPose.FaceLow ? 0.97f + Mathf.Min(h.y - HeroPose.FaceLow, 0.7f) * 0.45f : 0.97f + Mathf.Max(h.y - HeroPose.FaceLow, -0.6f) * 1.0f;
        return new Vector2(Mathf.Clamp(h.x * 1.3f, -0.42f, 0.42f), Mathf.Max(y, 0.58f)) * Size * 100f;
    }

    /// <summary>The hand's point of <paramref name="s"/> (BoutMoves' formula, without its median: the teacher is clean).</summary>
    static Vector2 HandOf(Sample s, int side, out bool ok)
    {
        Vector2 sl = s.Raw[5], sr = s.Raw[6], hl = s.Raw[11], hr = s.Raw[12];
        var shoulders = (sl + sr) * 0.5f;
        float torso = Vector2.Distance(shoulders, (hl + hr) * 0.5f);
        var sh = side < 0 ? sl : sr;
        Vector2 wrist = s.Raw[side < 0 ? 9 : 10];
        ok = s.Person && s.Vis[side < 0 ? 9 : 10] >= 0.9f && torso > 1e-3f;
        return (sh + (wrist - sh) * 1.1f - shoulders) / Mathf.Max(torso, 1e-3f) * BoutMoves.MetresPerTorso;
    }

    // ------------------------------------------------------------------ the pipelines

    sealed class Frame
    {
        public double G, T;           // game time, and the capture time it shows (the newest sample's)
        public readonly Vector2[] Drawn = new Vector2[2];
        public readonly bool[] Face = new bool[2], Out = new bool[2];
        public readonly Vector2[] Box = new Vector2[2];   // the hand's point the camera gave (after the median)
        public bool Valid;
    }

    /// <summary>Runs one pipeline: "old" (2026-12-12) or "new:OMEGA[:magnet=M]".</summary>
    static List<Frame> Run(List<Sample> samples, string mode)
    {
        var parts = mode.Split(':');
        bool old = parts[0] == "old", interp = parts[0] == "interp";
        float omega = !old && parts.Length > 1 ? float.Parse(parts[1], CultureInfo.InvariantCulture) : 20f;
        var moves = new BoutMoves();
        foreach (var p in parts.Skip(2))
        {
            var kv = p.Split('=');
            float v = float.Parse(kv[1], CultureInfo.InvariantCulture);
            for (int s = -1; s <= 1; s += 2)
            {
                var g = moves.Glove(s);
                if (kv[0] == "magnet") g.Magnet = v;
                if (kv[0] == "jump") g.JumpLimit = v;
                if (kv[0] == "leave") g.LeaveSamples = (int)v;
                if (kv[0] == "rope") g.Rope = v;
                if (kv[0] == "band") g.Band = v > 0f;
            }
        }
        var hands = new[]
        {
            new HandInterpolator(1f, 4f, 2f) { Margin = 0.5f, MaxExtrapolation = 0.08f },
            new HandInterpolator(1f, 4f, 2f) { Margin = 0.5f, MaxExtrapolation = 0.08f },
        };
        var spring = new Vector2[2];
        var speed = new Vector2[2];
        bool started = false;
        var frames = new List<Frame>();
        var punches = new List<BoutPunch>();
        var rng = new System.Random(5);
        double t0 = samples[0].T, t1 = samples[samples.Count - 1].T;
        int next = 0;
        double lastSample = double.NegativeInfinity;
        for (double g = t0 + 0.2; g < t1; g += 1.0 / 30.0)
        {
            while (next < samples.Count && samples[next].T + 0.07 + 0.004 * rng.NextDouble() <= g)
            {
                var s = samples[next++];
                if (!s.Person) continue;
                moves.Update(s.T, s.Raw, s.Vis, s.World, s.HasWorld, punches);
                lastSample = s.T;
                if (!double.IsNegativeInfinity(moves.Settled))
                {
                    double local = g - (s.T - moves.Settled);
                    hands[0].Sample(moves.Settled, interp ? moves.LeftGlove : moves.LeftHand, false, local);
                    hands[1].Sample(moves.Settled, interp ? moves.RightGlove : moves.RightHand, false, local);
                }
            }
            var f = new Frame { G = g, T = lastSample };
            if (double.IsNegativeInfinity(moves.Settled)) { frames.Add(f); continue; }
            var pose = moves.Pose;
            for (int h = 0; h < 2; h++)
            {
                int side = h == 0 ? -1 : 1;
                f.Out[h] = h == 0 ? pose.LeftOut : pose.RightOut;
                f.Box[h] = h == 0 ? moves.LeftHand : moves.RightHand;
                if (interp)
                {
                    var at = hands[h].HasSample ? (Vector2)hands[h].Evaluate(g, 1f / 30f, out _) : (h == 0 ? moves.LeftGlove : moves.RightGlove);
                    f.Drawn[h] = Map(at);
                    f.Face[h] = moves.Glove(side).Hold == GloveHold.Face;
                }
                else if (old)
                {
                    var at = hands[h].HasSample ? (Vector2)hands[h].Evaluate(g, 1f / 30f, out _) : (h == 0 ? moves.LeftHand : moves.RightHand);
                    f.Drawn[h] = Map(at);
                    f.Face[h] = HeroPose.Covers(h == 0 ? moves.LeftHand : moves.RightHand, false, side);
                }
                else
                {
                    var target = Map(h == 0 ? moves.LeftGlove : moves.RightGlove);
                    if (!started) spring[h] = target;
                    Spring.Step(ref spring[h], ref speed[h], target, omega, 1f / 30f);
                    f.Drawn[h] = spring[h];
                    f.Face[h] = moves.Glove(side).Hold == GloveHold.Face;
                }
            }
            started = true;
            f.Valid = true;
            frames.Add(f);
        }
        return frames;
    }

    // ------------------------------------------------------------------ the reference

    /// <summary>The teacher's hand points per sample, smoothed both ways a little (its own noise), and where it's sure.</summary>
    static (double[] t, Vector2[][] hand, bool[][] sure) Reference(List<Sample> teacher)
    {
        int n = teacher.Count;
        var t = teacher.Select(s => s.T).ToArray();
        var raw = new Vector2[2][];
        var ok = new bool[2][];
        for (int h = 0; h < 2; h++)
        {
            raw[h] = new Vector2[n];
            ok[h] = new bool[n];
            for (int i = 0; i < n; i++) raw[h][i] = HandOf(teacher[i], h == 0 ? -1 : 1, out ok[h][i]);
        }
        var hand = new Vector2[2][];
        for (int h = 0; h < 2; h++)
        {
            hand[h] = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 sum = Vector2.zero;
                float wsum = 0f;
                for (int d = -2; d <= 2; d++)
                {
                    int k = i + d;
                    if (k < 0 || k >= n || !ok[h][k]) continue;
                    float w = Mathf.Exp(-0.5f * d * d / 1.2f);
                    sum += raw[h][k] * w;
                    wsum += w;
                }
                hand[h][i] = wsum > 0f ? sum / wsum : raw[h][i];
            }
        }
        return (t, hand, ok);
    }

    static Vector2 At(double[] t, Vector2[] v, double time, out int index)
    {
        int i = Array.BinarySearch(t, time);
        if (i < 0) i = ~i;
        i = Mathf.Clamp(i, 1, t.Length - 1);
        index = i;
        double u = (time - t[i - 1]) / Math.Max(1e-6, t[i] - t[i - 1]);
        return Vector2.Lerp(v[i - 1], v[i], (float)Math.Max(0, Math.Min(1, u)));
    }

    // ------------------------------------------------------------------ scoring

    sealed class Score
    {
        public double StillJitter, StillJitterRef, Lag, Glitch, GlitchOld, Unfair, Forgiving, Flips, Minutes;
        public int GlitchSpans;
    }

    static Score Rate(List<Frame> frames, (double[] t, Vector2[][] hand, bool[][] sure) r)
    {
        var sc = new Score();
        sc.Minutes = (frames[frames.Count - 1].G - frames[0].G) / 60.0;
        int n = frames.Count;
        // the reference on the game's frames (the capture the frame shows: no lag), and whether it's sure there
        var refAt = new Vector2[2][];
        var sure = new bool[2][];
        for (int h = 0; h < 2; h++)
        {
            refAt[h] = new Vector2[n];
            sure[h] = new bool[n];
            for (int k = 0; k < n; k++)
            {
                if (!frames[k].Valid) continue;
                var v = At(r.t, r.hand[h], frames[k].T, out int i);
                refAt[h][k] = v;
                sure[h][k] = r.sure[h][i] && r.sure[h][i - 1];
            }
        }
        // 1. held still: the teacher's glove moved under 0.6 cm a frame for 5 frames each way: the drawn glove's step
        double jit = 0, jitRef = 0;
        int jn = 0;
        for (int k = 6; k < n - 6; k++)
        {
            bool ok = true;
            for (int h = 0; h < 2 && ok; h++) { }
            for (int h = 0; h < 2; h++)
            {
                ok = frames[k].Valid && frames[k - 1].Valid && !frames[k].Out[h] && !frames[k - 1].Out[h];
                for (int d = -5; d <= 5 && ok; d++)
                {
                    int q = k + d;
                    if (!frames[q].Valid || !frames[q - 1].Valid || !sure[h][q] || !sure[h][q - 1] || frames[q].Out[h]) ok = false;
                    else if ((Map(refAt[h][q]) - Map(refAt[h][q - 1])).magnitude > 0.6f) ok = false;
                }
                if (!ok) continue;
                jit += (frames[k].Drawn[h] - frames[k - 1].Drawn[h]).sqrMagnitude;
                jitRef += (Map(refAt[h][k]) - Map(refAt[h][k - 1])).sqrMagnitude;
                jn++;
            }
        }
        sc.StillJitter = Math.Sqrt(jit / Math.Max(1, jn));
        sc.StillJitterRef = Math.Sqrt(jitRef / Math.Max(1, jn));
        // 2. the lag: the shift that best lines the drawn glove's moves up with the teacher's (velocities' correlation)
        double bestCorr = double.MinValue;
        for (int lagF = 0; lagF <= 10; lagF++)
        {
            double sum = 0;
            for (int k = lagF + 1; k < n; k++)
                for (int h = 0; h < 2; h++)
                {
                    int q = k - lagF;
                    if (!frames[k].Valid || !frames[k - 1].Valid || !sure[h][q] || !sure[h][q - 1] || frames[k].Out[h]) continue;
                    var dv = frames[k].Drawn[h] - frames[k - 1].Drawn[h];
                    var rv = Map(refAt[h][q]) - Map(refAt[h][q - 1]);
                    sum += Vector2.Dot(dv, rv);
                }
            if (sum > bestCorr) { bestCorr = sum; sc.Lag = lagF * 1000.0 / 30.0; }
        }
        // 3. the pose model's jumps: frames whose newest hand point is over 0.12 m from the teacher's: how far the drawn
        // glove moves from where it was when the jump began (cm), the most in each span
        for (int h = 0; h < 2; h++)
        {
            int start = -1;
            double most = 0;
            for (int k = 1; k < n; k++)
            {
                var f = frames[k];
                bool glitch = f.Valid && sure[h][k] && !f.Out[h] && (f.Box[h] - refAt[h][k]).magnitude > 0.12f;
                if (glitch)
                {
                    if (start < 0) { start = k; most = 0; }
                    most = Math.Max(most, (f.Drawn[h] - frames[start - 1].Drawn[h]).magnitude);
                }
                else if (start >= 0)
                {
                    sc.Glitch += most;
                    sc.GlitchSpans++;
                    start = -1;
                }
            }
        }
        sc.Glitch /= Math.Max(1, sc.GlitchSpans);
        // 4. the rules against the teacher's hand at the capture the rules have (away from the borders, not punching)
        int an = 0, unfair = 0, forgiving = 0, flips = 0;
        for (int k = 1; k < n; k++)
            for (int h = 0; h < 2; h++)
            {
                var f = frames[k];
                if (!f.Valid || !frames[k - 1].Valid) continue;
                if (f.Face[h] != frames[k - 1].Face[h]) flips++;
                if (!sure[h][k] || f.Out[h] || frames[k - 1].Out[h]) continue;
                var now = refAt[h][k];
                if (Mathf.Abs(now.y - HeroPose.FaceLow) < 0.04f || Mathf.Abs(now.y - HeroPose.FaceHigh) < 0.04f
                    || Mathf.Abs(Mathf.Abs(now.x) - HeroPose.Reach) < 0.04f) continue;
                an++;
                bool truth = HeroPose.Covers(now, false, h == 0 ? -1 : 1);
                if (truth && !f.Face[h]) unfair++;
                if (!truth && f.Face[h]) forgiving++;
            }
        sc.Unfair = 100.0 * unfair / Math.Max(1, an);
        sc.Forgiving = 100.0 * forgiving / Math.Max(1, an);
        sc.Flips = flips / (sc.Minutes * 2);
        return sc;
    }

    static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    [Test]
    public void Bench()
    {
        string path = Environment.GetEnvironmentVariable("GLOVE_BENCH");
        string teacherPath = Environment.GetEnvironmentVariable("GLOVE_TEACHER");
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || string.IsNullOrEmpty(teacherPath)) Assert.Ignore("GLOVE_BENCH and GLOVE_TEACHER");
        var samples = Load(path);
        var teacher = Load(teacherPath);
        var reference = Reference(teacher);
        // the teacher's own guard flips (its hand crossing the face zone's border)
        int tflips = 0;
        for (int h = 0; h < 2; h++)
            for (int i = 1; i < teacher.Count; i++)
                if (reference.sure[h][i] && reference.sure[h][i - 1] &&
                    HeroPose.Covers(reference.hand[h][i], false, h == 0 ? -1 : 1) != HeroPose.Covers(reference.hand[h][i - 1], false, h == 0 ? -1 : 1))
                    tflips++;
        double minutes = (teacher[teacher.Count - 1].T - teacher[0].T) / 60.0;
        Console.WriteLine($"{Path.GetFileName(path)}: {samples.Count} samples, {minutes:0.00} min; the teacher's own face-guard switches {tflips / minutes / 2:0.0} a minute a glove");
        Console.WriteLine("pipeline                        held still cm/frame (ref) | lag ms | the model's jumps: spans, glove moved cm | guard: switches/min, missed %, forgiven %");
        string runs = Environment.GetEnvironmentVariable("GLOVE_BENCH_RUNS");
        var modes = string.IsNullOrEmpty(runs) ? new[] { "old", "new:20:rope=0", "new:20", "new:30", "new:40", "new:30:rope=0.03", "new:30:magnet=0.3", "new:30:leave=2", "new:30:jump=0.2" } : runs.Split(',');
        string dump = Environment.GetEnvironmentVariable("GLOVE_BENCH_DUMP");
        var dumped = new List<(string, List<Frame>)>();
        foreach (var mode in modes)
        {
            var frames = Run(samples, mode);
            dumped.Add((mode, frames));
            var s = Rate(frames, reference);
            Console.WriteLine($"{mode,-32} {s.StillJitter,6:0.00} ({s.StillJitterRef:0.00})          | {s.Lag,5:0}  | {s.GlitchSpans,5} {s.Glitch,7:0.0}                       | {s.Flips,6:0.0} {s.Unfair,7:0.0} {s.Forgiving,7:0.0}");
        }
        if (!string.IsNullOrEmpty(dump))
        {
            // one row a game frame: time, the teacher's glove (both hands, cm), then each pipeline's drawn gloves, face, out
            using var w = new StreamWriter(dump);
            w.WriteLine("g,t,refLx,refLy,refRx,refRy," + string.Join(",", dumped.Select(d => $"{d.Item1}_Lx,{d.Item1}_Ly,{d.Item1}_Rx,{d.Item1}_Ry,{d.Item1}_Lf,{d.Item1}_Rf,{d.Item1}_Lo,{d.Item1}_Ro")));
            var first = dumped[0].Item2;
            for (int k = 0; k < first.Count; k++)
            {
                if (!first[k].Valid) continue;
                var l = Map(At(reference.t, reference.hand[0], first[k].T, out _));
                var r = Map(At(reference.t, reference.hand[1], first[k].T, out _));
                var row = new List<string> { first[k].G.ToString("0.000", CultureInfo.InvariantCulture), first[k].T.ToString("0.000", CultureInfo.InvariantCulture),
                    F(l.x), F(l.y), F(r.x), F(r.y) };
                foreach (var d in dumped)
                {
                    var f = d.Item2[k];
                    row.AddRange(new[] { F(f.Drawn[0].x), F(f.Drawn[0].y), F(f.Drawn[1].x), F(f.Drawn[1].y), f.Face[0] ? "1" : "0", f.Face[1] ? "1" : "0", f.Out[0] ? "1" : "0", f.Out[1] ? "1" : "0" });
                }
                w.WriteLine(string.Join(",", row));
            }
        }
    }
}
