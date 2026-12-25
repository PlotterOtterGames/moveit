using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>One picture's camera.</summary>
    public struct BladeShot
    {
        public Vector3 Eye, Look;
        public float Fov;
        public BladeShot(Vector3 eye, Vector3 look, float fov) { Eye = eye; Look = look; Fov = fov; }
        public static BladeShot Lerp(BladeShot a, BladeShot b, float t) => new BladeShot(Vector3.Lerp(a.Eye, b.Eye, t), Vector3.Lerp(a.Look, b.Look, t), Mathf.Lerp(a.Fov, b.Fov, t));
        public void Use(Camera c)
        {
            c.fieldOfView = Fov;
            c.transform.position = Eye;
            var d = Look - Eye;
            c.transform.rotation = Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > 0.98f ? Vector3.forward : Vector3.up);
        }
    }

    /// <summary>The duel's pictures: over your left shoulder while you fight (your sword on the right, the other one clear beside you), from
    /// the side as the two come from under their trees, beside whoever loses their sword, up at the winner under the blossom. Placed on
    /// art/blade/field.py's previews.</summary>
    public static class BladeShots
    {
        /// <summary>Behind you and to your left. Driven back it comes round your side, or your own tree would stand before it; with the
        /// two close together it goes further out, or you'd hide the other one.</summary>
        public static BladeShot Behind(Vector3 me, Vector3 facing, float back, float gap, bool half)
        {
            float t = Mathf.InverseLerp(2.5f, BladeRules.BackAt, back);
            t = t * t * (3f - 2f * t);
            // it turns half as far as they do, and at the tree not at all: it would come round behind the trunk
            var along = facing.z >= 0f ? Vector3.forward : Vector3.back;
            facing = Quaternion.Euler(0f, Vector3.SignedAngle(along, facing, Vector3.up) * Mathf.Lerp(0.55f, 0f, t), 0f) * along;
            var right = Vector3.Cross(Vector3.up, facing);
            float close = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.85f, 1.05f, gap));
            float side = Mathf.Lerp(half ? -0.92f : -1.14f, half ? -1.40f : -1.44f, t) - (half ? 0.22f : 0.30f) * close, behind = Mathf.Lerp(half ? 2.25f : 1.98f, 0.80f, t);
            var eye = me + right * side - facing * behind + Vector3.up * Mathf.Lerp(1.52f, 1.44f, t);
            // never in a tree, nor right behind one: somebody driven back off the middle of the way has theirs at their shoulder
            foreach (float tree in Trees)
            {
                var trunk = new Vector3(0f, 0f, tree);
                var from = eye - trunk;
                float before = Mathf.Max(0f, from.z * -Mathf.Sign(tree)), clear = Mathf.Sqrt(Mathf.Max(0f, TrunkClear * TrunkClear - before * before));
                float left = facing.z >= 0f ? -1f : 1f, off = from.x * left;
                if (clear > 0f && off < clear) eye.x += left * (clear - off);
            }
            var look = me + right * Mathf.Lerp(-0.10f, half ? 0.44f : 0.10f, t) + facing * Mathf.Lerp(1.18f, 1.45f, t) + Vector3.up * 1.03f;
            return new BladeShot(eye, look, (half ? 56f : 48f) + 5f * t);
        }

        static readonly float[] Trees = { -BladeRules.TreeAt, BladeRules.TreeAt };
        /// <summary>How far from the middle of a trunk the camera stays.</summary>
        const float TrunkClear = 1.15f;

        public static BladeShot WalkIn(float t)
        {
            float e = 1f - (1f - t) * (1f - t);
            return new BladeShot(Vector3.Lerp(new Vector3(9.4f, 1.25f, -1.6f), new Vector3(7.3f, 1.35f, 0.2f), e), new Vector3(0f, Mathf.Lerp(1.75f, 1.30f, e), 0f), 45f);
        }

        /// <summary>Beside the one whose sword flies: them, their tree, the sword coming down before them.</summary>
        public static BladeShot Lost(int loser, float back, float t)
        {
            float z = (loser == 0 ? -1f : 1f) * (back - 0.75f);
            return new BladeShot(new Vector3(4.5f - 0.25f * Mathf.Min(t, 3f), 1.05f, z * 0.86f), new Vector3(0f, 1.22f, z), 46f);
        }

        /// <summary>Again: closer and lower, a longer lens, from before the one who loses it.</summary>
        public static BladeShot Replay(int loser, float back, float t)
        {
            float s = loser == 0 ? -1f : 1f, z = s * (back - 0.85f);
            return new BladeShot(new Vector3(4.5f, 0.98f, z - s * Mathf.Lerp(3.3f, 2.6f, t)), new Vector3(0f, 1.0f, z), Mathf.Lerp(33f, 28f, t));
        }

        /// <summary>Where the winner stands: before a tree, looking out from it.</summary>
        public static readonly Vector3 WinnerAt = new Vector3(0f, 0f, 3.35f);

        /// <summary>Up at the winner from in front, the blossom behind.</summary>
        public static BladeShot Winner(Vector3 at, Vector3 facing, float t)
        {
            var d = Quaternion.Euler(0f, 27f - 7f * Mathf.Min(t, 6f) / 6f, 0f) * facing;
            var eye = at + d * 2.95f + Vector3.up * 0.50f;
            // (they stand on the left, the word has the right)
            return new BladeShot(eye, at + Vector3.up * 1.12f + Vector3.Cross(Vector3.up, -d) * 0.72f, 45f);
        }

        /// <summary>Slowly along the field (the menu).</summary>
        public static BladeShot Round(float t)
        {
            float a = (104f + 11f * Mathf.Sin(t * 0.05f)) * Mathf.Deg2Rad;
            return new BladeShot(new Vector3(Mathf.Sin(a) * 9.6f, 1.75f, Mathf.Cos(a) * 9.6f), new Vector3(0f, 2.0f, 0f), 44f);
        }
    }

    /// <summary>The last seconds of the two duellists, bone by bone, for the replay.</summary>
    public sealed class BladeFilm
    {
        public struct Note { public float At; public DuelEvent Event; public Vector3 Where, Way; }
        sealed class Picture { public float At; public readonly FolkFrame[] Who = { new FolkFrame(), new FolkFrame() }; }
        const int Pictures = 330;
        readonly Picture[] _ring = new Picture[Pictures];
        int _count;
        public readonly List<Note> Notes = new List<Note>();
        readonly FolkFrame _between = new FolkFrame();

        public BladeFilm() { for (int i = 0; i < Pictures; i++) _ring[i] = new Picture(); }
        public void Clear() { _count = 0; Notes.Clear(); }
        public float First => _count == 0 ? 0f : At(0).At;
        public float Last => _count == 0 ? 0f : At(Kept - 1).At;
        int Kept => Mathf.Min(_count, Pictures);
        Picture At(int i) => _ring[_count <= Pictures ? i : (_count + i) % Pictures];

        public void Keep(float at, BladeFigure a, BladeFigure b)
        {
            var p = _ring[_count++ % Pictures];
            p.At = at;
            a.Keep(p.Who[0]);
            b.Keep(p.Who[1]);
        }

        public void Show(float at, BladeFigure a, BladeFigure b)
        {
            int n = Kept;
            if (n == 0) return;
            int i = 0;
            while (i < n - 2 && At(i + 1).At < at) i++;
            var p = At(i);
            var q = At(Mathf.Min(i + 1, n - 1));
            float t = q.At > p.At ? Mathf.Clamp01((at - p.At) / (q.At - p.At)) : 0f;
            _between.Lerp(p.Who[0], q.Who[0], t);
            a.Show(_between);
            _between.Lerp(p.Who[1], q.Who[1], t);
            b.Show(_between);
        }
    }
}
