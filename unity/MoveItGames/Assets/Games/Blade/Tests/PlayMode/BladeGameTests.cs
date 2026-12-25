using System.Collections;
using System.Collections.Generic;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>
    /// Dueli! in its scene: a whole match with the person's side playing itself (screenshots blade_*.png in unity/captures),
    /// and the scripted swordsman (fake_sender --script blade: guards upright, level and diagonal, slashes both ways, a chop,
    /// a diagonal cut) read through the camera pipeline into guards and cuts.
    /// </summary>
    public class BladeGameTests : BladeStageHand
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator Autoplay_AMatchFromTheStartToItsEnd()
        {
            BladeGame.Autoplay = true;
            Game.NewMatch(2);
            var events = new List<DuelEvent>();
            Game.Duel.OnEvent += events.Add;
            yield return new WaitForSeconds(0.5f);
            yield return Picture("play_start");
            var shots = new HashSet<string>();
            int hits = 0, blocks = 0, lost = 0;
            Time.timeScale = 3f;
            float deadline = Time.realtimeSinceStartup + 150f;
            while (Time.realtimeSinceStartup < deadline && Game.Duel.Phase != DuelPhase.Over)
            {
                var me = Game.Duel.Duellists[0];
                var cpu = Game.Duel.Duellists[1];
                string want = null;
                if (!shots.Contains("play_tell") && cpu.Stance == Stance.Windup && cpu.Clock > 0.2f) want = "play_tell";
                else if (!shots.Contains("play_guard") && me.Stance == Stance.Guard && cpu.Stance == Stance.Windup) want = "play_guard";
                else if (!shots.Contains("play_cut") && me.Stance == Stance.Cutting && me.Clock > 0.08f) want = "play_cut";
                else if (!shots.Contains("play_recoil") && (me.Stance == Stance.Recoil || cpu.Stance == Stance.Recoil)) want = "play_recoil";
                else if (!shots.Contains("play_lost") && (me.Stance == Stance.Disarmed || cpu.Stance == Stance.Disarmed) && (me.Clock > 0.4f || cpu.Clock > 0.4f)) want = "play_lost";
                if (want != null)
                {
                    shots.Add(want);
                    float scale = Time.timeScale;
                    Time.timeScale = 0f;
                    yield return Picture(want);
                    Time.timeScale = scale;
                }
                foreach (var e in events)
                {
                    if (e.Kind == DuelEventKind.Hit) hits++;
                    if (e.Kind == DuelEventKind.Blocked) blocks++;
                    if (e.Kind == DuelEventKind.Disarmed) lost++;
                }
                events.Clear();
                yield return null;
            }
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.3f);
            yield return Picture("play_over");
            Log($"match over: winner {Game.Duel.Winner} after {Game.Duel.Time:0.0} s, rounds {string.Join(",", Game.Duel.Results)}, hits {hits}, blocks {blocks}, swords lost {lost}, shots {string.Join(" ", shots)}");
            Assert.AreEqual(DuelPhase.Over, Game.Duel.Phase, "the match came to its end");
            Assert.Greater(hits, 3);
            Assert.Greater(lost, 0);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheScriptedSwordsman_ThroughTheCamera_GuardsAndCuts()
        {
            Game.Progress.TaughtDuel = true;   // (straight to the duel)
            Game.NewMatch(0);
            StartFakePlayer("blade");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && (MotionSystem.Instance.ActiveBody == null || !MotionSystem.Instance.ActiveBody.IsTracking)) yield return null;
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted swordsman is seen");
            Game.NewMatch(0);
            var cuts = new List<DuelEvent>();
            Game.Duel.OnEvent += e => { if (e.Kind == DuelEventKind.Cut && e.Duellist == 0) cuts.Add(e); };
            bool upright = false, level = false, diagonal = false, shotGuard = false, shotCut = false;
            int camera0 = Game.CameraCuts;
            var legs = new List<Transform>();
            foreach (var skin in Game.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (var bone in skin.bones)
                    if (bone && bone.name.StartsWith("Thigh")) legs.Add(bone);
            Assert.GreaterOrEqual(legs.Count, 4, "both duellists' legs");
            float longest = 0f;
            float until = Time.realtimeSinceStartup + 50f;
            while (Time.realtimeSinceStartup < until)
            {
                if (Game.Duel.Phase == DuelPhase.Over) Game.NewMatch(0);
                Assert.AreEqual("camera", Game.InputSource);
                foreach (var leg in legs) if (leg) longest = Mathf.Max(longest, leg.localScale.y / leg.localScale.x);
                var r = Game.Reader;
                if (r.Guard)
                {
                    upright |= BladeRules.Crossing(r.GuardAngle, 90f) < 15f;
                    level |= BladeRules.Crossing(r.GuardAngle, 0f) < 15f;
                    diagonal |= BladeRules.Crossing(r.GuardAngle, 45f) < 15f;
                    if (!shotGuard && Game.Duel.Duellists[0].Stance == Stance.Guard) { shotGuard = true; yield return Picture("play_camera_guard"); }
                }
                if (!shotCut && Game.Duel.Duellists[0].Stance == Stance.Cutting) { shotCut = true; yield return Picture("play_camera_cut"); }
                yield return null;
            }
            int read = Game.CameraCuts - camera0;
            var ways = new List<string>();
            foreach (var c in cuts) ways.Add(Mathf.RoundToInt(Mathf.Atan2(c.Way.y, c.Way.x) * Mathf.Rad2Deg).ToString());
            Log($"camera: {read} cuts read, {cuts.Count} started (ways {string.Join(" ", ways)}); guards upright {upright} level {level} diagonal {diagonal}; jumps {Game.Reader.Jumps}");
            Assert.Less(longest, 1.12f, "no leg is drawn out in a lunge");
            Assert.IsTrue(upright && level && diagonal, "every guard read with its line");
            Assert.GreaterOrEqual(read, 8, "the cuts read (four in each ~17 s cycle)");
            Assert.LessOrEqual(read, 16, "and nothing else: the draw-backs, the arms coming down and the guards rising are no cuts");
        }
    }
}
