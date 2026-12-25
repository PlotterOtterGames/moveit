// Tenis!'s whole way from a hand to the ball, with the game's own detector and rules (bench.sh runs it):
//   Loop   simulated arms (minimum jerk, the box's noise) that swing at every ball of a match, seen by a camera at one and two players' rates and
//          the box's delay: how many of the swings that came in time hit, how long after the hand's fastest moment the ball leaves and the toy moves
//   Dump   recordings of real arms through the detector: every swing with the moment it was told (score.py puts them beside the arms' own strikes)
//   Calls  whole matches: where the balls called out landed against the lines
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using System.Text.RegularExpressions;
using MoveIt.Games.Tennis; using NUnit.Framework; using UnityEngine;

public class TennisBench
{
    const float Dt = 1f / 60f;
    static string Env(string k, string or = "") => Environment.GetEnvironmentVariable(k) ?? or;
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static float Gauss(System.Random r) => (float)(Math.Sqrt(-2.0 * Math.Log(1.0 - r.NextDouble())) * Math.Cos(2.0 * Math.PI * r.NextDouble()));

    static SwingDetector Detector()
    {
        var d = new SwingDetector();
        // as the game sets it (TennisGame: every swing told quickly; two players are seen less often)
        typeof(SwingDetector).GetField("Quick")?.SetValue(d, Env("TENNIS_QUICK", "1") == "1");
        foreach (var set in Env("TENNIS_SET").Split(',').Where(p => p.Contains('=')))
        {
            var kv = set.Split('='); var f = typeof(SwingDetector).GetField(kv[0]); if (f == null) continue;
            f.SetValue(d, f.FieldType == typeof(int) ? (object)int.Parse(kv[1]) : f.FieldType == typeof(bool) ? kv[1] == "1" : F(kv[1]));
        }
        return d;
    }
    static void Tune(TennisMatch m)
    {
        foreach (var set in Env("TENNIS_SET").Split(',').Where(p => p.Contains('=')))
        {
            var kv = set.Split('='); var f = typeof(TennisMatch).GetField(kv[0]); if (f == null || f.IsLiteral) continue;
            f.SetValue(m, F(kv[1]));
        }
    }
    static readonly System.Reflection.PropertyInfo Settled = typeof(SwingDetector).GetProperty("SettledUntil");

    // ------------------------------------------------------------------------------------------------ a player's arm

    static readonly Vector2 Ready = new Vector2(0.25f, -0.55f), Right = new Vector2(1.25f, -0.35f), Left = new Vector2(-0.95f, -0.25f);

    /// <summary>One arm along key points (minimum jerk between them); new strokes are put on its end.</summary>
    sealed class Arm
    {
        readonly List<(double t, Vector2 p)> _keys = new List<(double, Vector2)> { (0, Ready) };
        public Vector2 At(double t)
        {
            for (int i = _keys.Count - 1; i >= 0; i--)
            {
                if (t < _keys[i].t) continue;
                if (i == _keys.Count - 1) return _keys[i].p;
                float k = (float)((t - _keys[i].t) / (_keys[i + 1].t - _keys[i].t));
                return Vector2.Lerp(_keys[i].p, _keys[i + 1].p, k * k * k * (10f - 15f * k + 6f * k * k));
            }
            return _keys[0].p;
        }
        /// <summary>A stroke whose fastest moment is at <paramref name="peak"/>, planned at <paramref name="now"/>.</summary>
        public void Stroke(string kind, double now, double peak, System.Random rng)
        {
            var here = At(now);
            while (_keys.Count > 0 && _keys[_keys.Count - 1].t > now) _keys.RemoveAt(_keys.Count - 1);
            _keys.Add((now, here));
            Vector2 J() => new Vector2(Gauss(rng), Gauss(rng)) * 0.08f;
            float length = 0.3f + 0.04f * Gauss(rng); bool flick = kind.StartsWith("flick");
            bool toRight = kind.EndsWith(">"), wound = kind.Contains("wound");
            var from = (toRight ? Left : Right) + J(); var to = (toRight ? Right : Left) + J();
            if (flick) { var mid = Ready + J(); from = mid + new Vector2(toRight ? -0.25f : 0.25f, 0f); to = mid + new Vector2(toRight ? 0.25f : -0.25f, 0.05f); length = 0.2f; }
            double start = peak - length * 0.5;
            // wound: the hand is taken back quickly just before the stroke; else it wandered over there in good time (slowly)
            double back = wound ? 0.28 : kind.Contains("drawn") ? 0.5 : 0.75;
            if (start - back < now + 0.02) back = Math.Max(0.12, start - now - 0.02);
            _keys.Add((start - back, here)); _keys.Add((start, from)); _keys.Add((start + length, to));
            _keys.Add((start + length + 0.15, to)); _keys.Add((start + length + 0.95, Ready + J()));
            _keys.RemoveAll(k => k.t < now - 3);
            _keys.Sort((a, b) => a.t.CompareTo(b.t));
        }
    }

