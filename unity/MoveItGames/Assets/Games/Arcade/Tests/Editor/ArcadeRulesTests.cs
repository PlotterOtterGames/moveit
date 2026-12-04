using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>Godit!, Fruta! and Kap! with simulated players (ArcadeSim: the camera's lag, noise, a child's speed).</summary>
    public class ArcadeRulesTests
    {
        static readonly Vector2 RestLeft = new Vector2(-0.52f, -0.24f), RestRight = new Vector2(0.52f, -0.24f);

        // ------------------------------------------------------------------------------------------ Godit! (whack)

        /// <summary>A player at the cabinet: notices a mole after their reaction, takes the nearer hand over its hole (up
        /// above the line), brings it down past the line, lifts it again; a child is slower, lets some go and drops the
        /// hands between moles.</summary>
        static Action<float, int, SimBody> WhackBrain(WhackRules rules, Profile prof, int seed)
        {
            var rng = new System.Random(seed);
            var noticed = new Dictionary<int, float>();
            var skipped = new HashSet<int>();
            var striking = new int[2];          // per hand: the critter it's after (0 = none)
            var down = new bool[2];
            float rest = prof == Profile.Child ? 0.2f : WhackRules.TableY + 0.35f;
            return (t, p, body) =>
            {
                float step = prof.HandSpeed * Sim.Dt;
                var board = rules.Boards[p];
                WhackRules.Critter target = null;
                foreach (var c in board.Critters)
                {
                    if (c.State is not (WhackRules.State.Rising or WhackRules.State.Up) || c.Kind == WhackRules.Kind.Hedgehog) continue;
                    if (!noticed.ContainsKey(c.Id))
                    {
                        noticed[c.Id] = t;
                        if (rng.NextDouble() < prof.Skip) skipped.Add(c.Id);
                    }
                    if (skipped.Contains(c.Id) || t - noticed[c.Id] < prof.Reaction) continue;
                    if (c.Id == striking[0] || c.Id == striking[1]) continue;
                    if (target == null || c.Id < target.Id) target = c;
                }
                for (int h = 0; h < 2; h++)
                {
                    var hand = h == 0 ? body.LeftHand : body.RightHand;
                    var home = new Vector2(h == 0 ? -0.75f : 0.75f, rest);
                    if (target != null && striking[h] == 0)
                    {
                        float tx = rules.HoleX(target.Hole);
                        bool mine = h == 0 ? tx < 0f || tx == 0f && target.Id % 2 == 0 : tx > 0f || tx == 0f && target.Id % 2 == 1;
                        if (mine)
                        {
                            striking[h] = target.Id;
                            down[h] = false;
                            target = null;
                        }
                    }
                    if (striking[h] != 0)
                    {
                        int id = striking[h];
                        var c = board.Critters.Find(k => k.Id == id);
                        if (c == null || c.State is WhackRules.State.Hit or WhackRules.State.Sinking)
                        {
                            striking[h] = 0;
                            hand = SimBody.Toward(hand, new Vector2(hand.x, WhackRules.TableY + 0.4f), step);
                        }
                        else
                        {
                            float x = rules.HoleX(c.Hole);
                            var above = new Vector2(x, WhackRules.TableY + 0.4f);
                            if (!down[h])
                            {
                                hand = SimBody.Toward(hand, above, step);
                                if (Vector2.Distance(hand, above) < 0.05f) down[h] = true;
                            }
                            else hand = SimBody.Toward(hand, new Vector2(x, WhackRules.TableY - 0.3f), step * 1.4f);
                        }
                    }
                    else hand = SimBody.Toward(hand, home, step);
                    if (h == 0) body.LeftHand = hand;
                    else body.RightHand = hand;
                }
            };
        }

        static WhackRules PlayWhack(Profile prof, int seed = 7, int players = 1)
        {
            var rules = new WhackRules(players, 60f, seed);
            Sim.Run(rules, new[] { prof, prof }, WhackBrain(rules, prof, seed + 1), seed);
            var b = rules.Boards[0];
            System.Console.WriteLine($"whack {prof.Name}: {rules.Score[0]} points, {b.Hits} hits ({b.Golds} gold), {b.Escapes} escaped, " +
                                     $"{b.Hedgehogs} hedgehogs, {b.Strikes} strikes, best combo {b.BestCombo}");
            return rules;
        }

        [Test]
        public void Whack_Balance_PerfectToIdle()
        {
            int perfect = PlayWhack(Profile.Perfect).Score[0], good = PlayWhack(Profile.Good).Score[0];
            int child = PlayWhack(Profile.Child).Score[0], idle = PlayWhack(Profile.Idle).Score[0];
            Assert.Greater(perfect, good - 40, "a perfect player scores at least as a good one");
            Assert.Greater(good, child, "a good player beats a child");
            Assert.Greater(child, idle, "a child beats standing still");
            Assert.AreEqual(0, idle, "standing still bonks nothing (the hands hang below the line)");
            Assert.AreEqual(3, ArcadeProgress.Stars(Machine.Whack, perfect), "a perfect player gets three stars");
            Assert.GreaterOrEqual(ArcadeProgress.Stars(Machine.Whack, child), 1, "a child gets a star or more");
        }

        [Test]
        public void Whack_TheHolesAreOneRow_EveryStrikeAlongItLandsInOne()
        {
            var rules = new WhackRules(1, 60f, 1);
            for (int h = 0; h < WhackRules.Holes.Length; h++) Assert.AreEqual(WhackRules.TableY, rules.HolePoint(h).y, "every hole at one height");
            for (float x = -1.6f; x <= 1.6f; x += 0.05f)
                Assert.GreaterOrEqual(rules.HoleAt(x), 0, $"a strike at {x:0.00} lands in a hole");
            Assert.AreEqual(0, rules.HoleAt(-1.2f));
            Assert.AreEqual(2, rules.HoleAt(0.1f));
            Assert.AreEqual(4, rules.HoleAt(1.5f));
            Assert.AreEqual(-1, rules.HoleAt(2.4f), "far out to the side is off the cabinet");
        }

        /// <summary>Steps <paramref name="rules"/> with a body whose right hand goes through <paramref name="path"/>
        /// (one point a frame), returning the events.</summary>
        static List<ArcadeEvent> Hand(WhackRules rules, IEnumerable<Vector2> path)
        {
            var seen = new List<ArcadeEvent>();
            var body = StageBody.Standing();
            foreach (var at in path)
            {
                body[Part.RightHand] = at;
                rules.Events.Clear();
                rules.Step(Sim.Dt, new[] { body });
                seen.AddRange(rules.Events);
            }
            return seen;
        }

        static WhackRules WithMole(int seed, out WhackRules.Critter critter)
        {
            var rules = new WhackRules(1, 60f, seed);
            var body = StageBody.Standing();
            critter = null;
            while (critter == null)
            {
                rules.Step(Sim.Dt, new[] { body });
                critter = rules.Boards[0].Critters.Find(k => k.Kind != WhackRules.Kind.Hedgehog && k.State == WhackRules.State.Up);
            }
            return rules;
        }

        [Test]
        public void Whack_ComingDownOverAMole_Bonks_ARestingHand_And_ASweepLow_DoNot()
        {
            var rules = WithMole(3, out var critter);
            float x = rules.HoleX(critter.Hole);
            // resting low right under the mole: nothing
            var resting = Hand(rules, Enumerable.Repeat(new Vector2(x, 0.1f), 6));
            Assert.IsFalse(resting.Exists(e => e.Kind is EventKind.Hit or EventKind.Gold or EventKind.Thunk), "a hand resting low never strikes");
            // sweeping along the row below the line: nothing
            var sweep = Hand(rules, Enumerable.Range(0, 12).Select(i => new Vector2(-1.5f + i * 0.27f, WhackRules.TableY - 0.2f)));
            Assert.IsFalse(sweep.Exists(e => e.Kind is EventKind.Hit or EventKind.Gold or EventKind.Thunk), "sweeping sideways low bonks nothing");
            // up above the mole, then down past the line: a bonk
            var strike = Hand(rules, new[] { 0.7f, 0.85f, 1.0f, 1.0f, 1.0f, 0.75f, 0.45f, 0.3f, 0.3f }.Select(y => new Vector2(x, y)));
            Assert.IsTrue(strike.Exists(e => e.Kind is EventKind.Hit or EventKind.Gold), "coming down over the mole bonks it");
        }

        [Test]
        public void Whack_AOneFrameGlitch_IsNotAStrike()
        {
            var rules = WithMole(5, out var critter);
            float x = rules.HoleX(critter.Hole);
            // the wrist below the line, one frame flung above it, back: the median never sees it up
            var seen = Hand(rules, new[] { 0.2f, 0.2f, 0.2f, 1.3f, 0.2f, 0.2f, 0.2f, 1.4f, 0.25f, 0.2f }.Select(y => new Vector2(x, y)));
            Assert.IsFalse(seen.Exists(e => e.Kind is EventKind.Hit or EventKind.Gold or EventKind.Thunk), "a glitch never strikes");
        }

        [Test]
        public void Whack_AStrikeOnAnEmptyHole_IsJustTheTable()
        {
            var rules = new WhackRules(1, 60f, 4);
            float x = rules.HoleX(0);
            var seen = Hand(rules, new[] { 1.0f, 1.0f, 1.0f, 0.4f, 0.3f, 0.3f }.Select(y => new Vector2(x, y)));
            Assert.IsTrue(seen.Exists(e => e.Kind == EventKind.Thunk), "a strike with no mole there is a thunk");
            Assert.AreEqual(0, rules.Score[0], "and costs nothing");
        }

        [Test]
        public void Whack_TheLastSeconds_AreTheFrenzy_PointsDoubled()
        {
            var rules = new WhackRules(1, 30f, 6);
            var body = StageBody.Standing();
            var events = new List<ArcadeEvent>();
            while (!rules.Frenzy)
            {
                rules.Events.Clear();
                rules.Step(Sim.Dt, new[] { body });
            }
            events.AddRange(rules.Events);
            Assert.IsTrue(events.Exists(e => e.Kind == EventKind.Frenzy), "the frenzy is announced");
            WhackRules.Critter c = null;
            while (c == null)
            {
                rules.Step(Sim.Dt, new[] { body });
                c = rules.Boards[0].Critters.Find(k => k.Kind != WhackRules.Kind.Hedgehog && k.State == WhackRules.State.Up);
            }
            float x = rules.HoleX(c.Hole);
            int multiplier = rules.Boards[0].Multiplier;
            var hit = Hand(rules, new[] { 1.0f, 1.0f, 1.0f, 0.4f, 0.3f }.Select(y => new Vector2(x, y))).Find(e => e.Kind is EventKind.Hit or EventKind.Gold);
            Assert.AreEqual((c.Kind == WhackRules.Kind.Gold ? WhackRules.GoldPoints : WhackRules.MolePoints) * 2 * multiplier, hit.Points,
                            "frenzy points are doubled");
        }

        [Test]
        public void Whack_TwoPlayers_GetTheSameMoles()
        {
            var rules = new WhackRules(2, 30f, 11);
            var bodies = new[] { StageBody.Standing(), StageBody.Standing() };
            var holes = new List<int>[] { new List<int>(), new List<int>() };
            while (!rules.Finished)
            {
                rules.Events.Clear();
                rules.Step(Sim.Dt, bodies);
                foreach (var e in rules.Events)
                    if (e.Kind == EventKind.Spawn) holes[e.Player].Add(rules.HoleAt(e.At.x) * 10 + e.Variant);
            }
            Assert.Greater(holes[0].Count, 15);
            CollectionAssert.AreEqual(holes[0], holes[1], "both players' moles come out of the same holes, in the same order");
        }

        // ------------------------------------------------------------------------------------------ Fruta! (slice)

        static Action<float, int, SimBody> SliceBrain(SliceRules rules, Profile prof, int seed, bool careful)
        {
            var rng = new System.Random(seed);
            var noticed = new Dictionary<int, float>();
            var skipped = new HashSet<int>();
            return (t, p, body) =>
            {
                float step = prof.HandSpeed * Sim.Dt;
                var board = rules.Boards[p];
                SliceRules.Fruit pick = null;
                foreach (var f in board.Fruit)
                {
                    if (f.Sliced || f.Kind == SliceRules.FruitKind.Bomb || f.Pos.y < -0.2f || f.Pos.y > 2.5f) continue;
                    if (!noticed.ContainsKey(f.Id))
                    {
                        noticed[f.Id] = t;
                        if (rng.NextDouble() < prof.Skip) skipped.Add(f.Id);
                    }
                    if (skipped.Contains(f.Id) || t - noticed[f.Id] < prof.Reaction) continue;
                    if (careful && board.Fruit.Exists(o => o.Kind == SliceRules.FruitKind.Bomb && !o.Sliced && Vector2.Distance(o.Pos, f.Pos) < 0.7f)) continue;
                    if (pick == null || f.Pos.y < pick.Pos.y) pick = f;
                }
                if (pick == null)
                {
                    body.LeftHand = SimBody.Toward(body.LeftHand, new Vector2(-0.8f, 0.8f), step);
                    body.RightHand = SimBody.Toward(body.RightHand, new Vector2(0.8f, 0.8f), step);
                    return;
                }
                // chase it with the nearer hand, through it and a little past (a swipe)
                bool left = pick.Pos.x < 0f;
                var target = pick.Pos + pick.Vel * 0.08f;
                if (left) body.LeftHand = SimBody.Toward(body.LeftHand, target + (target - body.LeftHand).normalized * 0.3f, step);
                else body.RightHand = SimBody.Toward(body.RightHand, target + (target - body.RightHand).normalized * 0.3f, step);
            };
        }

        static (int score, SliceRules rules) PlaySlice(Profile prof, bool careful = true, int seed = 9)
        {
            var rules = new SliceRules(1, 60f, seed);
            Sim.Run(rules, new[] { prof }, SliceBrain(rules, prof, seed + 1, careful), seed);
            var b = rules.Boards[0];
            System.Console.WriteLine($"slice {prof.Name}{(careful ? "" : " (careless)")}: {rules.Score[0]} points, {b.Sliced} sliced ({b.Stars} stars), " +
                                  $"{b.Dropped} dropped, {b.Bombs} bombs, {b.Combos} combos, best streak {b.BestStreak}");
            return (rules.Score[0], rules);
        }

        [Test]
        public void Slice_Balance_PerfectToIdle()
        {
            int perfect = PlaySlice(Profile.Perfect).score, good = PlaySlice(Profile.Good).score;
            int child = PlaySlice(Profile.Child, careful: false).score, idle = PlaySlice(Profile.Idle).score;
            Assert.Greater(perfect, child);
            Assert.Greater(good, child);
            Assert.Greater(child, idle);
            Assert.Less(idle, 40, "standing still slices next to nothing (a fruit flying into a jittering hand)");
            Assert.AreEqual(3, ArcadeProgress.Stars(Machine.Slice, perfect));
            Assert.GreaterOrEqual(ArcadeProgress.Stars(Machine.Slice, child), 1);
        }

        [Test]
        public void Slice_ASlowHand_DoesntSlice_AQuickOneDoes_ThreeInOneSwipeIsACombo()
        {
            var rules = new SliceRules(1, 60f, 1);
            var board = rules.Boards[0];
            rules.Step(Sim.Dt, new StageBody[1]);
            board.Fruit.Clear();
            board.NextWave = 99f;
            for (int i = 0; i < 3; i++)
                board.Fruit.Add(new SliceRules.Fruit { Id = 100 + i, Kind = SliceRules.FruitKind.Apple, Radius = 0.3f, Pos = new Vector2(-0.6f + 0.6f * i, 1.6f), Vel = new Vector2(0f, 0f) });
            var body = StageBody.Standing();
            // slowly through the first one: nothing (0.5 torso lengths a second)
            for (float x = -1.2f; x < -0.2f; x += 0.5f * Sim.Dt)
            {
                body[Part.RightHand] = new Vector2(x, 1.6f);
                foreach (var f in board.Fruit) f.Vel = Vector2.zero;
                rules.Step(Sim.Dt, new[] { body });
                foreach (var f in board.Fruit) f.Pos.y = 1.6f;
            }
            Assert.IsFalse(board.Fruit.Exists(f => f.Sliced), "a slow hand slices nothing");
            // a quick swipe through all three: sliced, and a combo once the hand stops
            rules.Events.Clear();
            var events = new List<ArcadeEvent>();
            for (float x = -1.2f; x <= 1.4f; x += 6f * Sim.Dt)
            {
                body[Part.RightHand] = new Vector2(x, 1.6f);
                rules.Events.Clear();
                rules.Step(Sim.Dt, new[] { body });
                foreach (var f in board.Fruit) f.Pos.y = 1.6f;
                events.AddRange(rules.Events);
            }
            for (int i = 0; i < 10; i++)
            {
                rules.Events.Clear();
                rules.Step(Sim.Dt, new[] { body });
                events.AddRange(rules.Events);
            }
            Assert.AreEqual(3, events.Count(e => e.Kind == EventKind.Slice), "a quick swipe slices all three");
            Assert.IsTrue(events.Exists(e => e.Kind == EventKind.Combo && e.Combo == 3), "three in one swipe: a combo");
        }

        [Test]
        public void Slice_ABomb_CostsPoints_AGlitchFrameThroughItDoesnt()
        {
            var rules = new SliceRules(1, 60f, 1);
            var board = rules.Boards[0];
            rules.Step(Sim.Dt, new StageBody[1]);
            board.Fruit.Clear();
            board.NextWave = 99f;
            var bomb = new SliceRules.Fruit { Id = 7, Kind = SliceRules.FruitKind.Bomb, Radius = 0.3f, Pos = new Vector2(0f, 1.6f) };
            board.Fruit.Add(bomb);
            var body = StageBody.Standing();
            body[Part.RightHand] = new Vector2(0.6f, 1.6f);
            rules.Step(Sim.Dt, new[] { body });
            // one frame: the wrist jumps across the bomb (a glitch), then back
            body[Part.RightHand] = new Vector2(-0.4f, 1.6f);
            bomb.Vel = Vector2.zero;
            rules.Step(Sim.Dt, new[] { body });
            bomb.Pos = new Vector2(0f, 1.6f);
            body[Part.RightHand] = new Vector2(0.6f, 1.6f);
            rules.Step(Sim.Dt, new[] { body });
            bomb.Pos = new Vector2(0f, 1.6f);
            Assert.IsFalse(bomb.Sliced, "one glitched frame never sets a bomb off");
            // a real swipe through it does
            rules.Score[0] = 50;
            for (float x = 1.0f; x >= -1.0f; x -= 6f * Sim.Dt)
            {
                body[Part.RightHand] = new Vector2(x, 1.6f);
                bomb.Vel = Vector2.zero;
                rules.Step(Sim.Dt, new[] { body });
                bomb.Pos = new Vector2(0f, 1.6f);
                if (bomb.Sliced) break;
            }
            Assert.IsTrue(bomb.Sliced, "a swipe through the bomb sets it off");
            Assert.AreEqual(50 + SliceRules.BombPoints, rules.Score[0]);
            Assert.Greater(board.Dazed, 0f, "dazed for a moment");
        }

        // ------------------------------------------------------------------------------------------ Kap! (catch)

        static Action<float, int, SimBody> CatchBrain(CatchRules rules, Profile prof, int seed, bool avoidBombs)
        {
            var rng = new System.Random(seed);
            var skipped = new HashSet<int>();
            var noticed = new Dictionary<int, float>();
            return (t, p, body) =>
            {
                var board = rules.Boards[p];
                float x = body.Hips.x, best = float.MaxValue, goal = x;
                foreach (var it in board.Items)
                {
                    if (it.Done || it.Kind is CatchRules.ItemKind.Bomb or CatchRules.ItemKind.Balloon || it.Pos.y < CatchRules.RimY) continue;
                    if (!noticed.ContainsKey(it.Id))
                    {
                        noticed[it.Id] = t;
                        if (rng.NextDouble() < prof.Skip) skipped.Add(it.Id);
                    }
                    if (skipped.Contains(it.Id) || t - noticed[it.Id] < prof.Reaction) continue;
                    float arrive = (it.Pos.y - CatchRules.RimY) / Mathf.Max(0.1f, it.Speed);
                    float need = Mathf.Abs(it.Pos.x - x) / Mathf.Max(0.1f, prof.StepSpeed);
                    if (need > arrive + 0.15f) continue;     // can't get there
                    if (arrive < best)
                    {
                        best = arrive;
                        goal = it.Pos.x;
                    }
                }
                if (avoidBombs)
                    foreach (var it in board.Items)
                    {
                        if (it.Done || it.Kind != CatchRules.ItemKind.Bomb) continue;
                        float arrive = (it.Pos.y - CatchRules.RimY) / it.Speed;
                        if (arrive > 0f && arrive < 0.6f && Mathf.Abs(it.Pos.x - goal) < CatchRules.CatchHalf + 0.15f)
                            goal = it.Pos.x + Mathf.Sign(goal - it.Pos.x + 0.001f) * (CatchRules.CatchHalf + 0.3f);
                    }
                body.Hips.x = Mathf.MoveTowards(body.Hips.x, goal, prof.StepSpeed * Sim.Dt);
                // a balloon at head height: reach for it
                var balloon = board.Items.Find(i => !i.Done && i.Kind == CatchRules.ItemKind.Balloon && Mathf.Abs(i.Pos.x - body.Hips.x) < 1.2f);
                float step = prof.HandSpeed * Sim.Dt;
                if (balloon != null && prof != Profile.Idle)
                {
                    if (balloon.Pos.x < body.Hips.x) body.LeftHand = SimBody.Toward(body.LeftHand, balloon.Pos, step);
                    else body.RightHand = SimBody.Toward(body.RightHand, balloon.Pos, step);
                }
                else
                {
                    body.LeftHand = SimBody.Toward(body.LeftHand, body.Hips + RestLeft, step + prof.StepSpeed * Sim.Dt);
                    body.RightHand = SimBody.Toward(body.RightHand, body.Hips + RestRight, step + prof.StepSpeed * Sim.Dt);
                }
            };
        }

        static int PlayCatch(Profile prof, bool avoid = true, int seed = 13)
        {
            var rules = new CatchRules(1, 60f, seed);
            Sim.Run(rules, new[] { prof }, CatchBrain(rules, prof, seed + 1, avoid), seed);
            var b = rules.Boards[0];
            System.Console.WriteLine($"catch {prof.Name}: {rules.Score[0]} points, {b.Caught} caught, {b.Missed} missed, {b.Bombs} bombs, " +
                                  $"{b.Balloons} balloons, best combo {b.BestCombo}");
            return rules.Score[0];
        }

        [Test]
        public void Catch_Balance_PerfectToIdle()
        {
            int perfect = PlayCatch(Profile.Perfect), good = PlayCatch(Profile.Good), child = PlayCatch(Profile.Child, avoid: false), idle = PlayCatch(Profile.Idle);
            Assert.Greater(perfect, child);
            Assert.Greater(good, child);
            Assert.Greater(child, idle);
            Assert.AreEqual(3, ArcadeProgress.Stars(Machine.Catch, perfect));
            Assert.GreaterOrEqual(ArcadeProgress.Stars(Machine.Catch, child), 1);
            Assert.LessOrEqual(ArcadeProgress.Stars(Machine.Catch, idle), 1, "standing still catches only what falls into the basket");
        }

        [Test]
        public void Catch_TheBasketFollowsTheHips_ABombShakesIt_ABalloonPopsAtAHand()
        {
            var rules = new CatchRules(1, 60f, 2);
            var board = rules.Boards[0];
            var body = StageBody.Standing(new Vector2(1.1f, 0f));
            rules.Step(Sim.Dt, new[] { body });
            Assert.AreEqual(1.1f, board.BasketX, 0.01f, "the basket is at the hips");
            board.Items.Clear();
            board.NextDrop = board.NextBalloon = 99f;
            board.Items.Add(new CatchRules.Item { Id = 1, Kind = CatchRules.ItemKind.Bomb, Pos = new Vector2(1.2f, CatchRules.RimY + 0.05f), Speed = 2f });
            rules.Score[0] = 40;
            rules.Events.Clear();
            for (int i = 0; i < 5; i++) rules.Step(Sim.Dt, new[] { body });
            Assert.AreEqual(40 + CatchRules.BombPoints, rules.Score[0], "a bomb in the basket costs points");
            Assert.Greater(board.Shaking, 0f);
            // the next candy into the shaking basket isn't caught
            board.Items.Add(new CatchRules.Item { Id = 2, Kind = CatchRules.ItemKind.Candy, Pos = new Vector2(1.1f, CatchRules.RimY + 0.02f), Speed = 2f });
            rules.Step(Sim.Dt, new[] { body });
            Assert.IsFalse(board.Items.Find(i => i.Id == 2).Caught);
            // a balloon at a raised hand pops
            var balloon = new CatchRules.Item { Id = 3, Kind = CatchRules.ItemKind.Balloon, Pos = new Vector2(1.5f, 2.0f), Drift = 0f };
            board.Items.Add(balloon);
            body[Part.RightHand] = new Vector2(1.45f, 1.95f);
            rules.Step(Sim.Dt, new[] { body });
            Assert.IsTrue(balloon.Done && balloon.Caught, "a raised hand pops the balloon");
        }
    }
}
