using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// The referee (2026-11-19 overhaul): a chibi in a striped shirt and a bow tie (<see cref="BoxingLooks.Referee"/>,
    /// the low-detail model lit per vertex), part of the fight like Wii Sports Club's: he watches from the side (at the
    /// screen's right, clear of the opponent; the side shots look from the other side); a knockdown, and he walks over to
    /// whoever is down and counts with his arm, one swing a number; at the end he points up at the winner.
    /// Everything he does comes from the bout's state and its events (<see cref="Follow"/>, <see cref="Count"/>).
    /// </summary>
    public sealed class RefereeView : MonoBehaviour
    {
        Chibi _chibi;
        Vector3 _pos, _target;
        float _facing, _wantFacing, _walk, _time, _countAt = -10f;
        float _arms;   // 0 at his sides .. 1 the winner's arm up (pointing)
        int _winner = -1;

        /// <summary>Where he watches from: the opponent's left, our right. (Between the boxers for the bell he stood in
        /// front of one of them in every shot.)</summary>
        public static readonly Vector3 Watch = new Vector3(1.72f, 0f, 1.25f);
        /// <summary>Where he watches a round from: by the ropes on our right, level with the boxers, just outside the
        /// fight's camera (2026-12-14: nothing on the screen but the two boxers; he comes in for a count).</summary>
        public static readonly Vector3 RoundWatch = new Vector3(2.0f, 0f, -0.35f);

        /// <summary>Where he stands at the end, from the hero's feet: behind its right shoulder, in the winner's shot beside
        /// it (<see cref="BoxingGame"/>'s WinnerShot) and never between it and the camera.</summary>
        public static readonly Vector3 EndSpot = new Vector3(0.7f, 0f, -0.55f);

        public static RefereeView Create(Transform parent, float ringHeight)
        {
            var go = new GameObject("Referee");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<RefereeView>();
            view._chibi = Chibi.Create("Chibi", BoxingLooks.Referee(), go.transform);
            if (view._chibi != null)
            {
                view._chibi.transform.localScale = Vector3.one * 0.95f;
                view._chibi.Low = true;
                view._chibi.VertexLit = true;
            }
            view._pos = view._target = Watch + Vector3.up * ringHeight;
            view._facing = view._wantFacing = -110f;
            go.transform.localPosition = view._pos;
            return view;
        }

        /// <summary>A number of the count: his arm swings down once.</summary>
        public void Count() => _countAt = _time;

        /// <summary>The fight is over: he points at <paramref name="fighter"/> (0 the hero, 1 the opponent).</summary>
        public void Winner(int fighter) => _winner = fighter;

        /// <summary>A new fight: back to his place, no winner.</summary>
        public void Reset(float ringHeight)
        {
            _winner = -1;
            _pos = _target = Watch + Vector3.up * ringHeight;
            transform.localPosition = _pos;
        }

        /// <summary>Where to be and what to do now: <paramref name="bout"/> (null = between fights: at his place), the
        /// hero's and the opponent's places on the canvas (their feet, local to the stage).</summary>
        public void Follow(Bout bout, Vector3 hero, Vector3 foe, float ringHeight, float dt)
        {
            _time += dt;
            var ring = Vector3.up * ringHeight;
            Vector3 lookAt = (hero + foe) * 0.5f;
            if (bout == null) _target = Watch + ring;
            else if (bout.Phase == BoutPhase.Down)
            {
                // beside whoever is down, toward the screen's right so the count shows
                var down = bout.DownFighter == 0 ? hero : foe;
                _target = down + new Vector3(0.95f, 0f, bout.DownFighter == 0 ? 0.15f : -0.15f);
                _target.y = ringHeight;
                lookAt = down;
            }
            else if (bout.Phase == BoutPhase.Over && _winner >= 0)
            {
                _target = hero + EndSpot;
                _target.y = ringHeight;
                lookAt = _winner == 0 ? hero : foe;
            }
            else
            {
                // watching: a slow shuffle round his place, out of the fight's picture while they box
                bool round = bout.Phase is BoutPhase.Fighting or BoutPhase.Starting;
                _target = (round ? RoundWatch : Watch) + ring + new Vector3(Mathf.Sin(_time * 0.37f) * (round ? 0.06f : 0.16f), 0f, Mathf.Sin(_time * 0.23f) * 0.22f);
            }
            var move = _target - _pos;
            move.y = 0f;
            float step = Mathf.Min(move.magnitude, 1.7f * dt);
            bool walking = move.magnitude > 0.05f;
            if (walking) _pos += move.normalized * step;
            _pos.y = ringHeight;
            _walk = Mathf.MoveTowards(_walk, walking ? 1f : 0f, dt * 4f);
            var to = lookAt - _pos;
            if (walking && move.magnitude > 0.4f) to = move;
            if (to.sqrMagnitude > 1e-4f) _wantFacing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _facing = Mathf.MoveTowardsAngle(_facing, _wantFacing, 360f * dt);
            transform.localPosition = _pos + Vector3.up * (Mathf.Abs(Mathf.Sin(_time * 9f)) * 0.025f * _walk);
            transform.localRotation = Quaternion.Euler(0f, _facing, 0f);
            _arms = Mathf.MoveTowards(_arms, bout != null && bout.Phase == BoutPhase.Over && _winner >= 0 && !walking ? 1f : 0f, dt * 2.5f);
            Pose(bout, dt);
        }

        void Pose(Bout bout, float dt)
        {
            if (_chibi == null) return;
            _chibi.ResetPose();
            float swing = Mathf.Sin(_time * 9f) * 28f * _walk;
            _chibi.SwingLeg(0, swing);
            _chibi.SwingLeg(1, -swing);
            bool counting = bout != null && bout.Phase == BoutPhase.Down;
            // leaning over whoever is down while he counts
            _chibi.TurnSpine(0f, counting ? 16f : 0f, 0f);
            _chibi.TurnHead(0f, counting ? 12f : 0f);
            var t = transform;
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                var shoulder = _chibi.Shoulder(s);
                // at his sides, swinging as he walks
                var hand = shoulder + t.TransformDirection(new Vector3(side * 0.12f, -0.36f, 0.04f + Mathf.Sin(_time * 9f + s * Mathf.PI) * 0.1f * _walk));
                if (counting && s == 1)
                {
                    // the count: his right arm up, then down at the boxer on the canvas, once a number
                    float u = Mathf.Clamp01((_time - _countAt) / 0.45f);
                    var up = shoulder + t.TransformDirection(new Vector3(0.12f, 0.42f, 0.1f));
                    var down = shoulder + t.TransformDirection(new Vector3(0.06f, -0.22f, 0.36f));
                    hand = u < 1f ? Vector3.Lerp(up, down, u * u * (3f - 2f * u)) : up;
                }
                if (_arms > 0.01f && s == 1)
                    hand = Vector3.Lerp(hand, shoulder + t.TransformDirection(new Vector3(0.1f, 0.48f, 0.12f)), _arms);
                _chibi.ReachArm(s, hand, t.TransformDirection(new Vector3(side * 0.6f, -1f, -0.2f)));
            }
            _chibi.SetFace(counting ? Chibi.Face.Sad : _winner >= 0 ? Chibi.Face.Happy : Chibi.Face.Smile);
        }

        // ------------------------------------------------------------------ the coach (the trainings, 2026-12-07)

        /// <summary>What one of the coach's arms does: 0 at his side, 1 an overhand throw (<see cref="U"/>: 0 .. 1 the
        /// wind-up, the arm drawn back and up; 1 .. 2 the throw and back), 2 holding a mitt with its hand at
        /// <see cref="Target"/> (world), 3 clapping, 4 a two-handed underhand lob (a bowling ball; <see cref="U"/> as for
        /// a throw).</summary>
        public struct CoachArm
        {
            public int Mode;
            public float U;
            public Vector3 Target;
        }

        /// <summary>The middle of one of his mittens (world): a ball in his hand.</summary>
        public Vector3 HandPosition(int side) => _chibi != null ? _chibi.HandCenter(side) : transform.position;

        /// <summary>
        /// The referee as the trainings' coach: he walks to <paramref name="spot"/> (local to the stage, the canvas's
        /// height) and faces <paramref name="lookAt"/> (the hero), his arms doing what <paramref name="left"/> and
        /// <paramref name="right"/> say (his own left and right: facing the hero, his left hand is on the screen's right),
        /// his face <paramref name="face"/>, his head shaking for <paramref name="shake"/> seconds (the mitts' "no").
        /// </summary>
        public void FollowCoach(Vector3 spot, Vector3 lookAt, CoachArm left, CoachArm right, Chibi.Face face, float shake, float dt)
        {
            _time += dt;
            _winner = -1;
            _arms = 0f;
            _target = spot;
            var move = _target - _pos;
            move.y = 0f;
            float step = Mathf.Min(move.magnitude, 2.2f * dt);
            bool walking = move.magnitude > 0.04f;
            if (walking) _pos += move.normalized * step;
            _pos.y = spot.y;
            _walk = Mathf.MoveTowards(_walk, walking ? 1f : 0f, dt * 4f);
            var to = lookAt - _pos;
            if (walking && move.magnitude > 0.4f) to = move;
            to.y = 0f;
            if (to.sqrMagnitude > 1e-4f) _wantFacing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _facing = Mathf.MoveTowardsAngle(_facing, _wantFacing, 360f * dt);
            transform.localPosition = _pos + Vector3.up * (Mathf.Abs(Mathf.Sin(_time * 9f)) * 0.025f * _walk);
            transform.localRotation = Quaternion.Euler(0f, _facing, 0f);
            if (_chibi == null) return;
            _chibi.ResetPose();
            float swing = Mathf.Sin(_time * 9f) * 28f * _walk;
            _chibi.SwingLeg(0, swing);
            _chibi.SwingLeg(1, -swing);
            var t = transform;
            float lean = 0f;
            for (int s = 0; s < 2; s++)
            {
                var arm = s == 0 ? left : right;
                float side = s == 0 ? -1f : 1f;
                var shoulder = _chibi.Shoulder(s);
                var rest = new Vector3(side * 0.12f, -0.36f, 0.06f + Mathf.Sin(_time * 9f + s * Mathf.PI) * 0.1f * _walk);
                Vector3 local = rest;
                Vector3? world = null;
                switch (arm.Mode)
                {
                    case 1:
                    {
                        // drawn back and up behind the shoulder, then thrown forward and back down
                        var back = new Vector3(side * 0.17f, 0.24f, -0.17f);
                        var forward = new Vector3(side * 0.03f, 0.1f, 0.4f);
                        float u = arm.U;
                        if (u <= 1f) local = Vector3.Lerp(rest, back, Ease(Mathf.Clamp01(u)));
                        else if (u <= 1.3f) local = Vector3.Lerp(back, forward, 1f - (1f - (u - 1f) / 0.3f) * (1f - (u - 1f) / 0.3f));
                        else local = Vector3.Lerp(forward, rest, Ease(Mathf.Clamp01((u - 1.3f) / 0.6f)));
                        lean += u <= 1f ? -8f * Ease(Mathf.Clamp01(u)) : u <= 1.3f ? 10f : 10f * (1f - Mathf.Clamp01((u - 1.3f) / 0.6f));
                        break;
                    }
                    case 4:
                    {
                        // a lob from between the knees: down and back, then up and out
                        var low = new Vector3(side * 0.05f, -0.42f, -0.06f);
                        var up = new Vector3(side * 0.05f, 0.08f, 0.38f);
                        float u = arm.U;
                        if (u <= 1f) local = Vector3.Lerp(rest, low, Ease(Mathf.Clamp01(u)));
                        else if (u <= 1.35f) local = Vector3.Lerp(low, up, Ease((u - 1f) / 0.35f));
                        else local = Vector3.Lerp(up, rest, Ease(Mathf.Clamp01((u - 1.35f) / 0.6f)));
                        lean += u <= 1f ? 14f * Ease(Mathf.Clamp01(u)) : 0f;
                        break;
                    }
                    case 2:
                        world = arm.Target;
                        break;
                    case 3:
                        local = new Vector3(-side * (0.015f + 0.07f * Mathf.Abs(Mathf.Sin(_time * 11f))), 0.02f, 0.26f);
                        break;
                }
                var hand = world ?? shoulder + t.TransformDirection(local);
                _chibi.ReachArm(s, hand, t.TransformDirection(new Vector3(side * 0.6f, -1f, -0.2f)));
            }
            _chibi.TurnSpine(0f, lean * 0.5f, 0f);
            float shook = Mathf.Clamp01(shake);
            _chibi.TurnHead(Mathf.Sin(_time * 24f) * 28f * shook, shook > 0f ? 6f : 0f);
            _chibi.SetFace(face);
        }

        static float Ease(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - 2f * u);
        }
    }
}