    // (newer than the version bench.sh may be asked to measure: found by name)
    static readonly Type SideType = typeof(TennisMatch).Assembly.GetType("MoveIt.Games.Tennis.HandSide");
    static readonly System.Reflection.MethodInfo SideUpdate = SideType?.GetMethod("Update"), Takes = typeof(TennisMatch).GetMethod("HandSide");

    sealed class Seen { public double T; public Vector2 L, R, S; public float V; }

    /// <summary>A match in which every ball of the players' is swung at with <paramref name="kind"/>, <paramref name="spread"/> s round its arrival.</summary>
    static void Match(string kind, bool two, int seed, Tally tally, float spread, float seconds)
    {
        const float torso = 0.25f, age = 0.075f, cameraFps = 31f;
        var m = new TennisMatch(TennisLevel.For(TennisDifficulty.Medium, 1, seed % 14), mode: two ? TennisMode.Versus : TennisMode.Solo, seed: seed, firstServer: seed % 2);
        Tune(m);
        int players = two ? 2 : 1;
        var rng = new System.Random(seed * 31 + 7);
        var arms = new Arm[players]; var dets = new SwingDetector[players]; var queue = new Queue<Seen>[players];
        var sides = new object[players]; if (SideType != null) for (int i = 0; i < players; i++) sides[i] = Activator.CreateInstance(SideType);
        for (int i = 0; i < players; i++) { arms[i] = new Arm(); dets[i] = Detector(); queue[i] = new Queue<Seen>(); }
        double planned = -1, toss = -1, nextFrame = 0; int turn = 0;
        double peak = -1, contact = -1; bool counted = true, inTime = false, reported = false; int swingsBefore = 0, owner = 0; CourtPlayer hitter = null; double early = 0, late = 0; bool ballRight = false;
        double toyAt = -1; string last = "";
        void Close(bool hit, double at)
        {
            if (counted) return;
            counted = true;
            if (!inTime) return;
            tally.Balls++;
            if (hit) { if ((hitter.SwingStroke == Stroke.Backhand) == kind.EndsWith(">")) tally.Ways++; if ((hitter.SwingStroke == Stroke.Backhand) == (m.Next.Side * hitter.RacketSide < 0f)) tally.Ready++; if (hitter.PrepareStroke == hitter.SwingStroke) tally.Racket++; tally.Hits++; tally.Leave.Add(at - Math.Max(peak, contact)); if (toyAt > 0) tally.Toy.Add(toyAt - peak); }
            else { string why = reported ? "told, no hit: " + last : "not told in time: " + last; tally.Lost[why] = tally.Lost.GetValueOrDefault(why) + 1; }
        }
        m.Events += e =>
        {
            if (e.Kind == MatchEventKind.Hit && m.IsHuman(e.Team) && !m.LastWasServe) Close(true, m.Time);
            if (e.Kind == MatchEventKind.Hit && m.LastWasServe) counted = true;
            if (e.Kind == MatchEventKind.Point) Close(false, m.Time);
        };
        m.Begin();
        while (m.Phase != MatchPhase.Over && m.Time < seconds)
        {
            var n = m.Next;
            if (m.Phase == MatchPhase.Rally && n.Active && n.Hitter.Controller >= 0 && !n.Taken && Math.Abs(n.Time - planned) > 1e-6)
            {
                planned = contact = n.Time; owner = n.Hitter.Controller; hitter = n.Hitter; swingsBefore = hitter.Swings; toyAt = -1; reported = false; last = "nothing told";
                m.Window(n, out early, out late);
                double off = Math.Max(-early * 0.85, Math.Min(late * 0.85, Gauss(rng) * spread));
                peak = n.Time + off; counted = false; inTime = n.Reachable;
                ballRight = n.Side * Court.RightSign(n.Team) > 0;
                arms[owner].Stroke(kind, m.Time, peak, rng);
            }
            if (m.Phase == MatchPhase.Toss && m.Server.Controller >= 0 && Math.Abs(m.TossTop - toss) > 1e-6)
            { toss = m.TossTop; arms[m.Server.Controller].Stroke("<", m.Time, m.TossTop + Gauss(rng) * 0.04, rng); }
            m.Step(Dt);
            if (!counted && toyAt < 0 && hitter.Swings != swingsBefore) toyAt = m.Time;
            // the camera's pictures: one player every one of them; two take turns, the one the ball is coming to two of three
            while (nextFrame <= m.Time)
            {
                int who = 0;
                if (two)
                {
                    int focus = m.Phase == MatchPhase.Rally && m.Next.Active && !m.Next.Taken && !m.Next.Missed ? m.Next.Hitter.Controller : m.Phase is MatchPhase.Serve or MatchPhase.Toss ? m.Server.Controller : -1;
                    who = focus < 0 ? turn % 2 : turn % 3 == 2 ? 1 - focus : focus;
                    turn++;
                }
                double t = nextFrame; nextFrame += 1.0 / cameraFps;
                var p = arms[who].At(t); float speed = (float)((arms[who].At(t + 0.01) - p).magnitude / 0.01);
                Vector2 N(float k) => new Vector2(Gauss(rng), Gauss(rng)) * k;
                float vis = speed > 6f && rng.NextDouble() < 0.12 ? 0.35f : speed > 4f && rng.NextDouble() < 0.3 ? 0.7f : 0.95f;   // blurs, as on the box
                queue[who].Enqueue(new Seen { T = t, S = new Vector2(0.9f, 0.62f) + N(0.006f) * torso, L = new Vector2(-0.45f, -0.95f) + N(0.009f), R = p + N(0.009f + Mathf.Min(0.08f, speed * 0.01f)), V = vis });
            }
            for (int k = 0; k < players; k++)
                while (queue[k].Count > 0 && queue[k].Peek().T + age <= m.Time)
                {
                    var s = queue[k].Dequeue(); var sh = new Vector2(0.9f, 0.62f);
                    bool swung = false; SwingEvent e = default;
                    if (Settled == null) m.SawUntil(k, s.T);   // (before 2026-12-25: as far as the camera has seen)
                    swung = dets[k].Update(s.T, s.S, torso, sh + s.L * torso, 0.95f, sh + s.R * torso, s.V, out e);
                    if (sides[k] != null) Takes.Invoke(m, new object[] { k, SideUpdate.Invoke(sides[k], new object[] { s.T, s.R, s.V, true }) });
                    if (swung)
                    {
                        bool ours = k == owner && !counted && Math.Abs(e.Time - peak) < 0.2;
                        if (ours) { reported = true; tally.Told.Add(m.Time - peak); }
                        var result = m.Swing(k, e.Time, e.Speed, e.Direction, e.RightHand, e.Gentle);
                        if (k == owner && !counted) last = $"{result}{(e.Gentle ? " gentle" : "")}{(ours ? "" : " (another move)")}";
                    }
                    if (Settled != null) m.SawUntil(k, (double)Settled.GetValue(dets[k]));
                }
        }
    }

