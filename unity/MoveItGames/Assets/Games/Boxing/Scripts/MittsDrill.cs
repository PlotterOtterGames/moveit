using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>One mitt the coach holds up: the hand and the punch it asks for (where it is held: a straight's in front at
    /// head height, a hook's out to the side turned in, an uppercut's low turned down), open (its target toward the hero)
    /// or closed (turned away: don't punch it).</summary>
    public sealed class Mitt
    {
        /// <summary>The hero's hand it is for: on the screen's right = the right hand.</summary>
        public bool Right;
        public Blow Blow;
        public bool Open;
        /// <summary>Punched (an open one: <see cref="Perfect"/> with its own punch).</summary>
        public bool Hit, Perfect;
    }

    /// <summary>One pattern of mitts: shown from <see cref="ShownAt"/> until <see cref="Until"/> (drill time).</summary>
    public sealed class MittCall
    {
        public readonly List<Mitt> Mitts = new List<Mitt>();
        public double ShownAt, Until, ResolvedAt = double.NaN;
        /// <summary>Both mitts open: a one-two.</summary>
        public bool OneTwo;
        public bool Resolved => !double.IsNaN(ResolvedAt);
        /// <summary>How it ended: hit (every open mitt), "no" (the closed one punched), missed (too slow).</summary>
        public DrillEventKind Outcome;
        public int Index;
    }

    /// <summary>
    /// The mitts, Wii Sports Boxing's Mituchi (docs/wii-boxing.md): the coach holds up mitts in one of seven patterns,
    /// one after another for a minute: a straight's left or right (in front, head high), a hook's left or right (out to
    /// the side, turned in), an uppercut's left or right (low, turned down), or a one-two (both straights open). Punch the
    /// open mitt with its hand (the one on its side of the screen): with its own punch = perfect (2 points), with another
    /// = good (1). Now and then the other mitt is held up closed (turned away): punching it is the coach's "no" (two
    /// points off, as much as a perfect punch brings: punching anything that's up doesn't pay; Wii's
    /// <c>close_mitt_punch</c>). Too slow and the coach lowers them.
    /// <list type="bullet">
    /// <item>It teaches one thing at a time: straights first, hooks from the 4th mitt hit, uppercuts from the 9th, the
    /// one-two from the 14th; the closed mitt from the 4th call; the time to punch shrinks from 2.3 s to 1 s as the hits
    /// add up.</item>
    /// <item>Forgiving like the fight: a punch with the other hand when no closed mitt is up is ignored (a child's guard
    /// hand moving); the camera's kind of a punch only decides perfect or good; a punch counts for the mitts shown at the
    /// moment the camera saw it, the call's end waits for the camera's news.</item>
    /// </list>
    /// </summary>
    public sealed class MittsDrill : Drill
    {
        public const float Seconds = 60f;
        /// <summary>The time to punch a call (s), from the first hits to past <see cref="HitsToFastest"/>.</summary>
        public const float SlowCall = 2.3f, FastCall = 1.0f;
        public const int HitsToFastest = 32;
        /// <summary>Hits (calls done) that bring hooks, uppercuts, the one-two; the call index from which a closed mitt
        /// may be up.</summary>
        public const int HooksFrom = 4, UppercutsFrom = 9, OneTwoFrom = 14, ClosedFrom = 3;
        /// <summary>The coach moving the mitts to the next pattern (s); longer after a "no" or a miss.</summary>
        public const float Change = 0.4f, ChangeAfterMiss = 0.7f;
        public const int PerfectPoints = 2, GoodPoints = 1, NoPoints = 2;

        /// <summary>The mitts held up now (null between patterns: the coach moving them).</summary>
        public MittCall Current { get; private set; }
        /// <summary>The call before (its mitts may still be landing).</summary>
        public MittCall Last { get; private set; }
        public int Calls { get; private set; }
        public int CallsDone { get; private set; }
        public int Perfects { get; private set; }
        public int Goods { get; private set; }
        public int Nos { get; private set; }
        public int Misses { get; private set; }
        public int Streak { get; private set; }
        public int BestStreak { get; private set; }
        int _points;
        double _nextCall = double.MaxValue;
        bool _lastRight;

        public MittsDrill(int seed) : base(DrillKind.Mitts, Seconds, seed) { }

        protected override void Begin() => _nextCall = Time + 0.3;

        protected override bool Settled => Current == null || Current.Resolved;

        protected override void Whistle()
        {
            // mitts up when the whistle goes stay up until their time (a punch on its way still counts)
        }

        public float CallTime => Mathf.Lerp(SlowCall, FastCall, CallsDone / (float)HitsToFastest);

        protected override void Run(float dt)
        {
            var c = Current;
            if (c != null && !c.Resolved && Time >= c.Until)
            {
                // its time is up: wait for the camera's news of that moment (a punch it saw in time still counts)
                if (Seen >= c.Until || Time - c.Until >= MaxWait) Resolve(c, DrillEventKind.MittMissed, -1);
            }
            if (c != null && c.Resolved && !TimeIsUp && double.IsPositiveInfinity(_nextCall))
                _nextCall = c.ResolvedAt + (c.Outcome == DrillEventKind.CallDone ? Change : ChangeAfterMiss);
            if (!TimeIsUp && Time >= _nextCall) Show();
        }

        void Show()
        {
            var c = new MittCall { Index = Calls, ShownAt = Time };
            Calls++;
            // its hand: mostly the other one than last time (a rhythm), sometimes the same
            bool right = Rand() < 0.7f ? !_lastRight : _lastRight;
            if (CallsDone >= OneTwoFrom && Rand() < 0.2f)
            {
                c.OneTwo = true;
                c.Mitts.Add(new Mitt { Right = false, Blow = Blow.Straight, Open = true });
                c.Mitts.Add(new Mitt { Right = true, Blow = Blow.Straight, Open = true });
            }
            else
            {
                var blow = Pick();
                c.Mitts.Add(new Mitt { Right = right, Blow = blow, Open = true });
                float closed = c.Index < ClosedFrom ? 0f : Mathf.Lerp(0.35f, 0.6f, CallsDone / 30f);
                if (Rand() < closed) c.Mitts.Add(new Mitt { Right = !right, Blow = Pick(), Open = false });
            }
            _lastRight = right;
            c.Until = Time + CallTime * (c.OneTwo ? 1.35f : 1f);
            Last = Current;
            Current = c;
            _nextCall = double.PositiveInfinity;
            Add(new DrillEvent { Kind = DrillEventKind.MittsUp, Right = right, Blow = c.Mitts[0].Blow, Level = c.Index });
        }

        Blow Pick()
        {
            if (CallsDone < HooksFrom) return Blow.Straight;
            float r = Rand();
            if (CallsDone < UppercutsFrom) return r < 0.55f ? Blow.Straight : Blow.Hook;
            return r < 0.4f ? Blow.Straight : r < 0.7f ? Blow.Hook : Blow.Uppercut;
        }

        protected override void Punched(double time, bool right, Blow blow, bool body, float speed)
        {
            // the mitts shown when the camera saw it (a reaction later): the current call, or the one before if this
            // punch was in its time (the news came late)
            var c = Current;
            if (c == null || time < c.ShownAt + MinReaction || time > c.Until) return;
            if (c.Resolved) return;
            for (int i = 0; i < c.Mitts.Count; i++)
            {
                var m = c.Mitts[i];
                if (!m.Open || m.Hit || m.Right != right) continue;
                m.Hit = true;
                m.Perfect = blow == m.Blow;
                int points = m.Perfect ? PerfectPoints : GoodPoints;
                if (m.Perfect) Perfects++;
                else Goods++;
                _points += points;
                Score = Mathf.Max(0, _points - NoPoints * Nos);
                Later(Bout.PunchTravel(blow), new DrillEvent
                {
                    Kind = DrillEventKind.MittHit, Mitt = i, Right = right, Blow = blow, Body = body, Perfect = m.Perfect, Points = points,
                    Level = c.Index, Combo = Streak + 1,
                });
                bool all = true;
                foreach (var o in c.Mitts) if (o.Open && !o.Hit) all = false;
                if (all) Resolve(c, DrillEventKind.CallDone, i);
                return;
            }
            for (int i = 0; i < c.Mitts.Count; i++)
            {
                var m = c.Mitts[i];
                if (m.Open || m.Right != right) continue;
                // the closed mitt: "no!"
                m.Hit = true;
                Nos++;
                Score = Mathf.Max(0, _points - NoPoints * Nos);
                Later(Bout.PunchTravel(blow), new DrillEvent { Kind = DrillEventKind.MittNo, Mitt = i, Right = right, Blow = blow, Level = c.Index });
                Resolve(c, DrillEventKind.MittNo, i);
                return;
            }
        }

        void Resolve(MittCall c, DrillEventKind outcome, int mitt)
        {
            c.ResolvedAt = Time;
            c.Outcome = outcome;
            if (outcome == DrillEventKind.CallDone)
            {
                CallsDone++;
                Streak++;
                BestStreak = Mathf.Max(BestStreak, Streak);
                bool perfect = true;
                foreach (var m in c.Mitts) if (m.Open && !m.Perfect) perfect = false;
                Later(0.16f, new DrillEvent { Kind = DrillEventKind.CallDone, Mitt = mitt, Perfect = perfect, Combo = Streak, Level = c.Index });
                return;
            }
            Streak = 0;
            if (outcome == DrillEventKind.MittMissed)
            {
                Misses++;
                Add(new DrillEvent { Kind = DrillEventKind.MittMissed, Level = c.Index });
            }
        }

        /// <summary>Test hook: as if <paramref name="hits"/> calls had been done (unlocks the patterns, shortens the time).</summary>
        public void SetCallsDone(int hits) => CallsDone = Mathf.Max(0, hits);
    }
}
