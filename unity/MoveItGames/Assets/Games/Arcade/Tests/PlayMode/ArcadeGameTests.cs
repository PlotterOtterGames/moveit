using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>
    /// Lunapark! end to end (2026-11-09; the 3D fair since 2026-11-22): motion-service-py/fake_sender.py (a scripted player)
    /// -> UDP -> the Arcade scene. The hall (the midway, a stall chosen, the prize counter); each booth played by its script
    /// for a while: strikes along the row bonk moles, swipes slice fruit, a held Y passes Y walls, steps catch sweets,
    /// flapping flies the bird, set shots score baskets; two players each get their own moles; a party runs through its
    /// five rounds. Screenshots: unity/captures/arcade_*.png.
    /// </summary>
    public class ArcadeGameTests
    {
        const int MotionPort = 5024, VideoPort = 5026, ControlPort = 5027;

        Process _sender;
        ArcadeGame _game;
        readonly List<ArcadeEvent> _events = new List<ArcadeEvent>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PlayerPrefs.DeleteKey("arcade.progress");
            PlayerPrefs.SetInt("arcade.players", 0);
            PlayerPrefs.SetInt("arcade.party", 0);
            CameraFeed.VideoPort = VideoPort;
            CameraFeed.ControlPort = ControlPort;
            SceneManager.LoadScene("Arcade");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<ArcadeGame>();
            Assert.IsNotNull(_game, "Arcade scene has no ArcadeGame");
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
            _events.Clear();
            _game.Events += e => _events.Add(e);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            if (_game != null) Object.Destroy(_game.gameObject);
            yield return null;
            CameraFeed.VideoPort = 5006;
            CameraFeed.ControlPort = 5007;
            PlayerPrefs.DeleteKey("arcade.progress");
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Hall_TheBooths_ThePrizeShelf_TheRows()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(ArcadeGame.Phase.Hall, _game.Current);
            Assert.IsNotNull(_game.World.Mesh("Booth_Godit"), "the fair's kit loaded");
            Assert.IsNotNull(_game.World.Mesh("Godit_Mole"), "the items' kit loaded");
            yield return Screenshot("arcade_hall.png");
            // a few tickets, a best, another stall chosen: the camera glides along the midway
            _game.Progress.Tickets = 75;
            _game.Progress.Best[0] = 2100;
            _game.Progress.Best[3] = 500;
            _game.Select(2);
            yield return new WaitForSecondsRealtime(1.4f);
            yield return Screenshot("arcade_hall_muri.png");
            _game.TwoPlayers = true;
            _game.PartyMode = true;
            _game.Select(4);
            yield return new WaitForSecondsRealtime(1.4f);
            yield return Screenshot("arcade_hall_party.png");
            // the prize counter: the toys won on its shelves
            _game.World.ShowPrizes(_game.Progress);
            _game.Select(6);
            yield return new WaitForSecondsRealtime(1.4f);
            yield return Screenshot("arcade_prizes.png");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator Whack_StrikesAlongTheRow_BonkTheMoles()
        {
            yield return PlayBooth(Machine.Whack, "arcade_whack", 30f, new[]
            {
                ("arcade_howto.png", 2f, ArcadeGame.Phase.HowTo), ("arcade_countdown.png", 1.5f, ArcadeGame.Phase.Countdown),
                ("arcade_whack.png", 14f, ArcadeGame.Phase.Playing), ("arcade_whack_late.png", 30f, ArcadeGame.Phase.Playing),
            });
            int hits = _events.Count(e => e.Kind is EventKind.Hit or EventKind.Gold);
            Log($"Godit!: {hits} moles bonked, {_events.Count(e => e.Kind == EventKind.Bad)} hedgehogs, {_events.Count(e => e.Kind == EventKind.Escape)} escaped");
            Assert.GreaterOrEqual(hits, 5, "the strikes along the row bonked moles");
            Assert.Greater(_events.Count(e => e.Kind == EventKind.Thunk), 3, "and some hit the empty table");
            yield return Screenshot("arcade_results.png", 2.5f);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator Whack_TheMalletsAreInTheMittens_SeenFromTheSide()
        {
            _game.SkipHowTo = true;
            _game.StartRound(Machine.Whack);
            yield return WaitFor(() => _game.Current == ArcadeGame.Phase.Playing, 8f, "Godit! playing");
            var booth = (WhackBooth)_game.View;
            var avatar = _game.World.GetComponentsInChildren<Chibi>(true).First(c => c.gameObject.activeInHierarchy);
            float worst = 0f;
            int frames = 0;
            var cam = _game.Cam;
            var keys = new[] { 0, 4, 2, 1, 3 };
            for (float t = 0f; t < 6f; t += Time.unscaledDeltaTime)
            {
                // the keys strike the holes in turn (the stand-in's hands go up over a hole and down)
                if (frames % 25 == 0) _game.PressStrike(keys[(frames / 25) % keys.Length]);
                yield return null;
                frames++;
                for (int hand = 0; hand < 2; hand++)
                {
                    float off = Vector3.Distance(booth.GripOf(0, hand), avatar.HandCenter(hand));
                    float other = Vector3.Distance(booth.GripOf(0, hand), avatar.HandCenter(1 - hand));
                    worst = Mathf.Max(worst, Mathf.Min(off, other));
                }
                if (frames == 60 || frames == 110)
                {
                    // from the side and from above the cabinet (the game's own camera puts itself back next frame)
                    var c = ArcadeWorld.BoothCentre(0);
                    cam.transform.position = frames == 60 ? c + new Vector3(2.4f, 1.5f, -0.2f) : c + new Vector3(0.9f, 2.6f, -1.6f);
                    cam.transform.LookAt(c + new Vector3(0f, 1.0f, 0f));
                    yield return Screenshot(frames == 60 ? "arcade_whack_side.png" : "arcade_whack_above.png");
                }
            }
            Log($"Godit!'s mallets: the grip at most {worst * 100f:0.0} cm from a mitten over {frames} frames");
            Assert.Less(worst, 0.04f, "every mallet's grip is in a mitten");
            yield return Screenshot("arcade_whack_strikes.png");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator Slice_SwipesSliceTheFruit()
        {
            yield return PlayBooth(Machine.Slice, "arcade_slice", 30f, new[] { ("arcade_slice.png", 16f, ArcadeGame.Phase.Playing) });
            int sliced = _events.Count(e => e.Kind == EventKind.Slice);
            Log($"Fruta!: {sliced} sliced, {_events.Count(e => e.Kind == EventKind.Boom)} bombs, {_events.Count(e => e.Kind == EventKind.Combo)} combos");
            Assert.GreaterOrEqual(sliced, 5, "the swipes sliced fruit");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator Wall_AHeldY_PassesTheYWalls()
        {
            var y = Array.Find(WallRules.Poses, p => p.Id == "y");
            yield return PlayBooth(Machine.Wall, "arcade_wall", 30f, new[]
            {
                ("arcade_wall_far.png", 9.6f, ArcadeGame.Phase.Playing), ("arcade_wall_near.png", 12.2f, ArcadeGame.Phase.Playing),
            }, rules => ((WallRules)rules).Choose = () => y);
            var board = ((WallRules)_game.Rules).Boards[0];
            Log($"Muri!: {board.Passed} passed ({board.Perfects} perfect), {board.Failed} failed");
            Assert.GreaterOrEqual(board.Passed, 4, "the held Y passed the Y walls");
            Assert.AreEqual(0, board.Failed, "and none failed");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator Catch_StepsCatchTheSweets()
        {
            // (the scripted steps don't aim: with a new sky of sweets every round it caught 3 to 9 in 30 s)
            _game.Seed = 11;
            yield return PlayBooth(Machine.Catch, "arcade_catch", 30f, new[] { ("arcade_catch.png", 16f, ArcadeGame.Phase.Playing) });
            int caught = _events.Count(e => e.Kind == EventKind.Catch);
            Log($"Kap!: {caught} caught, {_events.Count(e => e.Kind == EventKind.Drop)} dropped, {_events.Count(e => e.Kind == EventKind.Boom)} bombs");
            Assert.GreaterOrEqual(caught, 2, "stepping side to side caught sweets");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator Flap_FlappingFliesTheBird()
        {
            float highest = 0f;
            yield return PlayBooth(Machine.Flap, "arcade_flap", 30f, new[] { ("arcade_flap.png", 16f, ArcadeGame.Phase.Playing), ("arcade_flap_late.png", 24f, ArcadeGame.Phase.Playing) }, each: rules =>
            {
                highest = Mathf.Max(highest, ((FlapRules)rules).Birds[0].Y);
            });
            var bird = ((FlapRules)_game.Rules).Birds[0];
            Log($"Zogu!: {bird.Flaps} flaps, {bird.Stars} stars, {bird.Balloons} balloons, {bird.Rings} rings, {bird.Bumps} bumps; highest {highest:0.00}");
            Assert.GreaterOrEqual(bird.Flaps, 20, "the flapping arms flapped");
            Assert.Greater(highest, 0.5f, "and the bird flew up");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator Hoops_SetShots_ScoreBaskets()
        {
            yield return PlayBooth(Machine.Hoops, "arcade_hoops", 30f, new[]
            {
                ("arcade_hoops.png", 9f, ArcadeGame.Phase.Playing), ("arcade_hoops_flight.png", 13.3f, ArcadeGame.Phase.Playing),
                ("arcade_hoops_moving.png", 27f, ArcadeGame.Phase.Playing),
            });
            int shots = _events.Count(e => e.Kind == EventKind.Shot), baskets = _events.Count(e => e.Kind == EventKind.Basket);
            Log($"Koshi!: {shots} shots, {baskets} baskets, {_events.Count(e => e.Kind == EventKind.Fire)} fires");
            Assert.GreaterOrEqual(shots, 8, "the set shots shot");
            Assert.GreaterOrEqual(baskets, 5, "and the straight ones went in while the hoop stood still");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator TwoPlayers_EachBonksTheirOwnMoles()
        {
            Start("arcade_duo", alternate: true);
            yield return WaitFor(() => _game.Slots[0].Calibrated && _game.Slots[1].Calibrated, 15f, "both players calibrated");
            _game.SkipHowTo = true;
            _game.StartRound(Machine.Whack, 2);
            yield return WaitFor(() => _game.Current == ArcadeGame.Phase.Playing, 6f, "the round started");
            yield return new WaitForSecondsRealtime(14f);
            yield return Screenshot("arcade_two.png");
            yield return new WaitForSecondsRealtime(8f);
            var scores = _game.Rules.Score;
            Log($"two players: {scores[0]} / {scores[1]} points");
            Assert.AreEqual(2, _game.Rules.Players);
            Assert.Greater(scores[0], 0, "player 1 bonked moles");  // (each striking along their own row)
            Assert.Greater(scores[1], 0, "player 2 bonked moles");
            _game.FinishRound();
            yield return Screenshot("arcade_two_results.png", 2f);
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator TwoPlayers_Muri_EachTheirOwnHole_Zogu_TwoBirds()
        {
            Start("arcade_duo", alternate: true);
            yield return WaitFor(() => _game.Slots[0].Calibrated && _game.Slots[1].Calibrated, 15f, "both players calibrated");
            _game.SkipHowTo = true;
            _game.StartRound(Machine.Wall, 2);
            yield return WaitFor(() => _game.Current == ArcadeGame.Phase.Playing, 6f, "Muri! started");
            var wall = (WallRules)_game.Rules;
            yield return WaitFor(() => wall.Coming != null && wall.Coming.Approach(wall.Time) > 0.55f, 12f, "a wall on its way");
            Assert.AreNotEqual(wall.Coming.Poses[0], wall.Coming.Poses[1], "each player has their own shape");
            yield return Screenshot("arcade_two_wall.png");
            yield return WaitFor(() => wall.Coming != null && wall.Coming.Approach(wall.Time) > 0.97f, 8f, "the wall at the chibis");
            yield return Screenshot("arcade_two_wall_near.png");
            _game.FinishRound();
            _game.StartRound(Machine.Flap, 2);
            yield return WaitFor(() => _game.Current == ArcadeGame.Phase.Playing, 6f, "Zogu! started");
            var flap = (FlapRules)_game.Rules;
            yield return WaitFor(() => flap.Things.Exists(t => t.Obstacle && t.X - flap.Distance < 1.2f), 20f, "an obstacle in sight");
            yield return Screenshot("arcade_two_flap.png");
            _game.FinishRound();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Party_FiveRounds_ThenTheTotal()
        {
            _game.PartyMode = true;
            _game.SkipHowTo = true;
            _game.Continue();
            Assert.IsNotNull(_game.Party);
            var played = new List<Machine>();
            for (int round = 0; round < ArcadeParty.Rounds; round++)
            {
                yield return WaitFor(() => _game.Current == ArcadeGame.Phase.Playing, 8f, $"round {round + 1} playing");
                played.Add(_game.Playing);
                yield return new WaitForSecondsRealtime(1.5f);
                if (round == 2) yield return Screenshot($"arcade_party_{_game.Playing.ToString().ToLowerInvariant()}.png");
                _game.FinishRound();
                Assert.AreEqual(ArcadeGame.Phase.RoundEnd, _game.Current);
                yield return new WaitForSecondsRealtime(0.5f);
                _game.Continue();
            }
            Assert.AreEqual(ArcadeGame.Phase.PartyEnd, _game.Current);
            Assert.AreEqual(5, played.Distinct().Count(), "five different booths");
            yield return Screenshot("arcade_party_end.png", 2.5f);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>The script plays booth <paramref name="m"/>: started once the player is calibrated, played
        /// <paramref name="seconds"/>; screenshots at given times (since the round started) in given phases.</summary>
        IEnumerator PlayBooth(Machine m, string script, float seconds, (string file, float at, ArcadeGame.Phase phase)[] shots,
                              Action<MachineRules> setup = null, Action<MachineRules> each = null)
        {
            Start(script);
            yield return WaitFor(() => MotionSystem.Instance.ActiveBody != null && MotionSystem.Instance.ActiveBody.IsTracking, 10f, "the player");
            yield return new WaitForSecondsRealtime(2.2f);
            _game.StartRound(m);
            setup?.Invoke(_game.Rules);
            var pending = new List<(string file, float at, ArcadeGame.Phase phase)>(shots);
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds + 10f)
            {
                float t = Time.realtimeSinceStartup - start;
                for (int i = pending.Count - 1; i >= 0; i--)
                    if (t >= pending[i].at && _game.Current == pending[i].phase)
                    {
                        var file = pending[i].file;
                        pending.RemoveAt(i);
                        yield return Screenshot(file);
                    }
                if (_game.Current == ArcadeGame.Phase.Playing) each?.Invoke(_game.Rules);
                if (_game.Current == ArcadeGame.Phase.Playing && _game.Rules.Time >= seconds) break;
                yield return null;
            }
            Assert.AreEqual(ArcadeGame.Phase.Playing, _game.Current, $"{m} was playing");
            _game.FinishRound();
            Assert.AreEqual(ArcadeGame.Phase.RoundEnd, _game.Current);
        }

        void Start(string script, bool alternate = false)
        {
            string serviceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(serviceDir, ".venv/Scripts/python.exe");
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python,
                $"fake_sender.py --script {script} --port {MotionPort} --video-control-port {ControlPort}{(alternate ? " --alternate" : "")} --once")
            {
                WorkingDirectory = serviceDir, UseShellExecute = false, CreateNoWindow = true,
            });
        }

        static IEnumerator WaitFor(Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), $"timed out waiting for {what}");
        }

        static void Log(string text) => UnityEngine.Debug.Log("[Test] " + text);

        static IEnumerator Screenshot(string name, float after = 0f)
        {
            if (after > 0f) yield return new WaitForSecondsRealtime(after);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
            yield return null;
            yield return null;
        }
    }
}
