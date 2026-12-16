using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Boxing.Tests
{
    /// <summary>
    /// Simulated players for the fight rules (2026-12-12 rework: each glove is the player's own hand, Wii's). A player
    /// holds a stance with its two gloves (both up at the face, one up one low, or loose), moves each glove at a hand's
    /// speed; sees a wind-up after its reaction time, waits some of the tell (a good player waits for the punch to commit,
    /// a child moves at once), then brings the glove on the punch's side into the zone it goes to (the face or the body) or
    /// moves its head out of the way (an uppercut or a power punch: only that); it punches into the zones the opponent's
    /// gloves leave open (the side its punching glove left, the body under a high guard, an uppercut through the cover),
    /// its own punching glove guarding nothing until it's back. All through the camera's lag, with the pose model's glove
    /// glitches.
    /// </summary>
    public static class BoutSim
    {
        public sealed class Player
        {
            public string Name = "";
            /// <summary>From a wind-up's start to acting on it (s).</summary>
            public float Reaction = 0.3f;
            /// <summary>Chance to answer a punch the right way (the right glove into the right zone, or the right way out);
            /// else a guess.</summary>
            public float Read = 0.9f;
            /// <summary>Chance to defend at all.</summary>
            public float Defends = 1f;
            /// <summary>Against a punch gloves stop: a glove into its zone instead of a dodge.</summary>
            public float GuardShare = 0.6f;
            /// <summary>How much of the rest of the tell it waits before moving (0 = at once, 1 = to its very end).</summary>
            public float Patience = 0.5f;
            /// <summary>How far it moves its head (m) and how fast (m/s); camera noise on it (m).</summary>
            public float Move = 0.22f, MoveSpeed = 1.8f, Noise = 0.008f;
            /// <summary>How fast a glove moves (m/s, the fight's metres: a torso is half a metre).</summary>
            public float HandSpeed = 2.4f;
            /// <summary>Its stance between moves: 2 = both gloves up at the face, 1 = one up one low (it swaps now and then),
            /// 0 = loose (at the belly: the body guarded, the face open), -1 = hanging down (nothing guarded).</summary>
            public int Stance = 2;
            /// <summary>Share of the time it lets its stance drop to loose (a tired or careless child).</summary>
            public float Drops = 0f;
            /// <summary>Holds the defence this long past the impact (s).</summary>
            public float Hold = 0.3f;
            /// <summary>Punches a second when it punches; punching when nothing is open (a share of the time).</summary>
            public float Rate = 2.6f, Careless = 0.2f;
            /// <summary>Punching into a zone the gloves leave open (else anywhere).</summary>
            public float Aim = 0.7f;
            /// <summary>Punching right after a dodge or a block (into the side its punch left open).</summary>
            public float Counter = 0.6f;
            /// <summary>The camera's lag (s).</summary>
            public float Lag = 0.13f, LagJitter = 0.03f;
            /// <summary>The pose model's glove glitches a second (a wrist flipped for a frame or two).</summary>
            public float Glitches = 0.6f;
            public bool UsesSuper = true;
            /// <summary>Punches a second getting up.</summary>
            public float GetUpRate = 3f;
            public bool Turtle, Masher, Still;
            public override string ToString() => Name;
        }

        public static readonly Player Perfect = new Player { Name = "perfect", Reaction = 0.18f, Read = 1f, GuardShare = 0.75f, Patience = 0.6f, Move = 0.26f, MoveSpeed = 2.2f, HandSpeed = 3.2f, Stance = 2, Rate = 2.8f, Careless = 0f, Aim = 1f, Counter = 0.9f, GetUpRate = 5f };
        public static readonly Player Good = new Player { Name = "good", Reaction = 0.3f, Read = 0.9f, GuardShare = 0.65f, Patience = 0.45f, Move = 0.22f, MoveSpeed = 1.8f, HandSpeed = 2.6f, Stance = 2, Drops = 0.1f, Rate = 2.2f, Careless = 0.2f, Aim = 0.75f, Counter = 0.6f };
        public static readonly Player CarefulChild = new Player { Name = "careful child", Reaction = 0.42f, Read = 0.8f, GuardShare = 0.7f, Patience = 0.25f, Move = 0.2f, MoveSpeed = 1.4f, HandSpeed = 2f, Stance = 2, Drops = 0.2f, Rate = 1.7f, Careless = 0.3f, Aim = 0.45f, Counter = 0.4f };
        public static readonly Player Child = new Player { Name = "child", Reaction = 0.55f, Read = 0.65f, Defends = 0.8f, GuardShare = 0.6f, Patience = 0.1f, Move = 0.18f, MoveSpeed = 1.2f, HandSpeed = 1.7f, Stance = 1, Drops = 0.4f, Rate = 1.9f, Careless = 0.6f, Aim = 0.3f, Counter = 0.3f, GetUpRate = 2.6f, Glitches = 1f };
        public static readonly Player Struggling = new Player { Name = "struggling", Reaction = 0.7f, Read = 0.45f, Defends = 0.6f, GuardShare = 0.6f, Patience = 0f, Move = 0.15f, MoveSpeed = 1f, HandSpeed = 1.3f, Stance = 0, Drops = 0.5f, Rate = 1.3f, Careless = 0.7f, Aim = 0.15f, Counter = 0.15f, GetUpRate = 2.2f, Glitches = 1.2f };
        public static readonly Player Masher = new Player { Name = "masher", Masher = true, Stance = -1, HandSpeed = 3f, Rate = 3.2f, Defends = 0f, Careless = 1f, Aim = 0f, Counter = 0f, GetUpRate = 4f };
        public static readonly Player Turtle = new Player { Name = "turtle", Turtle = true, Stance = 2, Rate = 0f, UsesSuper = false };
        public static readonly Player Still = new Player { Name = "still", Still = true, Stance = -1, Rate = 0f, Defends = 0f, GetUpRate = 0f, UsesSuper = false };

        public static readonly Player[] Players = { Perfect, Good, CarefulChild, Child, Struggling, Masher, Turtle, Still };

        public struct Result
        {
            public bool Won;
            public Ending Ending;
            public float Seconds;
            public int Stars, HeroDowns, FoeDowns, Thrown, Landed, Dodges, Blocks, HitsTaken, Supers, Counters;
            public int FoeThrown, FoeHead, FoeBody, FoeDefended, FoeCounters, CoversBroken, BlockedPunches;
            public override string ToString() =>
                $"{(Won ? "won" : "lost")} {Ending} {Seconds:0}s stars {Stars} downs {HeroDowns}/{FoeDowns} punches {Landed}/{Thrown} " +
                $"(blocked {BlockedPunches}) dodges {Dodges} blocks {Blocks} hits {HitsTaken} supers {Supers} | foe {FoeThrown} " +
                $"(body {FoeBody}) defended {FoeDefended} counters {FoeCounters} covers broken {CoversBroken}";
        }

        /// <summary>How long a punch keeps its glove out (s): <see cref="BoutMoves.OutSeconds"/>.</summary>
        const float Out = BoutMoves.OutSeconds;
        static readonly Vector2 Hanging = new Vector2(0.2f, -0.56f);
        static readonly Vector2 Overhead = new Vector2(0.12f, 0.62f);

        public static Result Run(BoxingLevel level, Player player, int seed, Action<Bout> each = null)
        {
            var bout = new Bout(level, seed);
            var rng = new System.Random(seed * 7919 + 13);
            const float dt = 1f / 30f;
            // what the player did, with its match time, waiting for the camera's lag
            var pending = new Queue<(double arrive, double time, HeroPose pose, bool punch, bool right, Blow blow, bool body, int side)>();
            // the defence planned against the punch coming: from when, until when, which pose (a head's way out) or glove
            double defendFrom = double.MaxValue, defendUntil = double.MinValue;
            HeroPose dodge = default;
            int defendGlove = 0, defendZone = 0;   // glove -1 / 1 (0 = a dodge), zone 1 face 2 body
            Vector2 head = Vector2.zero;
            float bodyX = 0f;
            var glove = new[] { Place(player.Stance, -1, 0), Place(player.Stance, 1, 0) };
            var outUntil = new[] { double.MinValue, double.MinValue };
            var punchTo = new Vector2[2];
            double nextPunch = 0, superUntil = double.MinValue, counterUntil = double.MinValue, nextSwap = 2, nextDrop = 0;
            int mixed = 1;     // the stance's high glove when one up one low
            bool dropped = false;
            bool right = true;
            int seen = 0;
            var glitch = new double[2];
            var glitchBy = new Vector2[2];
            while (bout.Phase != BoutPhase.Over && bout.Time < 1200)
            {
                double now = bout.Time;
                // what happened: a new wind-up (or a fireball) to react to, its punch over (counter into its open side)
                for (; seen < bout.Events.Count; seen++)
                {
                    var e = bout.Events[seen];
                    if (e.Kind == BoutEventKind.WindUp || e.Kind == BoutEventKind.FireballThrown)
                    {
                        if (player.Still || player.Masher || player.Turtle || rng.NextDouble() >= player.Defends) continue;
                        bool fireball = e.Kind == BoutEventKind.FireballThrown;
                        var a = fireball ? new PlannedAttack { Attack = Attack.Fireball } : bout.Attack;
                        float rest = fireball ? level.FireballFlight : bout.StateLength + level.StrikeTime;
                        Choose(a, player, rng, out dodge, out defendGlove, out defendZone);
                        double start = now + player.Reaction;
                        double end = now + rest;
                        double wait = Math.Max(0.0, (end - 0.12 - start) * player.Patience);
                        defendFrom = start + wait + Gauss(rng, 0.04f);
                        defendUntil = end + player.Hold + MaxWaitPad;
                    }
                    else if (e.Kind == BoutEventKind.Impact && e.Outcome != Outcome.Hit)
                        counterUntil = now + 0.7;
                }
                bout.Events.Clear();
                seen = 0;

                // its stance: a one-up-one-low player swaps now and then; a careless one lets its gloves drop
                if (now >= nextSwap) { mixed = -mixed; nextSwap = now + 2.5 + 3 * rng.NextDouble(); }
                if (now >= nextDrop) { dropped = rng.NextDouble() < player.Drops; nextDrop = now + 1.5 + 2 * rng.NextDouble(); }
                int stance = dropped ? Math.Min(player.Stance, 0) : player.Stance;

                // the pose this moment: the head toward its way out (or back to the middle), each glove toward its place
                bool defending = now >= defendFrom && now <= defendUntil;
                var want = defending && defendGlove == 0 ? dodge : default;
                bool super = now < superUntil;
                if (bout.Power >= 1f && player.UsesSuper && !player.Still && bout.State is Foe.Ready or Foe.Recover or Foe.Staggered && !defending)
                    superUntil = now + 0.35;
                float step = player.MoveSpeed * dt;
                head = Vector2.MoveTowards(head, want.Head, step);
                bodyX = Mathf.MoveTowards(bodyX, want.BodyX, step);
                for (int g = 0; g < 2; g++)
                {
                    int side = g == 0 ? -1 : 1;
                    Vector2 target = Place(stance, side, mixed);
                    if (now < outUntil[g]) target = punchTo[g];
                    else if (defending && defendGlove == side) target = defendZone == 2 ? HeroPose.BodyPlace(side) : HeroPose.FacePlace(side);
                    if (super) target = new Vector2(Overhead.x * side, Overhead.y);
                    glove[g] = Vector2.MoveTowards(glove[g], target, player.HandSpeed * dt);
                }
                var pose = new HeroPose
                {
                    Lean = Math.Abs(head.x) > 0.1f ? Math.Sign(head.x) : 0, Duck = -head.y > 0.12f,
                    HeadX = head.x + Gauss(rng, player.Noise), HeadDrop = -head.y + Gauss(rng, player.Noise), BodyX = bodyX,
                    ArmsUp = super, GlovesSeen = true,
                    LeftOut = now < outUntil[0], RightOut = now < outUntil[1],
                };
                // the camera's view of the gloves: noise, and now and then the pose model's glitch (a wrist thrown for a frame
                // or two)
                var seenGlove = new Vector2[2];
                for (int g = 0; g < 2; g++)
                {
                    if (now >= glitch[g] && rng.NextDouble() < player.Glitches * dt)
                    {
                        glitch[g] = now + (rng.NextDouble() < 0.6 ? dt : 2 * dt);
                        float ang = (float)(rng.NextDouble() * Math.PI * 2), len = 0.1f + 0.2f * (float)rng.NextDouble();
                        glitchBy[g] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len;
                    }
                    seenGlove[g] = glove[g] + new Vector2(Gauss(rng, 0.01f), Gauss(rng, 0.01f)) + (now < glitch[g] ? glitchBy[g] : Vector2.zero);
                }
                pose.LeftGlove = seenGlove[0];
                pose.RightGlove = seenGlove[1];
                pose.Guard = HeroPose.Covers(seenGlove[0], false, -1) && HeroPose.Covers(seenGlove[1], false, 1);
                double lag = Math.Max(0.03, player.Lag + Gauss(rng, player.LagJitter));
                pending.Enqueue((now + lag, now, pose, false, false, Blow.Straight, false, 0));

                // punches
                if (!player.Still && !player.Turtle && now >= nextPunch && player.Rate > 0f)
                {
                    bool down = bout.Phase == BoutPhase.Down && bout.DownFighter == 0;
                    bool fighting = bout.Phase == BoutPhase.Fighting && bout.Hero == HeroState.Fighting;
                    if (down)
                    {
                        if (player.GetUpRate > 0f)
                        {
                            pending.Enqueue((now + lag, now, pose, true, right, Blow.Straight, false, right ? 1 : -1));
                            right = !right;
                            nextPunch = now + 1.0 / player.GetUpRate * (0.8 + 0.4 * rng.NextDouble());
                        }
                    }
                    else if (fighting && (player.Masher || !defending) && !super)
                    {
                        // the zones its gloves leave open (all of them while it's hurt, staggered, dizzy, showing off)
                        Span<bool> open = stackalloc bool[5];
                        int openCount = 0;
                        bool loose = bout.State is Foe.Recover or Foe.Staggered or Foe.Dizzy or Foe.Taunt or Foe.Hurt or Foe.Throwing;
                        for (int z = 0; z < 5; z++)
                        {
                            open[z] = bout.State == Foe.Covering ? z == 4
                                    : loose || !bout.GloveCovers(z == 4 ? 1 : (z & 1) == 0 ? -1 : 1, z == 4 ? Blow.Uppercut : Blow.Straight, z == 2 || z == 3);
                            if (open[z]) openCount++;
                        }
                        bool aimed = rng.NextDouble() < player.Aim;
                        bool counter = now < counterUntil && rng.NextDouble() < player.Counter * dt * 12;
                        bool go = player.Masher || aimed && openCount > 0 || counter || rng.NextDouble() < player.Careless * dt * 6;
                        if (go)
                        {
                            int zone;
                            if (counter && bout.Attack.Hand != 0 && open[bout.Attack.Hand < 0 ? 0 : 1]) zone = bout.Attack.Hand < 0 ? 0 : 1;
                            else if (aimed && openCount > 0)
                            {
                                // an open zone, the head first
                                int pick = rng.Next(openCount);
                                zone = 0;
                                for (int z = 0, k = 0; z < 5; z++)
                                    if (open[z] && k++ == pick) { zone = z; break; }
                                if (open[0] && open[1] && zone >= 2 && rng.NextDouble() < 0.5) zone = rng.Next(2);
                            }
                            else
                            {
                                double r = rng.NextDouble();
                                zone = r < 0.55 ? rng.Next(2) : r < 0.85 ? 2 + rng.Next(2) : 4;
                            }
                            Blow blow = zone == 4 ? Blow.Uppercut : zone < 2 && rng.NextDouble() < 0.3 ? Blow.Hook : Blow.Straight;
                            bool body = zone == 2 || zone == 3;
                            int side = zone == 4 ? (right ? 1 : -1) : (zone & 1) == 0 ? -1 : 1;
                            bool hand = side > 0;
                            int g = hand ? 1 : 0;
                            if (now >= outUntil[g])
                            {
                                pending.Enqueue((now + lag, now, pose, true, hand, blow, body, side));
                                outUntil[g] = now + Out;
                                punchTo[g] = body ? new Vector2(0.06f * side, -0.26f) : new Vector2(0.06f * side, 0.12f);
                                right = !hand;
                                nextPunch = now + 1.0 / player.Rate * (0.75 + 0.5 * rng.NextDouble());
                            }
                        }
                    }
                }

                // the camera's news arrives
                while (pending.Count > 0 && pending.Peek().arrive <= now)
                {
                    var p = pending.Dequeue();
                    if (p.punch) bout.Punch(p.time, p.right, p.blow, p.body, 3.5f + (float)rng.NextDouble() * 2f, p.side);
                    else
                    {
                        bout.Pose(p.time, p.pose);
                        bout.SawUntil(p.time);
                    }
                }
                each?.Invoke(bout);
                bout.Step(dt);
            }
            return new Result
            {
                Won = bout.HeroWon, Ending = bout.Ending, Seconds = (float)bout.Time, Stars = bout.Stars, HeroDowns = bout.HeroKnockdowns,
                FoeDowns = bout.Knockdowns, Thrown = bout.Thrown, Landed = bout.Landed, Dodges = bout.Dodges, Blocks = bout.Blocks,
                HitsTaken = bout.HitsTaken, Supers = bout.Supers, Counters = bout.Counters,
                FoeThrown = bout.FoeThrown, FoeHead = bout.FoeHead, FoeBody = bout.FoeBody, FoeDefended = bout.FoeDefended,
                FoeCounters = bout.FoeCounters, CoversBroken = bout.CoversBroken, BlockedPunches = bout.BlockedPunches,
            };
        }

        /// <summary>A glove's place in a stance (<see cref="Player.Stance"/>; <paramref name="high"/>: the glove that's up
        /// in a one-up-one-low stance).</summary>
        static Vector2 Place(int stance, int side, int high) => stance switch
        {
            2 => HeroPose.FacePlace(side),
            1 => side == high ? HeroPose.FacePlace(side) : HeroPose.BodyPlace(side),
            0 => HeroPose.LoosePlace(side),
            _ => new Vector2(Hanging.x * side, Hanging.y),
        };

        /// <summary>The impact may wait for the camera: hold the defence a little longer.</summary>
        const double MaxWaitPad = 0.15;

        /// <summary>The defence a player picks: by its reading skill the glove on the punch's side into its zone (the face
        /// or the body; a punch gloves stop) or a way out for the head (an uppercut, a power punch: only that), else a
        /// guess (a glove into the wrong zone, or a lean).</summary>
        static void Choose(PlannedAttack a, Player player, System.Random rng, out HeroPose dodge, out int glove, out int zone)
        {
            var centred = a;
            centred.Aim = Vector2.zero;
            dodge = default;
            glove = 0;
            zone = 0;
            if (rng.NextDouble() >= player.Read)
            {
                int guess = rng.Next(4);
                if (guess < 2)
                {
                    glove = rng.Next(2) == 0 ? -1 : 1;
                    zone = 1 + rng.Next(2);
                }
                else dodge = Bout.Escape(new PlannedAttack { Attack = Attack.Jab }, player.Move, rng.Next(3));
                return;
            }
            if (Bout.GuardStops(a.Attack) && (a.Body || rng.NextDouble() < player.GuardShare))
            {
                glove = a.Hand == 0 ? 1 : a.Hand;
                zone = a.Body ? 2 : 1;
                return;
            }
            dodge = Bout.Escape(centred, player.Move, rng.Next(6));
        }

        static float Gauss(System.Random rng, float sigma)
        {
            double u = Math.Max(1e-9, rng.NextDouble()), v = rng.NextDouble();
            return (float)(Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v)) * sigma;
        }
    }
}
