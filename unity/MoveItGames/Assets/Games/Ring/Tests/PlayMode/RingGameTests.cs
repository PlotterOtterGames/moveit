using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>
    /// Boks! in its scene: a whole bout with the person's side playing itself (screenshots ring_*.png in unity/captures),
    /// and the scripted boxer (fake_sender --script box: jabs, a held guard, steps aside, an uppercut, a body punch, a duck,
    /// a hook, a flurry) read through the camera pipeline into gloves, leans, the duck and punches.
    /// </summary>
    public class RingGameTests
    {
        const int MotionPort = 5041;

        Process _sender;
        RingGame _game;
        float _volume;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            _volume = AudioListener.volume;
            AudioListener.volume = 0f;  // tests make no noise
            RingGame.Autoplay = false;
            RingGame.StartOpponent = 0;
            RingGame.Intro = false;
            RingGame.Saving = false;
            SceneManager.LoadScene("Ring");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<RingGame>();
            Assert.IsNotNull(_game, "Ring scene has no RingGame");
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            AudioListener.volume = _volume;
            RingGame.Autoplay = false;
            RingGame.StartOpponent = -1;
            RingGame.Intro = true;
            RingGame.Saving = true;
            if (_game != null) _game.HeldForTests = null;
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Autoplay_ABoutFromTheBellToItsEnd()
        {
            RingGame.Autoplay = true;
            const int opponent = 3;
            _game.NewFight(opponent);
            var events = new List<FightEvent>();
            _game.Fight.OnEvent += events.Add;
            yield return new WaitForSeconds(0.5f);
            yield return Screenshot("ring_start.png");
            bool hitShot = false, downShot = false, blockShot = false;
            Time.timeScale = 3f;
            float deadline = Time.realtimeSinceStartup + 150f;
            while (Time.realtimeSinceStartup < deadline && _game.Fight.Phase != FightPhase.Over)
            {
                var batch = events.ToArray();
                events.Clear();
                foreach (var e in batch)
                {
                    if (!hitShot && e.Kind == FightEventKind.Landed && e.Fighter == 0) { hitShot = true; Time.timeScale = 1f; yield return Screenshot("ring_hit.png"); Time.timeScale = 3f; break; }
                    if (!blockShot && e.Kind == FightEventKind.Blocked) { blockShot = true; Time.timeScale = 1f; yield return Screenshot("ring_block.png"); Time.timeScale = 3f; break; }
                    if (!downShot && e.Kind == FightEventKind.Knockdown) { downShot = true; Time.timeScale = 1f; yield return new WaitForSeconds(0.6f); yield return Screenshot("ring_down.png"); Time.timeScale = 3f; break; }
                }
                yield return null;
            }
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.3f);
            yield return Screenshot("ring_end.png");
            var f = _game.Fight;
            Log($"autoplay against {RingRoster.Opponents[opponent].Name}: {f.End}, winner {f.Winner}, {f.Time:0} s; " +
                $"you {f.Fighters[0].Landed}/{f.Fighters[0].Thrown}, them {f.Fighters[1].Landed}/{f.Fighters[1].Thrown}");
            Assert.AreEqual(FightPhase.Over, f.Phase, "the bout ended");
            Assert.Greater(f.Fighters[0].Thrown, 3);
            Assert.Greater(f.Fighters[1].Thrown, 3);
            Assert.Greater(f.Fighters[0].Landed, 0);
            Assert.IsTrue(hitShot);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheScriptedBoxer_ThroughTheCamera_GlovesLeansAndPunches()
        {
            var thrown = new List<FightEvent>();
            _game.NewFight(0);
            StartFakePlayer("box");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && (MotionSystem.Instance.ActiveBody == null || !MotionSystem.Instance.ActiveBody.IsTracking)) yield return null;
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted boxer is seen");
            _game.NewFight(0);
            _game.Fight.OnEvent += e => { if (e.Kind == FightEventKind.Thrown && e.Fighter == 0) thrown.Add(e); };
            var kindsBy = new Dictionary<PunchKind, int>();
            _game.Fight.OnEvent += e => { if (e.Kind == FightEventKind.Thrown && e.Fighter == 0) kindsBy[e.Punch] = kindsBy.TryGetValue(e.Punch, out var n) ? n + 1 : 1; };
            int landedOrBlocked = 0;
            _game.Fight.OnEvent += e =>
            {
                if (e.Fighter == 0 && (e.Kind == FightEventKind.Landed || e.Kind == FightEventKind.Blocked)) landedOrBlocked++;
            };
            var shapes = new HashSet<PunchKind>();
            bool leanLeft = false, leanRight = false, back = false, guard = false, low = false;
            bool shotLean = false, shotBack = false;
            float away = 0f;
            float until = Time.realtimeSinceStartup + 45f;
            yield return new WaitForSeconds(1f);
            yield return Screenshot("ring_camera.png");
            while (Time.realtimeSinceStartup < until)
            {
                var me = _game.Fight.Fighters[0];
                if (_game.Fight.Phase == FightPhase.Over) _game.NewFight(0);
                Assert.AreEqual("camera", _game.InputSource);
                leanLeft |= me.Lean < -0.12f;
                leanRight |= me.Lean > 0.12f;
                back |= me.Down > 0.12f;
                guard |= me.Input.LeftHeld.y > 0.08f && me.Input.RightHeld.y > 0.08f;
                low |= RingRules.IsLow(me.Input.LeftHeld) || RingRules.IsLow(me.Input.RightHeld);
                // the gloves are the hands: a glove that isn't punching stands where its hand is
                foreach (var g in new[] { me.Left, me.Right })
                    if (g.State == PunchState.Ready && g.KnockLeft <= 0f) away = Mathf.Max(away, Vector3.Distance(g.Position, me.RestOf(g.Side)));
                if (!shotLean && Mathf.Abs(me.Lean) > 0.15f) { shotLean = true; yield return Screenshot("ring_camera_lean.png"); }
                if (!shotBack && me.Down > 0.15f) { shotBack = true; yield return Screenshot("ring_camera_back.png"); }
                yield return null;
            }
            foreach (var e in thrown) shapes.Add(e.Punch);
            var counts = new List<string>();
            foreach (var kv in kindsBy) counts.Add($"{kv.Key} {kv.Value}");
            Log($"scripted boxer: {thrown.Count} punches thrown ({string.Join(", ", counts)}), {landedOrBlocked} landed or blocked, " +
                $"{_game.CameraPunches} read; lean left {leanLeft} right {leanRight}, back {back}, guard {guard}, a glove low {low}; a glove at rest at most {away:0.00} m from its hand");
            Assert.GreaterOrEqual(_game.CameraPunches, 8, "the scripted punches are read");
            Assert.GreaterOrEqual(shapes.Count, 2, "of more than one kind");
            Assert.IsTrue(shapes.Contains(PunchKind.Straight) || shapes.Contains(PunchKind.Jab),
                "the jabs from a raised guard read as straights and jabs");
            Assert.Greater(landedOrBlocked, 0);
            Assert.IsTrue(guard, "the held guard");
            Assert.IsTrue(leanLeft && leanRight, "steps to both sides");
            Assert.IsTrue(back, "the duck");

            // the bout over (the next hit is a knockout), it says so and stays; the boxer goes on punching: the next one starts
            var over = _game.Fight;
            float end = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < end && over.Phase != FightPhase.Over)
            {
                over.Fighters[1].Health = Mathf.Min(over.Fighters[1].Health, 0.01f);
                over.Fighters[1].Stagger = 1f;
                over.Fighters[1].Knockdowns = 4;
                if (over.Phase == FightPhase.Count) Time.timeScale = 4f;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(FightPhase.Over, over.Phase, "knocked out");
            yield return new WaitForSeconds(0.5f);
            yield return Screenshot("ring_over.png");
            end = Time.realtimeSinceStartup + 45f;
            while (Time.realtimeSinceStartup < end && _game.Fight == over) yield return null;
            Assert.AreNotSame(over, _game.Fight, "two punches: the next bout");
            Assert.AreEqual(1, _game.Opponent, "against the next one, after a win");
        }

        /// <summary>The free right hand punching at each height against gloves before the face, photographed as it meets
        /// something (ring_kind_*.png), and what each did.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TheFreeHand_HitsWhereItGoes_AgainstAFaceGuard()
        {
            FighterInput Right(float x, float y) =>
                FighterInput.Guard(new Vector3(-0.22f, -0.28f, 0.2f), new Vector3(x, y, 0.3f));
            var kinds = new (string name, FighterInput hand, PunchKind kind, string expected)[]
            {
                ("face", Right(0.05f, 0.2f), PunchKind.Straight, "Blocked"),
                ("hook", Right(-0.1f, 0.15f), PunchKind.Hook, "landed on the head"),
                ("body", Right(0.05f, -0.25f), PunchKind.BodyJab, "landed on the body"),
                ("uppercut", Right(0.05f, 0.1f), PunchKind.Uppercut, "landed on the head"),
            };
            var results = new List<string>();
            var wanted = new List<string>();
            foreach (var k in kinds)
            {
                _game.NewFight(1);  // Dritan: gloves before the face
                _game.Cpu.Style.Still = true;  // it stands behind its guard: each punch meets it alone
                _game.HeldForTests = Right(0.22f, -0.28f);
                yield return new WaitForSeconds(1.8f);  // the round's banner gone
                var events = new List<FightEvent>();
                _game.Fight.OnEvent += events.Add;
                _game.HeldForTests = k.hand;
                Assert.IsTrue(_game.Fight.Punch(0, 1, k.kind, 0.8f), k.name);
                Time.timeScale = 0.15f;  // photographed as it meets what it hits, slowed down
                string what = "nothing";
                float until = Time.realtimeSinceStartup + 4f;
                while (what == "nothing" && Time.realtimeSinceStartup < until)
                {
                    foreach (var e in events)
                        if (e.Fighter == 0 && (e.Kind == FightEventKind.Landed || e.Kind == FightEventKind.Blocked || e.Kind == FightEventKind.Missed))
                        {
                            what = e.Kind == FightEventKind.Landed ? $"landed on the {(e.Body ? "body" : "head")}" : e.Kind.ToString();
                            break;
                        }
                    yield return null;
                }
                yield return Screenshot($"ring_kind_{k.name}.png");
                Time.timeScale = 1f;
                yield return new WaitForSeconds(0.12f);
                yield return Screenshot($"ring_kind_{k.name}_after.png");
                results.Add($"{k.name}: {what}");
                wanted.Add($"{k.name}: {k.expected}");
            }
            _game.HeldForTests = null;
            Log("the free hand against a high guard: " + string.Join("; ", results));
            CollectionAssert.AreEqual(wanted, results);
        }

        /// <summary>How every hit feels, picture by picture (a sixtieth of a second each, unity/captures/ring_feel/): the burst,
        /// the head turning away, the block's pop, the lines and the solid boxer when the person is hit, the fall.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TheFeel_OfEveryHit_PictureByPicture()
        {
            var low = FighterInput.Guard(new Vector3(0.16f, -0.3f, 0.24f));
            var ready = FighterInput.Guard(new Vector3(0.2f, 0f, 0.26f));
            FighterInput Right(float x, float y) => FighterInput.Guard(new Vector3(-0.2f, 0f, 0.26f), new Vector3(x, y, 0.3f));
            // (the person's right hand moves as a real one: drawn back first, then through: a swing from far out, an uppercut from low)
            var wide = new Vector3(0.58f, 0.02f, 0.2f);
            var under = new Vector3(0.2f, -0.33f, 0.2f);
            Vector3 Back(string name) => name.StartsWith("hook_body") ? new Vector3(0.56f, -0.22f, 0.2f) : name.StartsWith("hook") || name == "down" ? wide :
                name.StartsWith("uppercut") ? under : ready.RightHeld;
            // name, who punches, the person's hands then, its punch, strength, the other's punch first (a counter), pictures
            var shots = new (string name, int by, FighterInput hand, PunchKind kind, float strength, bool counter, GuardShape guard, float health, int frames)[]
            {
                ("light", 0, Right(0f, 0.2f), PunchKind.Straight, 0.25f, false, GuardShape.Low, 1f, 36),
                ("straight", 0, Right(0f, 0.2f), PunchKind.Straight, 1f, false, GuardShape.Low, 1f, 36),
                ("hook", 0, Right(-0.28f, 0.17f), PunchKind.Hook, 1f, false, GuardShape.Front, 1f, 64),
                ("hook_body", 0, Right(-0.28f, -0.2f), PunchKind.Hook, 1f, false, GuardShape.Front, 1f, 64),
                ("uppercut", 0, Right(-0.05f, 0.3f), PunchKind.Uppercut, 1f, false, GuardShape.Front, 1f, 64),
                ("uppercut_body", 0, Right(0f, -0.05f), PunchKind.Uppercut, 1f, false, GuardShape.Front, 1f, 64),
                ("body", 0, Right(0.05f, -0.25f), PunchKind.BodyJab, 1f, false, GuardShape.Front, 1f, 36),
                ("block", 0, Right(0.05f, 0.2f), PunchKind.Straight, 1f, false, GuardShape.Front, 1f, 30),
                ("counter", 0, Right(0f, 0.2f), PunchKind.Straight, 1f, true, GuardShape.Low, 1f, 72),
                ("down", 0, Right(-0.1f, 0.15f), PunchKind.Hook, 1f, false, GuardShape.Front, 0.05f, 110),
                ("hit", 1, low, PunchKind.Straight, 1f, false, GuardShape.Front, 1f, 44),
                ("hit_hook", 1, low, PunchKind.Hook, 1f, false, GuardShape.Front, 1f, 70),
            };
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/ring_feel"));
            Directory.CreateDirectory(dir);
            foreach (var old in Directory.GetFiles(dir, "*.jpg")) File.Delete(old);
            var seen = new List<string>();
            foreach (var shot in shots)
            {
                _game.NewFight(shot.guard == GuardShape.Low ? 0 : 1);  // Arta holds low, Dritan before the face
                _game.Cpu.Style.Still = true;
                _game.HeldForTests = shot.by == 0 ? ready : shot.hand;
                yield return new WaitForSeconds(1.5f);
                var drawn = ready;
                drawn.RightHeld = Back(shot.name);
                if (shot.by == 0 && !shot.counter) _game.HeldForTests = drawn;
                yield return new WaitForSeconds(0.3f);
                var them = _game.Fight.Fighters[1];
                them.Health = shot.health;
                yield return new WaitForSeconds(0.3f);
                Time.captureDeltaTime = 1f / 60f;
                FightEvent? met = null;
                void Seen(FightEvent e) { if (met == null && e.Fighter == shot.by && (e.Kind == FightEventKind.Landed || e.Kind == FightEventKind.Blocked)) met = e; }
                _game.Fight.OnEvent += Seen;
                if (shot.by == 0)
                {
                    if (shot.counter)
                    {
                        var aside = shot.hand;
                        aside.Lean = 0.34f;
                        _game.HeldForTests = aside;  // out of its way as it comes, and back at it
                        for (int k = 0; k < 14; k++) yield return null;
                        _game.Fight.Throw(1, 1, Jolt.Normal, 1f);
                        for (int k = 0; k < 4; k++) yield return null;
                    }
                    bool body = shot.name.EndsWith("body"), round = shot.kind == PunchKind.Hook;
                    Assert.IsTrue(_game.Fight.Punch(0, 1, new PunchShape { Kind = shot.kind, Body = body, Round = round ? 0.8f : 0.2f }, shot.strength), shot.name);
                }
                else Assert.IsTrue(_game.Fight.Throw(1, 1, shot.kind == PunchKind.Hook ? Jolt.Big : Jolt.Normal, shot.strength), shot.name);
                int at = -1;
                float turned = 0f;
                bool lines = false, flying = false;
                for (int k = 0; k < shot.frames + 40 && (at < 0 || k < at + shot.frames); k++)
                {
                    yield return new WaitForEndOfFrame();
                    if (shot.by == 0)
                    {
                        var hand = shot.hand;
                        hand.RightHeld = Vector3.Lerp(shot.counter ? hand.RightHeld : drawn.RightHeld, hand.RightHeld, (k + 1) / 12f);
                        _game.HeldForTests = hand;
                    }
                    if (at < 0 && met != null) at = k;
                    int hit = 1 - shot.by;
                    turned = Mathf.Max(turned, _game.Boxer(hit).HeadTurned);
                    lines |= _game.Effects.LinesShow;
                    flying |= _game.Effects.Flying > 5;
                    var t = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, $"{shot.name}_{k:000}.jpg"), t.EncodeToJPG(88));
                    Object.Destroy(t);
                    yield return null;
                }
                Time.captureDeltaTime = 0f;
                _game.Fight.OnEvent -= Seen;
                Assert.IsTrue(met != null, $"{shot.name}: it met something");
                seen.Add($"{shot.name}: {met.Value} at picture {at}, head turned {turned:0} deg");
                Assert.IsTrue(flying, $"{shot.name}: sparks fly");
                Assert.AreEqual(shot.by == 1, lines, $"{shot.name}: lines over the screen only when the person is hit");
                if (shot.by == 0) Assert.AreEqual(shot.name.EndsWith("body"), met.Value.Body, $"{shot.name}: where it lands");
                if (shot.name == "block") Assert.Less(turned, 5f, "a block turns no head");
                else if (!shot.name.EndsWith("body") && shot.name != "light") Assert.Greater(turned, 20f, $"{shot.name}: the head turns away");
            }
            // his punch goes by as you lean out of its way (ghosts of your head), and he stands rocked (stars round his)
            Assert.IsTrue(_game.Sounds.Complete, "every sound is there");
            _game.NewFight(1);
            _game.Cpu.Style.Still = true;
            _game.HeldForTests = low;  // (gloves down: nothing but the lean keeps it off)
            yield return new WaitForSeconds(2f);
            Time.captureDeltaTime = 1f / 60f;
            _game.Fight.Throw(1, 1, Jolt.Normal, 1f);
            var aside2 = low;
            aside2.Lean = 0.34f;
            _game.HeldForTests = aside2;
            int ghosts = 0;
            for (int k = 0; k < 26; k++)
            {
                if (k == 14) _game.Fight.Fighters[1].Stagger = 0.95f;
                yield return new WaitForEndOfFrame();
                ghosts = Mathf.Max(ghosts, _game.Effects.Flying);
                var t = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(dir, $"dodge_{k:000}.jpg"), t.EncodeToJPG(88));
                Object.Destroy(t);
                yield return null;
            }
            Time.captureDeltaTime = 0f;
            Assert.Greater(ghosts, 2, "a dodge leaves ghosts");
            Assert.AreEqual(1f, _game.Fight.Fighters[0].Health, 1e-4f, "the punch went by");
            _game.HeldForTests = null;
            Log("the feel:\n" + string.Join("\n", seen));
        }

        /// <summary>Every picture of the game, photographed (ring_look_*.png): the two before the bout, each opponent from behind
        /// your gloves, a hit, a knockdown and its count, you on the canvas, the knockout, whoever won.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator TheLook_EveryPicture()
        {
            var guard = FighterInput.Guard(new Vector3(0.19f, 0.06f, 0.26f));
            RingGame.Intro = true;
            _game.NewFight(6);
            yield return new WaitForSeconds(0.1f);
            yield return Screenshot("ring_look_versus0.png");
            yield return new WaitForSeconds(1.2f);
            yield return Screenshot("ring_look_versus.png");
            Assert.AreEqual(0f, _game.Fight.RoundClock, "nobody boxes yet");
            RingGame.Intro = false;
            _game.HeldForTests = guard;
            for (int i = 0; i < RingRoster.Opponents.Length; i++)
            {
                _game.NewFight(i);
                _game.Cpu.Style.Still = true;
                if (i == 0)
                {
                    yield return new WaitForSeconds(0.45f);
                    yield return Screenshot("ring_look_bell.png");
                }
                yield return new WaitForSeconds(1.6f);
                yield return Screenshot($"ring_look_{RingRoster.Opponents[i].Name.ToLowerInvariant()}.png");
            }
            // leaning, ducking
            var lean = guard;
            lean.Lean = 0.3f;
            _game.HeldForTests = lean;
            yield return new WaitForSeconds(0.5f);
            yield return Screenshot("ring_look_lean.png");
            var duck = guard;
            duck.Down = 0.4f;
            _game.HeldForTests = duck;
            yield return new WaitForSeconds(0.5f);
            yield return Screenshot("ring_look_duck.png");
            // a knockdown, the count, up again
            foreach (int down in new[] { 1, 0 })
            {
                string who = down == 1 ? "them" : "you";
                _game.NewFight(down == 1 ? 3 : 2);
                _game.Cpu.Style.Still = true;
                _game.HeldForTests = down == 1 ? guard : FighterInput.Guard(RingRules.LowHold);
                yield return new WaitForSeconds(1.6f);
                var f = _game.Fight;
                f.Fighters[down].Health = 0.02f;
                f.Fighters[down].Stagger = 0.6f;
                if (down == 1) Assert.IsTrue(f.Punch(0, 1, new PunchShape { Kind = PunchKind.Uppercut }, 1f));  // (nothing guards against it)
                else Assert.IsTrue(f.Throw(1, 1, Jolt.Big, 1f));
                float until = Time.realtimeSinceStartup + 4f;
                while (f.Phase != FightPhase.Count && Time.realtimeSinceStartup < until) yield return null;
                Assert.AreEqual(FightPhase.Count, f.Phase, $"{who}: down");
                yield return new WaitForSeconds(0.12f);
                yield return Screenshot($"ring_look_{who}_falls.png");
                while (f.Count < 1) yield return null;
                yield return new WaitForSeconds(0.25f);
                yield return Screenshot($"ring_look_{who}_count1.png");
                while (f.Phase == FightPhase.Count && f.Count < 3) yield return null;
                yield return new WaitForSeconds(0.25f);
                yield return Screenshot($"ring_look_{who}_count3.png");
                until = Time.realtimeSinceStartup + 8f;
                while (f.Phase == FightPhase.Count && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSeconds(0.35f);
                yield return Screenshot($"ring_look_{who}_up.png");
            }
            // the knockout, won and lost
            foreach (int loser in new[] { 1, 0 })
            {
                _game.NewFight(loser == 1 ? 5 : 6);
                _game.Cpu.Style.Still = true;
                _game.HeldForTests = loser == 1 ? guard : FighterInput.Guard(RingRules.LowHold);
                yield return new WaitForSeconds(0.4f);
                var f = _game.Fight;
                f.Fighters[loser].Health = 0.02f;
                f.Fighters[loser].Stagger = 1f;
                f.Fighters[loser].Knockdowns = 4;
                if (loser == 1) f.Punch(0, 1, new PunchShape { Kind = PunchKind.Uppercut }, 1f);
                else f.Throw(1, 1, Jolt.Big, 1f);
                yield return new WaitForSeconds(1f);
                Time.timeScale = 6f;
                float until = Time.realtimeSinceStartup + 10f;
                while (f.Phase != FightPhase.Over && Time.realtimeSinceStartup < until) yield return null;
                Time.timeScale = 1f;
                Assert.AreEqual(FightPhase.Over, f.Phase);
                yield return new WaitForSeconds(0.5f);
                yield return Screenshot($"ring_look_ko{loser}.png");
                yield return new WaitForSeconds(2.5f);
                yield return Screenshot($"ring_look_over{loser}_a.png");
                yield return new WaitForSeconds(2.2f);
                yield return Screenshot($"ring_look_over{loser}_b.png");
            }
            _game.HeldForTests = null;
        }

        void StartFakePlayer(string script)
        {
            string serviceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(serviceDir, ".venv/Scripts/python.exe");
            if (!File.Exists(python)) python = @"D:\Projects\moveit\motion-service-py\.venv\Scripts\python.exe";  // (a worktree has no environment of its own)
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python, $"fake_sender.py --script {script} --port {MotionPort}")
            {
                WorkingDirectory = serviceDir,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
        }

        static IEnumerator Screenshot(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
            yield return null;
        }

        static void Log(string message) => Debug.Log("[RingTest] " + message);
    }
}
