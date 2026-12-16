using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword.Tests
{
    /// <summary>
    /// The duel's simulated players (<see cref="DuelSim"/>'s profiles: the same reaction times, reading, patience, swing
    /// speeds and the camera's lag) on a Showdown stage: each sees an enemy's wind-up after its reaction time and raises the
    /// right shield or moves its head out of the cut's way, holds it past the blade and comes back; it cuts the enemy in
    /// front of it (where a guard's shield isn't, two hands now and then, straight into an opening after a block or a
    /// dodge), pops the breather's balloons, and raises both arms when the power is full.
    /// </summary>
    public static class ShowdownSim
    {
        public struct Result
        {
            public bool Won;
            public float Seconds;
            public int Stars, HeartsLost, BestCombo, KnockedOut, Thrown, Landed, Bounced, Blocks, Dodges, HitsTaken, Attacks, Supers, Balloons,
                       Counters, BigHits, Clashes, Wave;
            public override string ToString() =>
                $"{(Won ? "cleared" : $"lost at wave {Wave + 1}")} {Seconds:0}s stars {Stars} hearts lost {HeartsLost} best combo {BestCombo} " +
                $"down {KnockedOut} cuts {Landed}/{Thrown} bounced {Bounced} | their cuts {Attacks}: blocked {Blocks} dodged {Dodges} hit {HitsTaken} " +
                $"| counters {Counters} hard {BigHits} clashes {Clashes} supers {Supers} balloons {Balloons}";
        }

        /// <summary>A simulated player through <paramref name="level"/>.</summary>
        public static Result Run(ShowdownLevel level, DuelSim.Player player, int seed, Action<Showdown> each = null)
        {
            var s = new Showdown(level, seed);
            var rng = new System.Random(seed * 7919 + 17);
            const float dt = 1f / 30f;
            var pending = new Queue<(double arrive, double time, DuelPose pose, bool cut, Cut kind, int side)>();
            double defendFrom = double.MaxValue, defendUntil = double.MinValue;
            DuelPose defence = default;
            Vector2 head = Vector2.zero;
            float lift = 0f;
            double nextCut = 0, superUntil = double.MinValue, counterUntil = double.MinValue;
            int side = 1;
            while (s.Phase != ShowdownPhase.Over && s.Time < 1200)
            {
                double now = s.Time;
                foreach (var e in s.Events)
                {
                    if (e.Kind == ShowdownEventKind.WindUp)
                    {
                        if (player.Still || player.Masher || player.Turtle || rng.NextDouble() >= player.Defends) continue;
                        var enemy = s.Find(e.Enemy);
                        if (enemy == null) continue;
                        var a = enemy.Attack;
                        defence = Choose(a, player, level, rng);
                        double start = now + player.Reaction;
                        double end = now + enemy.ActLength + level.StrikeTime;
                        double wait = Math.Max(0.0, (end - 0.12 - start) * player.Patience);
                        defendFrom = start + wait + Gauss(rng, 0.04f);
                        defendUntil = end + player.Hold + 0.15;
                    }
                    else if (e.Kind == ShowdownEventKind.Opened) counterUntil = now + 0.8;
                }
                s.Events.Clear();

                bool defending = now >= defendFrom && now <= defendUntil;
                var want = defending ? defence : default;
                if (player.Turtle) want = new DuelPose { Shield = (int)(now / 1.7) % 2 == 0 ? Guard.Front : Guard.High };
                bool fighting = s.Phase is ShowdownPhase.Fighting or ShowdownPhase.BossIn;
                int onWalkway = 0;
                foreach (var en in s.Enemies) if (en.Place is EnemyPlace.Queued or EnemyPlace.Engaged or EnemyPlace.Stepping) onWalkway++;
                if (fighting && s.Power >= 1f && player.UsesSuper && !player.Still && !defending && (onWalkway >= 2 || s.Engaged != null && s.Engaged.Boss))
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

                // cuts: at the enemy in front, the breather's balloons
                if (!player.Still && !player.Turtle && now >= nextCut && player.Rate > 0f && s.HeroAct != Act.Super && (player.Masher || !defending)
                    && now >= superUntil)
                {
                    var f = s.Engaged;
                    bool balloon = false;
                    if (s.Phase == ShowdownPhase.Breather)
                        foreach (var b in s.Balloons) if (!b.Popped && b.Height >= Showdown.BalloonReach) balloon = true;
                    bool front = f != null && f.Place == EnemyPlace.Engaged;
                    bool shielded = front && f.Guard != Guard.Open && f.Act is Act.Ready or Act.Recover or Act.WindUp;
                    bool open = front && (f.Act is Act.Staggered or Act.Hurt or Act.Dizzy || !shielded && f.Act is Act.Ready or Act.WindUp or Act.Recover);
                    bool aimed = rng.NextDouble() < player.Aim;
                    bool counter = front && now < counterUntil && rng.NextDouble() < player.Counter * dt * 12;
                    bool want2 = player.Masher || balloon && rng.NextDouble() < 0.5 + 0.5 * player.Aim
                                 || front && (open || aimed && shielded || counter)
                                 || rng.NextDouble() < player.Careless * dt * 6;
                    if (want2)
                    {
                        Cut kind;
                        if (aimed && shielded)
                            kind = rng.NextDouble() < player.Cleave * 0.4 ? Cut.Cleave : f.Guard == Guard.High ? Cut.Slash : Cut.Chop;
                        else
                        {
                            double r = rng.NextDouble();
                            kind = r < 0.45 ? Cut.Chop : r < 0.92 ? Cut.Slash : Cut.Cleave;
                        }
                        pending.Enqueue((now + lag, now, pose, true, kind, side));
                        side = -side;
                        nextCut = now + 1.0 / player.Rate * (0.75 + 0.5 * rng.NextDouble());
                    }
                }

                while (pending.Count > 0 && pending.Peek().arrive <= now)
                {
                    var p = pending.Dequeue();
                    if (p.cut) s.Swing(p.time, p.kind, p.side, player.SwingMin + (float)rng.NextDouble() * (player.SwingMax - player.SwingMin));
                    else
                    {
                        s.Pose(p.time, p.pose);
                        s.SawUntil(p.time);
                    }
                }
                s.Step(dt);
                each?.Invoke(s);
            }
            return new Result
            {
                Won = s.Won, Seconds = (float)s.Time, Stars = s.Stars, HeartsLost = s.HeartsLost, BestCombo = s.BestCombo, KnockedOut = s.KnockedOut,
                Thrown = s.Thrown, Landed = s.Landed, Bounced = s.Bounced, Blocks = s.Blocks, Dodges = s.Dodges, HitsTaken = s.HitsTaken,
                Attacks = s.EnemyAttacks, Supers = s.Supers, Balloons = s.BalloonsPopped, Counters = s.Counters, BigHits = s.BigHits,
                Clashes = s.Clashes, Wave = s.Wave,
            };
        }

        /// <summary>The defence a player picks: the right shield or a way out (by its reading skill), else a guess (the duel
        /// simulation's).</summary>
        static DuelPose Choose(DuelAttack a, DuelSim.Player player, ShowdownLevel level, System.Random rng)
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
            if (rng.NextDouble() < player.ShieldShare)
            {
                var right = a.Cut == Cut.Chop ? Guard.High : Guard.Front;
                if (SwordCampaign.ShieldStops(right, a.Cut, level.ShieldExact)) return new DuelPose { Shield = right };
            }
            return Duel.Escape(centred, player.Move, rng.Next(6));
        }

        static float Gauss(System.Random rng, float sigma)
        {
            double u = Math.Max(1e-9, rng.NextDouble()), v = rng.NextDouble();
            return (float)(Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v)) * sigma;
        }
    }
}
