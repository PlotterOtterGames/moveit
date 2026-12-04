using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// A player's chibi at the fair (the Lunapark! rework of 2026-11-22: the booths are 3D now, and the player is their
    /// chibi instead of the camera picture): posed from the player's body every frame. Facing the camera it is a mirror
    /// (the player's left arm moves the chibi's right one, on the same side of the screen); with its back to the camera
    /// (Koshi!'s machine) the sides are its own. Arms follow the player's arms by their angles (the chibi's are short: a
    /// raised arm is a raised arm) or reach for a point (Godit!'s mallets, Fruta!'s blades); the body leans with the
    /// shoulders, slides with the hips, squats, opens its legs (Muri!'s shapes); the face reacts.
    /// </summary>
    public sealed class ArcadeAvatar
    {
        /// <summary>The chibis' arms are a third longer at the fair (their upper arm bones scaled, the whole arm and mitten
        /// with them): the kit's are shorter than its head is wide, so a Y or arms up went into the head (Muri!'s shapes,
        /// 2026-11-22), and every booth's reach was short.</summary>
        public const float ArmScale = 1.4f;
        public const float UpperArm = 0.145f * ArmScale, Forearm = 0.193f * ArmScale;

        public readonly Chibi Chibi;
        public readonly Transform Root;
        /// <summary>Facing the camera (a mirror) or its back to it.</summary>
        public bool Front = true;
        /// <summary>Where its feet stand when the player stands where they started.</summary>
        public Vector3 Home;
        /// <summary>Metres the chibi slides for a torso length the player's hips move sideways.</summary>
        public float SideScale = 0.6f;
        /// <summary>Metres the booth moves the chibi sideways on its own (Godit!: toward where its mallets reach).</summary>
        public float Nudge;
        /// <summary>The booth moves the root itself (a fall into the pool).</summary>
        public bool Held;

        Chibi.Face _face = Chibi.Face.Smile;
        float _faceUntil, _bob, _walk, _lean;
        Vector3 _lastRoot;
        readonly float[] _thigh = new float[2];

        public ArcadeAvatar(Transform parent, ChibiLook look, string name)
        {
            Chibi = Chibi.Create(name, look, parent);
            Root = Chibi.transform;
            // big on the screen in the booths: lit per pixel, the boxers cost Superboks! 12-15 % of the box's frame
            Chibi.VertexLit = true;
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("UpperArm")) t.localScale = Vector3.one * ArmScale;
        }

        public void Show(bool on)
        {
            if (Root != null && Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on);
        }

        /// <summary>The chibi's arm (0 = its left) that the player's <paramref name="playerSide"/> arm moves.</summary>
        public int ChibiSide(int playerSide) => Front ? 1 - playerSide : playerSide;

        Vector3 Out => Front ? Vector3.back : Vector3.forward;

        /// <summary>Puts it at <paramref name="feet"/>, facing the camera or away.</summary>
        public void Place(Vector3 feet)
        {
            Root.SetPositionAndRotation(feet, Quaternion.Euler(0f, Front ? 180f : 0f, 0f));
        }

        /// <summary>
        /// Poses the whole chibi from <paramref name="body"/> (stage units): the root at <see cref="Home"/> moved by the
        /// hips, the lean, the legs, and the arms by their angles unless <paramref name="arms"/> is false (the booth reaches
        /// them itself after this). No body: it stands and breathes.
        /// </summary>
        public void Mirror(StageBody body, float dt, bool arms = true, bool moveWithHips = true)
        {
            Chibi.ResetPose();
            UpdateFace();
            _bob += dt;
            if (body == null || !body.Present)
            {
                if (!Held) Place(Home + Vector3.up * (Mathf.Sin(_bob * 2.2f) * 0.006f));
                Hang(0);
                Hang(1);
                return;
            }
            var hips = body.Hips;
            float squat = Mathf.Clamp01((-hips.y - 0.12f) / 0.45f);
            float drop = 0f;
            for (int s = 0; s < 2; s++)
            {
                int c = ChibiSide(s);
                var hip = body[s == 0 ? Part.LeftHip : Part.RightHip];
                var knee = body[s == 0 ? Part.LeftKnee : Part.RightKnee];
                bool seen = body.Sees(s == 0 ? Part.LeftKnee : Part.RightKnee);
                // the leg's angle out from straight down, on the screen (+ outward from the body's middle)
                float dx = (knee.x - hip.x) * (s == 0 ? -1f : 1f), dy = hip.y - knee.y;
                float outward = seen && dy > 0.05f ? Mathf.Clamp(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg - 8f, -10f, 50f) : 0f;
                _thigh[s] = Mathf.Lerp(_thigh[s], outward, 1f - Mathf.Exp(-dt / 0.08f));
                if (squat > 0.02f)
                {
                    Chibi.BendLeg(c, 75f * squat, 125f * squat);
                    drop = Mathf.Max(drop, Chibi.LegDrop(75f * squat, 125f * squat));
                }
                else if (Mathf.Abs(_thigh[s]) > 3f) Chibi.FlyLeg(c, 0f, 0f, _thigh[s], 0f);
            }
            // the lean: the shoulders' tilt on the screen, the chibi's shoulders tilted the same way on the screen
            var ls = body[Part.LeftShoulder];
            var rs = body[Part.RightShoulder];
            float tilt = Mathf.Atan2(rs.y - ls.y, rs.x - ls.x) * Mathf.Rad2Deg;
            _lean = Mathf.Lerp(_lean, Mathf.Clamp(tilt, -35f, 35f), 1f - Mathf.Exp(-dt / 0.06f));
            Chibi.TurnSpine(0f, 0f, Front ? _lean : -_lean);
            if (!Held)
            {
                float x = (moveWithHips ? hips.x * SideScale : 0f) + Nudge;
                var at = Home + new Vector3(x, -drop, 0f);
                // a little walk when it slides (steps from the hips)
                float speed = dt > 0f ? (at - _lastRoot).magnitude / dt : 0f;
                _lastRoot = at;
                _walk += dt * Mathf.Clamp(speed * 9f, 0f, 14f);
                if (speed > 0.25f && squat < 0.02f)
                {
                    float swing = Mathf.Sin(_walk) * Mathf.Clamp01(speed / 1.2f) * 28f;
                    Chibi.SwingLeg(0, swing);
                    Chibi.SwingLeg(1, -swing);
                }
                Place(at);
            }
            // the head follows the head a little
            var head = body[Part.Head] - body.Shoulders;
            Chibi.TurnHead(Mathf.Clamp(head.x * (Front ? -25f : 25f), -20f, 20f), 0f);
            if (arms)
                for (int s = 0; s < 2; s++) ArmFromBody(body, s);
        }

        /// <summary>After <see cref="Mirror"/>: the upper body bowed forward <paramref name="pitch"/> degrees and leaned a
        /// further <paramref name="roll"/> degrees on the screen (+ = toward the screen's left), on top of the player's own
        /// lean (Godit!'s reach over the cabinet).</summary>
        public void Bow(float pitch, float roll = 0f)
        {
            float r = _lean + roll;
            Chibi.TurnSpine(0f, pitch, Front ? r : -r);
        }

        /// <summary>The player's arm <paramref name="side"/> (0 = their left) onto the chibi by its two angles.</summary>
        public void ArmFromBody(StageBody body, int side)
        {
            var shoulder = side == 0 ? Part.LeftShoulder : Part.RightShoulder;
            var elbow = side == 0 ? Part.LeftElbow : Part.RightElbow;
            var hand = side == 0 ? Part.LeftHand : Part.RightHand;
            int c = ChibiSide(side);
            if (!body.Sees(elbow) || !body.Sees(hand) || !body.Sees(shoulder))
            {
                Hang(c);
                return;
            }
            var up = body[elbow] - body[shoulder];
            var fore = body[hand] - body[elbow];
            if (up.sqrMagnitude < 1e-6f || fore.sqrMagnitude < 1e-6f)
            {
                Hang(c);
                return;
            }
            up = Splayed(up, side == 0);
            fore = Splayed(fore, side == 0);
            // on the screen's plane, a little out of the body toward where it faces (arms in front, not through it)
            // (a little: arms going up stay beside the big head, not in front of the face)
            var u = (new Vector3(up.x, up.y, 0f).normalized + Out * 0.08f).normalized;
            var f = (new Vector3(fore.x, fore.y, 0f).normalized + Out * 0.12f).normalized;
            var s = Chibi.Shoulder(c);
            Chibi.ReachArm(c, s + u * UpperArm + f * Forearm, u);
        }

        /// <summary>
        /// A raised arm drawn splayed out (degrees from hanging down, outward positive, as <see cref="Geo.Limb"/>): the
        /// chibi's arms are shorter than its head is wide, so an arm straight up or in a Y stayed inside the head's outline
        /// and Muri!'s holes for those poses were just the head (seen on the box, 2026-11-22). Up to 110 degrees as it is,
        /// 110-180 squeezed into 110-135 (straight up shows 45 degrees out, a Y ~124), over the head (past 180) turned the
        /// same way from there. The chibi and Muri!'s holes both use it (the chibi fits its own hole); the rules check the
        /// player's real angles, the HUD's figure shows the human pose.
        /// </summary>
        public static float Splay(float degrees)
        {
            if (degrees < -90f) degrees += 360f;
            if (degrees <= 110f) return degrees;
            if (degrees <= 180f) return 110f + (degrees - 110f) * 0.36f;
            return 135.2f + (degrees - 180f);
        }

        /// <summary><paramref name="dir"/> (on the screen, the player's <paramref name="left"/> arm) with <see cref="Splay"/>
        /// applied, its length kept.</summary>
        public static Vector2 Splayed(Vector2 dir, bool left)
        {
            float outward = dir.x * (left ? -1f : 1f);
            float degrees = Mathf.Atan2(outward, -dir.y) * Mathf.Rad2Deg;
            return Geo.Limb(left, Splay(degrees)) * dir.magnitude;
        }

        /// <summary>The player's <paramref name="side"/> arm reaching for <paramref name="target"/> (world), the elbow toward
        /// <paramref name="pole"/>.</summary>
        public void Reach(int side, Vector3 target, Vector3 pole) => Chibi.ReachArm(ChibiSide(side), target, pole);

        /// <summary>An arm hanging a little out (the chibi's own side).</summary>
        public void Hang(int chibiSide)
        {
            var s = Chibi.Shoulder(chibiSide);
            var side = Root.right * (chibiSide == 0 ? -1f : 1f);
            Chibi.ReachArm(chibiSide, s + Vector3.down * 0.42f + side * 0.12f + Root.forward * 0.04f, side + Root.forward * 0.2f);
        }

        /// <summary>Both arms up (a cheer), the face happy.</summary>
        public void ArmsUp(float wave)
        {
            for (int c = 0; c < 2; c++)
            {
                var s = Chibi.Shoulder(c);
                var side = Root.right * (c == 0 ? -1f : 1f);
                var dir = (Vector3.up * 1.0f + side * 0.45f + Root.forward * 0.15f).normalized;
                Chibi.ReachArm(c, s + dir * 0.42f + side * Mathf.Sin(wave + c * Mathf.PI) * 0.05f, side);
            }
        }

        public void Feel(Chibi.Face face, float seconds)
        {
            _face = face;
            _faceUntil = Time.time + seconds;
            Chibi.SetFace(face);
        }

        void UpdateFace()
        {
            if (_face != Chibi.Face.Smile && Time.time > _faceUntil)
            {
                _face = Chibi.Face.Smile;
                Chibi.SetFace(_face);
            }
        }

        public Vector3 HeadPosition => Chibi.HeadPosition;

        public void Destroy()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
        }
    }
}
