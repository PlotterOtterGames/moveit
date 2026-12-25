// What Dueli!'s reader (BladeReader) makes of a recording: every cut it reads (when, its way, how fast in Wii's measure, how far, how long)
// and the share of time in a guard. Recordings: the box's or main.py's .jsonl, or a scripted body's (record_script.py beside this).
//
//   B=unity/MoveItGames/Assets/Games/Blade; M=unity/MoveItGames/Assets/MoveSDK/Runtime
//   BLADE_BENCH="a.jsonl;b.jsonl" [BLADE_SET=DropSpeed=4.5,CutSpeed=3] tools/logic-tests/quick/run.sh BladeBench -- \
//     $B/Scripts/Blade{Rules,Duel,Reader}.cs $M/{Body,Joint,JointTimeline,HandInterpolator,OneEuroFilter}.cs tools/motion/blade_bench/BladeBench.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MoveIt.Games.Blade;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;

public class BladeBench
{
    static float[] Numbers(string line, string key)
    {
        var m = Regex.Match(line, "\"" + key + "\":\\s*\\[([^\\]]*)\\]");
        return m.Success ? m.Groups[1].Value.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray() : null;
    }
    static double Number(string line, string key) => double.Parse(Regex.Match(line, "\"" + key + "\":\\s*(-?[0-9.eE+-]+)").Groups[1].Value, CultureInfo.InvariantCulture);

    [Test]
    public void TheCuts_OfTheRecordings()
    {
        bool list = Environment.GetEnvironmentVariable("BLADE_LIST") != "0";
        foreach (var path in (Environment.GetEnvironmentVariable("BLADE_BENCH") ?? "").Split(';').Where(p => p.Length > 0))
        {
            var reader = new BladeReader();
            foreach (var set in (Environment.GetEnvironmentVariable("BLADE_SET") ?? "").Split(',').Where(p => p.Contains('=')))
            {
                var kv = set.Split('=');
                typeof(BladeReader).GetField(kv[0]).SetValue(reader, float.Parse(kv[1], CultureInfo.InvariantCulture));
            }
            Vector3[] smooth = null;
            var raw = new Vector3[17];
            var vis = new float[17];
            double first = -1, last = 0, guard = 0;
            var text = new StringBuilder();
            int cuts = 0, firm = 0;
            SeenCut? now = null;
            double began = 0;
            foreach (var line in File.ReadLines(path))
            {
                var k = Numbers(line, "k");
                if (k == null) continue;
                double t = Number(line, "t") / 1000.0;
                float aspect = (float)(Number(line, "w") / Number(line, "h"));
                if (first < 0) first = t;
                for (int i = 0; i < 17; i++) { raw[i] = new Vector3((1f - k[i * 4]) * aspect, 1f - k[i * 4 + 1], 0f); vis[i] = k[i * 4 + 3]; }
                if (smooth == null || t - last > 0.5) smooth = (Vector3[])raw.Clone();
                for (int i = 0; i < 17; i++) smooth[i] = Vector3.Lerp(smooth[i], raw[i], 0.45f);
                reader.Read(t, smooth, raw, vis);
                if (reader.Guard) guard += t - last;
                last = t;
                foreach (var c in reader.Cuts) { began = t; now = c; cuts++; }
                if (reader.Current.HasValue) now = reader.Current;
                else if (now.HasValue)
                {
                    var c = now.Value;
                    if (c.Cut.Speed >= 10f) firm++;
                    if (list) text.Append($"  {began - first,6:0.00} s  hand {c.Hand,2}  way {Mathf.Atan2(c.Cut.Way.y, c.Cut.Way.x) * Mathf.Rad2Deg,5:0}  speed {c.Cut.Speed,4:0.0}  {(c.Cut.Reaches ? "" : "past")}\n");
                    now = null;
                }
            }
            Debug.Log($"{Path.GetFileName(path)}: {last - first:0} s, {cuts} cuts ({firm} of speed 10 or more), guarding {guard:0.0} s, jumps {reader.Jumps}\n{text}");
        }
    }
}
