using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>The computer duellist on Wii's records, and whole matches between it and simulated people (BladePerson: a
    /// camera's lag, reactions, guards set across the tells, cuts along its guard or into its openings).</summary>
    public class BladeCpuTests
    {
        /// <summary>A whole match (or until <paramref name="maxSeconds"/>): the winner (-1 drawn) and its length.</summary>
        public static (int winner, float seconds, BladeDuel duel, BladeCpu cpu) Match(PersonStyle person, CpuStyle opponent, int seed, float maxSeconds = 400f)
        {
            var duel = new BladeDuel();
            var me = new BladePerson(person, 0, seed);
            var cpu = new BladeCpu(opponent.Clone(), 1, seed * 7 + 3);
            float dt = 1f / 30f;  // the game's frames: the people and the computer think once a frame, the duel steps at 60
            while (duel.Phase != DuelPhase.Over && duel.Time < maxSeconds)
            {
                me.Think(duel, dt);
                cpu.Think(duel, dt);
                duel.Step(dt);
            }
            return (duel.Winner, duel.Time, duel, cpu);
        }

        [Test]
        public void ItAttacks_WithItsTell_AtItsRate()
        {
            foreach (var style in new[] { BladeRoster.Opponents[0], BladeRoster.Opponents[5] })
            {
                var duel = new BladeDuel();
                var cpu = new BladeCpu(style.Clone(), 1, 5);
                var windups = new List<float>();
                float windupAt = -1f;
                int attacks = 0;
                duel.Duellists[0].Input = DuelInput.Guarding(90f);
                for (float t = 0f; t < 60f && duel.Phase != DuelPhase.Over; t += 1f / 30f)
                {
                    cpu.Think(duel, 1f / 30f);
                    duel.Step(1f / 30f);
                    foreach (var e in duel.Events)
                    {
                        if (e.Kind == DuelEventKind.Windup && e.Duellist == 1) { windupAt = e.Time; attacks++; }
                        if (e.Kind == DuelEventKind.Cut && e.Duellist == 1 && windupAt >= 0f) { windups.Add(e.Time - windupAt); windupAt = -1f; }
                    }
                }
                Assert.Greater(attacks, 3, style.Name);
                float mean = 0f;
                foreach (var w in windups) mean += w;
                mean /= Mathf.Max(1, windups.Count);
                Debug.Log($"{style.Name}: {attacks} attacks in a minute, tell {mean:0.00} s (style {style.Tell:0.00})");
                Assert.AreEqual(style.Tell, mean, 0.25f, style.Name);
            }
        }

        [Test]
        public void ItsGuard_TurnsAcrossTheOthersSword_AsWiisDid()
        {
            // Wii's computer guarding with defenseFollowShare: its guard turned square to the player's blade in 6-9 frames
            // (measured 2026-12-17). A cut along the line the other holds its sword in is then stopped.
            var style = BladeRoster.Opponents[5].Clone();
            style.GuardShare = 1f;
            style.GuardFollow = 1f;
            style.AttackRate = 0f;
            var duel = new BladeDuel();
            var cpu = new BladeCpu(style, 1, 3);
            var me = duel.Duellists[0];
            var them = duel.Duellists[1];
            void Hold(float line, float seconds)
            {
                me.Input = DuelInput.Holding(new Vector2(0.4f, 0f), line, 0.9f);
                for (float t = 0f; t < seconds; t += 1f / 30f)
                {
                    cpu.Think(duel, 1f / 30f);
                    duel.Step(1f / 30f);
                }
            }
            Hold(0f, BladeRules.ReadySeconds + 2f);       // the sword held level, out to the side
            Assert.AreEqual(Stance.Guard, them.Stance);
            float square = BladeRules.AsOtherSees(90f);   // square to a level line, in its own view
            Assert.Less(BladeRules.Crossing(them.GuardAngle, square), 12f, $"guard {them.GuardAngle:0}");
            Assert.IsTrue(BladeRules.Stops(them.GuardAngle, BladeRules.AsOtherSees(Vector2.left)), "a slash along the held line is stopped");
            Hold(90f, 0.05f);                             // the sword raised upright: it hasn't seen it yet
            Assert.Less(BladeRules.Crossing(them.GuardAngle, square), 12f, "it sees the sword its reaction late");
            Hold(90f, style.Reaction + 90f / BladeRules.GuardTurnRate + 0.1f);
            Assert.Less(BladeRules.Crossing(them.GuardAngle, 0f), 12f, $"turned square to the upright sword: {them.GuardAngle:0}");
            Assert.IsTrue(BladeRules.Stops(them.GuardAngle, Vector2.down), "now a chop is stopped");
        }

        [Test]
        public void TheWeakOnes_DontWatchTheSword()
        {
            var weak = BladeRoster.Opponents[0];
            Assert.AreEqual(0f, weak.GuardFollow);
            Assert.AreEqual(0f, weak.StaggerDefense);
            var strong = BladeRoster.Opponents[5];
            Assert.Greater(strong.GuardFollow, 0.4f);
            Assert.Greater(strong.StaggerDefense, 0.7f);
        }

        [Test]
        public void TheStrongOnes_StrikeBack_AfterBlocking()
        {
            var style = BladeRoster.Opponents[5].Clone();
            style.AttackRate = 0f;
            style.GuardShare = 1f;
            style.HoldSeconds = 100f;
            var duel = new BladeDuel();
            var cpu = new BladeCpu(style, 1, 3);
            for (float t = 0f; t < 4f; t += 1f / 30f) { cpu.Think(duel, 1f / 30f); duel.Step(1f / 30f); }
            Assert.AreEqual(Stance.Guard, duel.Duellists[1].Stance);
            // a cut across its guard
            float guard = duel.Duellists[1].GuardAngle;
            var across = BladeRules.AsOtherSees(new Vector2(Mathf.Cos((guard + 90f) * Mathf.Deg2Rad), Mathf.Sin((guard + 90f) * Mathf.Deg2Rad)));
            duel.StartCut(0, Cut.Of(across, 12f));
            bool blocked = false, hitBack = false;
            for (float t = 0f; t < 1.2f; t += 1f / 30f)
            {
                cpu.Think(duel, 1f / 30f);
                duel.Step(1f / 30f);
                foreach (var e in duel.Events)
                {
                    blocked |= e.Kind == DuelEventKind.Blocked && e.Duellist == 0;
                    hitBack |= e.Kind == DuelEventKind.Hit && e.Duellist == 1;
                }
            }
            Assert.IsTrue(blocked, "its guard stopped the cut across it");
            Assert.IsTrue(hitBack, "and it struck straight back into the recoil");
        }

        static readonly string[] People = { "perfect", "good", "careful child", "child", "masher", "turtle", "still" };

        [Test]
        public void ThePeoplesMatches_AgainstTheLadder()
        {
            const int Runs = 6;
            var table = new StringBuilder();
            table.Append("wins of ").Append(Runs).Append(" (minutes)\n").Append("".PadRight(14));
            foreach (var o in BladeRoster.Opponents) table.Append(o.Name.PadRight(12));
            table.Append('\n');
            var wins = new Dictionary<string, int[]>();
            foreach (var p in People)
            {
                wins[p] = new int[BladeRoster.Opponents.Length];
                table.Append(p.PadRight(14));
                for (int o = 0; o < BladeRoster.Opponents.Length; o++)
                {
                    float minutes = 0f;
                    for (int run = 0; run < Runs; run++)
                    {
                        var (winner, seconds, _, _) = Match(BladePerson.Styles[p], BladeRoster.Opponents[o], 100 + run * 13 + o);
                        if (winner == 0) wins[p][o]++;
                        minutes += seconds / 60f;
                    }
                    table.Append($"{wins[p][o]} ({minutes / Runs:0.0})".PadRight(12));
                }
                table.Append('\n');
            }
            Debug.Log(table.ToString());
            for (int o = 0; o < BladeRoster.Opponents.Length; o++)
            {
                Assert.AreEqual(0, wins["still"][o], "standing still never wins");
                Assert.AreEqual(0, wins["turtle"][o], "only guarding never wins");
            }
            Assert.GreaterOrEqual(wins["perfect"][BladeRoster.Opponents.Length - 1], 5, "a perfect player beats the last");
            Assert.GreaterOrEqual(wins["good"][0], 5, "a good player beats the first");
            Assert.GreaterOrEqual(wins["child"][0], 4, "a child beats the first");
            Assert.LessOrEqual(wins["masher"][BladeRoster.Opponents.Length - 1], 3, "nonstop swinging loses to the strong");
        }
    }
}
