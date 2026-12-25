// Vrapo!'s reader (RunnerReader) against the rule it replaced (BodyGestures', mirrored here) on recordings and simulated bodies.
//   R=unity/MoveItGames/Assets/Games/Runner; M=unity/MoveItGames/Assets/MoveSDK/Runtime
//   RUNNER_BENCH="a.jsonl;b.jsonl" [RUNNER_SET=PushSpeed=1.8,...] tools/logic-tests/quick/run.sh RunnerBench -- $R/Scripts/RunnerReader.cs $M/OneEuroFilter.cs tools/motion/runner_bench/RunnerBench.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MoveIt.Games.Runner;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;

public class RunnerBench
{
    /// <summary>BodyGestures' jump and crouch until 2026-12-23, on the low-lag track.</summary>
    sealed class Old
    {
        readonly OneEuroFilter _f = new OneEuroFilter(1f, 4f, 1f);
        float _prev, _v, _rs, _base; bool _has, _rising, _jump, _crouch; double _t, _lj = -10, _je = -10;
        public readonly List<double> Jumps = new List<double>(); public int Crouches;
        public Old(float standing) { _base = standing; }
        public void Read(double t, float y)
        {
            float dt = _has ? (float)(t - _t) : 0f; if (_has && dt < 0.012f) return; _t = t;
            float c = _f.Filter(y, dt, 1f);
            if (!_has) { _has = true; _prev = c; return; }
            _v = Mathf.Lerp(_v, (c - _prev) / dt, 0.7f); _prev = c; float o = c - _base;
            bool r = _v > 0.3f; if (r && !_rising) _rs = o; _rising = r; bool dip = _rs < -0.1f;
            bool take = o > 0.06f && _v > (dip ? 2.2f : 1.6f), high = !dip && o > 0.2f && _v > 0.9f;
            if (!_jump && t - _lj > 0.35 && (take || high)) { _crouch = false; _jump = true; _lj = t; Jumps.Add(t); }
            else if (_jump && o < 0.08f && t - _lj > 0.15) { _jump = false; _je = t; }
            if (!_crouch && !_jump && t - _je > 0.25 && (o < -0.28f || _v < -2f && o < -0.15f)) { _crouch = true; Crouches++; }
            else if (_crouch && o > -0.15f) _crouch = false;
            if (!_jump && !_crouch && Mathf.Abs(_v) < 0.3f && Mathf.Abs(o) < 0.15f) _base = Mathf.Lerp(_base, c, 0.25f * dt);
        }
    }

    static RunnerReader Reader()
    {
        var r = new RunnerReader();
        foreach (var set in (Environment.GetEnvironmentVariable("RUNNER_SET") ?? "").Split(',').Where(p => p.Contains('=')))
        { var kv = set.Split('='); typeof(RunnerReader).GetField(kv[0]).SetValue(r, float.Parse(kv[1], CultureInfo.InvariantCulture)); }
        return r;
    }

    static float[] Numbers(string line, string key)
    { var m = Regex.Match(line, "\"" + key + "\":\\s*\\[([^\\]]*)\\]"); return m.Success ? m.Groups[1].Value.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray() : null; }
    static double Number(string line, string key, double or)
    { var m = Regex.Match(line, "\"" + key + "\":\\s*(-?[0-9.eE+-]+)"); return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : or; }

    [Test] public void Recordings()
    {
        foreach (var path in (Environment.GetEnvironmentVariable("RUNNER_BENCH") ?? "").Split(';').Where(p => p.Length > 0))
        {
            var T = new List<double>(); var X = new List<float>(); var Y = new List<float>(); var L = new List<float>();
            foreach (var line in File.ReadLines(path))
            {
                var k = Numbers(line, "k"); if (k == null || k.Length < 68) continue;
                float a = (float)Number(line, "a", Number(line, "w", 4) / Number(line, "h", 3));
                T.Add(Number(line, "t", 0) / 1000.0);
                X.Add((1f - (k[20] + k[24] + k[44] + k[48]) / 4f) * a); Y.Add(1f - (k[21] + k[25] + k[45] + k[49]) / 4f);
                L.Add(Mathf.Abs((k[45] + k[49] - k[21] - k[25]) / 2f));
            }
            if (T.Count < 30) { Debug.Log(Path.GetFileName(path) + ": nothing"); continue; }
            float unit = L.OrderBy(v => v).ElementAt(L.Count / 2);
            // (someone wandering about: the standing height is what the last two seconds mostly were, set again whenever it's calm)
            var r = Reader(); r.Start(X[0], Y[0], unit); var old = new Old(Y[0] / unit); var mine = new List<double>(); int ducks = 0, lanes = 0; bool duck = false; int lane = 0;
            for (int i = 0; i < T.Count; i++)
            {
                int n = r.Jumps; r.Read(T[i], X[i], Y[i]); if (r.Jumps > n) mine.Add(T[i] - T[0]);
                if (r.Ducking && !duck) ducks++; duck = r.Ducking; if (r.Lane != lane) lanes++; lane = r.Lane;
                old.Read(T[i], Y[i] / unit);
            }
            Debug.Log($"{Path.GetFileName(path)}: {T[^1] - T[0]:0} s | jumps new {mine.Count}: {string.Join(" ", mine.Select(v => v.ToString("0.00", CultureInfo.InvariantCulture)))} | old {old.Jumps.Count}: {string.Join(" ", old.Jumps.Select(v => (v - T[0]).ToString("0.00", CultureInfo.InvariantCulture)))} | ducks new {ducks} old {old.Crouches} | lanes {lanes}");
        }
    }

