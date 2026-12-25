using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MoveIt.Games
{
    /// <summary>The way in and out of a game, and its pause: the same everywhere.</summary>
    public static class GameNavigation
    {
        public const string MenuScene = "Menu";

        /// <summary>The scene on its way (the curtain falls, then it loads), or null.</summary>
        public static string GoingTo { get; private set; }
        /// <summary>The curtain is down: the scene may change. Set by the shell's screen; without one it changes at once.</summary>
        public static bool HasCurtain;
        static AsyncOperation _loading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            GoingTo = null;
            HasCurtain = false;
            _loading = null;
            SceneManager.sceneLoaded -= Arrived;
            SceneManager.sceneLoaded += Arrived;
        }

        static void Arrived(Scene scene, LoadSceneMode mode)
        {
            GoingTo = null;
            _loading = null;
        }

        /// <summary>
        /// Call first in a game's Update. True: do nothing in this frame (the game stands still, or its scene is being left).
        /// </summary>
        /// <param name="inPlay">A round is on. Back then asks (<see cref="GamePause"/>); on a title, where nothing would be lost, it goes home at once.</param>
        /// <param name="toTitle">The game's own way back to its title or menu; null: its scene is loaded again.</param>
        /// <param name="counts">Going on counts down first (not in games where nothing runs away).</param>
        public static bool HandleCommonKeys(bool inPlay = true, Action toTitle = null, bool counts = true)
        {
            var kb = Keyboard.current;
            if (kb != null && kb.lKey.wasPressedThisFrame && BuildKind.IsAdmin) CommonStrings.Albanian = !CommonStrings.Albanian;
            if (SceneManager.GetActiveScene().name == MenuScene) return false;
            if (GoingTo != null) return true;
            GamePause.Hear(inPlay, toTitle, counts);
            if (GamePause.Blocks) return true;
            bool home = HomeButton.Take();
            if (!home && !RemoteInput.BackNotBackspace) return false;
            if (inPlay)
            {
                GameAudio.Ui("ui_back", 0.7f);
                GamePause.Ask(GamePause.Reason.Asked, home);
            }
            else BackToMenu();
            return true;
        }

        public static bool BackToMenu()
        {
            if (!Application.CanStreamedLevelBeLoaded(MenuScene)) return false;
            GameAudio.Ui("ui_back");
            Go(MenuScene);
            return true;
        }

        /// <summary>To a scene, behind the curtain.</summary>
        public static void Go(string scene)
        {
            if (GoingTo != null) return;
            GoingTo = scene;
            if (!HasCurtain) CurtainDown();
        }

        /// <summary>The curtain is down (the shell's screen): the scene changes behind it.</summary>
        public static void CurtainDown()
        {
            if (GoingTo != null) _loading ??= SceneManager.LoadSceneAsync(GoingTo);
        }
    }

    /// <summary>
    /// The remote's Home button. The app is the box's home screen itself, so Android has nowhere else to go: it hands the running app the wish once more (a new intent of the kind HOME).
    /// <see cref="Look"/> after every return to the app notices that it is a new one.
    /// </summary>
    public static class HomeButton
    {
        static bool _pressed;
        static int _known;

        /// <summary>It was pressed since the last time somebody asked.</summary>
        public static bool Take()
        {
            bool was = _pressed;
            _pressed = false;
            return was;
        }

        /// <summary>As if it had been pressed (tests).</summary>
        public static void Press() => _pressed = true;

        /// <summary>As the app starts, and whenever it comes back to the front.</summary>
        public static void Look(bool first)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity.Call<AndroidJavaObject>("getIntent");
                if (intent == null) return;
                using var system = new AndroidJavaClass("java.lang.System");
                int now = system.CallStatic<int>("identityHashCode", intent);
                bool another = now != _known;
                _known = now;
                if (first || !another || !intent.Call<bool>("hasCategory", "android.intent.category.HOME")) return;
                _pressed = true;
                Debug.Log("[Home] the remote's Home button");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Home] {e.Message}");
            }
#endif
        }
    }
}
