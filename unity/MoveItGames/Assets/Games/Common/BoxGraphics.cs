using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MoveIt.Games
{
    /// <summary>
    /// Render settings per game on the TV box (Android players only; the editor keeps the full look), from measurements
    /// on the first box, the X98K Pro (RK3566, Mali-G52 at 700 MHz; docs/hardware.md, 2026-10-30). Its GPU limits every
    /// 3D game: post-processing (bloom + grading + vignette) cost ~13 ms a frame and the 3D scenes can't reach 60 fps
    /// without it either, so they run without post at a steady 30 fps (frame pacing is on in the build); Sporte! also
    /// without real-time shadows (its athletes draw blob shadows then) and at a lower resolution. The home screen
    /// and the 2D games render at full resolution with HDR off, which lets URP draw straight to the screen instead of
    /// into a texture copied there afterwards (the copy alone kept the home screen under 60 fps).
    /// A scene can instead draw fewer pixels straight into the screen's buffer (<see cref="Settings.ScreenScale"/>,
    /// <see cref="Screen.SetResolution"/>): the TV's display hardware scales them up for nothing, where URP's render scale
    /// draws into a texture and copies it to the screen on the GPU (Tenis!, 2026-11-06: +16 % at the same resolution).
    /// The pose model is part of the same budget: the NPU and the GPU share the memory bus, and with the full model
    /// (~1.2 GB/s at 30 poses/s against lite's ~0.8) Vrapo! fell from 29.6–29.9 to 25–29 fps (2026-11-01), so the heavy
    /// 3D games use lite and the other scenes full (The Link's model: steadier arms, far steadier 3D joints).
    /// </summary>
    public static class BoxGraphics
    {
        /// <summary>Render scale, post-processing and real-time shadows kept or not, the target frame rate and the pose
        /// model of one scene.</summary>
        public readonly struct Settings
        {
            public readonly float Scale;
            public readonly bool Post;
            public readonly int Fps;
            public readonly bool Shadows;
            /// <summary>A player in front of the camera keeps the full frame rate (else only the remote does).</summary>
            public readonly bool BodyKeepsFps;
            /// <summary>"auto" (the full model, lite only if the NPU can't keep up; tried again on every scene load), "full" or
            /// "lite".</summary>
            public readonly string Model;
            /// <summary>Two players: the NPU's landmark runs per second shared by them (30 = they take turns, each ~15
            /// poses a second: the NPU as busy as with one player; 0 = both every frame).</summary>
            public readonly float TwoPlayerRuns;
            /// <summary>The scale while the screen is split for two players (<see cref="SetSplit"/>): the scene is drawn
            /// twice, so less resolution. With <see cref="ScreenScale"/> it's the screen's own resolution too (the surface
            /// is resized as a two-player match starts and ends), else URP's render scale.</summary>
            public readonly float SplitScale;
            /// <summary><see cref="Scale"/> is the screen's own resolution (<see cref="Screen.SetResolution"/>: the game
            /// draws that many pixels straight into the screen's buffer and the TV's display hardware scales them up)
            /// instead of URP's render scale (drawn into a texture, then copied to the screen on the GPU).</summary>
            public readonly bool ScreenScale;
            /// <summary>Tundu/Sky's lighter clouds (two octaves of noise, the global keyword TUNDU_LITE) all the time, not
            /// only in a split screen; the text keeps its outlines (<see cref="ApplyLite"/>).</summary>
            public readonly bool LiteSky;
            /// <summary>Dynamic resolution's floor (<see cref="DynamicResolution"/>): with <see cref="ScreenScale"/>, the
            /// screen's resolution may step down from <see cref="Scale"/> to this while the GPU can't keep the frame
            /// rate (0 = a fixed resolution).</summary>
            public readonly float MinScale;
            /// <summary>The frame rate once nobody has been in front of the camera or pressed a key for
            /// <see cref="RestAfter"/> s (0 = the scene never rests): a screen that shows nothing new while nobody is there
            /// needn't be drawn 30 times a second (<see cref="Resting"/>). Someone stepping in or a key brings the scene's
            /// rate back at once.</summary>
            public readonly int RestFps;

            /// <summary>The camera size the scene wants (<see cref="AndroidMotionService.SetCameraSize"/>): "" = the fast mode,
            /// "1024x768" = the sharp one, for a game that shows the camera's picture large.</summary>
            public readonly string Camera;

            public Settings(float scale, bool post, int fps, bool shadows = true, bool bodyKeepsFps = true,
                            string model = "auto", float twoPlayerRuns = 30f, float splitScale = 0f, bool screenScale = false,
                            bool liteSky = false, float minScale = 0f, int restFps = 0, string camera = "")
            {
                Camera = camera;
                RestFps = restFps;
                MinScale = minScale;
                Scale = scale;
                Post = post;
                Fps = fps;
                Shadows = shadows;
                BodyKeepsFps = bodyKeepsFps;
                Model = model;
                TwoPlayerRuns = twoPlayerRuns;
                SplitScale = splitScale > 0f ? splitScale : scale;
                ScreenScale = screenScale;
                LiteSky = liteSky;
            }
        }

        // Every scene drawn below the screen's resolution draws straight into the screen's buffer at that resolution and
        // the TV's display hardware scales it up (ScreenScale), since 2026-11-06: the same pixels as URP's render scale
        // without its texture and copy. On the hot box (83 degrees C, the GPU at 200-270 MHz), uncapped, as built against
        // the scaler: Vrapo! 21.2 -> 24.6 fps, Shpata! 21.5 -> 25.0, Fluturo! 22.7 -> 28.6, Vishu! 20.4 -> 24.0, Sporte!'s
        // football 18.5 -> 18.5 at a clock the thermal cap had dropped from 250 to 217 MHz (+15 % a MHz); the HUD's small
        // text a touch softer (docs/hardware.md "Tenis!'s frame on the box")
        public static Settings For(string scene) => scene switch
        {
            // Vrapo! (rebuilt 2026-12-23: the light painted into the valley, no lamps, no shadows worked out, one draw for the screen): 60 frames and the
            // camera's fast mode, because the jump has to be there with the player's; it holds its own pace (RunnerGame.KeepPace). Lite: it only
            // reads the shoulders and the hips
            "Runner" => new Settings(0.7f, false, 60, shadows: false, model: "lite", screenScale: true),
            // Shpata! (the overhaul of 2026-11-24): Superboks!'s shape (a platform, two chibis with their swords and shields,
            // the place one mesh lit at the vertices, its halos), so Superboks!'s settings: the full pose model (auto) because
            // the shield arm and the cuts are hands in front of the body, where lite's wrists jump most; two players' NPU
            // runs shared and their split screen at 0.6 as Tenis!'s. Not measured on the box yet
            "Sword" => new Settings(0.75f, false, 30, shadows: false, model: "auto", twoPlayerRuns: 30f, splitScale: 0.6f, screenScale: true),
            // Superboks! (2026-11-18, it replaced Fluturo!): a ring and two chibis, the stage one mesh and its glows; the full
            // pose model (auto: lite only if the NPU can't keep up), because the guard holds the hands in front of the face
            // and chest, where lite's wrists jump most (Zana!'s measurements, docs/hardware.md "Zana!'s wand jumps"). Not
            // measured on the box yet
            // the full pose model (2026-12-12): the guard holds the hands in front of the body, where lite's wrists jump
            // about twice as often (docs/hardware.md "Pikturo!'s hands over the body"); on the box under the app's heat
            // policy it costs ~1.2 ms of the main thread, 30 fps kept
            "Boxing" => new Settings(0.75f, false, 30, model: "full", screenScale: true),
            // Boks! (2026-12-14, bare bones: primitives and a debug HUD): Superboks!'s settings, the full pose model (the
            // guard holds the hands in front of the body, where lite's wrists jump most). 60 frames while it's only primitives
            // (2026-12-15 night): the gloves follow the hands ~30 ms closer than at 30, and the TV shows each frame sooner; it holds them itself (RingGame.KeepPace)
            "Ring" => new Settings(0.7f, false, 60, shadows: false, model: "full", twoPlayerRuns: 30f, splitScale: 0.6f, screenScale: true),
            // Dueli! (its look since 2026-12-22): Boks!'s settings (the guard holds both hands before the body, where lite's
            // wrists jump most; no lamps, no shadows worked out: it holds its 60 itself, BladeGame.KeepPace); two people's
            // halves a little softer
            "Blade" => new Settings(0.65f, false, 60, shadows: false, model: "full", splitScale: 0.55f, screenScale: true),
            // Tenis!: Wii's camera looks down on the court, so nearly every pixel is shadow-receiving grass: without
            // real-time shadows (blob shadows under the players instead) 28.8-29 fps against 27.5 at 80 degrees C with
            // four chibis and the camera AI tracking (2026-11-05). Two players: the NPU's runs shared (30 a second: as
            // busy as with one player, the game as fast). Since 2026-11-06 drawn at 0.75 of the screen's resolution
            // straight into the screen's buffer, the TV's display hardware scaling it up (ScreenScale): at the hot box's
            // 200-250 MHz, uncapped, 28.4 fps against 23.4 with URP's 0.8 render scale and its copy (21.0 before the
            // blit type was Auto); the HUD text a touch softer. The split screen at 0.6 since 2026-11-12 (the scene drawn
            // twice; a live two-player match at the hot box's 200 MHz, uncapped: 19.6 fps at 0.75, 26.5 at 0.6, 29.9 at
            // 0.6 without the crowd; docs/hardware.md "Two players on a hot box")
            "Tennis" => new Settings(0.75f, false, 30, shadows: false, model: "lite", twoPlayerRuns: 30f, splitScale: 0.6f, screenScale: true),
            // Volejboll! (made anew 2026-12-25: the light painted into the beach, no lamps, no shadows worked out, no post): Dueli!'s settings, because the arms on the screen are the
            // player's own; it holds its own pace (VolleyGame.KeepPace). Lite as before: the moves are both wrists beside the body or over it. Not measured on the box yet
            "Volley" => new Settings(0.7f, false, 60, shadows: false, model: "lite", twoPlayerRuns: 30f, splitScale: 0.55f, screenScale: true),
            // Gara! (2026-11-08): Tenis!'s settings (six chibis in karts, the computer's in low detail, the sun's shadows
            // drawn as soft shapes, two players' NPU runs shared, the split screen at 0.6 as the screen's resolution: it was
            // 0.7 as URP's render scale, a texture copied to the screen on top)
            "Kart" => new Settings(0.75f, false, 30, shadows: false, model: "lite", twoPlayerRuns: 30f, splitScale: 0.6f, screenScale: true, camera: "1024x768"),
            // Lunapark! (made anew 2026-12-25: a roller coaster, its fair one mesh a stretch with the light worked out beforehand; no lamps, no shadows, no post): Volejboll!'s settings, 60 frames
            // because the rider's arms are the player's own; it holds its own pace (RideGame.KeepPace). Lite: hands beside and over the body, where lite is as good. Not measured on the box yet
            "Arcade" => new Settings(0.7f, false, 60, shadows: false, model: "lite", twoPlayerRuns: 30f, screenScale: true),
            // Yjet! (the voyage, 2026-12-25): no lamps, no shadows worked out, no post: 60 frames and the camera's fast mode, because the jetpack has to follow the
            // arms; it holds its own pace (VoyageGame.KeepPace). Lite: it reads the shoulders and the arms held out to the sides, where lite is as good
            "Space" => new Settings(0.7f, false, 60, shadows: false, model: "lite", twoPlayerRuns: 30f, splitScale: 0.55f, screenScale: true),
            // Zana! (made anew 2026-12-24): the garden is a picture, a few small things in it, the wand and the signs one mesh: 60 frames a second for the
            // hand's sake, as Boks! and Dueli!; the full pose model (a hand over the body is put wrong 5 times less often than with lite). Two players share the view
            "Fairy" => new Settings(0.75f, false, 60, shadows: false, model: "full", twoPlayerRuns: 30f, screenScale: true),
            // Iks! (2026-12-25): the camera's picture is the game, so its sharp size and its own 30 pictures a second; two pictures, a few strokes of paint and the
            // paintbrush over them. The full pose model: a photo is judged on the arms. Not measured on the box yet
            "Iks" => new Settings(0.75f, false, 30, shadows: false, model: "full", twoPlayerRuns: 30f, screenScale: true, camera: "1024x768"),
            // Sporte!: every surface sampling the shadow map cost ~14 ms a frame (the athletes get blob shadows instead),
            // and up to nine athletes in a full stadium need a little less resolution. (The sky's lighter clouds were tried
            // on 2026-11-26: the football's sky is ~7 ms of a frame at the hot box's 200 MHz, but its clouds' four octaves
            // only ~0.5 ms of it, 14.9 against 15.1 fps: not worth the softer clouds)
            // Since 2026-12-04 at 0.64 of the screen (0.72 before): the box's heat budget. The football headed for 85 °C at the
            // product's clocks, the GPU its limit with the CPU threads waiting on it; 0.6 took ~6 °C off (docs/hardware.md
            // "The other over-budget games to their budget"). PerfLab res=0.72 as before
            "Sports" => new Settings(0.64f, false, 30, shadows: false, model: "lite", screenScale: true),
            // Vishu!: the camera picture behind the clothes is 640 px wide, so 70 % loses nothing there (the clothes get a
            // touch softer, the labels too since the screen scale: legible); at full size the GPU barely made 30 fps and
            // any throttling took it to 10-17
            // the camera's sharp picture (2026-12-21): the mirror is the game, the fast mode's 640 x 480 would be soft
            "Dress" => new Settings(0.7f, false, 30, screenScale: true, camera: "1024x768"),
            // the home screen: 60 fps while the remote is in use (the selection slides); steps and raised hands arrive at
            // the camera's 30 fps, and with someone in front its main thread needed ~17 ms a frame (43 fps, 39 % of the
            // frames late), so a steady 30 then. Nobody there for half a minute: 10 (Resting; the box sat at 77.5 °C on an
            // empty home screen, 2026-12-04: docs/hardware.md "Fixed clocks and the heat they hold")
            // (the ordinary camera mode: the box sits here most of the time, and nothing here needs a quick hand)
            "Menu" => new Settings(1f, false, 60, bodyKeepsFps: false, restFps: 10, camera: "1024x768"),
            // the camera test (Settings → Kamera): its IMGUI (the full-screen skeleton, the latency graph, the panel)
            // needs 18-21 ms of the main thread, so at 60 it ran 34-45 fps with 53-70 % of the frames late, and the
            // skeleton juddered on the TV (a screen recording: a joint stalled or lurched in ~27 % of the moving frames)
            "MotionDebug" => new Settings(1f, false, 30),
            // Pikturo!: the full pose model always (2026-11-21): the hands are the game, and in front of the body full
            // puts a wrist wrong half as often as lite (docs/hardware.md "Pikturo!'s hands over the body"). On a hot box
            // (81 °C) at Pikturo!'s 60 fps full's NPU part is 25-31 ms, right at auto's fallback line (31 ms): auto then
            // dropped to lite now and then, while full kept 30 poses a second with no camera frame skipped (57.6-58.2 fps
            // against lite's 58.9-59.1)
            "Paint" => new Settings(1f, false, 60, model: "full"),
            _ => new Settings(1f, false, 60),  // Bowling
        };

        /// <summary>The loaded scene's settings (PerfLab starts from them).</summary>
        public static Settings Current { get; private set; } = For("");

        /// <summary>
        /// The box's heat policy (docs/hardware.md "Fixed clocks and the heat they hold", 2026-12-04): the CPU's top
        /// clock in kHz and the GPU's in MHz (0 = the box's own top), the kernel power allocator's weights for the CPU and
        /// the GPU (1024 = the box's), its switch-on and target temperatures and its integral cutoff (millidegrees).
        /// Every scene runs <see cref="Product"/> (or <see cref="Quick"/>, one CPU clock more, <see cref="PowerFor"/>): the SoC held at ~78 °C at most, the CPU never above 1.416 GHz, the GPU
        /// never above 600 MHz. Set through the box's su (BoxPower.java) on every start: the stock firmware of the
        /// X98K Pro lets apps use it, so no firmware of the box maker's is needed; a box without one keeps its own policy.
        /// PerfLab's cpumax=, gpumax=, wcpu=, wgpu=, tripon=, target=, icut= and power=box|product|off change it.
        /// </summary>
        public readonly struct Power
        {
            public readonly int CpuMaxKhz, CpuWeight, GpuWeight, GpuMaxMhz, SwitchOnMilli, TargetMilli, IntegralCutoffMilli;

            public Power(int cpuMaxKhz, int cpuWeight = 1024, int gpuWeight = 1024, int gpuMaxMhz = 0,
                         int switchOnMilli = 75000, int targetMilli = 85000, int integralCutoffMilli = 0)
            {
                CpuMaxKhz = cpuMaxKhz;
                CpuWeight = cpuWeight;
                GpuWeight = gpuWeight;
                GpuMaxMhz = gpuMaxMhz;
                SwitchOnMilli = switchOnMilli;
                TargetMilli = targetMilli;
                IntegralCutoffMilli = integralCutoffMilli;
            }

            /// <summary>The box as it comes: the CPU up to 1.8 GHz, the GPU up to 700 MHz, weighted alike, the allocator
            /// switched on at 75 °C aiming at 85, no integral cutoff.</summary>
            public static readonly Power BoxDefault = new Power(0);

            /// <summary>What a family's box runs: the SoC held under ~78 °C (the allocator from 68 °C, aiming at 78, its
            /// integral let unwind below the target so a light game after a heavy one gets its clocks back), the CPU at
            /// most 1.416 GHz (1.18x a 1.104 GHz cycle's energy; 1.608 and 1.8 cost 1.38-1.53x), the GPU at most 600 MHz
            /// (the last clock at 0.85 V).</summary>
            public static readonly Power Product = new Power(1416000, gpuMaxMhz: 600, switchOnMilli: 68000, targetMilli: 78000,
                                                             integralCutoffMilli: ProductIntegralCutoff);

            /// <summary><see cref="Product"/> with the CPU's next clock (<see cref="PowerFor"/>).</summary>
            public static readonly Power Quick = new Power(1608000, gpuMaxMhz: 600, switchOnMilli: 68000, targetMilli: 78000,
                                                           integralCutoffMilli: ProductIntegralCutoff);

            /// <summary>The integral cutoff of <see cref="Product"/> (m°C): the box's 0 lets the integral only grow while
            /// the SoC is over the target, so after a heavy game a light one stayed trimmed for 20 minutes and more.</summary>
            public const int ProductIntegralCutoff = 3000;

            public bool AsBuilt => CpuMaxKhz == 0 && GpuMaxMhz == 0 && CpuWeight == 1024 && GpuWeight == 1024 &&
                                   SwitchOnMilli == 75000 && TargetMilli == 85000 && IntegralCutoffMilli == 0;

            public override string ToString() =>
                $"CPU top {(CpuMaxKhz > 0 ? $"{CpuMaxKhz / 1000} MHz" : "the box's")}, " +
                $"GPU top {(GpuMaxMhz > 0 ? $"{GpuMaxMhz} MHz" : "the box's")}, weights CPU {CpuWeight} GPU {GpuWeight}, " +
                $"allocator {SwitchOnMilli / 1000f:0.#}-{TargetMilli / 1000f:0.#} °C, integral cutoff {IntegralCutoffMilli / 1000f:0.#} °C";
        }

        /// <summary>PerfLab's say over the power policy: null = the scene's (<see cref="PowerFor"/>).</summary>
        public static Power? PowerOverride;

        /// <summary>PerfLab's power=off: the box's power settings are left as they are (a script on the box sets them).</summary>
        public static bool PowerUntouched;

        /// <summary>The power policy for the loaded scene (and the split screen, which draws everything twice): the
        /// product's, and a CPU clock more for the games that draw 60 frames a second for the hands' sake (2026-12-22): at
        /// 1.416 GHz their two threads needed 22 ms a frame and Boks! ran 49-50 fps, at 1.608 it runs 56 and the camera AI's
        /// own CPU part is a little quicker; 1.8 adds nothing. They are light enough for it (docs/hardware.md "What was still
        /// laggy"), and the target temperature holds whatever the clocks.</summary>
        public static Power PowerFor(string scene, bool split) => scene is "Ring" or "Blade" or "Paint" or "Runner" or "Fairy" or "Space" or "Volley" ? Power.Quick : Power.Product;

        /// <summary>When Android collects the finished frames, in ms after each refresh of the screen (BoxDisplay.java: the
        /// firmware's own 1 ms made every frame wait 7 ms longer), and PerfLab's say over it (collect=).</summary>
        public const float CollectAfterDefault = 9.5f;
        public static float CollectAfterMs = CollectAfterDefault;

        /// <summary>Asks for <see cref="CollectAfterMs"/> (Android 11 with root only, nothing elsewhere): on every scene, the
        /// compositor forgets it when the TV is plugged in anew.</summary>
        public static void ApplyCollect()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            try
            {
                using var display = new AndroidJavaClass("al.moveit.motion.BoxDisplay");
                display.CallStatic("collectAfter", Mathf.RoundToInt(CollectAfterMs * 1e6f));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[BoxGraphics] Frame collection not set: {e.Message}");
            }
        }

        static bool _powerChanged;

        /// <summary>Applies the power policy (Android players only, only when it changes: BoxPower keeps the last one).
        /// The box as it comes needs no call (no root asked for) unless something else was set before.</summary>
        public static void ApplyPower()
        {
            if (Application.platform != RuntimePlatform.Android || PowerUntouched) return;
            var p = PowerOverride ?? PowerFor(_sceneName, _split);
            if (p.AsBuilt && !_powerChanged) return;
            _powerChanged = !p.AsBuilt;
            try
            {
                using var power = new AndroidJavaClass("al.moveit.motion.BoxPower");
                power.CallStatic("apply", p.CpuMaxKhz, p.CpuWeight, p.GpuWeight, p.GpuMaxMhz, p.SwitchOnMilli, p.TargetMilli,
                    p.IntegralCutoffMilli);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[BoxGraphics] Power policy not applied: {e.Message}");
            }
        }

        /// <summary>
        /// A 60 fps scene nobody uses (no key for <see cref="IdleAfter"/> s, and nobody in front of the camera where
        /// <see cref="Settings.BodyKeepsFps"/>) runs at this rate: the box sits on the home screen most of the time, and
        /// there the main thread, the render thread and the GPU did ~half of their work for frames nobody needed (heat).
        /// A key, or someone stepping in, brings 60 back at once.
        /// </summary>
        public const int IdleFps = 30;
        public const float IdleAfter = 10f;

        /// <summary>True while a 60 fps scene runs at <see cref="IdleFps"/> because nobody uses it.</summary>
        public static bool Idle { get; private set; }

        /// <summary>
        /// Nobody in front of the camera and no key for this long: a scene with <see cref="Settings.RestFps"/> runs at that
        /// rate (<see cref="Resting"/>); for <see cref="AudioRestAfter"/> s more, the music fades out and the audio output
        /// stops (<see cref="GameAudio.Rest"/>). Both come back with the first key or the first body seen.
        /// </summary>
        public const float RestAfter = 30f, AudioRestAfter = 150f;

        /// <summary>True while the scene runs at its <see cref="Settings.RestFps"/> (or a game's
        /// <see cref="GameRestFps"/>) because nobody is there.</summary>
        public static bool Resting { get; private set; }

        /// <summary>A game's screens that show nothing new until someone comes rest at this rate (see <see cref="MayRest"/>).</summary>
        public const int GameRestFps = 10;

        static int _restAllowedFrame = -100;

        /// <summary>
        /// A game's screen where nothing happens until someone comes (its waiting screen with the menu, its results, its
        /// pause for a player who left): call every frame while it shows. Nobody in front of the camera and no key for
        /// <see cref="RestAfter"/> s, the scene rests at <see cref="GameRestFps"/> like the home screen, the music later;
        /// the first key or the first body seen brings it back at once (2026-12-04, the box's heat budget: a waiting screen
        /// left on drew a 3D world 30 times a second for nobody; Gara!'s headed for 83 °C at the product's clocks).
        /// </summary>
        public static void MayRest() => _restAllowedFrame = Time.frameCount;

        /// <summary>The rate this scene may rest at now (0: it doesn't rest).</summary>
        static int RestFpsNow => Current.RestFps > 0 ? Current.RestFps : Time.frameCount - _restAllowedFrame <= 2 ? GameRestFps : 0;

        /// <summary>PerfLab's rest=0: the scene never rests (to compare); restaudio=0: the music never rests.</summary>
        public static bool RestOff, AudioRestOff;

        static float _lastPresent;

        /// <summary>
        /// True while a 60 fps scene runs at <see cref="IdleFps"/> because its frames can't keep 60 (2026-11-26: on a hot box
        /// the GPU is held at 200-300 MHz, where Pikturo!'s full-resolution studio or the home screen with someone in view
        /// take 25-40 ms a frame). Frame pacing then shows them one, two or three refreshes apart, a judder; at 30 they come
        /// evenly. Judged over <see cref="StruggleWindow"/> s: more than <see cref="StruggleShare"/> of the frames shown at
        /// least a quarter of a frame late. 60 is tried again after <see cref="StruggleRetry"/> s, then after twice as long
        /// each time it fails again (up to 8x: a box that stays hot would otherwise judder for 2 s every 22 s); a window
        /// that keeps 60, or a new scene, starts over.
        /// Until 2026-12-22 it took 0.3 of them and a scene's first seconds counted: loading Pikturo! was enough to put it at 30
        /// for 20 s, while the user painted. 45-55 frames a second show a hand sooner than 30, with <see cref="FramePacer"/>
        /// evenly enough; the first <see cref="StruggleGrace"/> s of a scene don't count.
        /// </summary>
        public static bool Struggling { get; private set; }
        static int _struggles;

        /// <summary>PerfLab set the frame rate itself (fps=): neither idling nor <see cref="Struggling"/> touch it.</summary>
        public static bool FpsSetElsewhere;
        public const float StruggleWindow = 2f, StruggleShare = 0.5f, StruggleRetry = 20f, StruggleGrace = 4f;
        static float _windowStart, _struggleUntil;
        static int _windowFrames, _windowLate;

        static float _lastActive;
        static int _appliedFps;
        static bool _split;
        static Vector2Int _native;

        /// <summary>
        /// PerfLab's say over the screen's resolution: 0 = the scene's settings, -1 = the scene's scale as the screen's
        /// resolution (<see cref="Settings.ScreenScale"/>) whatever the scene says, 1 = the screen's own resolution with
        /// the render scale, another factor = that as the screen's resolution.
        /// </summary>
        public static float ScreenOverride;

        /// <summary>The scale the scene wants now: its own, or the split screen's.</summary>
        static float Wanted => _split ? Current.SplitScale : Current.Scale;

        /// <summary>The factor of the screen's own resolution the game draws into (1 = all of it).</summary>
        static float ScreenFactor => ScreenOverride > 0f ? ScreenOverride
            : ScreenOverride < 0f || Current.ScreenScale ? (_dynScale > 0f ? _dynScale : Wanted) : 1f;

        /// <summary>The render scale URP should draw at: the scene's (or the split screen's), less whatever the screen's
        /// resolution already takes off.</summary>
        public static float RenderScale => ScreenFactor < 1f ? Mathf.Min(1f, Wanted / ScreenFactor) : Wanted;

        /// <summary>The screen resolution asked for (PerfLab's log).</summary>
        public static string ScreenSize => $"{Mathf.RoundToInt(Native.x * ScreenFactor)}x{Mathf.RoundToInt(Native.y * ScreenFactor)}";

        /// <summary>The factor of the screen's own resolution the game draws into now (PerfLog's line).</summary>
        public static float ScreenFactorNow => ScreenFactor;

        /// <summary>
        /// Dynamic resolution (2026-12-03): a 30 fps scene drawn at the screen's own resolution (<see
        /// cref="Settings.ScreenScale"/>) with a <see cref="Settings.MinScale"/> starts at its <see cref="Settings.Scale"/>.
        /// When frames come late while the main and render threads finished in time (the GPU is the limit: on a hot box
        /// the allocator holds it at 200-400 MHz), the screen's resolution steps down by <see cref="DynamicStep"/> (twice
        /// that when most frames are late), as far as MinScale; the TV's display hardware scales it up, so a step costs no
        /// copy. After <see cref="_probeWait"/> s of frames on time it steps back up, and a step up that brings late frames
        /// back is undone and the next one waits twice as long (up to <see cref="ProbeWaitMax"/> s). Off in the split
        /// screen (its own scale), with PerfLab's res= and with dynres=0.
        /// </summary>
        public static class DynamicResolution
        {
            public const float Step = 0.05f, Window = 2f, LateShare = 0.06f, QuietShare = 0.02f, ProbeWaitMin = 20f,
                               ProbeWaitMax = 160f, ProbeHold = 6f, ResizeGrace = 0.6f;

            /// <summary>PerfLab: dynres=0 (off), dynmin= (another floor; 0 = the scene's).</summary>
            public static bool Off;
            public static float MinOverride;

            public static float Min => MinOverride > 0f ? MinOverride : Current.MinScale;

            public static bool Active => Application.platform == RuntimePlatform.Android && !Off && Min > 0f &&
                                         Current.ScreenScale && !_split && ScreenOverride == 0f && Current.Fps == 30;
        }

        static float _dynScale;   // the factor dynamic resolution has chosen (0 = the scene's own)
        static float _dynWindowStart, _dynQuietSince, _dynProbeStart, _dynIgnoreUntil, _probeWait = DynamicResolution.ProbeWaitMin;
        static int _dynFrames, _dynGpuLate, _dynCpuLate;
        static bool _dynProbing;
        static readonly FrameTiming[] _dynTiming = new FrameTiming[1];

        /// <summary>Back to the scene's own resolution (a new scene, the split screen, a PerfLab change).</summary>
        static void ResetDynamic(float now)
        {
            _dynScale = 0f;
            _dynProbing = false;
            _probeWait = DynamicResolution.ProbeWaitMin;
            _dynQuietSince = now;
            _dynWindowStart = now;
            _dynFrames = _dynGpuLate = _dynCpuLate = 0;
        }

        /// <summary>One frame of <see cref="DynamicResolution"/> (<see cref="IdleWatch"/>).</summary>
        static void WatchResolution(float now)
        {
            if (!DynamicResolution.Active)
            {
                if (_dynScale > 0f)
                {
                    ResetDynamic(now);
                    ApplyScreen();
                }
                return;
            }
            if (_dynScale <= 0f)
            {
                ResetDynamic(now);
                _dynScale = Wanted;
            }
            if (now < _dynIgnoreUntil)   // a resize just happened: its frames don't count
            {
                _dynWindowStart = now;
                _dynFrames = _dynGpuLate = _dynCpuLate = 0;
                return;
            }
            _dynFrames++;
            if (Time.unscaledDeltaTime > 1.25f / 30f)
            {
                // late because of the CPU (a thread that took the whole frame), or of the GPU (PerfLog captures the
                // timings every frame; without them a late frame counts as the GPU's)
                bool cpu = FrameTimingManager.GetLatestTimings(1, _dynTiming) > 0 &&
                           (_dynTiming[0].cpuMainThreadFrameTime > 30.0 || _dynTiming[0].cpuRenderThreadFrameTime > 30.0);
                if (cpu) _dynCpuLate++;
                else _dynGpuLate++;
            }
            if (now - _dynWindowStart < DynamicResolution.Window) return;
            float share = (float)_dynGpuLate / Mathf.Max(1, _dynFrames);
            if (share > DynamicResolution.LateShare)
            {
                if (_dynProbing) _probeWait = Mathf.Min(_probeWait * 2f, DynamicResolution.ProbeWaitMax);
                _dynProbing = false;
                StepResolution(share > 0.3f ? -2f * DynamicResolution.Step : -DynamicResolution.Step, now, share);
                _dynQuietSince = now;
            }
            else
            {
                if (share > DynamicResolution.QuietShare) _dynQuietSince = now;   // not late enough to step down, nor quiet
                if (_dynProbing && now - _dynProbeStart >= DynamicResolution.ProbeHold)
                {
                    _dynProbing = false;   // the step up held
                    _probeWait = DynamicResolution.ProbeWaitMin;
                }
                if (!_dynProbing && _dynScale < Wanted - 0.001f && now - _dynQuietSince >= _probeWait)
                {
                    _dynProbing = true;
                    _dynProbeStart = now;
                    StepResolution(DynamicResolution.Step, now, share);
                }
            }
            _dynWindowStart = now;
            _dynFrames = _dynGpuLate = _dynCpuLate = 0;
        }

        static void StepResolution(float delta, float now, float share)
        {
            float from = _dynScale;
            _dynScale = Mathf.Clamp(Mathf.Round((_dynScale + delta) * 100f) / 100f, DynamicResolution.Min, Wanted);
            if (Mathf.Approximately(from, _dynScale)) return;
            ApplyScreen();
            _dynIgnoreUntil = now + DynamicResolution.ResizeGrace;
            _dynQuietSince = now;
            Debug.Log($"[BoxGraphics] {_sceneName}: resolution {from:0.00} -> {_dynScale:0.00} of the screen " +
                      $"({100f * share:0} % of frames late on the GPU; {Screen.width}x{Screen.height} before)");
        }

        static Vector2Int Native
        {
            get
            {
                if (_native.x <= 0)
                    _native = Display.main != null && Display.main.systemWidth > 0
                        ? new Vector2Int(Display.main.systemWidth, Display.main.systemHeight)
                        : new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
                return _native;
            }
        }

        /// <summary>Sets the screen's resolution for the scene (<see cref="Settings.ScreenScale"/>, PerfLab's
        /// <see cref="ScreenOverride"/>): Android players only, and only when it changes (the surface is resized).</summary>
        public static void ApplyScreen()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            float f = Mathf.Clamp(ScreenFactor, 0.4f, 1f);
            int w = Mathf.RoundToInt(Native.x * f / 2f) * 2, h = Mathf.RoundToInt(Native.y * f / 2f) * 2;
            if (Screen.width != w || Screen.height != h) Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            SceneManager.sceneLoaded += (scene, mode) => Apply(scene.name);
            InputSystem.onAnyButtonPress.Call(_ => _lastActive = _lastPresent = Time.unscaledTime);
            var go = new GameObject("Box Graphics") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<IdleWatch>();
        }

        static string _sceneName = "";

        static void Apply(string scene)
        {
            _sceneName = scene;
            Current = For(scene);
            ResetDynamic(Time.unscaledTime);
            AndroidMotionService.SetModel(Current.Model);
            AndroidMotionService.SetCameraSize(Current.Camera);
            AndroidMotionService.SetPeople(1);   // a two-player game asks for two itself
            _split = false;
            ApplyScreen();
            ApplyLite();
            ApplyPower();
            ApplyCollect();
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = RenderScale;
            Application.targetFrameRate = _appliedFps = Current.Fps;
            Idle = false;
            Resting = false;
            GameAudio.Rest(false);
            Struggling = false;
            _struggles = 0;
            _windowStart = Time.unscaledTime + StruggleGrace;
            _windowFrames = _windowLate = 0;
            _lastActive = _lastPresent = Time.unscaledTime;
            foreach (var cam in Camera.allCameras)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing &= Current.Post;
                data.renderShadows &= Current.Shadows;
            }
            StillVolumes();
        }

        static bool _volumesLater;

        /// <summary>
        /// Without post-processing nothing reads the volumes, so URP needn't blend them for the scene's cameras every
        /// frame (~2 % of Gara!'s main thread in its split screen, two cameras; 2026-11-13). The first scene loads before
        /// URP has made its volume manager: then on the first frame (<see cref="IdleWatch"/>).
        /// </summary>
        static void StillVolumes()
        {
            _volumesLater = !VolumeManager.instance.isInitialized;
            if (_volumesLater) return;
            foreach (var cam in Camera.allCameras)
                if (!cam.GetUniversalAdditionalCameraData().renderPostProcessing)
                    cam.SetVolumeFrameworkUpdateMode(VolumeFrameworkUpdateMode.ViaScripting);
        }

        /// <summary>
        /// The two-player split screen on or off (Tenis!, Volejboll! and Gara! versus): the scene is drawn twice, so it
        /// draws at <see cref="Settings.SplitScale"/> while it's on: as the screen's own resolution where the scene uses
        /// <see cref="Settings.ScreenScale"/> (the surface is resized once as the match starts and once as it ends), else as
        /// URP's render scale. Android players only, like the rest of these settings.
        /// </summary>
        public static void SetSplit(bool split)
        {
            if (Application.platform != RuntimePlatform.Android || split == _split) return;
            _split = split;
            ResetDynamic(Time.unscaledTime);
            ApplyScreen();
            ApplyLite();
            ApplyPower();
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = RenderScale;
        }

        /// <summary>PerfLab's say over the split screens' lighter shader paths (<see cref="ApplyLite"/>): -1 = on with the
        /// split screen, 0 = never, 1 = always.</summary>
        public static int LiteOverride = -1;

        /// <summary>
        /// The lighter paths while the screen is split (2026-11-13: everything is drawn twice there): the global shader
        /// keyword TUNDU_LITE (Tundu/Sky's clouds from two octaves of noise instead of four, Tundu/Water without its
        /// drifting foam streaks) and <see cref="SportHud.LiteOutlines"/> (outlined text with one drop shadow); a scene with
        /// <see cref="Settings.LiteSky"/> keeps the keyword all the time (its text keeps the outlines). Android players only
        /// (the editor keeps the full look).
        /// </summary>
        public static void ApplyLite()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            bool lite = LiteOverride >= 0 ? LiteOverride == 1 : _split;
            // a scene with LiteSky keeps the lighter clouds all the time (PerfLab lite=0 turns them off to compare)
            if (lite || LiteOverride < 0 && Current.LiteSky) Shader.EnableKeyword("TUNDU_LITE");
            else Shader.DisableKeyword("TUNDU_LITE");
            SportHud.LiteOutlines = lite;
        }

        /// <summary>Back to the scene's own frame rate (idle or not), after something else set one (PerfLab).</summary>
        public static void RestoreFps() => Application.targetFrameRate = _appliedFps = SceneFps;

        /// <summary>The scene's frame rate now: resting, idle or struggling, or its own.</summary>
        static int SceneFps => Resting && RestFpsNow > 0 ? RestFpsNow : Idle || Struggling ? IdleFps : Current.Fps;

        sealed class IdleWatch : MonoBehaviour
        {
            void Update()
            {
                if (_volumesLater) StillVolumes();
                float now = Time.unscaledTime;
                WatchResolution(now);
                bool body = MotionSystem.Instance != null && MotionSystem.Instance.ActiveBody != null;
                if (body) _lastPresent = now;
                if (body && Current.BodyKeepsFps) _lastActive = now;
                WatchRest(now);
                // a frame rate set by someone else (PerfLab) is left alone
                if (FpsSetElsewhere || Application.targetFrameRate != _appliedFps) return;
                if (Current.Fps > IdleFps)
                {
                    bool idle = now - _lastActive > IdleAfter;
                    if (idle != Idle)
                    {
                        Idle = idle;
                        ResetWindow(now);
                    }
                    if (!Idle && !Resting) WatchPace(now);
                }
                int fps = SceneFps;
                if (fps != _appliedFps) Application.targetFrameRate = _appliedFps = fps;
            }

            /// <summary>Nobody there (<see cref="RestAfter"/>): the scene's <see cref="Settings.RestFps"/>, later the music
            /// rests too; anyone back, both come back.</summary>
            static void WatchRest(float now)
            {
                float away = now - Mathf.Max(_lastActive, _lastPresent);
                int rate = RestFpsNow;
                bool resting = rate > 0 && !RestOff && away > RestAfter;
                if (resting != Resting)
                {
                    Resting = resting;
                    Debug.Log($"[BoxGraphics] {SceneManager.GetActiveScene().name}: " +
                              (resting ? $"nobody for {RestAfter:0} s, resting at {rate} fps" : rate > 0 ? "someone's back" : "the game goes on"));
                }
                GameAudio.Rest(resting && !AudioRestOff && away > RestAfter + AudioRestAfter);
            }

            /// <summary>At 60: can its frames keep up? (<see cref="Struggling"/>)</summary>
            static void WatchPace(float now)
            {
                if (Struggling)
                {
                    if (now < _struggleUntil) return;
                    Struggling = false;   // try 60 again
                    ResetWindow(now);
                    return;
                }
                if (now < _windowStart) return;   // (the scene has only just loaded)
                _windowFrames++;
                if (Time.unscaledDeltaTime > 1.25f / _appliedFps) _windowLate++;
                if (now - _windowStart < StruggleWindow) return;
                if (_windowFrames > 0 && (float)_windowLate / _windowFrames > StruggleShare)
                {
                    Struggling = true;
                    float wait = StruggleRetry * (1 << Mathf.Min(_struggles, 3));
                    _struggles++;
                    _struggleUntil = now + wait;
                    Debug.Log($"[BoxGraphics] {SceneManager.GetActiveScene().name}: {_windowLate} of {_windowFrames} frames late at {_appliedFps} fps: {IdleFps} for {wait:0} s");
                }
                else _struggles = 0;   // it kept up: the next struggle waits the shortest again
                ResetWindow(now);
            }

            static void ResetWindow(float now)
            {
                _windowStart = now;
                _windowFrames = _windowLate = 0;
            }
        }
    }
}
