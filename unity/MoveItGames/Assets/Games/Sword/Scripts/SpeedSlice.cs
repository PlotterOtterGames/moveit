using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>Which way to cut, as the player sees it on the (mirrored) screen: the sword hand's way across the
    /// picture.</summary>
    public enum SliceWay { Left, Right, Down, DownLeft, DownRight }

    /// <summary>What sits on the stand (art/sword/slice.py builds each one, cut open at runtime by <c>MeshSlicer</c>).</summary>
    public enum SliceThing { Watermelon, Melon, Orange, Apple, Pumpkin, Pineapple, Cake, Bread, Cheese, Log, Candle, Egg }

    /// <summary>How a thing sounds and bursts when it's cut.</summary>
    public enum SliceStuff { Fruit, Soft, Wood, Wax, Egg }

    public enum SlicePhase { Ready, Dropping, Waiting, Arrow, Cut, Over }

    public enum SliceEventKind
    {
        /// <summary>A new thing drops onto the stand.</summary>
        Thing,
        /// <summary>The arrow shows: the race is on.</summary>
        Arrow,
        /// <summary><see cref="SliceEvent.Player"/> cut it first, the right way: a point.</summary>
        Sliced,
        /// <summary><see cref="SliceEvent.Player"/> cut the wrong way: the blade bounces off, stunned (Wii's caution).</summary>
        Wrong,
        /// <summary><see cref="SliceEvent.Player"/> cut before the arrow: the same.</summary>
        Early,
        /// <summary>Nobody cut it in time: it's taken away, no point.</summary>
        Missed,
        /// <summary><see cref="SliceEvent.Player"/> is a point from winning (Wii's drums change).</summary>
        MatchPoint,
        /// <summary>The match is won by <see cref="SliceEvent.Player"/>.</summary>
        Over,
        /// <summary>The computer's blade sets off (its stroke reaches the thing at <see cref="SliceEvent.Time"/>).</summary>
        CpuSwing,
    }

    public struct SliceEvent
    {
        public SliceEventKind Kind;
        public int Player;
        public SliceWay Way;
        public SliceThing Thing;
        /// <summary>The match time it happened (a cut: when the camera saw it).</summary>
        public double Time;
        /// <summary>A cut: seconds from the arrow showing to the cut.</summary>
        public float Reaction;
    }

    /// <summary>
    /// The computer's Speed Slice from Wii Sports Resort's Swordplay on the user's disc (2026-12-08, docs/wii-sword.md
    /// "Speed Slice"): every ranked duellist (0 the strongest .. 99) has a <c>makiwariResponse</c> (how soon it reacts to
    /// the arrow: Wii waits 17 - 13 x it frames) and a <c>makiwariSpeed</c> (its backswing shorter and quicker), 0.7 / 0.5
    /// for the strongest down to 0, averaged here over the bands of ranks where they change; and a rubber band: the one
    /// behind gets up to 0.3 more of both, the one ahead 0.3 less, five points apart at full.
    /// </summary>
    public static class WiiSpeedSlice
    {
        // the bands' middles (ranks 0-4, 5-15, 16-28, 29-36, 37-52, 53-68, 69-84, 85-99)
        static readonly float[] Ranks = { 2f, 10f, 22f, 32.5f, 44.5f, 60.5f, 76.5f, 92f };
        static readonly float[] Response = { 0.57f, 0.4364f, 0.4012f, 0.3017f, 0.2431f, 0.1653f, 0.0974f, 0.0316f };
        static readonly float[] Speed = { 0.4f, 0.3336f, 0.3146f, 0.2849f, 0.2431f, 0.1653f, 0.0974f, 0.0316f };

        /// <summary>Speed Slice's strength 0 .. 1 as a rank among Wii's duellists (99 .. 0: the whole table; the camera's
        /// share is in <see cref="SliceLevel"/>'s times, not in leaving the top out).</summary>
        public static float Rank(float strength) => Mathf.Lerp(99f, 0f, Mathf.Clamp01(strength));

        public static float ResponseAt(float rank) => At(Response, rank);
        public static float SpeedAt(float rank) => At(Speed, rank);

        /// <summary>Wii's rubber band: the computer's extra response and speed when it's <paramref name="behind"/> points
        /// behind (negative: ahead).</summary>
        public static float Band(int behind) => 0.3f * Mathf.Clamp(behind / 5f, -1f, 1f);

        static float At(float[] table, float rank)
        {
            if (rank <= Ranks[0]) return table[0];
            for (int i = 1; i < Ranks.Length; i++)
                if (rank <= Ranks[i])
                    return Mathf.Lerp(table[i - 1], table[i], (rank - Ranks[i - 1]) / (Ranks[i] - Ranks[i - 1]));
            return table[table.Length - 1];
        }
    }

    /// <summary>
    /// Every number of one Speed Slice match: the rival's speed (its place on the ladder and the difficulty, through
    /// <see cref="WiiSpeedSlice"/>) and how forgiving the rules are (the difficulty). Times in seconds, angles in degrees.
    /// </summary>
    public sealed class SliceLevel
    {
        public SwordDifficulty Difficulty;
        public float Strength;
        /// <summary>Two players against each other (no computer).</summary>
        public bool Versus;
        /// <summary>The rival on the ladder (<see cref="SwordCampaign.Opponent"/>); -1 against another player.</summary>
        public int Rival = -1;

        /// <summary>The arrows that may show (Easy: across both ways and down; else the two diagonals down too).</summary>
        public SliceWay[] Ways;
        /// <summary>A cut is the arrow's way when it goes within this many degrees of it.</summary>
        public float Tolerance;
        /// <summary>Wii's match: the first to ten points.</summary>
        public int PointsToWin = 10;
        /// <summary>A cut the wrong way or before the arrow: the blade bounces off and its cutter can't cut for this long
        /// (Wii's caution, three seconds there).</summary>
        public float Stun;
        /// <summary>The thing drops onto the stand; then the arrow shows after a wait between these (no guessing the
        /// moment); after a point the halves fall this long; nobody cutting for this long takes it away.</summary>
        public float Drop = 0.6f, WaitMin, WaitMax, Show = 1.15f, Timeout = 6f;
        /// <summary>A wind-up: a cut the wrong way followed within this long by a quicker one back the right way was the
        /// sword drawn back for it, no mistake.</summary>
        public float WindUpWindow = 0.45f, WindUpFaster = 1.2f;
        /// <summary>The computer's point waits up to this long past its cut for the camera's news (a player who cut first
        /// but was seen late still wins).</summary>
        public float CameraWait = 0.35f;

        // ------------------------------------------------------------------ the computer

        /// <summary>Its rank among Wii's duellists and Wii's makiwari values there.</summary>
        public float WiiRank, Response, Speed;
        /// <summary>Chance it cuts the wrong way first (and is stunned like a player): it's a person, not a machine.</summary>
        public float Mistake;
        /// <summary>Its times vary this share either way.</summary>
        public float Jitter = 0.1f;
        /// <summary>Never quicker than this to react (above the camera's lag and a TV's), nor to swing.</summary>
        public const float ReactionFloor = 0.3f, SwingFloor = 0.2f;
        /// <summary>Our times from Wii's values: its 17 - 13 x response frames of reaction and its shrinking backswing,
        /// scaled up to a person seen through a camera (the gentlest rival ~2.2 s from the arrow to its cut, the strongest
        /// ~0.75 s: a sharp adult's).</summary>
        public const float ReactionSlow = 1.3f, ReactionGain = 1.6f, SwingSlow = 0.99f, SwingGain = 1.6f;

        /// <summary>From the arrow to the computer's decision, with Wii's rubber band (<see cref="WiiSpeedSlice.Band"/>).</summary>
        public float Reaction(float band) => Mathf.Max(ReactionFloor, ReactionSlow - ReactionGain * Mathf.Clamp01(Response + band));
        /// <summary>From its decision to its blade at the thing.</summary>
        public float Swing(float band) => Mathf.Max(SwingFloor, SwingSlow - SwingGain * Mathf.Clamp01(Speed + band));
        public float CpuTime(float band) => Reaction(band) + Swing(band);

        /// <summary>One match against rival <paramref name="rival"/> (the ladder's 0 .. <see cref="SwordCampaign.Fights"/>
        /// - 1) at <paramref name="difficulty"/>.</summary>
        public static SliceLevel For(SwordDifficulty difficulty, int rival)
        {
            var l = Rules(difficulty);
            l.Rival = Mathf.Clamp(rival, 0, SwordCampaign.Fights - 1);
            l.Strength = SwordLevel.StrengthOf(difficulty, l.Rival);
            l.WiiRank = WiiSpeedSlice.Rank(l.Strength);
            l.Response = WiiSpeedSlice.ResponseAt(l.WiiRank);
            l.Speed = WiiSpeedSlice.SpeedAt(l.WiiRank);
            l.Mistake = Mathf.Lerp(0.12f, 0.03f, l.Strength);
            return l;
        }

        /// <summary>Two players side by side: the difficulty's arrows and forgiveness, no computer.</summary>
        public static SliceLevel ForVersus(SwordDifficulty difficulty)
        {
            var l = Rules(difficulty);
            l.Versus = true;
            l.Timeout = 6f;
            return l;
        }

        static SliceLevel Rules(SwordDifficulty d) => d switch
        {
            // Easy: what matters is reading the arrow: three ways, wide, a short stun, a slow rival
            SwordDifficulty.Easy => new SliceLevel
            {
                Difficulty = d, Ways = new[] { SliceWay.Left, SliceWay.Right, SliceWay.Down }, Tolerance = 50f, Stun = 2f,
                WaitMin = 0.8f, WaitMax = 1.6f,
            },
            SwordDifficulty.Medium => new SliceLevel
            {
                Difficulty = d, Ways = new[] { SliceWay.Left, SliceWay.Right, SliceWay.Down, SliceWay.DownLeft, SliceWay.DownRight },
                Tolerance = 40f, Stun = 2.4f, WaitMin = 0.6f, WaitMax = 1.5f,
            },
            _ => new SliceLevel
            {
                Difficulty = d, Ways = new[] { SliceWay.Left, SliceWay.Right, SliceWay.Down, SliceWay.DownLeft, SliceWay.DownRight },
                Tolerance = 35f, Stun = 2.8f, WaitMin = 0.5f, WaitMax = 1.4f,
            },
        };

        /// <summary>The way's direction on the screen (x right, y up), unit length.</summary>
        public static Vector2 DirectionOf(SliceWay way) => way switch
        {
            SliceWay.Left => new Vector2(-1f, 0f),
            SliceWay.Right => new Vector2(1f, 0f),
            SliceWay.Down => new Vector2(0f, -1f),
            SliceWay.DownLeft => new Vector2(-0.7071f, -0.7071f),
            _ => new Vector2(0.7071f, -0.7071f),
        };

        /// <summary>Whether a cut going <paramref name="direction"/> (screen, any length) is <paramref name="way"/>.</summary>
        public bool Matches(SliceWay way, Vector2 direction) =>
            direction.sqrMagnitude > 1e-8f && Vector2.Angle(direction, DirectionOf(way)) <= Tolerance;

        public static SliceStuff StuffOf(SliceThing t) => t switch
        {
            SliceThing.Cake or SliceThing.Bread or SliceThing.Cheese => SliceStuff.Soft,
            SliceThing.Log => SliceStuff.Wood,
            SliceThing.Candle => SliceStuff.Wax,
            SliceThing.Egg => SliceStuff.Egg,
            _ => SliceStuff.Fruit,
        };
    }

    /// <summary>
    /// Speed Slice (2026-12-08), after Wii Sports Resort's (docs/wii-sword.md): a thing drops onto a stand between the two
    /// fighters, a moment later an arrow shows which way to cut, and whoever cuts that way first scores; a cut the wrong
    /// way, or before the arrow, bounces off and stuns its cutter for a moment (Wii's caution); the first to ten wins.
    /// For a camera:
    /// <list type="bullet">
    /// <item>every player's cut is judged at <b>the moment the camera saw it</b> (its capture time in the match's time), so
    /// the camera's lag costs nothing: a point waits until every other player's camera has told everything up to the cut
    /// (<see cref="SawUntil"/>), the computer's at most <see cref="SliceLevel.CameraWait"/>;</item>
    /// <item>a cut the wrong way followed quickly by a quicker one back the right way was drawing the sword back for it
    /// (<see cref="SliceLevel.WindUpWindow"/>): no mistake;</item>
    /// <item>the computer (player 1 unless <see cref="SliceLevel.Versus"/>) reacts and swings on Wii's curves, never quicker
    /// than a person and a camera, with Wii's rubber band, and now and then cuts the wrong way itself.</item>
    /// </list>
    /// Pure logic: the game and the tests feed it cuts and step it.
    /// </summary>
    public sealed class SpeedSlice
    {
        public readonly SliceLevel Level;
        public readonly List<SliceEvent> Events = new List<SliceEvent>();
        public double Time { get; private set; }
        public SlicePhase Phase { get; private set; } = SlicePhase.Ready;
        public double PhaseStart { get; private set; }
        public float PhaseTime => (float)(Time - PhaseStart);
        public SliceThing Thing { get; private set; }
        public SliceWay Way { get; private set; }
        /// <summary>When the arrow showed (+inf before).</summary>
        public double ArrowAt { get; private set; } = double.PositiveInfinity;
        /// <summary>When the thing on the stand appeared (cuts before it were at the one before).</summary>
        public double ThingAt { get; private set; } = double.PositiveInfinity;
        /// <summary>Who cut the last thing (-1: nobody yet, or it was missed).</summary>
        public int Cutter { get; private set; } = -1;
        /// <summary>The way the last thing was cut (the winner's own cut's direction on its screen).</summary>
        public Vector2 CutDirection { get; private set; }
        public int Winner { get; private set; } = -1;
        public int Things { get; private set; }

        public readonly Side[] Sides = { new Side(), new Side() };

        public sealed class Side
        {
            public bool Human = true;
            public int Points;
            /// <summary>Can't cut before this (a bounce off the thing).</summary>
            public double StunnedUntil = double.NegativeInfinity;
            /// <summary>The camera has told every cut up to this match time.</summary>
            public double Saw = double.NegativeInfinity;
            public int Right, Wrong, Early, WindUps, Ignored;
            public float ReactionSum, BestReaction = float.PositiveInfinity;
            internal readonly List<(double t, Vector2 d, float speed)> Cuts = new List<(double, Vector2, float)>();
            /// <summary>A right cut found for this thing (its time), else +inf.</summary>
            internal double Claim = double.PositiveInfinity;
            internal Vector2 ClaimDirection;
            public bool Stunned(double t) => t < StunnedUntil;
            public float MeanReaction => Right == 0 ? 0f : ReactionSum / Right;
        }

        readonly System.Random _rng;
        // the computer's plan for this thing
        double _cpuAt = double.PositiveInfinity;
        bool _cpuWrongFirst, _cpuSwung;
        SliceWay _cpuWay;
        double _waitUntil;
        int _lastWay = -1, _sameWay;
        readonly bool[] _matchPointSaid = new bool[2];

        public const float StartDelay = 1.6f;

        public SpeedSlice(SliceLevel level, int seed)
        {
            Level = level;
            _rng = new System.Random(seed);
            Sides[1].Human = level.Versus;
        }

        /// <summary>The computer's cut is planned for this match time (+inf: none planned); the way it will go.</summary>
        public double CpuCutAt => _cpuAt;
        public SliceWay CpuWay => _cpuWay;

        /// <summary>A cut of player <paramref name="player"/> the camera saw at match time <paramref name="t"/> going
        /// <paramref name="direction"/> on its screen (x right, y up) at <paramref name="speed"/> torso lengths a second.
        /// Cuts come in time order per player.</summary>
        public void Cut(int player, double t, Vector2 direction, float speed)
        {
            if (Phase is SlicePhase.Over or SlicePhase.Ready || !Sides[player].Human) return;
            Sides[player].Cuts.Add((t, direction, speed));
        }

        /// <summary>Player <paramref name="player"/>'s camera has told everything up to match time <paramref name="t"/>.</summary>
        public void SawUntil(int player, double t)
        {
            var s = Sides[player];
            if (t > s.Saw) s.Saw = t;
        }

        public void Step(float dt)
        {
            Time += dt;
            switch (Phase)
            {
                case SlicePhase.Ready:
                    if (Time - PhaseStart >= StartDelay) NextThing();
                    break;
                case SlicePhase.Dropping:
                    Judge();
                    if (Time - PhaseStart >= Level.Drop) SetPhase(SlicePhase.Waiting);
                    break;
                case SlicePhase.Waiting:
                    Judge();
                    if (Time >= _waitUntil) ShowArrow();
                    break;
                case SlicePhase.Arrow:
                    CpuStep();
                    Judge();
                    if (Phase == SlicePhase.Arrow && Time - ArrowAt >= Level.Timeout && double.IsPositiveInfinity(_cpuAt))
                    {
                        Emit(SliceEventKind.Missed, -1);
                        Cutter = -1;
                        SetPhase(SlicePhase.Cut);
                    }
                    else if (Phase == SlicePhase.Arrow && Time - ArrowAt >= Level.Timeout + 4f)
                    {
                        // a computer that never got its cut in (stunned over and over): gone
                        Emit(SliceEventKind.Missed, -1);
                        Cutter = -1;
                        SetPhase(SlicePhase.Cut);
                    }
                    break;
                case SlicePhase.Cut:
                    // cuts during the show are no guesses at the next thing: dropped as they come
                    foreach (var s in Sides) DropCuts(s, Time);
                    if (Time - PhaseStart >= Level.Show) NextThing();
                    break;
            }
        }

        void SetPhase(SlicePhase p)
        {
            Phase = p;
            PhaseStart = Time;
        }

        void NextThing()
        {
            if (Winner >= 0)
            {
                SetPhase(SlicePhase.Over);
                return;
            }
            Things++;
            var things = (SliceThing[])Enum.GetValues(typeof(SliceThing));
            var next = things[_rng.Next(things.Length)];
            if (Things > 1 && next == Thing) next = things[(Array.IndexOf(things, next) + 1 + _rng.Next(things.Length - 1)) % things.Length];
            Thing = next;
            // the way: never the same three times running
            int w;
            do w = _rng.Next(Level.Ways.Length);
            while ((int)Level.Ways[w] == _lastWay && _sameWay >= 2);
            _sameWay = (int)Level.Ways[w] == _lastWay ? _sameWay + 1 : 1;
            _lastWay = (int)Level.Ways[w];
            Way = Level.Ways[w];
            ArrowAt = double.PositiveInfinity;
            ThingAt = Time;
            Cutter = -1;
            _cpuAt = double.PositiveInfinity;
            _cpuSwung = false;
            foreach (var s in Sides)
            {
                s.Claim = double.PositiveInfinity;
                // a stun runs on into the next thing (Wii's caution count goes on)
            }
            _waitUntil = Time + Level.Drop + Level.WaitMin + _rng.NextDouble() * (Level.WaitMax - Level.WaitMin);
            SetPhase(SlicePhase.Dropping);
            Emit(SliceEventKind.Thing, -1);
        }

        void ShowArrow()
        {
            ArrowAt = Time;
            SetPhase(SlicePhase.Arrow);
            Emit(SliceEventKind.Arrow, -1);
            if (!Level.Versus && !CpuOff) PlanCpu(Time);
        }

        /// <summary>The computer sees the arrow at <paramref name="from"/> (or is free again after a stun) and plans its
        /// cut: Wii's reaction and swing for the score as it stands, give or take a little; sometimes the wrong way.</summary>
        void PlanCpu(double from)
        {
            var cpu = Sides[1];
            float band = WiiSpeedSlice.Band(Sides[0].Points - cpu.Points);
            double start = Math.Max(from, cpu.StunnedUntil);
            // after a stun it's looking at the arrow already: only its swing (and a beat)
            float reaction = from < cpu.StunnedUntil ? 0.15f : Level.Reaction(band);
            float t = (reaction + Level.Swing(band)) * (1f + Level.Jitter * (float)(_rng.NextDouble() * 2.0 - 1.0));
            _cpuAt = start + t;
            _cpuWrongFirst = from >= cpu.StunnedUntil && _rng.NextDouble() < Level.Mistake;
            _cpuWay = _cpuWrongFirst ? WrongWay(Way) : Way;
            _cpuSwung = false;
        }

        SliceWay WrongWay(SliceWay way)
        {
            // what a person gets wrong: the mirror image, or the next way round
            var options = new List<SliceWay>();
            foreach (var w in Level.Ways) if (w != way) options.Add(w);
            return options[_rng.Next(options.Count)];
        }

        /// <summary>The computer's blade: its stroke sets off a little before it arrives (the view's swing), then the
        /// cut; a wrong one bounces off and it plans again once the stun is over.</summary>
        void CpuStep()
        {
            if (Level.Versus || double.IsPositiveInfinity(_cpuAt)) return;
            if (!_cpuSwung && Time >= _cpuAt - CpuLead)
            {
                _cpuSwung = true;
                Events.Add(new SliceEvent { Kind = SliceEventKind.CpuSwing, Player = 1, Way = _cpuWay, Thing = Thing, Time = _cpuAt });
            }
            if (!_cpuWrongFirst || Time < _cpuAt) return;
            // its wrong cut lands: stunned, then it tries again
            var cpu = Sides[1];
            cpu.Wrong++;
            cpu.StunnedUntil = _cpuAt + Level.Stun;
            Emit(SliceEventKind.Wrong, 1, _cpuAt, _cpuWay);
            PlanCpu(_cpuAt);
        }

        /// <summary>The computer's stroke shows this long before its blade arrives.</summary>
        public const float CpuLead = 0.18f;

        /// <summary>Every player's cuts that can be judged now, then the point if one is decided.</summary>
        void Judge()
        {
            for (int p = 0; p < 2; p++)
                if (Sides[p].Human) Settle(p);
            if (Phase != SlicePhase.Arrow) return;
            // the computer's claim: its right cut, once its time has come
            if (!Level.Versus && !_cpuWrongFirst && Time >= _cpuAt && !Sides[1].Stunned(_cpuAt))
            {
                Sides[1].Claim = _cpuAt;
                Sides[1].ClaimDirection = DirectionOf(Way);
            }
            int first = Sides[0].Claim <= Sides[1].Claim ? 0 : 1;
            double at = Sides[first].Claim;
            if (double.IsPositiveInfinity(at)) return;
            // the other player can't have cut earlier unseen: its camera has told everything up to the claim (or it's
            // the computer, which knows its own), or we've waited long enough
            var other = Sides[1 - first];
            bool known = !other.Human || other.Saw >= at || Known(1 - first, at);
            if (!known && Time - at < Level.CameraWait) return;
            if (Math.Abs(Sides[0].Claim - Sides[1].Claim) < 1e-9 && first == 0 && Sides[1].Human)
            {
                // the very same moment (no camera does this): nobody
                Emit(SliceEventKind.Missed, -1);
                Cutter = -1;
                SetPhase(SlicePhase.Cut);
                return;
            }
            Award(first, at);
        }

        static Vector2 DirectionOf(SliceWay w) => SliceLevel.DirectionOf(w);

        /// <summary>Whether player <paramref name="p"/>'s queue already tells it didn't cut the right way before
        /// <paramref name="t"/> (its first undecided cut is later).</summary>
        bool Known(int p, double t)
        {
            var s = Sides[p];
            return s.Cuts.Count > 0 && s.Cuts[0].t >= t;
        }

        /// <summary>Player <paramref name="p"/>'s cuts in order, as far as they can be told: before the arrow = early
        /// (stunned), while stunned = nothing, the arrow's way = its claim, another way = wrong (stunned) unless a quicker
        /// cut back the right way follows within the wind-up window (the camera must have told that window first).</summary>
        void Settle(int p)
        {
            var s = Sides[p];
            while (s.Cuts.Count > 0 && double.IsPositiveInfinity(s.Claim))
            {
                var c = s.Cuts[0];
                if (Phase is SlicePhase.Cut or SlicePhase.Over or SlicePhase.Ready) { s.Cuts.RemoveAt(0); continue; }
                if (c.t < ThingAt || s.Stunned(c.t))
                {
                    // the last thing's (seen late), or a blade still bouncing: nothing
                    s.Ignored++;
                    s.Cuts.RemoveAt(0);
                    continue;
                }
                if (c.t < ArrowAt)
                {
                    // before the arrow (cuts come from the past: the arrow, shown now or later, is after it): a guess
                    s.Early++;
                    s.StunnedUntil = c.t + Level.Stun;
                    s.Cuts.RemoveAt(0);
                    Emit(SliceEventKind.Early, p, c.t, WayOf(c.d));
                    continue;
                }
                if (Level.Matches(Way, c.d))
                {
                    s.Claim = c.t;
                    s.ClaimDirection = c.d;
                    s.Cuts.RemoveAt(0);
                    break;
                }
                // the wrong way: a wind-up if a quicker cut back the right way follows soon
                if (s.Cuts.Count > 1 && s.Cuts[1].t - c.t <= Level.WindUpWindow)
                {
                    var n = s.Cuts[1];
                    if (Level.Matches(Way, n.d) && Vector2.Dot(n.d.normalized, c.d.normalized) < -0.3f && n.speed >= c.speed * Level.WindUpFaster)
                    {
                        s.WindUps++;
                        s.Cuts.RemoveAt(0);
                        continue;
                    }
                }
                else if (s.Saw < c.t + Level.WindUpWindow && Time - c.t < Level.WindUpWindow + Level.CameraWait)
                    break;   // not told yet whether the sword comes back
                s.Wrong++;
                s.StunnedUntil = c.t + Level.Stun;
                s.Cuts.RemoveAt(0);
                Emit(SliceEventKind.Wrong, p, c.t, WayOf(c.d));
            }
        }

        void DropCuts(Side s, double before)
        {
            while (s.Cuts.Count > 0 && s.Cuts[0].t <= before) s.Cuts.RemoveAt(0);
        }

        /// <summary>The way a cut went (the nearest arrow of all five: for the view and the logs).</summary>
        public static SliceWay WayOf(Vector2 d)
        {
            var best = SliceWay.Right;
            float bestAngle = float.MaxValue;
            foreach (SliceWay w in Enum.GetValues(typeof(SliceWay)))
            {
                float a = Vector2.Angle(d, SliceLevel.DirectionOf(w));
                if (a < bestAngle) { bestAngle = a; best = w; }
            }
            return best;
        }

        void Award(int p, double at)
        {
            var s = Sides[p];
            s.Points++;
            s.Right++;
            float reaction = (float)(at - ArrowAt);
            s.ReactionSum += reaction;
            s.BestReaction = Mathf.Min(s.BestReaction, reaction);
            Cutter = p;
            CutDirection = s.ClaimDirection;
            // whatever the other had queued for this thing is spent
            foreach (var x in Sides)
            {
                x.Claim = double.PositiveInfinity;
                DropCuts(x, Math.Max(Time, at));
            }
            _cpuAt = double.PositiveInfinity;
            SetPhase(SlicePhase.Cut);
            Events.Add(new SliceEvent { Kind = SliceEventKind.Sliced, Player = p, Way = Way, Thing = Thing, Time = at, Reaction = reaction });
            if (s.Points >= Level.PointsToWin)
            {
                Winner = p;
                Emit(SliceEventKind.Over, p);
            }
            else if (s.Points == Level.PointsToWin - 1 && !_matchPointSaid[p])
            {
                _matchPointSaid[p] = true;
                Emit(SliceEventKind.MatchPoint, p);
            }
        }

        void Emit(SliceEventKind kind, int player, double? at = null, SliceWay? way = null) =>
            Events.Add(new SliceEvent { Kind = kind, Player = player, Way = way ?? Way, Thing = Thing, Time = at ?? Time });

        /// <summary>Test hook: the computer never cuts (a scripted player's pace).</summary>
        public bool CpuOff;

        /// <summary>Test hook: the thing on the stand (dropping or waiting) shows its arrow at match time
        /// <paramref name="at"/> (not before it has landed), the way <paramref name="way"/>.</summary>
        public void ShowArrowAt(double at, SliceWay way)
        {
            if (Phase is not (SlicePhase.Dropping or SlicePhase.Waiting)) return;
            Way = way;
            _waitUntil = Math.Max(at, ThingAt + Level.Drop);
        }

        /// <summary>Test hook: the score as it stands.</summary>
        public void SetScore(int a, int b)
        {
            Sides[0].Points = a;
            Sides[1].Points = b;
        }
    }
}
