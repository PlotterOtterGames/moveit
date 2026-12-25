using System;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MoveIt.Games
{
    /// <summary>
    /// A game that stands still, the same in all of them: the remote's Back or Home during a round, the box going to sleep, or the camera being pulled out. The world stops
    /// (<see cref="Time.timeScale"/>, every sound), the game's own Update does nothing (<see cref="GameNavigation.HandleCommonKeys"/> tells it so) and the shell shows a card over it
    /// (MoveIt.Shell.SystemScreen: go on, from the start, home). Going on counts down first where the player needs a moment to stand ready again.
    /// </summary>
    public static class GamePause
    {
        public enum Reason { None, Asked, Camera }

        /// <summary>A beat of the count before a game goes on, and how many there are.</summary>
        public const float Beat = 0.75f;
        public const int Beats = 3;

        public static Reason Why { get; private set; }
        /// <summary>The card is up.</summary>
        public static bool Open => Why != Reason.None;
        /// <summary>Seconds until the game goes on (0: it isn't counting).</summary>
        public static float Count { get; private set; }
        /// <summary>The remote's Home opened the card (or was pressed while it is up): "home" is the one to press then.</summary>
        public static bool WantsHome { get; private set; }

        /// <summary>The game must do nothing in this frame.</summary>
        public static bool Blocks => Open || Count > 0f || Time.frameCount <= _still;

        /// <summary>A round is on: leaving now would lose something. What the running game last said.</summary>
        public static bool InPlay { get; private set; }
        /// <summary>A game's scene is running (it asked in the last few frames).</summary>
        public static bool GameRuns => Time.frameCount - _heard <= 3;

        static int _still = -1, _heard = -10;
        static bool _counts, _frozen;
        static float _scale = 1f;
        static Action _toTitle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Clear();
            SceneManager.sceneLoaded -= NewScene;
            SceneManager.sceneLoaded += NewScene;
        }

        static void NewScene(Scene scene, LoadSceneMode mode) => Clear();

        static void Clear()
        {
            Why = Reason.None;
            Count = 0f;
            WantsHome = InPlay = false;
            _toTitle = null;
            _still = -1;
            _heard = -10;
            Thaw();
        }

        /// <summary>The running game, every frame.</summary>
        internal static void Hear(bool inPlay, Action toTitle, bool counts)
        {
            _heard = Time.frameCount;
            if (Blocks) return;
            InPlay = inPlay;
            _toTitle = toTitle;
            _counts = counts;
        }

        /// <summary>The card comes up and the world stops.</summary>
        public static void Ask(Reason why, bool home = false)
        {
            if (why == Reason.None) return;
            WantsHome = home;
            Count = 0f;
            Why = why;
            Freeze();
            Debug.Log($"[Pause] {SceneManager.GetActiveScene().name} stands still ({why}{(home ? ", Home" : "")})");
        }

        /// <summary>On with it: after the count in a round that needs one.</summary>
        public static void GoOn()
        {
            if (!Open) return;
            Why = Reason.None;
            WantsHome = false;
            _still = Time.frameCount;      // the key that said so isn't the game's
            if (_counts && InPlay) Count = Beat * Beats;
            else Thaw();
        }

        /// <summary>The game's own title or menu again: its own way there, or its scene from the start.</summary>
        public static void FromTheStart()
        {
            var way = _toTitle;
            Why = Reason.None;
            WantsHome = false;
            _still = Time.frameCount;
            if (way == null)
            {
                GameNavigation.Go(SceneManager.GetActiveScene().name);
                return;
            }
            Thaw();
            way();
        }

        /// <summary>The count goes on (the shell's screen, every frame).</summary>
        public static void Step(float dt)
        {
            if (Count <= 0f || Open) return;
            Count -= dt;
            if (Count > 0f) return;
            Count = 0f;
            _still = Time.frameCount;
            Thaw();
        }

        static void Freeze()
        {
            if (_frozen) return;
            _frozen = true;
            _scale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        static void Thaw()
        {
            if (!_frozen) return;
            _frozen = false;
            Time.timeScale = _scale;
            AudioListener.pause = false;
        }
    }
}
