using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>The cutting and two people, played by scripted bodies through the camera pipeline; and the screens the
    /// playing game itself hardly ever shows.</summary>
    public class BladeCameraTests : BladeStageHand
    {
        static readonly Vector2[] Asked = { Vector2.left, Vector2.down, Vector2.right, new Vector2(-1f, -1f).normalized };

        [UnityTest, Timeout(120000)]
        public IEnumerator Cutting_TheScriptedBody_CutsWhatIsAsked()
        {
            Taken.Clear();
            Game.Progress.TaughtCut = true;
            Game.Open(BladeModeKind.Cut, 0);
            var mode = (BladeCutMode)Game.Mode;
            StartFakePlayer("blade_cuts");
            // where the script is: after the last cut read, by its way (counting them lost the place for good with one cut more)
            int next = 0;
            int cuts = 0, right = 0, wrong = 0, early = 0, asked = 0;
            float judged = 0f;   // (the next way is asked for once the cut just read has been judged)
            float end = Time.realtimeSinceStartup + 36f;
            mode.Slice.OnEvent += e =>
            {
                if (e.Kind == SliceEventKind.Arrow && Time.time >= judged) mode.Slice.Ask(Asked[next]);
                if (e.Kind == SliceEventKind.Point && e.Side == 0) right++;
                if (e.Kind == SliceEventKind.Wrong && e.Side == 0) wrong++;
                if (e.Kind == SliceEventKind.Early && e.Side == 0) early++;
            };
            int before = Game.CameraCuts;
            while (Time.realtimeSinceStartup < end)
            {
                foreach (var c in Game.Players[0].Cuts)
                {
                    int k = next;
                    if (Vector2.Angle(c.Cut.Way, Asked[next]) > 35f)
                        for (int i = 0; i < Asked.Length; i++) if (Vector2.Angle(c.Cut.Way, Asked[i]) < Vector2.Angle(c.Cut.Way, Asked[k])) k = i;
                    next = (k + 1) % Asked.Length;
                }
                int n = Game.CameraCuts - before;
                if (n != cuts) { cuts = n; judged = Time.time + 0.6f; }
                if (asked != cuts && Time.time >= judged) { asked = cuts; if (mode.Slice.Phase == SlicePhase.Shown) mode.Slice.Ask(Asked[next]); }
                if (Need("cut_caution") && early > 0 && mode.Slice.Caution[0] is < 1.3f and > 0.3f) yield return Picture("cut_caution");
                // the script can't see the arrow: one cut too early must not shut it out of the next (once the wait's picture is taken)
                if (!Need("cut_caution")) mode.Slice.Caution[0] = 0f;
                yield return null;
            }
            Log($"cutting by camera: {cuts} cuts read, {right} points, {wrong} another way, {early} before the arrow; {mode.Slice.Points[0]}:{mode.Slice.Points[1]}");
            StopFakePlayer();
            yield return Seconds(1.6f);
            Assert.IsTrue(Game.Waiting, "nobody there: it waits");
            yield return Picture("stepin");
            Assert.GreaterOrEqual(cuts, 9);
            Assert.LessOrEqual(cuts, 15, "nothing but the script's cuts");
            // (six things decided in this time; how many of them the computer is quicker at is its own luck: one or two)
            Assert.GreaterOrEqual(right + mode.Slice.Points[1], 6, "nearly every cut in time has its point");
            Assert.GreaterOrEqual(right, 4);
            Assert.LessOrEqual(wrong, 1, "a cut the arrow's way is never taken for another");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TwoPeople_EachTheirOwnSword()
        {
            Game.Open(BladeModeKind.Duel, 0, 2);
            var duel = Game.Duelling.Duel;
            StartFakePlayer("blade_duo", "--alternate");
            var cuts = new int[2];
            var guards = new float[2];
            int blocked = 0;
            duel.OnEvent += e => { if (e.Kind == DuelEventKind.Cut) cuts[e.Duellist]++; if (e.Kind == DuelEventKind.Blocked) blocked++; };
            float end = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < end)
            {
                for (int i = 0; i < 2; i++) if (duel.Duellists[i].Stance == Stance.Guard) guards[i] += Time.deltaTime;
                if (Need("two_camera") && blocked > 0) yield return Picture("two_camera");
                yield return null;
            }
            Log($"two people by camera: sources {Game.Players[0].Source} {Game.Players[1].Source}, cuts {cuts[0]} {cuts[1]}, guarding {guards[0]:0.0} s {guards[1]:0.0} s, blocked {blocked}, results {string.Join(",", duel.Results)}");
            Assert.AreEqual("camera", Game.Players[0].Source);
            Assert.AreEqual("camera", Game.Players[1].Source);
            Assert.GreaterOrEqual(cuts[0], 3);
            Assert.GreaterOrEqual(cuts[1], 3);
            Assert.Greater(guards[0], 1f);
            Assert.Greater(guards[1], 1f);
        }

        static bool Need(string shot) => !Taken.Contains(shot);

        /// <summary>Every thing that gets cut, whole and just cut; a lost duel; the last seconds; the water behind you.</summary>
        [UnityTest, Timeout(150000)]
        public IEnumerator Screens_ThingsCut_ALostDuel_TheEdge_TheLastSeconds()
        {
            Taken.Clear();
            BladeGame.Autoplay = true;
            Game.Open(BladeModeKind.Cut, 0);
            yield return null;
            Game.enabled = false;
            var root = new GameObject("things").transform;
            var views = new List<BladeThingView>();
            for (int i = 0; i < BladeLooks.Things.Length; i++)
            {
                var v = new BladeThingView(Game.Kit, root);
                v.Show(BladeLooks.Things[i]);
                v.Place(new Vector3((i % 5 - 2) * 0.85f, i < 5 ? 1.55f : 0.45f, 1.0f), Quaternion.identity);
                views.Add(v);
            }
            Game.View.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, -3.2f), Quaternion.Euler(3f, 0f, 0f));
            yield return Picture("things_whole");
            var ways = new[] { Vector3.right, Vector3.down, new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), Vector3.left };
            for (int i = 0; i < views.Count; i++) views[i].Cut(ways[(i + i / 5) % 5].normalized, new Vector3(0f, 1.6f, -3.2f), i < 5 ? 1.2f : 0f);
            for (int f = 0; f < 9; f++) foreach (var v in views) v.Step(1f / 60f);
            yield return Picture("things_cut");
            foreach (var v in views) v.Destroy();
            Object.Destroy(root.gameObject);

            Game.enabled = true;
            BladeGame.Autoplay = false;
            Game.HeldForTests = default(DuelInput);
            Game.Open(BladeModeKind.Duel, 6);
            var mode = Game.Duelling;
            yield return Until(() => mode.PartNow == "Fight" && mode.Duel.Phase == DuelPhase.Fighting, 8f);
            yield return Seconds(1f);
            mode.Duel.Duellists[0].Position = new Vector2(0f, -(BladeRules.BackAt - 0.1f));
            mode.Duel.Duellists[1].Position = new Vector2(0f, -(BladeRules.BackAt - 0.1f - BladeRules.HoverGap));
            yield return Seconds(0.5f);
            yield return Picture("cornered");
            Time.timeScale = 3f;
            yield return Until(() => mode.PartNow == "Over", 40f);
            Time.timeScale = 1f;
            yield return Seconds(2.6f);
            yield return Picture("duel_lost");

            Game.Open(BladeModeKind.Duel, 0);
            mode = Game.Duelling;
            yield return Until(() => mode.PartNow == "Fight" && mode.Duel.Phase == DuelPhase.Fighting, 8f);
            mode.Duel.SkipTo(6.5f);
            yield return Seconds(2f);
            yield return Picture("seconds");
            yield return Until(() => mode.Duel.Phase == DuelPhase.RoundOver || mode.Duel.LastHit, 12f);
            yield return Seconds(0.8f);
            yield return Picture("timeup");
        }
    }
}