    sealed class Tally
    {
        public int Balls, Hits, Ways, Ready, Racket; public readonly Dictionary<string, int> Lost = new Dictionary<string, int>();
        public readonly List<double> Leave = new List<double>(), Toy = new List<double>(), Told = new List<double>();
        static string P(List<double> v) { if (v.Count == 0) return "-"; v.Sort(); return $"{v[v.Count / 10] * 1000:0} / {v[v.Count / 2] * 1000:0} / {v[v.Count * 9 / 10] * 1000:0}"; }
        public string Line => FormattableString.Invariant($"{Balls,5} balls, hit {100f * Hits / Math.Max(1, Balls),5:0.0} %   the toy swings that way {100f * Ways / Math.Max(1, Hits),3:0} %, its racket was back there {100f * Racket / Math.Max(1, Hits),3:0} %, the ball on that side {100f * Ready / Math.Max(1, Hits),3:0} %   told {P(Told),-18} ball leaves {P(Leave),-18} {string.Join(", ", Lost.Select(l => $"{l.Key}: {l.Value}"))}");
    }

    [Test, Explicit] public void Loop()
    {
        bool two = Env("TENNIS_TWO") == "1"; int seeds = int.Parse(Env("TENNIS_SEEDS", "14"));
        Console.WriteLine($"-- {(two ? "two players" : "one player")}: ms after the hand's fastest moment, p10 / p50 / p90");
        foreach (var kind in Env("TENNIS_KINDS", "<;>;drawn <;drawn >;wound <;wound >;flick <;flick >").Split(';'))
        {
            var tally = new Tally();
            for (int seed = 1; seed <= seeds; seed++) Match(kind, two, seed, tally, 0.07f, 90f);
            Console.WriteLine($"  {kind.Replace("<", "right to left").Replace(">", "left to right"),-22} {tally.Line}");
        }
    }

