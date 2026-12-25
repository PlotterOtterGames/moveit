using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Dress
{
    /// <summary>The doll's eyes and mouths: an object each in art/dress/wardrobe.blend ("doll.eyes open", "doll.mouth grin", ...).</summary>
    public enum DollEyes { Open, Shut, Happy }
    public enum DollMouth { Smile, Grin, Oh }

    /// <summary>
    /// The paper doll's routine while nobody is in front of the camera (2026-11-23, the console polish): she poses in the
    /// boutique like a model in a shop window: breathing and swaying, a hand on her hip, a wave, a three-quarter turn
    /// each way to show her outfit, the runway's star and heart. Key poses blended over half a second, on a loop of ~26 s.
    /// Joints in the camera picture's space like the player's (y up), and her turn (radians) for the rig: the clothes
    /// turn on her as on a turning player. She has a child's proportions (art/dress/doll.py): a bigger head, shorter arms and legs.
    /// Her body moves as one's does: the head goes first, the arms come a little after; her feet stay where they stand while her hips shift, the leg
    /// she isn't standing on goes easy at the knee. Her face goes with what she does (<see cref="Face"/>), and she blinks.
    /// No engine objects (tools/logic-tests).
    /// </summary>
    public static class DollPoses
    {
        /// <summary>A key pose: each arm by two angles from hanging straight down (radians; the upper arm outward +, the
        /// forearm's own direction), the turn, the head's tilt, the hips' sideways shift (torso lengths).</summary>
        public struct Key
        {
            public float LUpper, LFore, RUpper, RFore, Yaw, Tilt, Hips, Wave;
            public DollEyes Eyes;
            public DollMouth Mouth;

            public static Key Lerp(Key a, Key b, float t) => new Key
            {
                LUpper = Mathf.Lerp(a.LUpper, b.LUpper, t), LFore = Mathf.Lerp(a.LFore, b.LFore, t),
                RUpper = Mathf.Lerp(a.RUpper, b.RUpper, t), RFore = Mathf.Lerp(a.RFore, b.RFore, t),
                Yaw = Mathf.Lerp(a.Yaw, b.Yaw, t), Tilt = Mathf.Lerp(a.Tilt, b.Tilt, t), Hips = Mathf.Lerp(a.Hips, b.Hips, t),
                Wave = Mathf.Lerp(a.Wave, b.Wave, t), Eyes = t < 0.4f ? a.Eyes : b.Eyes, Mouth = t < 0.4f ? a.Mouth : b.Mouth,
            };
        }

        static readonly Key Rest = new Key { LUpper = 0.14f, LFore = 0.1f, RUpper = 0.14f, RFore = 0.1f };
        // a hand on the hip: the elbow well out, the hand ends at her side (not in front of her belly)
        static readonly Key HipRight = new Key { LUpper = 0.16f, LFore = 0.08f, RUpper = 0.88f, RFore = -0.78f, Tilt = 0.08f, Hips = 0.07f };
        static readonly Key HipLeft = new Key { LUpper = 0.88f, LFore = -0.78f, RUpper = 0.16f, RFore = 0.08f, Tilt = -0.08f, Hips = -0.07f };
        static readonly Key TurnLeft = new Key { LUpper = 0.12f, LFore = 0.05f, RUpper = 0.88f, RFore = -0.78f, Yaw = -0.6f, Tilt = -0.05f, Hips = 0.03f };
        static readonly Key TurnRight = new Key { LUpper = 0.88f, LFore = -0.78f, RUpper = 0.12f, RFore = 0.05f, Yaw = 0.6f, Tilt = 0.05f, Hips = -0.03f };
        static readonly Key Wave = new Key { LUpper = 0.16f, LFore = 0.1f, RUpper = 2.30f, RFore = 2.80f, Tilt = 0.10f, Hips = -0.03f, Wave = 1f, Mouth = DollMouth.Grin };
        static readonly Key Star = new Key { LUpper = 2.3f, LFore = 2.45f, RUpper = 2.3f, RFore = 2.45f, Eyes = DollEyes.Happy, Mouth = DollMouth.Grin };
        static readonly Key Heart = new Key { LUpper = 2.86f, LFore = 3.92f, RUpper = 2.86f, RFore = 3.92f, Tilt = 0.06f, Eyes = DollEyes.Happy };
        static readonly Key BothHips = new Key { LUpper = 0.88f, LFore = -0.78f, RUpper = 0.88f, RFore = -0.78f, Tilt = -0.06f, Mouth = DollMouth.Grin };

        /// <summary>The loop: (pose, seconds held after blending in).</summary>
        static readonly (Key key, float hold)[] Routine =
        {
            (Rest, 2.6f), (HipRight, 2.2f), (Rest, 0.8f), (TurnLeft, 1.8f), (Rest, 0.5f), (TurnRight, 1.8f), (Rest, 1.2f),
            (Wave, 2.4f), (Rest, 1.0f), (Star, 1.6f), (Rest, 0.6f), (HipLeft, 2.0f), (Rest, 0.8f), (Heart, 1.8f), (BothHips, 1.4f),
        };

        /// <summary>Her proportions, in torso lengths: a head much bigger than a grown-up's, short arms (art/dress/ties.py, person(doll)).</summary>
        public const float UpperArm = 0.58f, Forearm = 0.50f, HeadSize = 1.72f, HeadHeight = 0.565f;

        const float Blend = 0.65f;
        /// <summary>How long before her body her head goes, and how long after it her arms come (seconds).</summary>
        const float HeadFirst = 0.10f, ArmsAfter = 0.09f;

        public static float Length
        {
            get
            {
                float total = 0f;
                foreach (var (_, hold) in Routine) total += hold + Blend;
                return total;
            }
        }

        /// <summary>The middle of the <paramref name="i"/>-th pose, seconds into the loop (tests, pictures).</summary>
        public static float Middle(int i)
        {
            float t = 0f;
            for (int k = 0; k < i; k++) t += Routine[k].hold + Blend;
            return t + Blend + Routine[i].hold * 0.5f;
        }
        public static int Count => Routine.Length;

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
        /// Her face at <paramref name="time"/>: what the pose she is in (or going into) looks like, "oh!" and then a wide smile for a while after she
        /// was given something new to wear (<paramref name="sinceNew"/> seconds ago), and a blink every few seconds. The eyes change behind a blink.
        /// </summary>
        public static (DollEyes eyes, DollMouth mouth) Face(float time, float sinceNew)
        {
            var (eyes, mouth) = Look(time, sinceNew);
            if (Look(time - BlinkTime, sinceNew - BlinkTime).eyes != eyes) return (DollEyes.Shut, mouth);
            if (eyes != DollEyes.Open) return (eyes, mouth);
            // a blink once in every stretch of 3.4 s, never at the same place in it; now and then two in a row
            float n = Mathf.Floor(time / 3.4f), at = time - n * 3.4f;
            float r = Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.547f, 1f), first = 0.3f + 2.4f * r;
            bool shut = at >= first && at < first + BlinkTime || r > 0.7f && at >= first + 0.30f && at < first + 0.30f + BlinkTime;
            return (shut ? DollEyes.Shut : eyes, mouth);
        }

        const float BlinkTime = 0.12f, Glad = 2.2f;
        /// <summary>How long her "oh!" lasts (seconds).</summary>
        public const float Oh = 0.40f;

        static (DollEyes eyes, DollMouth mouth) Look(float time, float sinceNew)
        {
            if (sinceNew >= 0f && sinceNew < Oh) return (DollEyes.Open, DollMouth.Oh);
            if (sinceNew >= 0f && sinceNew < Glad) return (sinceNew < Oh + 0.9f ? DollEyes.Happy : DollEyes.Open, DollMouth.Grin);
            Key k = At(time);
            return (k.Eyes, k.Mouth);
        }

        /// <summary>
        /// The doll's joints at <paramref name="time"/> (camera picture space, y up), her shoulders' middle at
        /// <paramref name="center"/>, a torso <paramref name="t"/> long. Returns her turn (radians, for the rig).
        /// </summary>
        public static float Joints(Vector2 center, float t, float time, Vector2[] joints, float[] visibility)
        {
            Key k = At(time), arms = At(time - ArmsAfter), ahead = At(time + HeadFirst);
            float sway = Mathf.Sin(time * 1.4f) * 0.022f + k.Hips, breathe = Mathf.Sin(time * 2.1f) * 0.012f;
            float swing = Mathf.Sin(time * 1.4f + 0.6f) * 0.04f;
            float tilt = Mathf.Sin(time * 0.9f) * 0.04f + ahead.Tilt;
            // standing still she turns a little to and fro: one sees she is round
            float idle = Mathf.Sin(time * 0.55f) * 0.09f, turn = k.Yaw + idle * (1f - Mathf.Abs(k.Yaw) / 0.6f);
            float cos = Mathf.Cos(turn);
            // how far each height goes along with the hips: the shoulders half as far, the feet not at all
            float Along(float y) => y <= 1f ? Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(y)) : 1f - Mathf.Clamp01((y - 1f) / 1.58f);
            // template units: x to the screen's right, y down; the body's width foreshortened by the turn
            Vector2 P(float x, float y) => center + new Vector2((x * cos + sway * Along(y)) * t, -(y - breathe * (y < 0.5f ? 1f : 0f)) * t);
            Vector2 ls = P(-0.335f, 0f), rs = P(0.335f, 0f);
            Set(Joint.LeftShoulder, ls);
            Set(Joint.RightShoulder, rs);
            Arm(Joint.LeftElbow, Joint.LeftWrist, ls, -1f, arms.LUpper + swing, arms.LFore + swing * 1.6f, 0f);
            Arm(Joint.RightElbow, Joint.RightWrist, rs, 1f, arms.RUpper + swing, arms.RFore + swing * 1.6f, arms.Wave * Mathf.Sin(time * 9f) * 0.33f);
            Set(Joint.LeftHip, P(-0.215f, 1.0f));
            Set(Joint.RightHip, P(0.215f, 1.0f));
            // the leg she isn't standing on: its knee comes in a little
            float easy = 0.75f;
            Set(Joint.LeftKnee, P(-0.200f + easy * Mathf.Max(0f, k.Hips), 1.80f));
            Set(Joint.RightKnee, P(0.200f + easy * Mathf.Min(0f, k.Hips), 1.80f));
            Set(Joint.LeftAnkle, P(-0.180f, 2.58f));
            Set(Joint.RightAnkle, P(0.180f, 2.58f));
            // the head: points on a ball (eyes 25 degrees either side, ears at the sides), turned with the body
            Vector2 head = P(0f, -HeadHeight);
            float c = Mathf.Cos(tilt), s = Mathf.Sin(tilt);
            Vector2 H(float x, float y)
            {
                Vector2 d = new Vector2(x * HeadSize * t, -y * HeadSize * t);
                return head + new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
            }
            float eye = 0.442f;
            float face = ahead.Yaw + idle * 1.4f * (1f - Mathf.Abs(ahead.Yaw) / 0.6f), side = Mathf.Cos(face);
            Set(Joint.Nose, H(0.205f * Mathf.Sin(face), 0.09f));
            Set(Joint.LeftEye, H(0.15f * Mathf.Sin(-eye + face), 0f));
            Set(Joint.RightEye, H(0.15f * Mathf.Sin(eye + face), 0f));
            Set(Joint.LeftEar, H(-0.15f * side, 0.04f));
            Set(Joint.RightEar, H(0.15f * side, 0.04f));
            return turn;

            void Arm(Joint elbow, Joint wrist, Vector2 shoulder, float sg, float upper, float fore, float wave)
            {
                // angles from hanging straight down, outward positive; y down in template units, so up on the screen is +
                Vector2 Dir(float a) => new Vector2(sg * Mathf.Sin(a) * t, Mathf.Cos(a) * t * -1f);
                Vector2 e = shoulder + Dir(upper) * UpperArm;
                Set(elbow, e);
                Set(wrist, e + Dir(fore + wave) * Forearm);
            }

            void Set(Joint j, Vector2 p)
            {
                joints[(int)j] = p;
                visibility[(int)j] = 1f;
            }
        }
    }
}