    // ---- simulated bodies (torso lengths): the two real jumps' shape, smaller and bigger, by adults and children

    static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

    /// <summary>A jump: a dip (deep, for this long), the push up through standing height at the take-off speed, the flight, a soft landing.</summary>
    static float Jump(float t, float dip, float down, float rise, float g, out float push)
    {
        float v0 = Mathf.Sqrt(2f * g * rise), pushT = 2f * dip / v0; push = down;
        if (t < 0f) return 0f;
        if (t < down) return -dip * Ease(t / down);
        t -= down;
        if (t < pushT) return -dip + dip * (t / pushT) * (t / pushT);
        t -= pushT; float fly = 2f * v0 / g;
        if (t < fly) return v0 * t - g * t * t / 2f;
        t -= fly;
        return t < 0.3f ? -0.09f * Mathf.Sin(Mathf.PI * t / 0.3f) : 0f;
    }

    static float Gauss(System.Random q) => (float)(Math.Sqrt(-2.0 * Math.Log(1.0 - q.NextDouble())) * Math.Cos(2.0 * Math.PI * q.NextDouble()));

    [Test] public void Simulated()
    {
        var text = new StringBuilder();
        foreach (float hz in new[] { 30f, 36f })
        foreach (var (name, lo, hi, dl, dh) in new[] { ("small", 0.18f, 0.30f, 0.06f, 0.16f), ("usual", 0.30f, 0.50f, 0.10f, 0.25f), ("big", 0.5f, 0.9f, 0.15f, 0.38f), ("no dip", 0.2f, 0.5f, 0.0f, 0.03f) })
        {
            int N = 400, a = 0, b = 0; var la = new List<float>(); var lb = new List<float>(); int extra = 0; var q = new System.Random(5);
            for (int n = 0; n < N; n++)
            {
                float U(float x, float y) => x + (y - x) * (float)q.NextDouble();
                float g = U(17f, 24f), dip = U(dl, dh), down = U(0.14f, 0.30f), rise = U(lo, hi), at = 1f + U(0f, 0.04f);
                var r = Reader(); r.Start(0f, 0f, 1f); var o = new Old(0f); float push = 0f; double first = -1;
                for (int i = 0; i < 90; i++)
                {
                    float t = i / hz; float y = Jump(t - at, dip, down, rise, g, out push) + 0.006f * Gauss(q);
                    int j = r.Jumps; r.Read(10 + t, 0f, y); if (r.Jumps > j && first < 0) first = t; o.Read(10 + t, y);
                }
                float off = at + push + 2f * dip / Mathf.Sqrt(2f * g * rise);    // the feet leave the floor
                if (first > 0) { a++; la.Add(((float)first - off) * 1000f); } if (r.Jumps > 1) extra++;
                if (o.Jumps.Count > 0) { b++; lb.Add((float)(o.Jumps[0] - 10 - off) * 1000f); }
            }
            float M(List<float> l) => l.Count == 0 ? 999 : l.OrderBy(v => v).ElementAt(l.Count / 2);
            text.Append($"{hz:0} Hz {name,-7}: found new {a * 100f / N:0} % {M(la):+0;-0} ms from take-off | old {b * 100f / N:0} % {M(lb):+0;-0} ms | twice {extra * 100f / N:0.0} %\n");
        }
        // what is no jump: how often in a hundred
        foreach (var (name, f) in new (string, Func<float, System.Random, float[], float>)[]
        {
            ("a duck, up again", (t, q, p) => { float d = 0.45f + 0.5f * p[0], a = 0.22f + 0.2f * p[1], stay = 0.25f + 0.8f * p[2], up = 0.32f + 0.3f * p[3]; return t < 1 ? 0 : -d * Ease((t - 1) / a) + d * Ease((t - 1 - a - stay) / up); }),
            ("a quick bob down", (t, q, p) => { float d = 0.25f + 0.25f * p[0], a = 0.2f + 0.1f * p[1], up = 0.3f + 0.2f * p[3]; return t < 1 ? 0 : -d * Ease((t - 1) / a) + d * Ease((t - 1 - a) / up); }),
            ("running on the spot", (t, q, p) => (0.04f + 0.09f * p[0]) * (Mathf.Abs(Mathf.Sin(Mathf.PI * (2.2f + 1.0f * p[1]) * t + p[2] * 3f)) - 0.6f)),
            ("side steps", (t, q, p) => -(0.03f + 0.07f * p[0]) * Mathf.Abs(Mathf.Sin(Mathf.PI * (0.9f + 0.9f * p[1]) * t))),
            ("both arms up", (t, q, p) => (0.04f + 0.06f * p[0]) * (Ease((t - 1) / (0.2f + 0.2f * p[1])) - Ease((t - 2) / 0.3f))),
        })
        {
            int N = 400, a = 0, b = 0, da = 0; var q = new System.Random(9);
            for (int n = 0; n < N; n++)
            {
                var p = Enumerable.Range(0, 5).Select(_ => (float)q.NextDouble()).ToArray(); var r = Reader(); r.Start(0f, 0f, 1f); var o = new Old(0f); bool d = false;
                for (int i = 0; i < 130; i++) { float t = i / 36f; float y = f(t, q, p) + 0.008f * Gauss(q); r.Read(10 + t, 0f, y); o.Read(10 + t, y); d |= r.Ducking; }
                if (r.Jumps > 0) a++; if (o.Jumps.Count > 0) b++; if (d) da++;
            }
            text.Append($"{name,-20}: called a jump, new {a * 100f / N:0.0} % old {b * 100f / N:0.0} %  (a duck {da * 100f / N:0} %)\n");
        }
        Debug.Log(text.ToString());
    }
}
