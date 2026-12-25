using System;
using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Iks
{
    public enum Kind
    {
        /// <summary>Red: whoever touches it in the photo is splattered.</summary>
        X,
        /// <summary>Green: whoever touches it in the photo has a golden one, and a splat is washed off.</summary>
        O,
        /// <summary>Red, right across: duck under it, step beside it, jump over it.</summary>
        Bar,
    }

    /// <summary>One thing the brush paints on the picture (view space).</summary>
    public sealed class Mark
    {
        public Kind Kind;
        public Vector2 At;
        /// <summary>From its middle to a stroke's end; an O's radius.</summary>
        public float Size;
        /// <summary>Half as wide as its strokes.</summary>
        public float R;
        /// <summary>Degrees.</summary>
        public float Turn;
        /// <summary>A bar's ends.</summary>
        public Vector2 A, B;
        /// <summary>Painted from .. till (seconds after the page began).</summary>
        public float Begin, End;
        /// <summary>Whose it is (two players: each has their own half), and which of the brush strokes' pictures it is.</summary>
        public int Player, Look;

        /// <summary>Its red strokes: two for an X, one for a bar.</summary>
        public int Strokes => Kind == Kind.X ? 2 : 1;

        public Capsule Stroke(int i)
        {
            if (Kind == Kind.Bar) return new Capsule(A, B, R);
            float a = (Turn + (i == 0 ? -45f : 45f)) * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (Size - R);
            return new Capsule(At + d, At - d, R);   // (from the top down, as one writes it)
        }

        /// <summary>The smallest gap to a body, and where: under 0 they touch.</summary>
        public float Gap(List<Capsule> body, out int which, out Vector2 at)
        {
            which = -1;
            at = At;
            float best = float.MaxValue;
            int strokes = Kind == Kind.O ? 1 : Strokes;
            for (int s = 0; s < strokes; s++)
            {
                var c = Kind == Kind.O ? new Capsule(At, At, Size * 0.62f) : Stroke(s);
                for (int i = 0; i < body.Count; i++)
                {
                    float g = body[i].Gap(c, out var p);
                    if (g >= best) continue;
                    best = g;
                    which = i;
                    at = p;
                }
            }
            return best;
        }

        public float Gap(List<Capsule> body) => Gap(body, out _, out _);
    }

    /// <summary>What there is room for: the part of the picture in the mirror, and what of the body the camera sees there.</summary>
    public struct Field
    {
        /// <summary>View space.</summary>
        public Rect Room;
        /// <summary>Nothing is painted lower than this (a table, the picture's edge).</summary>
        public float Low;
        public bool Knees, Ankles;
    }

    /// <summary>Somebody to make a page for: how they are built and where they stand.</summary>
    public sealed class Stander
    {
        public Build Build = new Build();
        /// <summary>Between their feet as they stand at rest (view space), and their torso's length.</summary>
        public Vector2 Floor;
        public float Unit = 0.18f;
        public Field Field;
        /// <summary>The body as it is now (the first X goes there).</summary>
        public Figure Now = new Figure();
        /// <summary>What they did on the page before: the next one asks for something else.</summary>
        public Move Last = Move.None;
        /// <summary>How hard their half of the page is (below 0: as the wish says).</summary>
        public float Strength = -1f;
        /// <summary>An O for them whatever the wish says (1), none (-1), as the wish says (0).</summary>
        public int O;
    }

    /// <summary>What a page asks for.</summary>
    public enum Move { None, Step, Up, Lean, Duck, Wide, OneUp, Strong, Star, Under, Beside, Over }

    /// <summary>A page: the marks for one or two players, and for each a way to stand that works.</summary>
    public sealed class Page
    {
        public readonly List<Mark> Marks = new List<Mark>();
        public readonly Move[] Move = new Move[2];
        public readonly Stance[] Way = new Stance[2];
        /// <summary>How many of the ways to stand in the book work here (0 .. 1), each player's.</summary>
        public readonly float[] Free = new float[2];
        /// <summary>That player hardly fits into the picture (too close): there is only one X, with a small move out of it.</summary>
        public readonly bool[] Cramped = new bool[2];
        /// <summary>The last mark is painted; the lamps begin.</summary>
        public float Painted;
        /// <summary>That player's last mark is painted: from then on they know it all.</summary>
        public readonly float[] Done = new float[2];
        /// <summary>The flash.</summary>
        public float Flash;
        public bool Jump;
    }

    /// <summary>
    /// Makes a page. It begins with a way to stand that this body can do (a <see cref="Stance"/> out of the book, built like the player), then paints round
    /// it: so every page can be done, by a child as by a grown-up, and only where the camera sees them. The first X always lands on where they are. How hard
    /// it is isn't guessed: of all the ways in the book, tried in a row of places, it counts how many work (<see cref="Page.Free"/>) and takes the page whose
    /// number is nearest to the one wanted. No engine and no Unity random: it runs beside the game, on a thread of its own.
    /// </summary>
    public sealed class PageMaker
    {
        readonly System.Random _r;
        public PageMaker(int seed) => _r = new System.Random(seed);

        float Range(float a, float b) => a + (float)_r.NextDouble() * (b - a);
        bool Chance(float p) => _r.NextDouble() < p;

        readonly struct Entry
        {
            public readonly Move Move;
            public readonly Stance Way;
            /// <summary>Asked for from this strength on.</summary>
            public readonly float From;
            public Entry(Move m, float from, Stance s) { Move = m; From = from; Way = s; }
        }

        static Stance S(float armL, float bendL, float armR, float bendR, float crouch = 0f, float lean = 0f, float legL = 5f, float legR = 5f, float x = 0f, float air = 0f) =>
            new Stance { ArmL = armL, BendL = bendL, ArmR = armR, BendR = bendR, Crouch = crouch, Lean = lean, LegL = legL, LegR = legR, X = x, Air = air };

        /// <summary>The book: ways to stand that anybody can do. The unlike ones are used in a mirror as well.</summary>
        static readonly Entry[] Book =
        {
            new Entry(Move.Step, 0.00f, S(8, 0, 8, 0)),
            new Entry(Move.Up, 0.00f, S(168, 6, 168, 6)),
            new Entry(Move.Up, 0.25f, S(150, 40, 150, 40)),
            new Entry(Move.Lean, 0.05f, S(6, 0, 20, 0, lean: 24f, legL: 12f, legR: 4f)),
            new Entry(Move.Lean, 0.35f, S(150, 20, 10, 0, lean: 28f, legL: 14f, legR: 4f)),
            new Entry(Move.Duck, 0.05f, S(8, 0, 8, 0, crouch: 0.75f)),
            new Entry(Move.Duck, 0.45f, S(150, 20, 150, 20, crouch: 0.7f)),
            new Entry(Move.Duck, 0.35f, S(92, 0, 92, 0, crouch: 0.6f)),
            new Entry(Move.Wide, 0.10f, S(90, 0, 90, 0)),
            new Entry(Move.OneUp, 0.10f, S(6, 0, 172, 0)),
            new Entry(Move.OneUp, 0.30f, S(8, 0, 90, 0)),
            new Entry(Move.OneUp, 0.40f, S(90, 0, 172, 0)),
            new Entry(Move.Strong, 0.20f, S(90, 88, 90, 88)),
            new Entry(Move.Strong, 0.45f, S(90, 88, 88, -86)),
            new Entry(Move.Strong, 0.35f, S(40, -118, 40, -118)),
            new Entry(Move.Star, 0.30f, S(130, 0, 130, 0, legL: 26f, legR: 26f)),
            new Entry(Move.Star, 0.50f, S(20, 0, 150, 10, legL: 30f, legR: 6f, lean: 8f)),
        };

        public static int Ways => Book.Length;

        /// <summary>How a page is, by how far one has come (0 .. 1 the hardest page .. 2 the least time for it).</summary>
        public struct Wish
        {
            public float Strength;
            /// <summary>The first page of a run: the simplest there is.</summary>
            public bool First;
            public bool O, Bar;
        }

        public static int Exes(float s) => s < 0.06f ? 1 : s < 0.18f ? 2 : s < 0.40f ? 3 : s < 0.70f ? 4 : 5;
        /// <summary>The air between the way that works and the paint (torso lengths).</summary>
        public static float Air(float s) => Mathf.Lerp(0.24f, 0.10f, s);
        /// <summary>How many of the book's ways should work.</summary>
        public static float FreeWanted(float s) => Mathf.Lerp(0.55f, 0.05f, Mathf.Sqrt(Mathf.Clamp01(s)));

        const float XSize = 0.37f, XWide = 0.105f, OSize = 0.30f, BarWide = 0.11f;

        public Page Make(Wish wish, params Stander[] players)
        {
            var page = new Page();
            for (int p = 0; p < players.Length; p++)
            {
                var own = wish;
                if (players[p].Strength >= 0f) own.Strength = players[p].Strength;
                own.O = own.O && players[p].O >= 0 || players[p].O > 0;
                MakeFor(page, own, players[p], p);
            }
            // the brush goes from one player's to the other's; the Os last (they are what one goes for). Whoever plays the harder half gets theirs later, so has less time for it
            float t = 0.25f, s = Mathf.Clamp01(wish.Strength);
            float hop = Mathf.Lerp(0.20f, 0.12f, s);
            var later = new float[2];
            if (players.Length > 1)
            {
                later[Chance(0.5f) ? 0 : 1] = 0.5f;
                for (int p = 0; p < 2; p++) later[p] += 12f * Mathf.Max(0f, Mathf.Clamp01(Of(p)) - Mathf.Clamp01(Of(1 - p)));
            }
            float Of(int p) => p < players.Length && players[p].Strength >= 0f ? players[p].Strength : wish.Strength;
            var order = new List<Mark>(page.Marks);
            order.Sort((a, b) => (Rank(a) + later[a.Player]).CompareTo(Rank(b) + later[b.Player]));
            page.Marks.Clear();
            foreach (var m in order)
            {
                float paint = m.Kind switch { Kind.X => Mathf.Lerp(0.46f, 0.30f, s), Kind.O => Mathf.Lerp(0.42f, 0.32f, s), _ => Mathf.Lerp(0.60f, 0.42f, s) };
                if (players.Length > 1) paint *= 0.8f;
                m.Begin = t + hop;
                m.End = m.Begin + paint;
                t = m.End;
                page.Done[m.Player] = t;
                page.Marks.Add(m);
            }
            page.Painted = t;
            for (int p = 0; p < players.Length; p++) page.Flash = Mathf.Max(page.Flash, page.Done[p] + Hold(Of(p), wish.First) + (page.Jump ? 0.3f : 0f));
            page.Flash = Mathf.Max(page.Flash, t + 0.5f);
            return page;
        }

        static int Rank(Mark m) => (m.Kind == Kind.Bar ? 0 : m.Kind == Kind.X ? 1 : 7) + m.Look;

        /// <summary>From the last stroke to the flash: three lamps. Past the hardest page (1) only this goes on getting shorter.</summary>
        public static float Hold(float strength, bool first = false) => first ? 3.0f : strength <= 1f ? Mathf.Lerp(2.4f, 1.25f, strength) : Mathf.Lerp(1.25f, 0.55f, strength - 1f);

        // ---- one player's

        readonly List<Capsule> _way = new List<Capsule>(24), _now = new List<Capsule>(24), _caps = new List<Capsule>(24);
        readonly List<(Capsule[] body, bool rest, Stance way)> _ways = new List<(Capsule[], bool, Stance)>(512);
        readonly Figure _figure = new Figure();

        void MakeFor(Page page, Wish wish, Stander who, int player)
        {
            float u = who.Unit, s = Mathf.Clamp01(wish.Strength);
            who.Now.Capsules(_now);
            if (_now.Count == 0) { Put(Stance.Rest, who); _figure.Capsules(_now); }
            Try(who);
            List<Mark> best = null;
            Entry bestEntry = default;
            Stance bestWay = default;
            float bestFree = 0f, bestScore = float.MaxValue, wanted = FreeWanted(s);
            for (int attempt = 0; attempt < 40; attempt++)
            {
                if (best != null && (attempt >= 6 || bestScore < 0.03f)) break;
                if (!Pick(wish, who, attempt, out var entry, out var way)) continue;
                var marks = Paint(wish, who, player, entry, way);
                if (marks == null) continue;
                if (wish.O && attempt < 25 && !marks.Exists(m => m.Kind == Kind.O)) continue;     // (a way with the hands at the body has no place for one)
                float free = FreeOf(marks, out int count);
                if (count < 2) continue;                          // (never only one way out)
                float score = Mathf.Abs(free - wanted);
                if (score >= bestScore) continue;
                bestScore = score;
                best = marks;
                bestEntry = entry;
                bestWay = way;
                bestFree = free;
            }
            if (best == null) best = Small(page, who, player, out bestWay, out bestFree, out bestEntry);
            page.Marks.AddRange(best);
            page.Move[player] = bestEntry.Move;
            page.Way[player] = bestWay;
            page.Free[player] = bestFree;
            if (bestEntry.Move == Move.Over) page.Jump = true;
            who.Last = bestEntry.Move;
        }

        /// <summary>Puts <see cref="_figure"/> where the player would be, standing this way; what the camera doesn't see of them isn't there.</summary>
        void Put(in Stance way, Stander who)
        {
            way.Place(who.Build, who.Floor, who.Unit, _figure);
            if (!who.Field.Knees) _figure.Sure[(int)Joint.LeftKnee] = _figure.Sure[(int)Joint.RightKnee] = false;
            if (!who.Field.Ankles || !who.Field.Knees) _figure.Sure[(int)Joint.LeftAnkle] = _figure.Sure[(int)Joint.RightAnkle] = false;
        }

        /// <summary>
        /// Nearly no room (somebody right before the camera): one X on the edge of the body, out of which the most ways lead. When the body doesn't fit into the picture at all, a way
        /// counts as long as its middle is in there. There is always one.
        /// </summary>
        List<Mark> Small(Page page, Stander who, int player, out Stance way, out float free, out Entry entry)
        {
            float u = who.Unit;
            var room = who.Field.Room;
            page.Cramped[player] = true;
            var one = new List<Mark>(1) { null };
            Mark best = null;
            int most = 0;
            for (int loose = 0; loose < 2 && most == 0; loose++)
            {
                if (loose == 1) Try(who, true);
                for (int t = 0; t < 160; t++)
                {
                    var c = _now[_r.Next(_now.Count)];
                    var at = Vector2.Lerp(c.A, c.B, Range(0f, 1f)) + new Vector2(Range(-0.45f, 0.45f), Range(-0.45f, 0.45f)) * u;
                    var m = Ex(at, u, player, 0, 0.8f);
                    if (!room.Contains(at) || at.y < who.Field.Low || m.Gap(_now) > -0.05f * u) continue;
                    one[0] = m;
                    FreeOf(one, out int count);
                    if (count <= most) continue;
                    most = count;
                    best = m;
                }
            }
            entry = Book[0];
            way = Book[0].Way;
            free = 0f;
            if (best == null)   // (not one place on them that the picture shows: beside them, then nothing touches it)
            {
                way.X = who.Floor.x > room.center.x ? -1.3f : 1.3f;
                best = Ex(room.center, u, player, 0, 0.8f);
            }
            one[0] = best;
            // the way that is nearest to how they stand
            float near = float.MaxValue;
            foreach (var (body, rest, w) in _ways)
            {
                float far = Mathf.Abs(w.X) + (rest ? 0f : 0.8f);
                if (far >= near || !Clear(one, body)) continue;
                near = far;
                way = w;
            }
            if (_ways.Count > 0) free = most / (float)_ways.Count;
            return one;
        }

        /// <summary>Is the body in the picture, all that counts of it?</summary>
        bool Fits(Stander who)
        {
            var room = who.Field.Room;
            float m = 0.08f * who.Unit;
            for (int i = 0; i < _figure.J.Length; i++)
            {
                if (!_figure.Sure[i]) continue;
                var p = _figure.J[i];
                if (p.x < room.xMin + m || p.x > room.xMax - m || p.y > room.yMax - m) return false;
            }
            return _figure[Joint.Nose].y + 0.30f * who.Unit < room.yMax;
        }

        /// <summary>All of the book, each way in a row of places, as this body would look.</summary>
        void Try(Stander who, bool loose = false)
        {
            var room = who.Field.Room;
            _ways.Clear();
            for (int i = 0; i < Book.Length; i++)
                for (int side = 0; side < 2; side++)
                {
                    if (side == 1 && Same(Book[i].Way)) continue;
                    for (float x = -1.8f; x <= 1.81f; x += 0.3f)
                    {
                        var w = side == 0 ? Book[i].Way : Book[i].Way.Mirrored;
                        w.X = x;
                        Put(w, who);
                        if (loose ? _figure.Hips.x < room.xMin || _figure.Hips.x > room.xMax : !Fits(who)) continue;
                        _figure.Capsules(_caps);
                        _ways.Add((_caps.ToArray(), i == 0, w));
                    }
                }
        }

        static bool Same(in Stance s) => Mathf.Approximately(s.ArmL, s.ArmR) && Mathf.Approximately(s.BendL, s.BendR) && Mathf.Approximately(s.Lean, 0f) && Mathf.Approximately(s.LegL, s.LegR);

        float FreeOf(List<Mark> marks, out int count)
        {
            count = 0;
            foreach (var (body, _, _) in _ways) if (Clear(marks, body)) count++;
            return _ways.Count == 0 ? 0f : count / (float)_ways.Count;
        }

        static bool Clear(List<Mark> marks, Capsule[] body)
        {
            foreach (var m in marks)
            {
                if (m.Kind == Kind.O) continue;
                for (int s = 0; s < m.Strokes; s++)
                {
                    var c = m.Stroke(s);
                    for (int i = 0; i < body.Length; i++) if (body[i].Touches(c)) return false;
                }
            }
            return true;
        }

        bool Pick(Wish wish, Stander who, int attempt, out Entry entry, out Stance way)
        {
            entry = default;
            way = default;
            float s = Mathf.Clamp01(wish.Strength);
            if (wish.Bar && attempt < 20)
            {
                bool over = who.Field.Ankles && Chance(0.45f);
                var move = over ? Move.Over : who.Last == Move.Under ? Move.Beside : who.Last == Move.Beside ? Move.Under : Chance(0.6f) ? Move.Under : Move.Beside;
                way = move switch
                {
                    Move.Under => S(10, 0, 10, 0, crouch: 0.85f),
                    Move.Over => S(60, 0, 60, 0, crouch: 0.25f, air: 0.55f),
                    _ => S(8, 0, 8, 0),
                };
                if (move == Move.Beside) way.X = (Chance(0.5f) ? 1f : -1f) * Range(0.95f, 1.25f);
                entry = new Entry(move, 0f, way);
            }
            else
            {
                for (int k = 0; k < 30; k++)
                {
                    var e = Book[wish.First || attempt >= 25 ? 0 : _r.Next(Book.Length)];
                    if (e.From > s + 0.02f || e.Move == who.Last && attempt < 25) continue;
                    if (e.Move == Move.Star && !who.Field.Knees) continue;
                    entry = e;
                    way = Chance(0.5f) ? e.Way : e.Way.Mirrored;
                    break;
                }
                if (entry.Move == Move.None) return false;
                way.X = entry.Move == Move.Step ? (Chance(0.5f) ? 1f : -1f) * Range(1.0f, 1.0f + 0.4f * s) : (Chance(0.5f) ? 1f : -1f) * Range(0.15f, 0.35f + 0.4f * s);
            }
            // (drifting off to one side over the pages: back toward the middle)
            float off = (who.Floor.x - who.Field.Room.center.x) / who.Unit;
            if (Mathf.Abs(off) > 0.7f && way.X * off > 0f) way.X = -way.X;
            Put(way, who);
            if (Fits(who)) return true;
            way.X = -way.X;
            Put(way, who);
            return Fits(who);
        }

        Mark Ex(Vector2 at, float u, int player, int k, float bigger = 1f) =>
            new Mark { Kind = Kind.X, At = at, Size = XSize * bigger * u, R = XWide * Mathf.Sqrt(bigger) * u, Turn = Range(-9f, 9f), Player = player, Look = k };

        List<Mark> Paint(Wish wish, Stander who, int player, Entry entry, Stance way)
        {
            float u = who.Unit, s = Mathf.Clamp01(wish.Strength), air = Air(s) * u;
            var field = who.Field;
            var marks = new List<Mark>(8);
            _figure.Capsules(_way);   // (Pick left the way that works in _figure)
            Vector2 mid = (_figure.Shoulders + _figure.Hips) * 0.5f;
            float low = Mathf.Max(field.Low, field.Room.yMin) + 0.05f * u;

            // the Os: at the hands of the way that works
            if (wish.O && entry.Move != Move.Over)
            {
                int many = s > 0.5f && Chance(0.4f) ? 2 : 1;
                bool right = Chance(0.5f);
                for (int k = 0; k < 2 && marks.Count < many; k++, right = !right)
                {
                    var h = right ? _figure.Hand(Joint.RightElbow, Joint.RightWrist) : _figure.Hand(Joint.LeftElbow, Joint.LeftWrist);
                    // (not on the body itself: one must reach for it)
                    if (Mathf.Abs(h.x - mid.x) < 0.62f * u && h.y < _figure.Shoulders.y + 0.55f * u) continue;
                    var o = new Mark { Kind = Kind.O, At = h, Size = OSize * u, R = XWide * 0.8f * u, Turn = Range(0f, 360f), Player = player, Look = marks.Count };
                    if (Inside(o.At, o.Size, field.Room, low)) marks.Add(o);
                }
            }

            int exes = Exes(s);
            if (entry.Move is Move.Under or Move.Beside or Move.Over)
            {
                var bar = Bar(entry.Move, who, player);
                if (bar == null || bar.Gap(_way) < air * 0.6f) return null;
                marks.Add(bar);
                exes = Mathf.Max(0, exes - 2);
            }

            bool lands = false;
            foreach (var m in marks) if (m.Kind == Kind.Bar && m.Gap(_now) < 0f) lands = true;
            for (int k = 0; k < exes; k++)
            {
                Mark chosen = null;
                float top = float.MinValue;
                _open.Clear();
                foreach (var (body, rest, _) in _ways) if (rest && Clear(marks, body)) _open.Add(body);
                bool must = !lands && k == 0;
                float bigger = !wish.First && s > 0.3f && Chance(0.25f) ? 1.35f : 1f;
                for (int t = 0; t < 70; t++)
                {
                    Vector2 at;
                    if (must)   // where they are now
                    {
                        var c = _now[_r.Next(_now.Count)];
                        at = Vector2.Lerp(c.A, c.B, Range(0f, 1f)) + new Vector2(Range(-0.3f, 0.3f), Range(-0.3f, 0.3f)) * u;
                    }
                    else at = mid + new Vector2(Range(-1.7f, 1.7f), Range(-1.9f, 1.8f)) * u;
                    var m = Ex(at, u, player, k, bigger);
                    if (!Inside(at, m.Size * 0.8f, field.Room, low)) continue;
                    float gap = m.Gap(_way), least = must ? air * 0.6f : air;
                    if (gap < least) continue;
                    bool apart = true;
                    foreach (var o in marks) if (Apart(o, m) < 0.10f * u) { apart = false; break; }
                    if (!apart) continue;
                    float now = m.Gap(_now);
                    if (must && now > -0.08f * u) continue;
                    // near the way that works (it shapes it), on the places where one would just stand
                    float score = 1.5f * Mathf.Exp(-(gap - air) / (0.30f * u)) + (now < 0f ? 0.5f : 0f) + Range(0f, 0.5f);
                    if (score + 1.3f <= top) continue;      // (not even with all it could take away)
                    score += 1.3f * Blocks(m);
                    if (score <= top) continue;
                    top = score;
                    chosen = m;
                }
                if (chosen == null)
                {
                    if (must) return null;
                    break;
                }
                marks.Add(chosen);
                lands = true;
            }
            return marks;
        }

        /// <summary>The places where one could still simply stand.</summary>
        readonly List<Capsule[]> _open = new List<Capsule[]>(16);

        /// <summary>How many of them this one takes away (0 .. 1).</summary>
        float Blocks(Mark m)
        {
            int taken = 0;
            foreach (var body in _open)
            {
                bool hit = false;
                for (int s = 0; s < m.Strokes && !hit; s++)
                {
                    var c = m.Stroke(s);
                    for (int i = 0; i < body.Length && !hit; i++) hit = body[i].Touches(c);
                }
                if (hit) taken++;
            }
            return _open.Count == 0 ? 0f : taken / (float)_open.Count;
        }

        static bool Inside(Vector2 at, float r, Rect room, float low) => at.x - r >= room.xMin && at.x + r <= room.xMax && at.y + r <= room.yMax && at.y - r >= low;

        static float Apart(Mark a, Mark b)
        {
            if (a.Kind != Kind.Bar) return Vector2.Distance(a.At, b.At) - a.Size - b.Size;
            return new Capsule(a.A, a.B, a.R).Gap(new Capsule(b.At, b.At, b.Size));
        }

        Mark Bar(Move move, Stander who, int player)
        {
            float u = who.Unit;
            var room = who.Field.Room;
            var b = who.Build;
            float hips = who.Floor.y + (b.Thigh + b.Shin) * u, shoulders = hips + u;
            float tip = Range(-0.05f, 0.05f) * u;
            var m = new Mark { Kind = Kind.Bar, R = BarWide * u, Player = player };
            switch (move)
            {
                case Move.Under:   // at the height of the face
                    float y = shoulders + b.Nose * u - 0.10f * u;
                    float half = Mathf.Min(1.9f * u, room.width * 0.5f - 0.1f * u), x = Mathf.Clamp(who.Floor.x, room.xMin + half + 0.05f * u, room.xMax - half - 0.05f * u);
                    m.A = new Vector2(x - half, y + tip);
                    m.B = new Vector2(x + half, y - tip);
                    break;
                case Move.Over:    // at the shins
                    float z = who.Floor.y + 0.16f * u;
                    if (z - m.R < who.Field.Low) return null;
                    m.A = new Vector2(Mathf.Max(room.xMin + 0.15f * u, who.Floor.x - 1.7f * u), z + tip * 0.5f);
                    m.B = new Vector2(Mathf.Min(room.xMax - 0.15f * u, who.Floor.x + 1.7f * u), z - tip * 0.5f);
                    break;
                default:           // down through the middle of them
                    float c = who.Now.Whole ? who.Now.Hips.x : who.Floor.x;
                    m.A = new Vector2(c + tip, Mathf.Min(room.yMax - 0.15f * u, shoulders + 1.25f * u));
                    m.B = new Vector2(c - tip, Mathf.Max(Mathf.Max(room.yMin, who.Field.Low) + 0.15f * u, hips - 1.2f * u));
                    break;
            }
            m.At = (m.A + m.B) * 0.5f;
            m.Size = Vector2.Distance(m.A, m.B) * 0.5f;
            return m;
        }
    }
}