    // ------------------------------------------------------------------------------------------------ real arms

    static float[] N(string line, string key) { var m = Regex.Match(line, "\"" + key + "\":\\s*\\[([^\\]]*)\\]"); return m.Success ? m.Groups[1].Value.Split(',').Select(F).ToArray() : null; }
    static double V(string line, string key, double or) { var m = Regex.Match(line, "\"" + key + "\":\\s*(-?[0-9.eE+-]+)"); return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : or; }

    [Test, Explicit] public void Dump()
    {
        foreach (var path in Env("DUMP_IN").Split(';').Where(p => p.Length > 0))
        {
            var samples = new List<(double t, Vector2 l, float lv, Vector2 r, float rv, Vector2 sh, float torso)>(); float torso = 0f;
            foreach (var line in File.ReadLines(path))
            {
                var k = N(line, "k"); if (k == null || k.Length < 68) continue;
                double t = V(line, "t", 0) / 1000.0; float a = (float)V(line, "a", V(line, "w", 4) / V(line, "h", 3));
                Vector2 P(int i) => new Vector2((1f - k[i * 4]) * a, 1f - k[i * 4 + 1]);
                var sh = (P(5) + P(6)) * 0.5f; float now = ((P(11) + P(12)) * 0.5f - sh).magnitude; torso = torso <= 0f ? now : Mathf.Lerp(torso, now, 0.15f);
                samples.Add((t, P(9), k[9 * 4 + 3], P(10), k[10 * 4 + 3], sh, torso));
            }
            foreach (var (name, keep) in new (string, Func<int, bool>)[] { ("all", i => true), ("2of3", i => i % 3 != 2), ("1of2", i => i % 2 == 0) })
            {
                var text = new StringBuilder();
                // each hand on its own, as the racket hand (the recordings are of boxing: both hands strike)
                foreach (bool right in new[] { true, false })
                {
                    var d = Detector(); d.RightHanded = right;
                    for (int i = 0; i < samples.Count; i++)
                    {
                        if (!keep(i)) continue; var s = samples[i]; var rest = s.sh + new Vector2(right ? -0.45f : 0.45f, -0.95f) * s.torso;
                        if (d.Update(s.t, s.sh, s.torso, right ? rest : s.l, right ? 0.95f : s.lv, right ? s.r : rest, right ? s.rv : 0.95f, out var e))
                            text.Append(FormattableString.Invariant($"{s.t:0.0000},{e.Time:0.0000},{(e.RightHand ? 1 : -1)},{Mathf.Atan2(e.Direction.y, e.Direction.x) * Mathf.Rad2Deg:0},{e.Speed:0.00},{(e.Gentle ? 1 : 0)}\n"));
                    }
                }
                File.WriteAllText($"{Env("DUMP_OUT")}/{Path.GetFileNameWithoutExtension(path)}.{name}.csv", text.ToString());
            }
        }
    }

