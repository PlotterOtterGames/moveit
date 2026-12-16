using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword.Tests
{
    /// <summary>
    /// Simulated players for the duel rules (2026-11-24 overhaul), like Superboks!'s: each sees a wind-up after its
    /// reaction time, waits some of the tell (a good player waits for the cut to commit, a child moves at once), then
    /// raises the right shield (flat over the head for a chop, upright for a slash or a thrust) or moves its head out of the
    /// cut's way (a step, a duck, a jump), holds it past the blade's arrival and comes back; it cuts into the opponent's
    /// openings (across under a flat shield, down over an upright one, two-handed into a cover; into a stagger), all through
    /// the camera's lag.
    /// </summary>
    public static class DuelSim
    {
        public sealed class Player
        {
            public string Name = "";
            /// <summary>From a wind-up's start to acting on it (s).</summary>
            public float Reaction = 0.3f;
            /// <summary>Chance to pick a defence that works for the cut it sees (else a guess).</summary>
            public float Read = 0.9f;
            /// <summary>Chance to defend at all.</summary>
            public float Defends = 1f;
            /// <summary>Against an ordinary cut a shield stops: the shield instead of a dodge.</summary>
            public float ShieldShare = 0.5f;
            /// <summary>How much of the rest of the tell it waits before moving (0 = at once, 1 = to its very end).</summary>
            public float Patience = 0.5f;
            /// <summary>How far it moves its head (m) and how fast (m/s); camera noise on it (m).</summary>
            public float Move = 0.22f, MoveSpeed = 1.8f, Noise = 0.008f;
            /// <summary>Holds the defence this long past the blade's arrival (s).</summary>
            public float Hold = 0.3f;
            /// <summary>Cuts a second when it cuts; cutting when nothing is open (a share of the time).</summary>
            public float Rate = 1.8f, Careless = 0.2f;
            /// <summary>Cutting where the shield isn't.</summary>
            public float Aim = 0.7f;
            /// <summary>Cutting right after a dodge, a block or a clash (into the stagger).</summary>
            public float Counter = 0.6f;
            /// <summary>Knows the two-handed chop for a cover or a raised guard.</summary>
            public float Cleave = 0.5f;
            /// <summary>Swings a magic ball back (else dodges it).</summary>
            public float Return = 0.6f;
            /// <summary>The camera's lag (s).</summary>
            public float Lag = 0.13f, LagJitter = 0.03f;
            /// <summary>How fast its cuts are, as the camera sees them (torso lengths a second, uniform between these): a
            /// child's lazy swing ~3-6, an adult's 4-9 (the cut threshold is 2.6).</summary>
            public float SwingMin = 3.5f, SwingMax = 7.5f;
            public bool UsesSuper = true;
            public bool Turtle, Masher, Still;
            public override string ToString() => Name;
        }

        public static readonly Player Perfect = new Player { Name = "perfect", Reaction = 0.18f, Read = 1f, ShieldShare = 0.4f, Patience = 0.75f, Move = 0.26f, MoveSpeed = 2.2f, Rate = 2.2f, Careless = 0f, Aim = 1f, Counter = 0.9f, Cleave = 0.9f, Return = 0.95f, SwingMin = 4.5f, SwingMax = 9f };
        public static readonly Player Good = new Player { Name = "good", Reaction = 0.3f, Read = 0.9f, ShieldShare = 0.5f, Patience = 0.55f, Move = 0.22f, MoveSpeed = 1.8f, Rate = 1.8f, Careless = 0.2f, Aim = 0.7f, Counter = 0.6f, Cleave = 0.6f, Return = 0.7f, SwingMin = 4f, SwingMax = 8f };
        public static readonly Player CarefulChild = new Player { Name = "careful child", Reaction = 0.42f, Read = 0.8f, ShieldShare = 0.65f, Patience = 0.3f, Move = 0.2f, MoveSpeed = 1.4f, Rate = 1.4f, Careless = 0.3f, Aim = 0.4f, Counter = 0.4f, Cleave = 0.3f, Return = 0.45f, SwingMin = 3.2f, SwingMax = 6.5f };
        public static readonly Player Child = new Player { Name = "child", Reaction = 0.55f, Read = 0.65f, Defends = 0.8f, ShieldShare = 0.55f, Patience = 0.1f, Move = 0.18f, MoveSpeed = 1.2f, Rate = 1.5f, Careless = 0.6f, Aim = 0.25f, Counter = 0.3f, Cleave = 0.15f, Return = 0.3f, SwingMin = 3f, SwingMax = 6f };
        public static readonly Player Struggling = new Player { Name = "struggling", Reaction = 0.7f, Read = 0.45f, Defends = 0.6f, ShieldShare = 0.5f, Patience = 0f, Move = 0.15f, MoveSpeed = 1f, Rate = 1.1f, Careless = 0.7f, Aim = 0.1f, Counter = 0.15f, Cleave = 0.05f, Return = 0.15f, SwingMin = 2.8f, SwingMax = 5.5f };
        public static readonly Player Masher = new Player { Name = "masher", Masher = true, Rate = 2.4f, Defends = 0f, Careless = 1f, Aim = 0f, Counter = 0f, Cleave = 0.1f, Return = 0f, SwingMin = 4f, SwingMax = 8f };
        public static readonly Player Turtle = new Player { Name = "turtle", Turtle = true, Rate = 0f, UsesSuper = false, Return = 0f };
        public static readonly Player Still = new Player { Name = "still", Still = true, Rate = 0f, Defends = 0f, UsesSuper = false, Return = 0f };

        public static readonly Player[] Players = { Perfect, Good, CarefulChild, Child, Struggling, Masher, Turtle, Still };

        public struct Result
        {
            public bool Won;
            public float Seconds;
            public int Stars, Rounds, Falls, FoeFalls, Thrown, Landed, Dodges, Blocks, HitsTaken, Clashes, Supers, Counters;
            public int FoeThrown, FoeDefended, FoeCounters, CoversBroken, GuardsBroken, BoltsReturned, Sudden;
            public int Recoils, FoeRecoils, BigHits, Feints;
            public override string ToString() =>
                $"{(Won ? "won" : "lost")} {Seconds:0}s stars {Stars} rounds {Rounds} falls {Falls}/{FoeFalls} cuts {Landed}/{Thrown} " +
                $"dodges {Dodges} blocks {Blocks} clashes {Clashes} hits {HitsTaken} supers {Supers} | foe {FoeThrown} defended {FoeDefended} " +
                $"counters {FoeCounters} covers broken {CoversBroken} guards broken {GuardsBroken} sudden {Sudden} | recoils {Recoils}/{FoeRecoils} " +
                $"big hits {BigHits} feints {Feints}";
        }

        /// <summary>A simulated player against the opponent of <paramref name="level"/>.</summary>
        public static Result Run(SwordLevel level, Player player, int seed, Action<Duel> each = null)
        {
            var duel = new Duel(level, seed);
            var rng = new System.Random(seed * 7919 + 13);
            const float dt = 1f / 30f;
            // what the player did, with its match time, waiting for the camera's lag
            var pending = new Queue<(double arrive, double time, DuelPose pose, bool cut, Cut kind, int side)>();
            double defendFrom = double.MaxValue, defendUntil = double.MinValue, returnAt = double.MaxValue;
            DuelPose defence = default;
            Vector2 head = Vector2.zero;
            float lift = 0f;
            double nextCut = 0, superUntil = double.MinValue, counterUntil = double.MinValue;
            int seen = 0, sudden = 0, side = 1;
            while (duel.Phase != DuelPhase.Over && duel.Time < 1500)
            {
                double now = duel.Time;
                for (; seen < duel.Events.Count; seen++)
                {
                    var e = duel.Events[seen];
                    if (e.Kind == DuelEventKind.SuddenDeath) sudden++;
                    if (e.Kind == DuelEventKind.WindUp && e.Attacker == 1 || e.Kind == DuelEventKind.BoltThrown)
                    {
                        if (player.Still || player.Masher || player.Turtle || rng.NextDouble() >= player.Defends) continue;
                        bool bolt = e.Kind == DuelEventKind.BoltThrown;
                        var a = bolt ? new DuelAttack { Cut = Cut.Bolt } : duel.Foe.Attack;
                        if (!bolt && a.Cut == Cut.Bolt) continue;   // the wizard's wind-up: wait for the ball itself
                        float rest = bolt ? level.BoltFlight : duel.Foe.ActLength + level.StrikeTime;
                        if (bolt && rng.NextDouble() < player.Return * player.Read)
                        {
                            // a swing as it arrives (the camera time of the swing within the return window)
                            returnAt = now + rest - 0.12 + Gauss(rng, 0.07f);
                            continue;
                        }
                        defence = Choose(a, player, level, rng);
                        double start = now + player.Reaction;
                        double end = now + rest;
                        double wait = Math.Max(0.0, (end - 0.12 - start) * player.Patience);
                        defendFrom = start + wait + Gauss(rng, 0.04f);
                        defendUntil = end + player.Hold + 0.15;
                    }
                    else if (e.Kind == DuelEventKind.Feint && e.Attacker == 1)
                    {
                        // the blade turned: a player who waited for the cut sees it and changes the defence, if there's time
                        if (player.Still || player.Masher || player.Turtle) continue;
                        float rest = duel.Foe.ActLength - duel.Foe.ActTime + level.StrikeTime;
                        if (rest - player.Reaction * 0.7f < 0.12f || rng.NextDouble() >= player.Read * (0.3 + 0.7 * player.Patience)) continue;
                        defence = Choose(duel.Foe.Attack, player, level, rng);
                        defendFrom = Math.Max(Math.Min(defendFrom, now + rest), now + player.Reaction * 0.7);
                        defendUntil = now + rest + player.Hold + 0.15;
                    }
                    else if (e.Kind == DuelEventKind.Landed && e.Attacker == 1 && e.Outcome != Outcome.Hit || e.Kind == DuelEventKind.Clash
                             || e.Kind == DuelEventKind.Recoil && e.Fighter == 1)
                        counterUntil = now + 0.8;
                }
                duel.Events.Clear();
                seen = 0;

                bool defending = now >= defendFrom && now <= defendUntil;
                var want = defending ? defence : default;
                if (player.Turtle) want = new DuelPose { Shield = (int)(now / 1.7) % 2 == 0 ? Guard.Front : Guard.High };
                bool fighting = duel.Phase == DuelPhase.Fighting;
                if (fighting && duel.Hero.Power >= 1f && player.UsesSuper && !player.Still && !defending &&
                    duel.Foe.Act is Act.Ready or Act.Recover or Act.Staggered)
                    superUntil = now + 0.35;
                float step = player.MoveSpeed * dt;
                head = Vector2.MoveTowards(head, new Vector2(want.HeadX, -want.HeadDrop), step);
                lift = Mathf.MoveTowards(lift, want.Lift, step * 1.5f);
                var pose = new DuelPose
                {
                    Shield = want.Shield, Lean = Math.Abs(head.x) > 0.1f ? Math.Sign(head.x) : 0, Duck = -head.y > 0.12f, Jump = lift > 0.05f,
                    HeadX = head.x + Gauss(rng, player.Noise), HeadDrop = Mathf.Max(0f, -head.y + Gauss(rng, player.Noise)), Lift = lift,
                    ArmsUp = now < superUntil,
                };
                double lag = Math.Max(0.03, player.Lag + Gauss(rng, player.LagJitter));
                pending.Enqueue((now + lag, now, pose, false, Cut.Chop, 0));

                // swinging a magic ball back
                if (now >= returnAt)
                {
                    returnAt = double.MaxValue;
                    pending.Enqueue((now + lag, now, pose, true, Cut.Slash, side));
                    side = -side;
                }
                // cuts
                if (!player.Still && !player.Turtle && fighting && now >= nextCut && player.Rate > 0f && duel.Hero.Act != Act.Super
                    && (player.Masher || !defending) && now >= superUntil)
                {
                    var f = duel.Foe;
                    bool open = f.Act is Act.Recover or Act.Staggered or Act.Dizzy or Act.Taunt or Act.Hurt or Act.Throwing
                                || f.Act is Act.Ready or Act.Blocking or Act.WindUp && f.Guard == Guard.Open;
                    bool aimed = rng.NextDouble() < player.Aim;
                    bool target = aimed && f.Act is Act.Covering or Act.Ready or Act.Blocking or Act.WindUp;
                    bool counter = now < counterUntil && rng.NextDouble() < player.Counter * dt * 12;
                    if (player.Masher || open || target || counter || rng.NextDouble() < player.Careless * dt * 6)
                    {
                        Cut kind;
                        if (aimed)
                        {
                            if (f.Act == Act.Covering) kind = rng.NextDouble() < player.Cleave ? Cut.Cleave : Cut.Chop;
                            else if (f.Guard == Guard.High) kind = rng.NextDouble() < player.Cleave * 0.3 ? Cut.Cleave : Cut.Slash;
                            else if (f.Guard == Guard.Front) kind = rng.NextDouble() < player.Cleave * 0.3 ? Cut.Cleave : Cut.Chop;
                            else kind = rng.NextDouble() < 0.5 ? Cut.Chop : Cut.Slash;
                        }
                        else
                        {
                            double r = rng.NextDouble();
                            kind = r < 0.45 ? Cut.Chop : r < 0.9 ? Cut.Slash : Cut.Cleave;
                        }
                        pending.Enqueue((now + lag, now, pose, true, kind, side));
                        side = -side;
                        nextCut = now + 1.0 / player.Rate * (0.75 + 0.5 * rng.NextDouble());
                    }
                }

                // the camera's news arrives
                while (pending.Count > 0 && pending.Peek().arrive <= now)
                {
                    var p = pending.Dequeue();
                    if (p.cut) duel.Swing(0, p.time, p.kind, p.side, player.SwingMin + (float)rng.NextDouble() * (player.SwingMax - player.SwingMin));
                    else
                    {
                        duel.Pose(0, p.time, p.pose);
                        duel.SawUntil(0, p.time);
                    }
                }
                duel.Step(dt);
                each?.Invoke(duel);
            }
            return Summary(duel, sudden);
        }

        static Result Summary(Duel duel, int sudden) => new Result
        {
            Won = duel.HeroWon, Seconds = (float)duel.Time, Stars = duel.Stars, Rounds = duel.Round, Falls = duel.Hero.Falls, FoeFalls = duel.Foe.Falls,
            Thrown = duel.Hero.Thrown, Landed = duel.Hero.Landed, Dodges = duel.Hero.Dodges, Blocks = duel.Hero.Blocks, HitsTaken = duel.Hero.HitsTaken,
            Clashes = duel.Hero.Clashes, Supers = duel.Hero.Supers, Counters = duel.Hero.Counters, FoeThrown = duel.Foe.Thrown,
            FoeDefended = duel.Foe.Defended, FoeCounters = duel.Foe.CountersMade, CoversBroken = duel.Hero.CoversBroken,
            GuardsBroken = duel.Hero.GuardsBroken, BoltsReturned = duel.Hero.BoltsReturned, Sudden = sudden,
            Recoils = duel.Hero.Recoils, FoeRecoils = duel.Foe.Recoils, BigHits = duel.Hero.BigHits, Feints = duel.Foe.Feints,
        };

        /// <summary>The defence a player picks: the right shield or a way out (by its reading skill), else a guess.</summary>
        static DuelPose Choose(DuelAttack a, Player player, SwordLevel level, System.Random rng)
        {
            var centred = a;
            centred.Aim = Vector2.zero;
            if (rng.NextDouble() >= player.Read)
            {
                return rng.Next(5) switch
                {
                    0 => new DuelPose { Shield = Guard.High },
                    1 => new DuelPose { Shield = Guard.Front },
                    2 => Duel.Escape(new DuelAttack { Cut = Cut.Chop }, player.Move, 0),
                    3 => Duel.Escape(new DuelAttack { Cut = Cut.Slash }, player.Move, 0),
                    _ => Duel.Escape(new DuelAttack { Cut = Cut.Sweep }, player.Move, 0),
                };
            }
            // a shield that stops it, by its way (on the gentlest difficulty any raised shield)
            if (rng.NextDouble() < player.ShieldShare)
            {
                var right = a.Cut == Cut.Chop ? Guard.High : Guard.Front;
                if (SwordCampaign.ShieldStops(right, a.Cut, level.ShieldExact)) return new DuelPose { Shield = right };
            }
            return Duel.Escape(centred, player.Move, rng.Next(6));
        }

        // ------------------------------------------------------------------ two players

        /// <summary>Two simulated players against each other: each cuts where the other's shield isn't (as it saw it a
        /// reaction ago), holds a shield part of the time when not cutting, both through the camera's lag.</summary>
        public static Result RunVersus(SwordLevel level, Player p1, Player p2, int seed)
        {
            var duel = new Duel(level, seed);
            var rng = new System.Random(seed * 104729 + 7);
            const float dt = 1f / 30f;
            var players = new[] { p1, p2 };
            var pending = new Queue<(double arrive, int who, double time, DuelPose pose, bool cut, Cut kind, int side)>();
            var nextCut = new double[2];
            var shieldUntil = new double[2];
            var shields = new Guard[2];
            var sides = new[] { 1, -1 };
            while (duel.Phase != DuelPhase.Over && duel.Time < 1500)
            {
                double now = duel.Time;
                duel.Events.Clear();
                for (int k = 0; k < 2; k++)
                {
                    var me = players[k];
                    var other = duel.Fighters[1 - k];
                    if (now >= shieldUntil[k])
                    {
                        // now and then a shield for a while, the way it guesses the other will cut
                        bool raise = !me.Masher && !me.Still && rng.NextDouble() < me.ShieldShare * 0.8;
                        shields[k] = raise ? (rng.NextDouble() < 0.5 ? Guard.High : Guard.Front) : Guard.Open;
                        if (me.Turtle) shields[k] = rng.NextDouble() < 0.5 ? Guard.High : Guard.Front;
                        shieldUntil[k] = now + 0.6 + rng.NextDouble() * 1.2;
                    }
                    var pose = new DuelPose { Shield = shields[k], HeadX = Gauss(rng, me.Noise), HeadDrop = Mathf.Abs(Gauss(rng, me.Noise)) };
                    double lag = Math.Max(0.03, me.Lag + Gauss(rng, me.LagJitter));
                    pending.Enqueue((now + lag, k, now, pose, false, Cut.Chop, 0));
                    bool fighting = duel.Phase == DuelPhase.Fighting;
                    if (fighting && !me.Still && !me.Turtle && now >= nextCut[k] && me.Rate > 0f && shields[k] == Guard.Open)
                    {
                        // where the other's shield isn't, as it saw it a reaction ago
                        var seenShield = other.LastPose.Shield;
                        Cut kind;
                        if (rng.NextDouble() < me.Aim)
                            kind = seenShield == Guard.High ? Cut.Slash : seenShield == Guard.Front ? (rng.NextDouble() < me.Cleave * 0.4 ? Cut.Cleave : Cut.Chop)
                                 : rng.NextDouble() < 0.5 ? Cut.Chop : Cut.Slash;
                        else kind = rng.NextDouble() < 0.5 ? Cut.Chop : Cut.Slash;
                        bool counter = other.Act == Act.Staggered;
                        if (me.Masher || counter || rng.NextDouble() < 0.7)
                        {
                            pending.Enqueue((now + lag, k, now, pose, true, kind, sides[k]));
                            sides[k] = -sides[k];
                        }
                        nextCut[k] = now + 1.0 / me.Rate * (0.75 + 0.5 * rng.NextDouble());
                    }
                }
                while (pending.Count > 0 && pending.Peek().arrive <= now)
                {
                    var p = pending.Dequeue();
                    if (p.cut) duel.Swing(p.who, p.time, p.kind, p.side, players[p.who].SwingMin + (float)rng.NextDouble() * (players[p.who].SwingMax - players[p.who].SwingMin));
                    else
                    {
                        duel.Pose(p.who, p.time, p.pose);
                        duel.SawUntil(p.who, p.time);
                    }
                }
                duel.Step(dt);
            }
            return Summary(duel, 0);
        }

        static float Gauss(System.Random rng, float sigma)
        {
            double u = Math.Max(1e-9, rng.NextDouble()), v = rng.NextDouble();
            return (float)(Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v)) * sigma;
        }
    }
}
