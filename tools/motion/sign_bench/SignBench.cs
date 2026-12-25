using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MoveIt.Games.Fairy;
using NUnit.Framework;
using UnityEngine;

/// <summary>Zana!'s sign reader on recorded people: every sign it reads in their hands' own camera samples (the paint bench's csv files), written to a text
/// file that draw.py turns into a picture of what the hand did and what was read. SIGN_BENCH = csv files, SIGN_OUT = the text file.</summary>
public sealed class SignBench
{
    [Test] public void Read()
    {
        var files = (Environment.GetEnvironmentVariable("SIGN_BENCH") ?? "").Split(';').Where(f => f.Length > 0).ToArray();
        var o = new StringWriter();
        foreach (var f in files)
        {
            for (int k = 0; k < 2; k++)
            {
                var r = new SignReader();
                var got = new Dictionary<Sign, int>();
                double last = 0;
                foreach (var line in File.ReadLines(f))
                {
                    if (!line.StartsWith("S," + k + ",")) continue;
                    var c = line.Split(',');
                    float F(int i) => float.Parse(c[i], CultureInfo.InvariantCulture);
                    double t = double.Parse(c[2], CultureInfo.InvariantCulture);
                    // the paper's 480 pixels a torso length, y down, the shoulders at (960, 578)
                    var p = new Vector2((F(3) - 960f) / 480f, (578f - F(4)) / 480f);
                    last = t;
                    if (F(5) < 0.6f) continue;
                    o.WriteLine(FormattableString.Invariant($"P {Path.GetFileNameWithoutExtension(f)} {k} {t:0.000} {p.x:0.000} {p.y:0.000}"));
                    if (p.y < -0.75f) { r.Reset(); continue; }
                    if (!r.Sample(t, p, out var read)) continue;
                    got[read.Sign] = got.TryGetValue(read.Sign, out int n) ? n + 1 : 1;
                    o.WriteLine(FormattableString.Invariant($"R {Path.GetFileNameWithoutExtension(f)} {k} {t:0.000} {read.Sign} ") + string.Join(" ", read.Points.Select(q => FormattableString.Invariant($"{q.x:0.000},{q.y:0.000}"))));
                }
                Console.WriteLine($"  {Path.GetFileNameWithoutExtension(f),-8} {(k == 0 ? "left " : "right")} {last:0} s: " + string.Join(", ", got.OrderBy(q => q.Key).Select(q => $"{q.Key} {q.Value}")));
            }
        }
        var to = Environment.GetEnvironmentVariable("SIGN_OUT");
        if (!string.IsNullOrEmpty(to)) File.WriteAllText(to, o.ToString());
    }
}