    // ------------------------------------------------------------------------------------------------ the calls

    [Test, Explicit] public void Calls()
    {
        foreach (var (mode, difficulty, spread) in new[] { (TennisMode.Solo, TennisDifficulty.Hard, 0.13f), (TennisMode.Versus, TennisDifficulty.Easy, 0.08f), (TennisMode.Versus, TennisDifficulty.Medium, 0.13f),
                                                           (TennisMode.Versus, TennisDifficulty.Hard, 0.08f), (TennisMode.Together, TennisDifficulty.Medium, 0.13f) })
        {
            int outs = 0, inAlley = 0; float nearest = 99f; double seconds = 0, flight = 0; int points = 0, hits = 0, balls = 0, away = 0, flights = 0; var ends = new Dictionary<PointReason, int>();
            for (int seed = 1; seed <= 10; seed++)
            {
                var m = new TennisMatch(TennisLevel.For(difficulty, 1, seed, mode != TennisMode.Together), mode: mode, seed: seed, firstServer: seed % 2);
                Tune(m);
                var rng = new System.Random(seed); double planned = -1, at = 0, toss = -1, serveAt = 0, lastHit = -1; bool waiting = false, serving = false;
                m.Events += e =>
                {
                    if (e.Kind == MatchEventKind.Hit) { hits++; if (lastHit > 0) { flight += m.Time - lastHit; flights++; } lastHit = m.Time; }
                    if (e.Kind == MatchEventKind.Point) { points++; lastHit = -1; ends[e.Reason] = ends.GetValueOrDefault(e.Reason) + 1; }
                    if (e.Kind != MatchEventKind.Bounce || e.In) return;
                    // how far past the lines in play it came down; in singles, inside the doubles alleys (drawn until 2026-12-25)?
                    float x = Mathf.Abs(e.Position.x), z = Mathf.Abs(e.Position.z) - Court.HalfLength;
                    outs++; nearest = Mathf.Min(nearest, Mathf.Max(x - m.HalfWidth, z)); if (m.Singles && x < Court.HalfWidth + 0.15f && z < 0f) inAlley++;
                };
                m.Begin();
                while (m.Phase != MatchPhase.Over && m.Time < 900f)
                {
                    m.Step(Dt); m.SawUntil(0, m.Time); m.SawUntil(1, m.Time);
                    var n = m.Next;
                    if (m.Phase == MatchPhase.Toss && m.Server.Controller >= 0 && Math.Abs(m.TossTop - toss) > 1e-6) { toss = m.TossTop; serveAt = toss + Gauss(rng) * 0.05; serving = true; }
                    if (serving && m.Time >= serveAt) { serving = false; m.Swing(m.Server.Controller, serveAt, 6f, Vector2.down); }
                    if (m.Phase == MatchPhase.Rally && n.Active && n.Hitter.Controller >= 0 && !n.Taken && Math.Abs(n.Time - planned) > 1e-6)
                    { planned = n.Time; at = planned + Gauss(rng) * spread; waiting = true; balls++; if (!n.Reachable) away++; }
                    if (waiting && m.Time >= at) { waiting = false; if (n.Active && n.Hitter.Controller >= 0) m.Swing(n.Hitter.Controller, at, 5f + 3f * (float)rng.NextDouble(), new Vector2(-n.Side * Court.RightSign(n.Team), 0.1f).normalized); }
                }
                seconds += m.Time;
            }
            Console.WriteLine(FormattableString.Invariant($"  {mode + " " + difficulty,-16} {outs,3} balls called out: the nearest {(outs > 0 ? nearest : 0):0.00} m past the line, {inAlley} between the singles and the doubles lines; {points} points ({string.Join(", ", ends.Select(e => $"{e.Key} {e.Value}"))}), {hits / (float)Math.Max(1, points):0.0} hits, {seconds / Math.Max(1, points):0.0} s a point; {flight / Math.Max(1, flights):0.00} s from hit to hit; out of reach {100f * away / Math.Max(1, balls):0.0} %"));
        }
    }
}
