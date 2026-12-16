using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Boxing.Tests
{
    /// <summary>
    /// Simulated players for the three trainings (<see cref="Drill"/>), in <see cref="BoutSim"/>'s way: everything they
    /// do reaches the drill through the camera's lag (its capture time kept, its news late), they react after their
    /// reaction time and move as far and as fast as they can.
    /// <list type="bullet">
    /// <item>Dodging: they watch a ball leave the coach's hand (the wind-up before it is no use: he aims as he lets go),
    /// read where it and a ball beside it go, lean away (or duck), hold it past the arrival, come back to the middle.</item>
    /// <item>The mitts: they see the mitts go up, punch the open one with its hand (or the other by mistake) and its punch
    /// (or another), a one-two with both; now and then nothing at all.</item>
    /// <item>The sandbag: punches at their rate, as hard as they punch, a hook or an uppercut now and then.</item>
    /// </list>
    /// </summary>
    public static class TrainingSim
    {
        public sealed class Player
        {
            public string Name = "";
            public float Reaction = 0.3f, ReactionJitter = 0.05f;
            /// <summary>Dodging: reads a ball beside the head right (leans away from it).</summary>
            public float Read = 0.9f;
            /// <summary>Dodging: chance to move at all.</summary>
            public float Defends = 1f;
            public float Move = 0.22f, MoveSpeed = 1.8f, Hold = 0.25f, Noise = 0.008f, DuckShare = 0.25f;
            /// <summary>The mitts: the right hand, the right punch, no punch at all.</summary>
            public float Hand = 0.95f, Kind = 0.75f, Skip = 0f;
            /// <summary>Punches a second (the sandbag; a masher everywhere), how fast (torso lengths a second) and its spread.</summary>
            public float Rate = 2.6f, Speed = 5f, SpeedJitter = 0.8f, Hooks = 0.3f;
            public float Lag = 0.13f, LagJitter = 0.03f;
            public bool Masher, Still;
            public override string ToString() => Name;
        }

        public static readonly Player Perfect = new Player { Name = "perfect", Reaction = 0.2f, Read = 1f, Move = 0.26f, MoveSpeed = 2.2f, Hand = 1f, Kind = 0.95f, Rate = 3.2f, Speed = 6.5f, Hooks = 0.35f };
        public static readonly Player Good = new Player { Name = "good", Reaction = 0.3f, Read = 0.9f, Move = 0.22f, MoveSpeed = 1.8f, Hand = 0.95f, Kind = 0.75f, Rate = 2.6f, Speed = 5f };
        public static readonly Player CarefulChild = new Player { Name = "careful child", Reaction = 0.42f, Read = 0.8f, Move = 0.2f, MoveSpeed = 1.4f, Hand = 0.9f, Kind = 0.5f, Rate = 2f, Speed = 4f, Hooks = 0.2f };
        public static readonly Player Child = new Player { Name = "child", Reaction = 0.55f, ReactionJitter = 0.1f, Read = 0.65f, Defends = 0.9f, Move = 0.18f, MoveSpeed = 1.2f, Hand = 0.8f, Kind = 0.35f, Skip = 0.1f, Rate = 2.2f, Speed = 3.6f, Hooks = 0.2f };
        public static readonly Player Struggling = new Player { Name = "struggling", Reaction = 0.7f, ReactionJitter = 0.12f, Read = 0.45f, Defends = 0.75f, Move = 0.15f, MoveSpeed = 1f, Hand = 0.65f, Kind = 0.25f, Skip = 0.2f, Rate = 1.5f, Speed = 3f, Hooks = 0.15f };
        public static readonly Player Masher = new Player { Name = "masher", Masher = true, Defends = 0f, Rate = 3.2f, Speed = 4.2f, Hooks = 0.4f };
        public static readonly Player Still = new Player { Name = "still", Still = true, Defends = 0f, Rate = 0f };

        public static readonly Player[] Players = { Perfect, Good, CarefulChild, Child, Struggling, Masher, Still };

        /// <summary>A drill played by <paramref name="player"/> to its end; <paramref name="each"/> sees it every step.</summary>
        public static Drill Run(DrillKind kind, Player player, int seed, Action<Drill> each = null)
        {
            var drill = Drill.Create(kind, seed);
            Play(drill, player, seed, each);
            return drill;
        }

        public static void Play(Drill drill, Player player, int seed, Action<Drill> each = null)
        {
            var rng = new System.Random(seed * 7919 + 101);
            const float dt = 1f / 30f;
            var pending = new Queue<(double arrive, double time, HeroPose pose, bool punch, bool right, Blow blow, float speed)>();
            // planned punches (their drill time), the dodge planned (from, until, where the head goes)
            var punches = new List<(double at, bool right, Blow blow)>();
            double moveFrom = double.MaxValue, moveUntil = double.MinValue, nextMash = 0;
            Vector2 target = Vector2.zero, head = Vector2.zero;
            bool mashRight = true;
            int seen = 0;
            while (drill.Phase != DrillPhase.Over && drill.Time < 300)
            {
                double now = drill.Time;
                for (; seen < drill.Events.Count; seen++)
                {
                    var e = drill.Events[seen];
                    if (player.Still) continue;
                    switch (e.Kind)
                    {
                        case DrillEventKind.Release when drill is DodgeDrill dodge && !player.Masher:
                        {
                            // react to a throw's first ball; a ball beside it says which way not to go
                            var ball = dodge.Balls[e.Ball];
                            if (e.Ball != dodge.ThrowStart || rng.NextDouble() >= player.Defends) break;
                            int sideBall = 0;
                            double last = ball.ArrivesAt;
                            for (int i = dodge.ThrowStart; i < dodge.Balls.Count; i++)
                            {
                                var b = dodge.Balls[i];
                                if (b.Offset.x != 0f) sideBall = b.Offset.x > 0f ? 1 : -1;
                                last = Math.Max(last, b.ArrivesAt);
                            }
                            bool duck = rng.NextDouble() < player.DuckShare;
                            int dir = rng.NextDouble() < 0.5 ? -1 : 1;
                            if (sideBall != 0) dir = rng.NextDouble() < player.Read ? -sideBall : (rng.NextDouble() < 0.5 ? -1 : 1);
                            var aim = ball.Aim;
                            target = duck ? new Vector2(aim.x * 0.5f, -player.Move) : new Vector2(Mathf.Clamp(aim.x + dir * player.Move, -0.4f, 0.4f), 0f);
                            if (duck && sideBall != 0 && rng.NextDouble() >= player.Read) target = new Vector2(sideBall * 0.2f, -player.Move * 0.5f);
                            moveFrom = now + player.Reaction + Gauss(rng, player.ReactionJitter);
                            moveUntil = last + player.Hold + 0.15;
                            break;
                        }
                        case DrillEventKind.MittsUp when drill is MittsDrill mitts && !player.Masher:
                        {
                            if (rng.NextDouble() < player.Skip) break;
                            var call = mitts.Current;
                            double at = now + player.Reaction + Math.Abs(Gauss(rng, player.ReactionJitter));
                            foreach (var m in call.Mitts)
                            {
                                if (!m.Open) continue;
                                bool right = rng.NextDouble() < player.Hand ? m.Right : !m.Right;
                                var blow = rng.NextDouble() < player.Kind ? m.Blow : Other(m.Blow, rng);
                                punches.Add((at, right, blow));
                                at += 0.22 + 0.1 * rng.NextDouble();
                            }
                            break;
                        }
                    }
                }

                // the head: toward the dodge, then back to the middle
                if (!player.Still)
                {
                    var want = now >= moveFrom && now <= moveUntil ? target : Vector2.zero;
                    head = Vector2.MoveTowards(head, want, player.MoveSpeed * dt);
                }
                var pose = new HeroPose
                {
                    Lean = Math.Abs(head.x) > 0.1f ? Math.Sign(head.x) : 0, Duck = -head.y > 0.12f,
                    HeadX = head.x + Gauss(rng, player.Noise), HeadDrop = -head.y + Gauss(rng, player.Noise), BodyX = head.x * 0.3f,
                };
                double lag = Math.Max(0.03, player.Lag + Gauss(rng, player.LagJitter));
                pending.Enqueue((now + lag, now, pose, false, false, Blow.Straight, 0f));

                // punches: the sandbag at the player's rate, a masher everywhere
                bool running = drill.Phase == DrillPhase.Running && !drill.TimeIsUp;
                if (running && !player.Still && (player.Masher || drill.Kind == DrillKind.Bag) && player.Rate > 0f && now >= nextMash)
                {
                    double r = rng.NextDouble();
                    var blow = r < 1 - player.Hooks ? Blow.Straight : r < 1 - player.Hooks / 2 ? Blow.Hook : Blow.Uppercut;
                    punches.Add((now, mashRight, blow));
                    mashRight = rng.NextDouble() < 0.85 ? !mashRight : mashRight;
                    nextMash = now + 1.0 / player.Rate * (0.75 + 0.5 * rng.NextDouble());
                }
                for (int i = 0; i < punches.Count; i++)
                {
                    if (punches[i].at > now) continue;
                    var p = punches[i];
                    punches.RemoveAt(i--);
                    float speed = Mathf.Max(2.3f, player.Speed + Gauss(rng, player.SpeedJitter));
                    pending.Enqueue((now + lag, now, pose, true, p.right, p.blow, speed));
                }

                // the camera's news arrives
                while (pending.Count > 0 && pending.Peek().arrive <= now)
                {
                    var p = pending.Dequeue();
                    if (p.punch) drill.Punch(p.time, p.right, p.blow, false, p.speed);
                    else
                    {
                        drill.Pose(p.time, p.pose);
                        drill.SawUntil(p.time);
                    }
                }
                each?.Invoke(drill);
                drill.Step(dt);
            }
        }

        static Blow Other(Blow b, System.Random rng)
        {
            int k = rng.Next(2);
            return b switch
            {
                Blow.Straight => k == 0 ? Blow.Hook : Blow.Uppercut,
                Blow.Hook => k == 0 ? Blow.Straight : Blow.Uppercut,
                _ => k == 0 ? Blow.Straight : Blow.Hook,
            };
        }

        static float Gauss(System.Random rng, float sigma)
        {
            double u = Math.Max(1e-9, rng.NextDouble()), v = rng.NextDouble();
            return (float)(Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v)) * sigma;
        }
    }
}
