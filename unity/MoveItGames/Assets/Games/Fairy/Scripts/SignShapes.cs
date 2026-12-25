using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>The signs as one draws them: a box of -0.5 .. 0.5, y down, as the screen.</summary>
    public static class SignShapes
    {
        static readonly Vector2[][] Corners =
        {
            new[] { new Vector2(-0.5f, 0f), new Vector2(0.5f, 0f) },
            new[] { new Vector2(0f, -0.5f), new Vector2(0f, 0.5f) },
            new[] { new Vector2(-0.42f, -0.46f), new Vector2(0f, 0.46f), new Vector2(0.42f, -0.46f) },
            new[] { new Vector2(-0.42f, 0.46f), new Vector2(0f, -0.46f), new Vector2(0.42f, 0.46f) },
            null,
            new[] { new Vector2(0.24f, -0.5f), new Vector2(-0.28f, 0.03f), new Vector2(0.28f, -0.03f), new Vector2(-0.24f, 0.5f) },
        };

        /// <summary>The point so far along the sign (0 .. 1).</summary>
        public static Vector2 At(Sign s, float t)
        {
            t = Mathf.Clamp01(t);
            var c = Corners[(int)s];
            if (c == null)
            {
                float a = -Mathf.PI * 0.5f + t * Mathf.PI * 2.04f;
                return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.46f;
            }
            float all = 0f;
            for (int i = 1; i < c.Length; i++) all += Vector2.Distance(c[i], c[i - 1]);
            float to = t * all;
            for (int i = 1; i < c.Length; i++)
            {
                float l = Vector2.Distance(c[i], c[i - 1]);
                if (to <= l || i == c.Length - 1) return Vector2.Lerp(c[i - 1], c[i], l > 0f ? to / l : 1f);
                to -= l;
            }
            return c[c.Length - 1];
        }
    }
}
