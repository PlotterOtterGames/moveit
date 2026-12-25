// every sample: time, guard, cut started (hand, way, speed); for truth.py
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using System.Text.RegularExpressions;
using MoveIt.Games.Blade; using MoveIt.Motion; using NUnit.Framework; using UnityEngine;
public class SwingDump
{
    static float[] N(string line, string key) { var m = Regex.Match(line, "\"" + key + "\":\\s*\\[([^\\]]*)\\]"); return m.Success ? m.Groups[1].Value.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray() : null; }
    static double V(string line, string key, double or) { var m = Regex.Match(line, "\"" + key + "\":\\s*(-?[0-9.eE+-]+)"); return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : or; }
    [Test] public void Dump()
    {
        string o = Environment.GetEnvironmentVariable("DUMP_OUT");
        foreach (var path in Environment.GetEnvironmentVariable("DUMP_IN").Split(';').Where(p => p.Length > 0))
        {
            var reader = new BladeReader();
            foreach (var set in (Environment.GetEnvironmentVariable("BLADE_SET") ?? "").Split(',').Where(p => p.Contains('=')))
            { var kv = set.Split('='); typeof(BladeReader).GetField(kv[0]).SetValue(reader, float.Parse(kv[1], CultureInfo.InvariantCulture)); }
            Vector3[] smooth = null; var raw = new Vector3[17]; var vis = new float[17]; double last = 0; var text = new StringBuilder();
            foreach (var line in File.ReadLines(path))
            {
                var k = N(line, "k"); if (k == null || k.Length < 68) continue;
                double t = V(line, "t", 0) / 1000.0; float a = (float)V(line, "a", V(line, "w", 4) / V(line, "h", 3));
                for (int i = 0; i < 17; i++) { raw[i] = new Vector3((1f - k[i * 4]) * a, 1f - k[i * 4 + 1], 0f); vis[i] = k[i * 4 + 3]; }
                if (smooth == null || t - last > 0.5) smooth = (Vector3[])raw.Clone();
                for (int i = 0; i < 17; i++) smooth[i] = Vector3.Lerp(smooth[i], raw[i], 0.45f);
                last = t; reader.Read(t, smooth, raw, vis);
                text.Append(FormattableString.Invariant($"{t:0.0000},{(reader.Guard ? 1 : 0)},{reader.Cuts.Count}"));
                foreach (var c in reader.Cuts) text.Append(FormattableString.Invariant($",{c.Hand},{Mathf.Atan2(c.Cut.Way.y, c.Cut.Way.x) * Mathf.Rad2Deg:0},{c.Cut.Speed:0.0}"));
                text.Append('\n');
            }
            File.WriteAllText(o + "/" + Path.GetFileNameWithoutExtension(path) + ".csv", text.ToString());
        }
    }
}
