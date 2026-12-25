using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>A whole bout between a simulated person (RingPerson: reacts, reads the guard, all of it late by a camera's
    /// lag) and a computer boxer.</summary>
    public static class RingSim
    {
        public struct Result
        {
            public int Winner;
            public FightEnd End;
            public float Minutes;
            public int PlayerLanded, PlayerThrown, CpuLanded, CpuThrown;
        }

        public static Result Bout(PersonStyle player, CpuStyle opponent, int seed)
        {
            var fight = new RingFight();
            fight.Fighters[0].IsPlayer = true;
            var a = new RingPerson(player, 0, seed * 31 + 7);
            var b = new RingCpu(opponent, 1, seed * 17 + 3);
            float dt = RingRules.Frame;
            for (int i = 0; i < 60 * 60 * 6 && fight.Phase != FightPhase.Over; i++)
            {
                a.Think(fight, dt);
                b.Think(fight, dt);
                fight.Step(dt);
            }
            var p = fight.Fighters[0];
            var c = fight.Fighters[1];
            return new Result
            {
                Winner = fight.Winner, End = fight.End, Minutes = fight.Time / 60f,
                PlayerLanded = p.Landed, PlayerThrown = p.Thrown, CpuLanded = c.Landed, CpuThrown = c.Thrown,
            };
        }

        /// <summary>Wins of <paramref name="runs"/> for a simulated person against each opponent.</summary>
        public static int[] Wins(string player, int runs, out string report)
        {
            var wins = new int[RingRoster.Opponents.Length];
            var sb = new StringBuilder();
            sb.Append($"{player,-14}");
            for (int k = 0; k < RingRoster.Opponents.Length; k++)
            {
                float minutes = 0f;
                int kos = 0, landed = 0, thrown = 0, taken = 0, draws = 0;
                for (int s = 0; s < runs; s++)
                {
                    var r = Bout(RingRoster.Player(player), RingRoster.Opponents[k], s + 1);
                    if (r.Winner == 0) wins[k]++;
                    if (r.End == FightEnd.KnockOut) kos++;
                    if (r.End == FightEnd.Draw) draws++;
                    minutes += r.Minutes;
                    landed += r.PlayerLanded;
                    thrown += r.PlayerThrown;
                    taken += r.CpuLanded;
                }
                sb.Append($" | {RingRoster.Opponents[k].Name} {wins[k]}/{runs} ko {kos} draw {draws} {minutes / runs:0.0}min hit {landed / runs}/{thrown / runs} took {taken / runs}");
            }
            report = sb.ToString();
            return wins;
        }
    }

    /// <summary>The computer boxer (RingCpu) has the habits read in Wii's code and measured at five skills in Dolphin, and the
    /// ladder's balance against simulated people.</summary>
    public class RingCpuTests
    {
        /// <summary>Places on the ladder: the first, one that keeps its gloves before its face, two that change them, the champion.</summary>
        const int First = 0, Front = 1, Changes = 5, Quick = 6, Champion = 10;

        static RingFight Fight(CpuStyle style, out RingCpu cpu, int seed = 1, Vector3? guard = null)
        {
            var fight = new RingFight();
            fight.Fighters[0].IsPlayer = true;
            fight.Fighters[0].Input = FighterInput.Guard(guard ?? RingRules.HighGuard);
            fight.Settle();
            cpu = new RingCpu(style.Clone(), 1, seed);
            return fight;
        }

        static void Run(RingFight fight, RingCpu cpu, float seconds, System.Action each = null)
        {
            for (float t = 0f; t < seconds; t += RingRules.Frame)
            {
                fight.Fighters[0].Health = 1f;   // the bout goes on
                cpu.Think(fight, RingRules.Frame);
                fight.Step(RingRules.Frame);
                each?.Invoke();
            }
        }

        [Test]
        public void Skill_BlendsWiisRows()
        {
            var a = RingRoster.Opponents[First];
            var z = RingRoster.Opponents[Champion];
            Assert.AreEqual(0f, a.Power, 1e-4f, "Wii's first: the least strength");
            Assert.AreEqual(0.86f, z.Power, 1e-3f);
            for (int k = 1; k < RingRoster.Opponents.Length; k++)
            {
                Assert.Greater(RingRoster.Opponents[k].Power, RingRoster.Opponents[k - 1].Power);
                Assert.Less(RingRoster.Opponents[k].WindUp, RingRoster.Opponents[k - 1].WindUp);
            }
        }

        [Test]
        public void ItsFirstPunch_IsTold_TheWeakersLonger()
        {
            foreach (var (k, frames) in new[] { (0, 45f + RingCpu.CameraFrames), (Champion, 45f * 0.45f + RingCpu.CameraFrames) })
            {
                var fight = Fight(RingRoster.Opponents[k], out var cpu);
                var tells = new List<int>();
                int tell = 0;
                Run(fight, cpu, 40f, () =>
                {
                    var f = fight.Fighters[1];
                    if (f.Tell != 0) tell++;
                    foreach (var e in fight.Events)
                        if (e.Kind == FightEventKind.Thrown && e.Fighter == 1 && tell > 0) tells.Add(tell);
                    if (f.Tell == 0) tell = 0;
                });
                Assert.Greater(tells.Count, 4);
                Assert.AreEqual(frames, tells.Max(), 3.5f, "measured: 46 frames the weakest, 24 the strongest; and the camera's lag on top");
            }
        }

        [Test]
        public void ItThrowsAboutAsOftenAsWiis_WithItsStrength()
        {
            for (int k = 0; k <= Champion; k++)
            {
                int thrown = 0;
                float strongest = 0f;
                for (int seed = 1; seed <= 4; seed++)
                {
                    var fight = Fight(RingRoster.Opponents[k], out var cpu, seed);
                    Run(fight, cpu, 25f, () =>
                    {
                        foreach (var e in fight.Events)
                            if (e.Kind == FightEventKind.Thrown && e.Fighter == 1) { thrown++; strongest = Mathf.Max(strongest, e.Strength); }
                    });
                }
                float each = thrown / 4f;
                System.Console.WriteLine($"{RingRoster.Opponents[k].Name}: {each:0.0} punches in 25 s, strongest {strongest:0.00}");
                Assert.That(each, Is.InRange(4f, 24f), $"{RingRoster.Opponents[k].Name}: measured 6-20 in 25 s");
                Assert.LessOrEqual(strongest, Mathf.Max(0.1f, RingRoster.Opponents[k].Power * 1.1f) + 1e-3f);
            }
        }

        [Test]
        public void ItAttacksInSpells_WithQuietOnesBetween()
        {
            var style = RingRoster.Opponents[First];
            var fight = Fight(style, out var cpu);
            int quiet = 0, longest = 0, started = 0;
            string was = "";
            Run(fight, cpu, 30f, () =>
            {
                bool attacking = cpu.Mode == "approach" || cpu.Mode == "tell" || cpu.Mode == "punch";
                quiet = attacking ? 0 : quiet + 1;
                longest = Mathf.Max(longest, quiet);
                if (cpu.Mode == "tell" && was != "tell") started++;
                was = cpu.Mode;
            });
            Assert.That(longest, Is.InRange(50, 180), "Wii's mood: 100 frames on, 100 off");
            Assert.Greater(started, 5);
        }

        [Test]
        public void ItComesToYourLine_ToPunch()
        {
            foreach (float lean in new[] { 0.15f, -0.15f })
            {
                var fight = Fight(RingRoster.Opponents[Champion], out var cpu);
                var i = FighterInput.Guard(RingRules.HandsDown);
                i.Lean = lean;
                fight.Fighters[0].Input = i;
                var at = new List<float>();
                Run(fight, cpu, 25f, () =>
                {
                    foreach (var e in fight.Events)
                        if (e.Kind == FightEventKind.Thrown && e.Fighter == 1) at.Add(fight.Fighters[1].Lean);
                });
                Assert.Greater(at.Count, 3);
                float there = at.Average() / -lean;
                Assert.That(there, Is.InRange(0.4f, 1.1f), "toward the mirror of your lean, not quite there (measured: half way)");
            }
        }

        [Test]
        public void ItNeverReactsToAPunchOnItsWay()
        {
            // the same seed, with and without a punch of the person's coming: its input is the same until the punch ends
            var a = Fight(RingRoster.Opponents[Champion], out var cpuA);
            var b = Fight(RingRoster.Opponents[Champion], out var cpuB);
            Run(a, cpuA, 0.1f);
            Run(b, cpuB, 0.1f);
            Assert.IsTrue(b.Throw(0, 1, Jolt.Big, 0.6f));
            for (int i = 0; i < 12 && b.Fighters[0].Right.Coming; i++)
            {
                Run(a, cpuA, RingRules.Frame * 0.5f);
                Run(b, cpuB, RingRules.Frame * 0.5f);
                Assert.AreEqual(a.Fighters[1].Input.Lean, b.Fighters[1].Input.Lean, 1e-5f);
                Assert.AreEqual(a.Fighters[1].Input.RightHeld.y, b.Fighters[1].Input.RightHeld.y, 1e-5f);
            }
        }

        [Test]
        public void ItPunchesAtItsGuardsHeight_YourGlovesThereStopIt()
        {
            int Landed(Vector3 guard)
            {
                int n = 0;
                for (int seed = 1; seed <= 4; seed++)
                {
                    var fight = Fight(RingRoster.Opponents[Front], out var cpu, seed, guard);
                    Run(fight, cpu, 25f, () => n += fight.Events.Count(e => e.Kind == FightEventKind.Landed && e.Fighter == 1));
                }
                return n;
            }
            int face = Landed(RingRules.HighGuard), chest = Landed(RingRules.ChestGuard);
            Assert.Less(face, chest * 0.7f, $"gloves before his face, he punches at the face: {face} past gloves there, {chest} past gloves at the chest");
        }

        [Test]
        public void ItFollowsUp_OnlyAfterAPunchThatLanded()
        {
            int Follows(Vector3 guard, out int firsts)
            {
                int follows = 0, first = 0;
                for (int seed = 1; seed <= 4; seed++)
                {
                    var fight = Fight(RingRoster.Opponents[Quick], out var cpu, seed, guard);
                    Run(fight, cpu, 40f, () =>
                    {
                        foreach (var e in fight.Events)
                            if (e.Kind == FightEventKind.Thrown && e.Fighter == 1) { if (e.InCombo) follows++; else first++; }
                    });
                }
                firsts = first;
                return follows;
            }
            int open = Follows(RingRules.HandsDown, out _);
            int closed = Follows(RingRules.HighGuard, out _);
            Assert.Greater(open, 6, "nothing in the way: one-twos");
            Assert.Less(closed, open * 0.6f, "into a guard at its height hardly any");
        }

        /// <summary>A person's free right hand against this boxer, kept at a distance from its mood: Passive, or not.</summary>
        static RingFight Person(int opponent, bool passive, out RingCpu cpu, int seed = 1)
        {
            var style = RingRoster.Opponents[opponent].Clone();
            style.Passive = passive;
            var fight = Fight(style, out cpu, seed, RingRules.LowHold);
            fight.Fighters[0].Free = true;
            return fight;
        }

        [Test]
        public void HitAFewTimesInARow_ItClosesUp_AndThenItsItsTurn()
        {
            var fight = Person(Changes, false, out var cpu, 3);
            cpu.Style.Wild = 1f;
            cpu.Style.Starts = cpu.Style.StartsAside = cpu.Style.Answers = cpu.Style.WhenHit = 0f;  // nothing of its own accord
            var modes = new List<string>();
            int landed = 0, blocked = 0;
            fight.OnEvent += e =>
            {
                if (e.Fighter != 0) return;
                if (e.Kind == FightEventKind.Landed && modes.Count == 0) landed++;
                if (e.Kind == FightEventKind.Blocked && cpu.Mode == "closed up") blocked++;
            };
            float next = 0f;
            for (float t = 0f; t < 6f && !(modes.Contains("punch")); t += RingRules.Frame)
            {
                if (t >= next) { fight.Punch(0, 1, cpu.Shape == GuardShape.Low ? PunchKind.Straight : PunchKind.BodyJab, 0.4f); next = t + 0.4f; }
                fight.Fighters[1].Health = 1f;
                Run(fight, cpu, RingRules.Frame * 0.5f);
                if (cpu.Mode == "closed up" || modes.Count > 0) if (modes.Count == 0 || modes[^1] != cpu.Mode) modes.Add(cpu.Mode);
            }
            Assert.LessOrEqual(landed, 4, "a few land through the hole");
            Assert.Greater(blocked, 0, "closed up, nothing does");
            StringAssert.StartsWith("closed up,approach,tell,punch", string.Join(",", modes).Replace("closed up,tell", "closed up,approach,tell"));
        }

        [Test]
        public void ClosedUp_OnlyAnUppercutGetsThrough()
        {
            foreach (var (kind, expected) in new[] { (PunchKind.Straight, FightEventKind.Blocked), (PunchKind.Hook, FightEventKind.Blocked),
                         (PunchKind.BodyJab, FightEventKind.Blocked), (PunchKind.Uppercut, FightEventKind.Landed) })
            {
                var fight = Person(0, true, out _);
                var them = fight.Fighters[1];
                them.Input = FighterInput.Guard(RingRules.ShellHold);
                fight.Settle();
                them.Shell = true;
                Assert.IsTrue(fight.Punch(0, 1, kind, 0.7f));
                FightEvent? did = null;
                fight.OnEvent += e => { if (e.Fighter == 0 && e.Kind != FightEventKind.Thrown) did ??= e; };
                for (int i = 0; i < 30 && did == null; i++) fight.Step(RingRules.Frame);
                Assert.AreEqual(expected, did?.Kind, kind.ToString());
            }
        }

        [Test]
        public void ItsPunchBlocked_ItStandsOpen_ForAMoment()
        {
            var fight = Person(Front, false, out var cpu, 2);  // from before his face at yours
            fight.Fighters[0].Input = FighterInput.Guard(new Vector3(0.08f, 0.15f, 0.3f));
            int blocks = 0, open = 0;
            fight.OnEvent += e => { if (e.Kind == FightEventKind.Blocked && e.Fighter == 1) blocks++; };
            Run(fight, cpu, 30f, () => { if (cpu.Mode == "open") open++; });
            Assert.Greater(blocks, 3);
            Assert.Greater(open / (float)blocks, 25f, "half a second and more each time");
        }

        [Test]
        public void EachBoxersHole_AndTheLastOnesChange()
        {
            for (int k = 0; k <= Champion; k++)
            {
                var fight = Person(k, true, out var cpu);
                var seen = new HashSet<GuardShape>();
                Run(fight, cpu, 20f, () => seen.Add(cpu.Shape));
                CollectionAssert.AreEquivalent(RingRoster.Opponents[k].Homes.Distinct(), seen, RingRoster.Opponents[k].Name);
            }
        }

        /// <summary>The last boxer, only defending himself, and a person's right hand that punches every now and then, drawn out wide
        /// before it or not: the share that lands.</summary>
        static float Lands(System.Action<CpuStyle> style, bool drawnWide, System.Func<int, PunchShape> punch, int from = 0) =>
            new[] { 5, 6, 7, 8, 9, 10 }.Average(seed => Lands(style, drawnWide, punch, from, seed));

        /// <summary>One round of it.</summary>
        static float Lands(System.Action<CpuStyle> style, bool drawnWide, System.Func<int, PunchShape> punch, int from, int seed)
        {
            const int punches = 45;
            var s = RingRoster.Opponents[RingRoster.TheKing].Clone();
            s.Passive = true;
            s.CoversAfter = 999;
            s.Learns = 0f;
            s.Reads = 1f;
            style(s);
            var fight = new RingFight();
            fight.Fighters[0].IsPlayer = fight.Fighters[0].Free = true;
            var belly = FighterInput.Guard(new Vector3(0.2f, -0.2f, 0.2f));
            fight.Fighters[0].Input = belly;
            fight.Settle();
            var cpu = new RingCpu(s, 1, seed);
            int landed = 0;
            bool counts = false;
            fight.OnEvent += e => { if (counts && e.Fighter == 0 && e.Kind == FightEventKind.Landed) landed++; };
            for (int i = 0; i < punches; i++)
            {
                counts = i >= from;
                Run(fight, cpu, 0.6f);
                fight.Fighters[1].Health = fight.Fighters[1].MaxHealth;
                fight.Fighters[1].Stagger = 0f;
                if (drawnWide) fight.Fighters[0].Input.RightHeld = new Vector3(0.55f, 0.05f, 0.2f);
                Run(fight, cpu, 0.28f);
                fight.Fighters[0].Input.RightHeld = new Vector3(0f, 0.15f, 0.35f);
                fight.Punch(0, 1, punch(i), 0.6f);
                Run(fight, cpu, 0.35f);
                fight.Fighters[0].Input = belly;
            }
            return landed / (float)(punches - from);
        }

        static readonly PunchShape Swing = new PunchShape { Kind = PunchKind.Hook, Round = 0.8f }, Ahead = new PunchShape { Kind = PunchKind.Straight };

        [Test]
        public void TheKing_SeesASwingDrawnBack_AndIsFooledByAStraightAfterIt()
        {
            float seen = Lands(s => { }, true, _ => Swing), unseen = Lands(s => s.Reads = 0f, true, _ => Swing);
            float fooled = Lands(s => { }, true, _ => Ahead), plain = Lands(s => { }, false, _ => Ahead);
            System.Console.WriteLine($"a swing lands {unseen:0.00} unseen, {seen:0.00} seen coming; a straight {plain:0.00}, {fooled:0.00} after a hand drawn out as for a swing");
            Assert.Less(seen, unseen - 0.3f, "his gloves are there, or his head isn't");
            Assert.Greater(fooled, plain + 0.02f, "and then the middle is open");
        }

        [Test]
        public void TheKing_LearnsWhatYouThrowMost()
        {
            foreach (var same in new[] { Ahead, Swing, new PunchShape { Kind = PunchKind.BodyJab, Body = true } })
            {
                float learnt = Lands(s => { s.Learns = 1f; s.Reads = 0f; }, false, _ => same, 10), not = Lands(s => s.Reads = 0f, false, _ => same, 10);
                System.Console.WriteLine($"{same.Kind} again and again: lands {not:0.00}, {learnt:0.00} once he's used to it");
                Assert.Less(learnt, not - 0.25f, same.Kind.ToString());
            }
        }

        [Test]
        public void TheKing_PunchesWhereYourGlovesArent()
        {
            float AtTheBody(float gloves)
            {
                var fight = new RingFight();
                fight.Fighters[0].IsPlayer = fight.Fighters[0].Free = true;
                fight.Fighters[0].Input = FighterInput.Guard(new Vector3(0.09f, gloves, 0.3f));
                fight.Settle();
                var cpu = new RingCpu(RingRoster.Opponents[RingRoster.TheKing].Clone(), 1, 3);
                int thrown = 0, low = 0;
                fight.OnEvent += e => { if (e.Fighter == 1 && e.Kind == FightEventKind.Thrown) { thrown++; if (e.Body) low++; } };
                Run(fight, cpu, 40f);
                Assert.Greater(thrown, 25, "and often");
                return low / (float)thrown;
            }
            Assert.Greater(AtTheBody(0.16f), 0.75f, "gloves at the face: at the body");
            Assert.Less(AtTheBody(-0.17f), 0.25f, "gloves at the belly: at the face");
        }

        [Test]
        public void ThePeoplesFights_AgainstTheLadder()
        {
            const int runs = 24;   // (6 until 2026-12-21, the same shares: a masher's wins against the last two came out 0-3 whatever was changed)
            var log = new StringBuilder();
            int[] Wins(string who)
            {
                var w = RingSim.Wins(who, runs, out var report);
                log.AppendLine(report);
                return w;
            }
            var all = RingRoster.Players.ToDictionary(p => p, Wins);
            System.Console.WriteLine(log.ToString());
            Assert.AreEqual(runs, all["perfect"][0], "the best beat the first");
            Assert.GreaterOrEqual(all["perfect"][Champion], 12, "and mostly the champion");
            Assert.GreaterOrEqual(all["child"][0], runs - 1, "a child beats the first");
            Assert.LessOrEqual(all["child"][Champion], 4, "but not the champion");
            Assert.LessOrEqual(all["careful child"][Champion], 8, "nor does a careful one often");
            Assert.LessOrEqual(all["masher"][Champion], 4, "flailing doesn't beat the champion");
            Assert.Greater(all["good"].Sum(), all["masher"].Sum() + 24, "looking for the hole and defending beat flailing");
            Assert.GreaterOrEqual(all["perfect"][RingRoster.TheKing], 12, "the King can be beaten");
            Assert.LessOrEqual(all["good"][RingRoster.TheKing], 8, "but a good player mostly isn't enough");
            Assert.AreEqual(0, all["careful child"][RingRoster.TheKing] + all["child"][RingRoster.TheKing] + all["masher"][RingRoster.TheKing]);
            for (int k = 0; k < RingRoster.Opponents.Length; k++)
            {
                Assert.AreEqual(0, all["still"][k], "standing still never wins");
                Assert.AreEqual(0, all["turtle"][k], "nor only guarding");
            }
        }
    }
}
