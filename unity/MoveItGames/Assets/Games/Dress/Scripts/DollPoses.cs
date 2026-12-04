using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// The paper doll's routine while nobody is in front of the camera (2026-11-23, the console polish): she poses in the
    /// boutique like a model in a shop window: breathing and swaying, a hand on her hip, a wave, a three-quarter turn
    /// each way to show her outfit, the runway's star and heart. Key poses blended over half a second, on a loop of ~26 s.
    /// Joints in the camera picture's space like the player's (y up), and her turn (radians) for the rig: the clothes
    /// wrap round her as round a turning player. Never more than ~35 degrees: the doll's face is part of her head's art,
    /// a turn past a profile would show it on the back. No engine objects (tools/logic-tests).
    /// </summary>
    public static class DollPoses
    {
        /// <summary>A key pose: each arm by two angles from hanging straight down (radians; the upper arm outward +, the
        /// forearm's own direction), the turn, the head's tilt, the hips' sideways shift (torso lengths).</summary>
        public struct Key
        {
            public float LUpper, LFore, RUpper, RFore, Yaw, Tilt, Hips, Wave;

            public static Key Lerp(Key a, Key b, float t) => new Key
            {
                LUpper = Mathf.Lerp(a.LUpper, b.LUpper, t), LFore = Mathf.Lerp(a.LFore, b.LFore, t),
                RUpper = Mathf.Lerp(a.RUpper, b.RUpper, t), RFore = Mathf.Lerp(a.RFore, b.RFore, t),
                Yaw = Mathf.Lerp(a.Yaw, b.Yaw, t), Tilt = Mathf.Lerp(a.Tilt, b.Tilt, t), Hips = Mathf.Lerp(a.Hips, b.Hips, t),
                Wave = Mathf.Lerp(a.Wave, b.Wave, t),
            };
        }

        static readonly Key Rest = new Key { LUpper = 0.14f, LFore = 0.1f, RUpper = 0.14f, RFore = 0.1f };
        static readonly Key HipRight = new Key { LUpper = 0.14f, LFore = 0.08f, RUpper = 0.78f, RFore = -1.3f, Tilt = 0.08f, Hips = 0.05f };
        static readonly Key HipLeft = new Key { LUpper = 0.78f, LFore = -1.3f, RUpper = 0.14f, RFore = 0.08f, Tilt = -0.08f, Hips = -0.05f };
        static readonly Key TurnLeft = new Key { LUpper = 0.1f, LFore = 0.05f, RUpper = 0.78f, RFore = -1.3f, Yaw = -0.6f, Tilt = -0.05f };
        static readonly Key TurnRight = new Key { LUpper = 0.78f, LFore = -1.3f, RUpper = 0.1f, RFore = 0.05f, Yaw = 0.6f, Tilt = 0.05f };
        static readonly Key Wave = new Key { LUpper = 0.14f, LFore = 0.1f, RUpper = 2.35f, RFore = 2.85f, Tilt = 0.1f, Wave = 1f };
        static readonly Key Star = new Key { LUpper = 2.3f, LFore = 2.45f, RUpper = 2.3f, RFore = 2.45f, Hips = 0f };
        static readonly Key Heart = new Key { LUpper = 2.62f, LFore = 4.25f, RUpper = 2.62f, RFore = 4.25f, Tilt = 0.06f };
        static readonly Key Bow = new Key { LUpper = 0.45f, LFore = -0.9f, RUpper = 0.45f, RFore = -0.9f, Tilt = -0.05f };

        /// <summary>The loop: (pose, seconds held after blending in).</summary>
        static readonly (Key key, float hold)[] Routine =
        {
            (Rest, 2.6f), (HipRight, 2.2f), (Rest, 0.8f), (TurnLeft, 1.8f), (Rest, 0.5f), (TurnRight, 1.8f), (Rest, 1.2f),
            (Wave, 2.4f), (Rest, 1.0f), (Star, 1.8f), (Rest, 0.6f), (HipLeft, 2.0f), (Rest, 0.8f), (Heart, 1.8f), (Bow, 1.2f),
        };

        const float Blend = 0.55f;

        public static float Length
        {
            get
            {
                float total = 0f;
                foreach (var (_, hold) in Routine) total += hold + Blend;
                return total;
            }
        }

        /// <summary>The pose at <paramref name="time"/> seconds into the loop.</summary>
        public static Key At(float time)
        {
            float t = Mathf.Repeat(time, Length);
            for (int i = 0; i < Routine.Length; i++)
            {
                var (key, hold) = Routine[i];
                var previous = Routine[(i + Routine.Length - 1) % Routine.Length].key;
                if (t < Blend)
                {
                    float k = t / Blend;
                    return Key.Lerp(previous, key, k * k * (3f - 2f * k));
                }
                t -= Blend;
                if (t < hold) return key;
                t -= hold;
            }
            return Rest;
        }

        /// <summary>
        /// The doll's joints at <paramref name="time"/> (camera picture space, y up), her shoulders' middle at
        /// <paramref name="center"/>, a torso <paramref name="t"/> long. Returns her turn (radians, for the rig).
        /// </summary>
        public static float Joints(Vector2 center, float t, float time, Vector2[] joints, float[] visibility)
        {
            var k = At(time);
            float sway = Mathf.Sin(time * 1.4f) * 0.025f + k.Hips, breathe = Mathf.Sin(time * 2.1f) * 0.012f;
            float swing = Mathf.Sin(time * 1.4f + 0.6f) * 0.04f;
            float tilt = Mathf.Sin(time * 0.9f) * 0.04f + k.Tilt;
            float cos = Mathf.Cos(k.Yaw);
            // template units: x to the screen's right, y down; the body's width foreshortened by the turn
            Vector2 P(float x, float y) => center + new Vector2((x * cos + sway * (1f - y * 0.2f)) * t, -(y - breathe * (y < 0.5f ? 1f : 0f)) * t);
            Vector2 ls = P(-0.40f, 0f), rs = P(0.40f, 0f);
            Set(Joint.LeftShoulder, ls);
            Set(Joint.RightShoulder, rs);
            Arm(Joint.LeftElbow, Joint.LeftWrist, ls, -1f, k.LUpper + swing, k.LFore + swing * 1.6f, 0f);
            Arm(Joint.RightElbow, Joint.RightWrist, rs, 1f, k.RUpper + swing, k.RFore + swing * 1.6f, k.Wave * Mathf.Sin(time * 9f) * 0.35f);
            Set(Joint.LeftHip, P(-0.24f, 1.0f));
            Set(Joint.RightHip, P(0.24f, 1.0f));
            Set(Joint.LeftKnee, P(-0.25f, 1.92f));
            Set(Joint.RightKnee, P(0.25f, 1.92f));
            Set(Joint.LeftAnkle, P(-0.25f, 2.85f));
            Set(Joint.RightAnkle, P(0.25f, 2.85f));
            // the head: points on a ball (eyes 25 degrees either side, ears at the sides), turned with the body
            Vector2 head = P(0f, -0.47f);
            float c = Mathf.Cos(tilt), s = Mathf.Sin(tilt);
            Vector2 H(float x, float y)
            {
                Vector2 d = new Vector2(x * t, -(y + 0.47f) * t);
                return head + new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
            }
            float eye = 0.442f;
            Set(Joint.Nose, H(0.205f * Mathf.Sin(k.Yaw), -0.38f));
            Set(Joint.LeftEye, H(0.15f * Mathf.Sin(-eye + k.Yaw), -0.47f));
            Set(Joint.RightEye, H(0.15f * Mathf.Sin(eye + k.Yaw), -0.47f));
            Set(Joint.LeftEar, H(-0.15f * cos, -0.43f));
            Set(Joint.RightEar, H(0.15f * cos, -0.43f));
            return k.Yaw;

            void Arm(Joint elbow, Joint wrist, Vector2 shoulder, float side, float upper, float fore, float wave)
            {
                // angles from hanging straight down, outward positive; y down in template units, so up on the screen is +
                Vector2 Dir(float a) => new Vector2(side * Mathf.Sin(a) * t, Mathf.Cos(a) * t * -1f);
                Vector2 e = shoulder + Dir(upper) * 0.64f;
                Set(elbow, e);
                Set(wrist, e + Dir(fore + wave) * 0.56f);
            }

            void Set(Joint j, Vector2 p)
            {
                joints[(int)j] = p;
                visibility[(int)j] = 1f;
            }
        }
    }
}
