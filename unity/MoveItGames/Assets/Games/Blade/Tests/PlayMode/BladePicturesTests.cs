using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>Every screen of Dueli!, to look at (unity/captures/blade).</summary>
    public class BladePicturesTests : BladeStageHand
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator Menu()
        {
            Game.Progress.Duel = 3;
            Game.Progress.Cut = 1;
            Game.Open(BladeModeKind.Menu);
            var menu = (BladeMenuMode)Game.Mode;
            menu.Set(0, 1);
            yield return Seconds(1.6f);
            yield return Picture("menu_duel");
            menu.Set(1, 2);
            yield return Seconds(1f);
            yield return Picture("menu_cut_two");
            menu.Set(0, 1);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Duel()
        {
            Game.Open(BladeModeKind.Duel, 1);
            yield return Seconds(1.2f);
            yield return Picture("duel_teach");
            BladeGame.Autoplay = true;
            Game.Open(BladeModeKind.Duel, 1);
            var mode = Game.Duelling;
            yield return Seconds(0.9f);
            yield return Picture("duel_intro");
            yield return Until(() => mode.PartNow == "Fight" && mode.Duel.Phase == DuelPhase.Ready, 5f);
            yield return Seconds(0.45f);
            yield return Picture("duel_ready");
            yield return Until(() => mode.Duel.Phase == DuelPhase.Fighting, 5f);
            yield return Seconds(0.25f);
            yield return Picture("duel_go");
            var me = mode.Duel.Duellists[0];
            var cpu = mode.Duel.Duellists[1];
            DuelEvent last = default;
            float at = 0f;
            mode.Duel.OnEvent += e => { last = e; at = Time.time; };
            Time.timeScale = 1f;
            Taken.Clear();
            float end = Time.realtimeSinceStartup + 75f;
            while (Time.realtimeSinceStartup < end && mode.PartNow != "Over")
            {
                float since = Time.time - at;
                string want = null;
                if (Need("duel_tell") && cpu.Stance == Stance.Windup && cpu.Clock > 0.25f) want = "duel_tell";
                else if (Need("duel_guard") && me.Stance == Stance.Guard && me.Clock > 0.2f) want = "duel_guard";
                else if (Need("duel_cut") && me.Stance == Stance.Cutting && me.Clock > 0.09f) want = "duel_cut";
                else if (Need("duel_hit") && last.Kind == DuelEventKind.Hit && last.Duellist == 0 && since > 0.03f && since < 0.12f) want = "duel_hit";
                else if (Need("duel_hurt") && last.Kind == DuelEventKind.Hit && last.Duellist == 1 && since > 0.03f && since < 0.12f) want = "duel_hurt";
                else if (Need("duel_block") && last.Kind == DuelEventKind.Blocked && since > 0.03f && since < 0.12f) want = "duel_block";
                else if (Need("duel_cornered") && me.Cornered && me.Stance != Stance.Disarmed) want = "duel_cornered";
                else if (Need("duel_corner_them") && cpu.Cornered && cpu.Stance != Stance.Disarmed) want = "duel_corner_them";
                else if (Need("duel_lost_a") && Lost(mode) > 0.25f) want = "duel_lost_a";
                else if (Need("duel_lost_b") && Lost(mode) > 0.60f) want = "duel_lost_b";
                else if (Need("duel_lost_c") && Lost(mode) > 1.05f) want = "duel_lost_c";
                else if (Need("duel_lost_d") && Lost(mode) > 2.2f) want = "duel_lost_d";
                else if (Need("duel_replay") && mode.PartNow == "Replay") { yield return Seconds(1.9f); want = "duel_replay"; }
                if (want != null) yield return Picture(want);
                yield return null;
            }
            if (mode.PartNow == "Over") { yield return Seconds(2.6f); yield return Picture("duel_over"); }
            Log("taken " + string.Join(" ", Taken));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheThirdRound_InTheEvening_ThenTwoPlayers()
        {
            Taken.Clear();
            BladeGame.Autoplay = true;
            Game.Open(BladeModeKind.Duel, 6);
            var mode = Game.Duelling;
            mode.ToTheThird();
            yield return Seconds(1.6f);
            yield return Picture("third_intro");
            yield return Until(() => mode.PartNow == "Fight" && mode.Duel.Phase == DuelPhase.Fighting, 8f);
            yield return Seconds(1.2f);
            yield return Picture("third_fight");

            Game.Open(BladeModeKind.Duel, 0, 2);
            mode = Game.Duelling;
            yield return Seconds(1f);
            yield return Picture("two_intro");
            yield return Until(() => mode.PartNow == "Fight" && mode.Duel.Phase == DuelPhase.Fighting, 6f);
            DuelEvent last = default;
            float at = -9f;
            mode.Duel.OnEvent += e => { last = e; at = Time.time; };
            yield return Seconds(0.9f);
            yield return Picture("two_fight");
            float end = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < end && Taken.Count < 8)
            {
                float since = Time.time - at;
                if (Need("two_hit") && last.Kind == DuelEventKind.Hit && since > 0.04f && since < 0.15f) yield return Picture("two_hit");
                if (Need("two_guard") && mode.Duel.Duellists[1].Stance == Stance.Guard && mode.Duel.Duellists[1].Clock > 0.2f) yield return Picture("two_guard");
                if (Need("two_corner") && (mode.Duel.Duellists[0].Cornered || mode.Duel.Duellists[1].Cornered)) yield return Picture("two_corner");
                yield return null;
            }
            Game.Open(BladeModeKind.Cut, 0, 2);
            yield return Seconds(4.2f);
            yield return Picture("two_cut");
        }

        /// <summary>Driven back to the tree, off the middle of the way: where the camera has least room.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator AtTheTree()
        {
            Game.HeldForTests = default(DuelInput);
            foreach (int people in new[] { 1, 2 })
            {
                Game.Open(BladeModeKind.Duel, 0, people);
                var mode = Game.Duelling;
                yield return Until(() => mode.PartNow == "Fight" && mode.Duel.Phase == DuelPhase.Fighting, 6f);
                int k = 0;
                foreach (var (back, x, over) in new[] { (3.3f, 0.80f, 0f), (3.9f, -0.6f, 0.5f), (4.55f, 0.15f, -0.7f) })
                {
                    float until = Time.time + 0.9f;
                    while (Time.time < until)
                    {
                        mode.Duel.Duellists[0].Position = new Vector2(x, -back);
                        mode.Duel.Duellists[1].Position = new Vector2(over, 1.5f - back);
                        yield return null;
                    }
                    yield return Picture($"tree_{people}_{k++}");
                }
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Cutting()
        {
            Taken.Clear();
            BladeGame.Autoplay = false;
            Game.Open(BladeModeKind.Cut, 1);
            yield return Seconds(1.8f);
            yield return Picture("cut_teach");
            BladeGame.Autoplay = true;
            Game.Open(BladeModeKind.Cut, 1);
            var mode = (BladeCutMode)Game.Mode;
            float at = 99f;
            SliceEvent last = default;
            mode.Slice.OnEvent += e => { last = e; at = Time.time; };
            float end = Time.realtimeSinceStartup + 50f;
            int points = 0;
            while (Time.realtimeSinceStartup < end && mode.PartNow != "Over")
            {
                float since = Time.time - at;
                string want = null;
                var s = mode.Slice;
                if (Need("cut_throw") && s.Phase == SlicePhase.Coming && s.Clock > 0.35f && mode.PartNow == "Play") want = "cut_throw";
                else if (Need("cut_arrow") && s.Phase == SlicePhase.Shown && s.Clock > 0.35f) want = "cut_arrow";
                else if (points < 4 && Need("cut_point" + points) && last.Kind == SliceEventKind.Point && since > 0.12f + 0.09f * points && since < 0.6f) { want = "cut_point" + points; points++; }
                else if (Need("cut_flag") && last.Kind == SliceEventKind.Point && since > 1.0f) want = "cut_flag";
                else if (Need("cut_wrong") && last.Kind == SliceEventKind.Wrong && since > 0.5f) want = "cut_wrong";
                if (want != null) yield return Picture(want);
                Time.timeScale = Taken.Count >= 8 ? 4f : 1f;
                yield return null;
            }
            Time.timeScale = 1f;
            if (mode.PartNow == "Over") { yield return Seconds(2.4f); yield return Picture("cut_over"); }
            Log("cutting: " + string.Join(" ", Taken) + $" points {mode.Slice.Points[0]}:{mode.Slice.Points[1]}");
        }

        /// <summary>The menu's two pictures, taken in the game's own places (then tools/blade/hud.py puts them on their cards).</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Cards()
        {
            Game.Open(BladeModeKind.Menu);
            yield return null;
            Game.enabled = false;   // (the menu's own two stand still, out of sight)
            foreach (var r in Game.GetComponentsInChildren<Renderer>()) if (r.name == "Body") r.enabled = false;
            var a = new BladeFigure(Game.Kit, BladeLooks.You, Game.transform);
            var b = new BladeFigure(Game.Kit, BladeLooks.Ladder[1], Game.transform);
            FolkPose Pose(Vector3 at, float yaw, Vector3 hand, Vector3 blade, Vector3 other, Vector3 torso) =>
                new FolkPose { At = at, Yaw = yaw, Tumble = Quaternion.identity, HandR = hand, HandL = other, Blade = blade.normalized, Edge = Vector3.up, Torso = torso, Stride = 0.24f, Crouch = 0.04f };
            Game.Stage.Light(0);
            Game.Stage.Step(0.01f);
            a.Set(Pose(new Vector3(-0.60f, 0f, 0.4f), 118f, new Vector3(-0.04f, 1.02f, 0.32f), new Vector3(-0.62f, 0.66f, 0.30f), new Vector3(-0.26f, 0.70f, 0.10f), new Vector3(4f, -10f, 0f)), 0f);
            b.Set(Pose(new Vector3(0.60f, 0f, 0.4f), -118f, new Vector3(0.24f, 1.02f, 0.26f), new Vector3(0.62f, 0.66f, 0.30f), new Vector3(-0.26f, 0.70f, 0.10f), new Vector3(4f, 10f, 0f)), 0f);
            a.Feel(FolkFace.Look);
            b.Feel(FolkFace.Look);
            new BladeShot(new Vector3(0f, 1.30f, -3.1f), new Vector3(0f, 0.86f, 0.4f), 32f).Use(Game.View);
            Game.Fx.Clear();
            yield return Seconds(1.5f);   // (the editor makes its shaders the first time they're seen)
            yield return Picture("card_duel");

            b.Visible = false;
            var block = Game.Kit.Put(Game.Kit.field, "Stump", Game.transform, Game.Kit.far);
            block.localPosition = new Vector3(0.48f, 0f, 0.5f);
            a.Plant();
            a.Set(Pose(new Vector3(-0.46f, 0f, 0.2f), 156f, new Vector3(0.30f, 1.06f, 0.14f), new Vector3(0.16f, 0.96f, 0.10f), new Vector3(-0.27f, 0.66f, 0.12f), new Vector3(-3f, 8f, 0f)), 0f);
            a.Feel(FolkFace.Glad);
            var thing = new BladeThingView(Game.Kit, Game.transform);
            thing.Show(BladeLooks.Things[0]);
            thing.Place(new Vector3(0.48f, 0.42f, 0.5f), Quaternion.Euler(0f, 24f, 0f));
            thing.Cut(new Vector3(-1f, -0.45f, 0f).normalized, new Vector3(0f, 1.3f, -3f), 0.2f);
            for (int i = 0; i < 9; i++) thing.Step(1f / 60f);
            new BladeShot(new Vector3(0f, 1.35f, -3.3f), new Vector3(0f, 0.92f, 0.4f), 37f).Use(Game.View);
            yield return null;
            yield return Picture("card_cut");
            a.Destroy(); b.Destroy(); thing.Destroy(); Object.Destroy(block.gameObject);
        }

        /// <summary>How long ago somebody lost their sword (-1: nobody).</summary>
        static float Lost(BladeDuelMode mode)
        {
            foreach (var d in mode.Duel.Duellists) if (d.Stance == Stance.Disarmed && mode.PartNow != "Replay") return d.Clock;
            return -1f;
        }

        static bool Need(string name) => !Taken.Contains(name);
    }
}
