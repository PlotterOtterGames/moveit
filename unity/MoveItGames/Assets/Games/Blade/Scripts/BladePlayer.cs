using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// One person playing: what their hands (or keys) do this frame. The camera's body goes through <see cref="BladeReader"/>: the sword
    /// they hold (<see cref="Held"/>), the guard and the sword's line (<see cref="Input"/>), the cuts just seen (<see cref="Cuts"/>) and
    /// the one still going on (<see cref="Current"/>). Without a camera the keys: G held = the guard (upright; ↑ level, → ← slanted),
    /// A D S W Q E cuts ← → ↓ ↑ ↙ ↘, Shift light, the remote's OK a chop; a second person: right Ctrl, J L K I U O.
    /// </summary>
    public sealed class BladePlayer
    {
        public readonly int Index;
        public readonly BladeReader Reader = new BladeReader();
        public readonly List<SeenCut> Cuts = new List<SeenCut>();
        public SeenCut? Current { get; private set; }
        public DuelInput Input;
        public SwordPose? Held { get; private set; }
        /// <summary>"camera", "keys" or "" (nobody yet).</summary>
        public string Source { get; private set; } = "";
        /// <summary>Not there: never seen, gone for a while, or only just stepping in.</summary>
        public bool Away { get; private set; }
        public float UnseenFor => Time.unscaledTime - _seenAt;
        /// <summary>Cuts the camera has read so far (tests).</summary>
        public int CameraCuts { get; private set; }

        const float LostAfter = 0.8f, StepsInFor = 0.7f;
        bool _byCamera;
        float _seenAt = -10f, _seenSince = -1f;

        public BladePlayer(int index) { Index = index; }

        public void Reset() { Reader.Reset(); Cuts.Clear(); Current = null; }

        /// <summary><paramref name="body"/>: whom the camera follows for this person (null = nobody); <paramref name="camera"/>: there is a
        /// camera at all; <paramref name="keys"/>: the letters count (off in menus where they would fight with nothing).</summary>
        public void Read(Body body, bool camera, float dt)
        {
            Cuts.Clear();
            Current = null;
            Held = null;
            Away = false;
            float clock = Time.unscaledTime;
            double now = Time.unscaledTimeAsDouble;
            bool seen = body != null && body.IsTracking;
            _byCamera |= seen || camera;
            if (_byCamera && KeyCut(out _)) _byCamera = seen;   // somebody plays on the keys after all
            if (seen)
            {
                if (_seenSince < 0f || clock - _seenAt > LostAfter) _seenSince = clock;
                _seenAt = clock;
                Away = clock - _seenSince < StepsInFor;
                Source = "camera";
                if (Reader.Read(body, now))
                {
                    Cuts.AddRange(Reader.Cuts);
                    CameraCuts += Reader.Cuts.Count;
                    Current = Reader.Current;
                }
                Input = new DuelInput { Guard = Reader.Guard, GuardAngle = Reader.GuardAngle, Hand = Reader.SwordAt, SwordAngle = Reader.SwordAngle, SwordShown = Reader.SwordShown };
                Held = Reader.PoseAt(now, dt);
                return;
            }
            if (_byCamera)
            {
                // lost for a moment: the sword stays where it was
                Source = "camera";
                Away = clock - _seenAt > LostAfter;
                Held = Reader.PoseAt(now, dt);
                return;
            }
            Source = "keys";
            Keys();
        }

        bool KeyCut(out Vector2 way)
        {
            way = Vector2.zero;
            var kb = Keyboard.current;
            if (kb == null) return false;
            bool one = Index == 0;
            if (kb[one ? Key.A : Key.J].wasPressedThisFrame) way = Vector2.left;
            else if (kb[one ? Key.D : Key.L].wasPressedThisFrame) way = Vector2.right;
            else if (kb[one ? Key.S : Key.K].wasPressedThisFrame) way = Vector2.down;
            else if (kb[one ? Key.Q : Key.U].wasPressedThisFrame) way = new Vector2(-1f, -1f);
            else if (kb[one ? Key.E : Key.O].wasPressedThisFrame) way = new Vector2(1f, -1f);
            else if (kb[one ? Key.W : Key.I].wasPressedThisFrame) way = Vector2.up;
            return way != Vector2.zero;
        }

        void Keys()
        {
            var kb = Keyboard.current;
            Input = DuelInput.Holding(new Vector2(0.3f, -0.4f), 60f);
            if (kb != null && kb[Index == 0 ? Key.G : Key.RightCtrl].isPressed)
            {
                float angle = 90f;
                if (kb.upArrowKey.isPressed) angle = 0f;
                else if (kb.rightArrowKey.isPressed) angle = 45f;
                else if (kb.leftArrowKey.isPressed) angle = 135f;
                Input = DuelInput.Guarding(angle);
            }
            bool light = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if (KeyCut(out var way)) Cuts.Add(new SeenCut { Cut = Cut.Of(way, light ? 6f : 14f), Hand = 1 });
            else if (Index == 0 && RemoteInput.Confirm) Cuts.Add(new SeenCut { Cut = Cut.Of(Vector2.down, 14f), Hand = 1 });
        }
    }
}
