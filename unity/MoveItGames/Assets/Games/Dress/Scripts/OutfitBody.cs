using System;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Dress
{
    /// <summary>The bones the clothes hang on (art/dress/ties.py BONES, the same order). "L" is the side on the viewer's left.</summary>
    public enum Bone
    {
        Chest, Hips, Head, HairHang, ShoulderL, UpperL, ForeL, HandL, ShoulderR, UpperR, ForeR, HandR, ThighL, ShinL, ThighR, ShinR,
        Waist, SkirtLow, TailKnee, TailAnkle, CapeLow, WingL, WingR, Held,
    }

    /// <summary>
    /// The clothes on the body: real 3D garments (art/dress), made once for a template body and carried by its bones onto the joints the camera
    /// sees. This is where every bone is for a pose, the same sum as <c>bones()</c> in art/dress/ties.py (change both together: OutfitBodyTests
    /// compares them). Space: x to the screen's right, y up, z away from the viewer, in the pose's own units; the template is one torso length
    /// (shoulders to hips) high there, its shoulders' middle at 0.
    ///
    /// What the camera can't say is how deep a joint sits. The body's turn gives it for shoulders and hips; an arm is taken to be a
    /// little in front of the body (<see cref="Reach"/>), as it nearly always is when it crosses it.
    /// </summary>
    public sealed class OutfitBody
    {
        public const int BoneCount = 24;
        // the template (art/dress/ties.py)
        const float ArmAngle = 40f * Mathf.Deg2Rad, Shoulder = 0.40f, Hip = 0.24f, Elbow = 0.64f, Wrist = 1.21f;
        const float WaistY = -0.80f, KneeY = -1.92f, AnkleY = -2.85f, HeadY = 0.47f, HangY = 0.20f, Armhole = 1.5f;
        static readonly Vector3 WingRoot = new Vector3(0.05f, -0.14f, 0.19f);

        /// <summary>From the template to the pose, a bone each.</summary>
        public readonly Matrix4x4[] Bones = new Matrix4x4[BoneCount];
        static readonly Matrix4x4[] RestInverse = MakeRest();

        /// <summary>A body to dress: joints with their depth, and the sizes a joint can't tell.</summary>
        public struct Joints
        {
            public Vector3 ShoulderL, ShoulderR, ElbowL, ElbowR, WristL, WristR, HipL, HipR, KneeL, KneeR, AnkleL, AnkleR, Head;
            /// <summary>The body's and the head's turn (0 facing, + = the chest toward the screen's right), the head's tilt; radians.</summary>
            public float Yaw, HeadYaw, HeadRoll;
            /// <summary>Half the shoulders' and hips' width as seen facing the camera; the length a template unit has on the head; the wings' beat.</summary>
            public float HalfShoulders, HalfHips, HeadScale, Flap;
            /// <summary>How much nearer the viewer each hand is taken to be than its place says, only for what hides what: a hand hanging beside a wide
            /// skirt lies on it. (Said by the place itself it would tilt the forearm at the viewer: one looked into the cuffs.)</summary>
            public float NearL, NearR;
        }

        static Matrix4x4 Frame(Vector3 o, Vector3 x, Vector3 up, Vector3 away) =>
            new Matrix4x4(new Vector4(x.x, x.y, x.z), new Vector4(up.x, up.y, up.z), new Vector4(away.x, away.y, away.z), new Vector4(o.x, o.y, o.z, 1f));

        static Matrix4x4 At(float x, float y, float z = 0f) => Frame(new Vector3(x, y, z), Vector3.right, Vector3.up, Vector3.forward);

        static Matrix4x4 ArmRest(float side, float along)
        {
            var d = new Vector3(side * Mathf.Sin(ArmAngle), -Mathf.Cos(ArmAngle), 0f);
            return Frame(new Vector3(side * Shoulder, 0f, 0f) + d * along, Vector3.Cross(-d, Vector3.forward).normalized, -d, Vector3.forward);
        }

        static Matrix4x4[] MakeRest()
        {
            var m = new Matrix4x4[BoneCount];
            void Set(Bone b, Matrix4x4 f) => m[(int)b] = f.inverse;
            Set(Bone.Chest, At(0f, 0f));
            Set(Bone.Hips, At(0f, -1f));
            Set(Bone.Head, At(0f, HeadY));
            Set(Bone.HairHang, At(0f, HangY));
            Set(Bone.ShoulderL, ArmRest(-1f, 0f));
            Set(Bone.UpperL, ArmRest(-1f, 0f));
            Set(Bone.ForeL, ArmRest(-1f, Elbow));
            Set(Bone.HandL, ArmRest(-1f, Wrist));
            Set(Bone.ShoulderR, ArmRest(1f, 0f));
            Set(Bone.UpperR, ArmRest(1f, 0f));
            Set(Bone.ForeR, ArmRest(1f, Elbow));
            Set(Bone.HandR, ArmRest(1f, Wrist));
            Set(Bone.ThighL, At(-Hip, -1f));
            Set(Bone.ShinL, At(-0.25f, KneeY));
            Set(Bone.ThighR, At(Hip, -1f));
            Set(Bone.ShinR, At(0.25f, KneeY));
            Set(Bone.Waist, At(0f, WaistY));
            Set(Bone.SkirtLow, At(0f, KneeY));
            Set(Bone.TailKnee, At(0f, KneeY));
            Set(Bone.TailAnkle, At(0f, AnkleY));
            Set(Bone.CapeLow, At(0f, -1.6f));
            Set(Bone.WingL, At(-WingRoot.x, WingRoot.y, WingRoot.z));
            Set(Bone.WingR, At(WingRoot.x, WingRoot.y, WingRoot.z));
            Set(Bone.Held, At(0f, 0f));
            return m;
        }

        /// <summary>A limb from a to b: stretched along itself to fit, <paramref name="wide"/> across, its front as near to <paramref name="front"/> as it goes.</summary>
        static Matrix4x4 Limb(Vector3 a, Vector3 b, float length, float wide, Vector3 front)
        {
            Vector3 d = b - a;
            float along = d.magnitude;
            Vector3 up = -d / (along + 1e-9f);
            Vector3 away = -front;
            away = (away - up * Vector3.Dot(away, up)).normalized;
            Vector3 x = Vector3.Cross(up, away);
            return Frame(a, x * wide, up * (along / length), away * wide);
        }

        /// <summary>Works out every bone but <see cref="Bone.Held"/> (<see cref="Hold"/>).</summary>
        public void Pose(in Joints j)
        {
            Vector3 sc = (j.ShoulderL + j.ShoulderR) * 0.5f, hc = (j.HipL + j.HipR) * 0.5f;
            sc.z = hc.z = 0f;
            float T = Mathf.Max((hc - sc).magnitude, 1e-4f);
            Vector3 up = (sc - hc) / T, across = new Vector3(up.y, -up.x, 0f), away = Vector3.forward;
            float c = Mathf.Cos(j.Yaw), s = Mathf.Sin(j.Yaw);
            Vector3 X = across * c + away * s, Y = -across * s + away * c;
            float ws = j.HalfShoulders / Shoulder, wh = j.HalfHips / Hip;
            float ds = (T + ws) * 0.5f, dh = (T + wh) * 0.5f;
            Vector3 front = -Y;
            Matrix4x4 chest = Frame(sc, X * ws, up * T, Y * ds);
            Put(Bone.Chest, chest);
            Put(Bone.Hips, Frame(hc, X * wh, up * T, Y * dh));
            Vector3 refer = (front - up * 0.25f).normalized;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                float sg = left ? -1f : 1f;
                Vector3 a = left ? j.ShoulderL : j.ShoulderR, b = left ? j.ElbowL : j.ElbowR, w = left ? j.WristL : j.WristR;
                Vector3 hip = left ? j.HipL : j.HipR, knee = left ? j.KneeL : j.KneeR, ankle = left ? j.AnkleL : j.AnkleR;
                a.z = (X * (ws * Shoulder * sg)).z;
                hip.z = (X * (wh * Hip * sg)).z;
                int k = left ? (int)Bone.ShoulderL : (int)Bone.ShoulderR;
                // the armhole: between hanging as the body hangs and the arm, nearer the arm
                Vector3 half = X * (sg * Mathf.Sin(ArmAngle)) - up * Mathf.Cos(ArmAngle) + (b - a).normalized * Armhole;
                if (half.magnitude < 0.3f) half += X * (sg * 0.5f);
                Put((Bone)k, Limb(a, a + half.normalized * (T * Elbow), Elbow, T, refer));
                Put((Bone)(k + 1), Limb(a, b, Elbow, T, refer));
                Matrix4x4 fore = Limb(b, w, Wrist - Elbow, T, refer);
                Put((Bone)(k + 2), fore);
                Vector3 fu = ((Vector3)fore.GetColumn(1)).normalized * T;
                Put((Bone)(k + 3), Frame(w, fore.GetColumn(0), fu, fore.GetColumn(2)));
                float close = left ? j.NearL : j.NearR;
                Bones[k + 1].m23 -= 0.25f * close;
                Bones[k + 2].m23 -= 0.75f * close;
                Bones[k + 3].m23 -= close;
                int l = left ? (int)Bone.ThighL : (int)Bone.ThighR;
                Put((Bone)l, Limb(hip, knee, 0.92f, T, front));
                Put((Bone)(l + 1), Limb(knee, ankle, 0.93f, T, front));
            }
            float ww = 0.2f * ws + 0.8f * wh, dw = 0.2f * ds + 0.8f * dh;
            Vector3 wc = sc + (hc - sc) * 0.8f;
            Put(Bone.Waist, Frame(wc, X * ww, up * T, Y * dw));
            Vector3 kc = (j.KneeL + j.KneeR) * 0.5f;
            kc.z = 0f;
            Vector3 leg = kc - wc;
            float n = Mathf.Min(Mathf.Max(leg.magnitude, 0.8f * T), 1.45f * T);
            Vector3 down = (-up * 0.3f + leg.normalized * 0.7f).normalized;
            float knees = Mathf.Abs(j.KneeR.x - j.KneeL.x) / (0.5f * T);
            float wide = Mathf.Max(1f, 0.55f + 0.45f * knees);
            Vector3 low = wc + down * n;
            Put(Bone.SkirtLow, Frame(low, X * (ww * wide), up * T, Y * dw));
            Put(Bone.TailKnee, Frame(low, X * (T * Mathf.Max(1f, knees)), -down * T, Y * T));
            Vector3 ac = (j.AnkleL + j.AnkleR) * 0.5f;
            ac.z = 0f;
            Vector3 shin = ac - low;
            float m = Mathf.Min(Mathf.Max(shin.magnitude, 0.6f * T), 1.3f * T);
            shin.Normalize();
            Put(Bone.TailAnkle, Frame(low + shin * m, X * (T * Mathf.Max(1f, knees)), -shin * T, Y * T));
            Put(Bone.CapeLow, Frame(sc - (up * 0.4f + Vector3.up * 0.6f).normalized * (1.6f * T), X * ws, Vector3.up * T, Y * ds));

            float hs = j.HeadScale;
            float hc2 = Mathf.Cos(j.HeadRoll), hs2 = Mathf.Sin(j.HeadRoll);
            Vector3 hx = new Vector3(hc2, hs2, 0f), hu = new Vector3(-hs2, hc2, 0f);
            c = Mathf.Cos(j.HeadYaw);
            s = Mathf.Sin(j.HeadYaw);
            Vector3 HX = hx * c + away * s, HY = -hx * s + away * c;
            Put(Bone.Head, Frame(j.Head, HX * hs, hu * hs, HY * hs));
            Put(Bone.HairHang, Frame(j.Head + hu * (hs * (HangY - HeadY)), HX * hs, Vector3.up * hs, HY * hs));
            for (int side = 0; side < 2; side++)
            {
                float sg = side == 0 ? -1f : 1f, a = j.Flap * sg;
                c = Mathf.Cos(a);
                s = Mathf.Sin(a);
                Vector3 wx = X * c + Y * s, wy = -X * s + Y * c;
                Vector3 o = chest.MultiplyPoint3x4(new Vector3(sg * WingRoot.x, WingRoot.y, WingRoot.z));
                Put(side == 0 ? Bone.WingL : Bone.WingR, Frame(o, wx * T, up * T, wy * T));
            }
            Put(Bone.Held, Bones[(int)Bone.HandR] * RestInverse[(int)Bone.HandR].inverse);
        }

        /// <summary>The thing in the hand: its grip at <paramref name="at"/>, its top toward <paramref name="up"/>.</summary>
        public void Hold(Vector3 at, Vector2 up, float size)
        {
            Vector3 u = ((Vector3)up).normalized;
            Put(Bone.Held, Frame(at, new Vector3(u.y, -u.x, 0f) * size, u * size, Vector3.forward * size));
        }

        void Put(Bone b, Matrix4x4 posed) => Bones[(int)b] = posed * RestInverse[(int)b];

        /// <summary>The template standing as it was made (the wardrobe's pictures), turned by <paramref name="yaw"/>.</summary>
        public void Rest(float yaw)
        {
            var m = Matrix4x4.Rotate(Quaternion.Euler(0f, -yaw * Mathf.Rad2Deg, 0f));
            for (int i = 0; i < BoneCount; i++) Bones[i] = m;
        }

        /// <summary>
        /// The joints of the player (or the doll) with the depth the camera can't tell. An arm on the near side comes a little toward the viewer
        /// (its hand more), so it passes in front of the dress and the skirt as in the picture; the far arm of a turned body stays behind it; seen
        /// from behind, a hand held in front of the body is hidden by it.
        /// </summary>
        public static Joints Reach(OutfitPose pose, float flap)
        {
            var J = pose.J;
            float T = pose.T;
            Vector3 P(Joint k) => J[(int)k];
            var j = new Joints
            {
                ShoulderL = P(Joint.LeftShoulder), ShoulderR = P(Joint.RightShoulder), ElbowL = P(Joint.LeftElbow), ElbowR = P(Joint.RightElbow),
                WristL = P(Joint.LeftWrist), WristR = P(Joint.RightWrist), HipL = P(Joint.LeftHip), HipR = P(Joint.RightHip),
                KneeL = P(Joint.LeftKnee), KneeR = P(Joint.RightKnee), AnkleL = P(Joint.LeftAnkle), AnkleR = P(Joint.RightAnkle),
                Head = pose.SkullCenter, Yaw = pose.Yaw, HeadYaw = pose.HeadYaw, HeadRoll = pose.HeadRoll,
                HalfShoulders = pose.FrontShoulderHalf, HalfHips = Mathf.Max(pose.FrontHipHalf, 0.6f * Hip * T), HeadScale = pose.HeadScale, Flap = flap,
            };
            float c = Mathf.Cos(pose.Yaw), s = Mathf.Sin(pose.Yaw);
            Vector2 middle = Vector2.Lerp(pose.ShoulderC, pose.HipC, 0.6f), across = pose.Across;
            for (int side = 0; side < 2; side++)
            {
                float sg = side == 0 ? -1f : 1f;
                float shoulder = s * sg * pose.FrontShoulderHalf, hip = s * sg * pose.FrontHipHalf;
                Vector3 e = side == 0 ? j.ElbowL : j.ElbowR, w = side == 0 ? j.WristL : j.WristR;
                float near = 1f - Smooth(0.10f * T, 0.28f * T, shoulder);
                float inside = c >= 0f ? 0f : (1f - Smooth(0.6f * pose.FrontHipHalf, 1.3f * pose.FrontHipHalf, Mathf.Abs(Vector2.Dot((Vector2)w - middle, across)))) * Smooth(0.15f, 0.6f, -c);
                near *= 1f - inside;
                e.z = shoulder + 0.10f * T * (inside - near);
                w.z = shoulder + 0.30f * T * (inside - near);
                if (side == 0) j.NearL = 0.46f * T * near;
                else j.NearR = 0.46f * T * near;
                Vector3 k = side == 0 ? j.KneeL : j.KneeR, a = side == 0 ? j.AnkleL : j.AnkleR;
                k.z = a.z = hip;
                if (side == 0) { j.ElbowL = e; j.WristL = w; j.KneeL = k; j.AnkleL = a; }
                else { j.ElbowR = e; j.WristR = w; j.KneeR = k; j.AnkleR = a; }
            }
            return j;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
