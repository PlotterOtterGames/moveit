using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.LowLevel;

namespace MoveIt.Games
{
    /// <summary>
    /// Starts each frame on the box as late as it can be, so that the hands in it are as fresh as they can be
    /// (<see cref="PaceClock"/>; 2026-12-22). Unity's own frame pacing kept a finished frame ~50 ms in front of the screen
    /// (off since 2026-12-21, BoxBuild); without it a game that kept a steady 60 still had one more waiting all the time
    /// (28 ms from ready to shown where ~11 will do), and 30 fps games drifted against the screen's refreshes. The camera
    /// plugin (libtundupose, frame_pace.cpp) asks Android when each frame was ready, collected and shown. Android players
    /// only, and only where the driver says so; PerfLab's <c>pace=0</c> turns it off. The [Perf] line says what it's worth:
    /// how long a frame takes from its start to the screen (<see cref="Describe"/>).
    /// </summary>
    public static class FramePacer
    {
        /// <summary>PerfLab's pace=0: the frames start as Unity starts them (the times are still taken).</summary>
        public static bool Off;

        static readonly PaceClock Clock = new PaceClock();
        static readonly long[] Times = new long[4 * 32];
        static IntPtr _event;
        static int _number;
        static bool _dead;
        // since the last Describe
        static double _toScreen, _lay;
        static int _shown, _moves;
        // since the last SleepPerFrame
        static double _slept;
        static int _begun;

#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("tundupose")] static extern IntPtr tundu_pace_func();
        [DllImport("tundupose")] static extern int tundu_pace_state();
        [DllImport("tundupose")] static extern long tundu_pace_now();
        [DllImport("tundupose")] static extern void tundu_pace_begin(int number, long at);
        [DllImport("tundupose")] static extern int tundu_pace_shown([Out] long[] times, int most);
        [DllImport("tundupose")] static extern void tundu_pace_sleep(long until);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            try { _event = tundu_pace_func(); }
            catch (Exception e)   // (a libtundupose from before)
            {
                Debug.Log($"[FramePacer] Not here: {e.Message}");
                return;
            }
            double hz = Screen.currentResolution.refreshRateRatio.value;
            if (hz > 20) Clock.Refresh = 1e9 / hz;
            // before everything else in a frame, its time and the input included
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var systems = new PlayerLoopSystem[loop.subSystemList.Length + 1];
            systems[0] = new PlayerLoopSystem { type = typeof(FramePacer), updateDelegate = Begin };
            loop.subSystemList.CopyTo(systems, 1);
            loop.subSystemList = systems;
            PlayerLoop.SetPlayerLoop(loop);
        }

        static void Begin()
        {
            if (_dead) return;
            int state = tundu_pace_state();
            if (state == 0)
            {
                _dead = true;
                Debug.Log("[FramePacer] This device doesn't say when frames are shown: they start as Unity starts them");
                return;
            }
            int n = tundu_pace_shown(Times, Times.Length / 4);
            for (int i = 0; i < n; i++)
            {
                long begun = Times[4 * i], ready = Times[4 * i + 1], collected = Times[4 * i + 2], shown = Times[4 * i + 3];
                Clock.Shown(begun, ready, collected);
                _toScreen += (shown - begun) * 1e-6;
                _lay += (shown - ready) * 1e-6;
                _shown++;
            }
            long now = tundu_pace_now(), start = now;
            if (!Off && state > 0)
            {
                int fps = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60;
                int refreshes = Mathf.Max(1, Mathf.RoundToInt((float)(1e9 / Clock.Refresh / fps)));
                start = Clock.Next(now, refreshes);
                if (start > now)
                {
                    tundu_pace_sleep(start);
                    _slept += (start - now) * 1e-6;
                }
            }
            _begun++;
            _number = (_number + 1) & 0xFFFFFF;
            tundu_pace_begin(_number, start);
            GL.IssuePluginEvent(_event, _number);
        }
#endif

        /// <summary>What a frame's start was put off by on average since the last call, ms: Unity counts it as the main thread's
        /// work.</summary>
        public static double SleepPerFrame()
        {
            double each = _begun > 0 ? _slept / _begun : 0;
            _slept = 0;
            _begun = 0;
            return each;
        }

        /// <summary>For the [Perf] line: a frame's way from its start to the screen and how much of it it lay finished,
        /// since the last call; "" when unknown.</summary>
        public static string Describe()
        {
            if (_shown == 0) return "";
            string s = $"start to screen {_toScreen / _shown:0.0} ms (finished for {_lay / _shown:0.0} of it{(Off ? ", unpaced" : $", {Clock.Moves - _moves} moves")})";
            _toScreen = _lay = 0;
            _shown = 0;
            _moves = Clock.Moves;
            return s;
        }
    }
}
