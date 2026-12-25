using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// One camera (2026-12-25; what it does since 2026-12-17): behind a person's see-through boxer, a long lens low over the canvas, going a
    /// little with their lean and their duck, kicked and rolled by what hits them, rising over somebody who's down as the count goes on. Two
    /// people have one each, on either side of the ring, in their own half of the screen.
    /// </summary>
    public sealed class RingView
    {
        public const float FieldOfView = 30f;

        public readonly int Index;
        public readonly Camera Camera;
        Vector3 _eye, _kick, _kickTo;
        float _pitch, _roll, _rollTo, _shake, _downFor;
        bool _cut = true;

        public RingView(int index, Camera camera)
        {
            Index = index;
            Camera = camera;
            camera.cullingMask = RingFigure.Mask(index);
        }

        public Vector3 Eye => Camera.transform.position;

        /// <summary>Another picture: nothing of the last one goes on in it.</summary>
        public void Cut()
        {
            _cut = true;
            _kick = _kickTo = Vector3.zero;
            _roll = _rollTo = _shake = _downFor = 0f;
        }

        /// <summary>Pushed (in the camera's own directions), rolled over (degrees), shaken (metres).</summary>
        public void Push(Vector3 by) => _kickTo += by;
        public void Roll(float by) => _rollTo = Mathf.Clamp(_rollTo + by, -14f, 14f);
        public void Shake(float by) => _shake = Mathf.Max(_shake, by);

        /// <summary>Behind <paramref name="me"/>, <paramref name="them"/> ahead; <paramref name="lies"/>: where somebody lies whom it shouldn't
        /// lose from the picture.</summary>
        public void Bout(Fighter me, Fighter them, float speed, float real, Vector3? lies = null)
        {
            // measured on Wii's in Dolphin: 2.35 m behind the person's boxer, 1.3 m up, 30 degrees, looking 9 down, the other seen through its
            // head. While someone is down it rises slowly over the two of them as the count goes on.
            bool down = me.State != FighterState.Boxing || them.State != FighterState.Boxing;
            _downFor = down ? _downFor + real : 0f;
            float over = down ? 1f - Mathf.Exp(-Mathf.Max(0f, _downFor - 0.25f) * 1.25f) : 0f;
            float lean = me.Lean * RingStage.Across;
            // (when it's the person lying there, from further back: they lie nearest)
            var above = me.State != FighterState.Boxing ? new Vector3(0.04f, 3.25f, -4.75f) : new Vector3(0.04f, 3.15f, -3.55f);
            var eye = Vector3.Lerp(new Vector3(0.04f + lean * 0.42f, 1.30f - me.Down * 0.45f, -3.34f), above, over);
            float pitch = Mathf.Lerp(8.9f - me.Down * 4f, me.State != FighterState.Boxing ? 34f : 35f, over);
            if (lies.HasValue) eye.x += lies.Value.x * (Index == 1 ? -1f : 1f) * 1.02f * over;
            float ease = 1f - Mathf.Exp(-real * (down ? 6f : 14f));
            if (_cut) { _eye = eye; _pitch = pitch; }
            _eye = Vector3.Lerp(_eye, eye, ease);
            _pitch = Mathf.Lerp(_pitch, pitch, ease);
            // a blow kicks it and it swings back
            _kick = Vector3.Lerp(_kick, _kickTo, 1f - Mathf.Exp(-real * 40f));
            _roll = Mathf.Lerp(_roll, _rollTo, 1f - Mathf.Exp(-real * 40f));
            _kickTo *= Mathf.Exp(-real * 7f);
            _rollTo *= Mathf.Exp(-real * 3.2f);
            _shake *= Mathf.Exp(-real * 11f);
            float t = Time.unscaledTime;
            var shake = new Vector3(Mathf.Sin(t * 91f), Mathf.Sin(t * 113f + 1f), 0f) * (_shake * 1.3f);
            var turn = Quaternion.Euler(_pitch, -lean * 1.5f, 0f);
            // a slow moment draws you in a little
            float lens = Mathf.Lerp(FieldOfView - 2.5f, FieldOfView, speed);
            Film(_eye + _kick + turn * shake, turn * Quaternion.Euler(_kick.z * 20f, 0f, _roll), _cut ? lens : Mathf.Lerp(Camera.fieldOfView, lens, 1f - Mathf.Exp(-real * 12f)), Index == 1);
        }

        /// <summary><paramref name="round"/>: the same from the ring's other side.</summary>
        public void Film(Vector3 eye, Quaternion turn, float lens, bool round = false)
        {
            if (round)
            {
                eye = new Vector3(-eye.x, eye.y, -eye.z);
                turn = Quaternion.Euler(0f, 180f, 0f) * turn;
            }
            _cut = false;
            Camera.transform.SetPositionAndRotation(eye, turn);
            Camera.fieldOfView = lens;
        }

        public void Look(Vector3 eye, Vector3 at, float lens) => Film(eye, Quaternion.LookRotation(at - eye), lens);
    }
}
