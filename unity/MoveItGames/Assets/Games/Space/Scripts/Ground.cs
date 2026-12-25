using System;
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// A planet's ground: how high it is in every direction (metres over its water, or over its lowest place), from the corners of tools/space/cubes.py's six
    /// faces. The ball one sees (<see cref="SmallWorld"/>) has a corner every <see cref="Cell"/> steps; the hills are made soft enough for it, and between its corners the ground is what lies between them:
    /// no chopped edges against the sky, and feet stand on what one sees.
    /// </summary>
    public sealed class Ground
    {
        /// <summary>Corners along a face's side; steps between them.</summary>
        public const int Corners = 129, Steps = Corners - 1, Cell = 4;
        public readonly World World;
        readonly float[] _height;   // (6 faces, rows, columns)
        readonly float[] _map;

        public Ground(World world, byte[] maps)
        {
            World = world;
            var l = world.Look;
            int n = 6 * Corners * Corners, from = l.Map * n * 2;
            _height = new float[n];
            _map = new float[n];
            float low = l.Sea > 0f ? l.Sea + 0.015f : 0f;
            for (int i = 0; i < n; i++)
            {
                int k = from + i * 2;
                _map[i] = (maps[k] | maps[k + 1] << 8) / 65535f;
            }
            Shape(low);
        }

        const int Ball = Steps / Cell + 1;      // (the ball's corners along a face's side)

        /// <summary>The hills: from the map made soft, then once more, so that no peak is a spike of a single corner. Between the ball's corners the ground is on the line between them.</summary>
        void Shape(float low)
        {
            var l = World.Look;
            var soft = Soft(_map, 0.040f, 0.080f);
            for (int i = 0; i < soft.Length; i++) soft[i] = l.Relief * Mathf.Pow(Mathf.Clamp01(1.08f * (soft[i] - low) / (1f - low)), l.Peaks);
            Between(soft);
            Between(Soft(_height, 0.035f, 0.070f));
        }

        /// <summary>At every corner of the ball: what its neighbourhood is on the whole, two rings round it (radians).</summary>
        static float[] Soft(float[] of, float near, float far)
        {
            var soft = new float[6 * Ball * Ball];
            for (int f = 0; f < 6; f++)
                for (int r = 0; r < Ball; r++)
                    for (int c = 0; c < Ball; c++)
                    {
                        var d = Direction(f, r * Cell, c * Cell);
                        Vector3 a = Globe.Side(d), b = Vector3.Cross(d, a);
                        float sum = At(of, d), all = 1f;
                        for (int k = 0; k < 18; k++)
                        {
                            bool inner = k < 6;
                            float w = (inner ? k : k - 5.5f) * Mathf.PI / (inner ? 3f : 6f), much = inner ? 0.8f : 0.4f;
                            sum += much * At(of, (d + (a * Mathf.Cos(w) + b * Mathf.Sin(w)) * (inner ? near : far)).normalized);
                            all += much;
                        }
                        soft[(f * Ball + r) * Ball + c] = sum / all;
                    }
            return soft;
        }

        void Between(float[] corners)
        {
            for (int f = 0; f < 6; f++)
                for (int r = 0; r < Corners; r++)
                    for (int c = 0; c < Corners; c++)
                    {
                        int r0 = Mathf.Min(r / Cell, Ball - 2), c0 = Mathf.Min(c / Cell, Ball - 2), i = (f * Ball + r0) * Ball + c0;
                        float fr = r / (float)Cell - r0, fc = c / (float)Cell - c0;
                        _height[(f * Corners + r) * Corners + c] = Mathf.Lerp(Mathf.Lerp(corners[i], corners[i + 1], fc), Mathf.Lerp(corners[i + Ball], corners[i + Ball + 1], fc), fr);
                    }
        }

        /// <summary>Where a face's corner looks (the faces and their rows as Unity's cube maps have them), before the planet's mirroring.</summary>
        public static Vector3 Direction(int face, float row, float column)
        {
            float u = column / Steps * 2f - 1f, v = row / Steps * 2f - 1f;
            switch (face)
            {
                case 0: return new Vector3(1f, -v, -u).normalized;
                case 1: return new Vector3(-1f, -v, u).normalized;
                case 2: return new Vector3(u, 1f, v).normalized;
                case 3: return new Vector3(u, -1f, -v).normalized;
                case 4: return new Vector3(u, -v, 1f).normalized;
                default: return new Vector3(-u, -v, -1f).normalized;
            }
        }

        /// <summary>The face a direction goes through, and where on it.</summary>
        public static void Place(Vector3 d, out int face, out float row, out float column)
        {
            float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z), m, u, v;
            if (ax >= ay && ax >= az) { m = ax; face = d.x >= 0f ? 0 : 1; u = d.x >= 0f ? -d.z : d.z; v = -d.y; }
            else if (ay >= az) { m = ay; face = d.y >= 0f ? 2 : 3; u = d.x; v = d.y >= 0f ? d.z : -d.z; }
            else { m = az; face = d.z >= 0f ? 4 : 5; u = d.z >= 0f ? d.x : -d.x; v = -d.y; }
            column = Mathf.Clamp((u / m + 1f) * 0.5f * Steps, 0f, Steps);
            row = Mathf.Clamp((v / m + 1f) * 0.5f * Steps, 0f, Steps);
        }

        public float Corner(int face, int row, int column) => _height[(face * Corners + row) * Corners + column];

        /// <summary>A direction on the planet as its map has it (some planets are a map's mirror image).</summary>
        public Vector3 Mirrored(Vector3 d) => World.Look.Flip ? new Vector3(-d.x, d.y, d.z) : d;

        float Read(float[] of, Vector3 d) => At(of, Mirrored(d));

        static float At(float[] of, Vector3 d)
        {
            Place(d, out int f, out float r, out float c);
            int r0 = Mathf.Min((int)r, Steps - 1), c0 = Mathf.Min((int)c, Steps - 1);
            float fr = r - r0, fc = c - c0;
            int i = (f * Corners + r0) * Corners + c0;
            return Mathf.Lerp(Mathf.Lerp(of[i], of[i + 1], fc), Mathf.Lerp(of[i + Corners], of[i + Corners + 1], fc), fr);
        }

        /// <summary>How high the ground is there (m; 0 = the water, the lowest place).</summary>
        public float Height(Vector3 d) => Read(_height, d);
        /// <summary>The map's own height there, 0..1: what the colours go by.</summary>
        public float Map(Vector3 d) => Read(_map, d);
        public bool Water(Vector3 d) => World.Look.Sea > 0f && Map(d) < World.Look.Sea;

        /// <summary>Which way the ground faces there.</summary>
        public Vector3 Normal(Vector3 d)
        {
            var a = Globe.Side(d);
            var b = Vector3.Cross(d, a);
            float e = 1.6f / World.Radius;
            float ha = Height((d + a * e).normalized) - Height((d - a * e).normalized), hb = Height((d + b * e).normalized) - Height((d - b * e).normalized);
            return (d - a * (ha / 3.2f) - b * (hb / 3.2f)).normalized;
        }

        /// <summary>How uneven it is within <paramref name="metres"/> of there: the highest less the lowest (m).</summary>
        public float Rough(Vector3 d, float metres)
        {
            var a = Globe.Side(d);
            float lo = Height(d), hi = lo;
            for (int q = 1; q <= 2; q++)
                for (int i = 0; i < 8; i++)
                {
                    float h = Height(Globe.Along(d, Globe.Turned(a, d, (i + q * 0.5f) * Mathf.PI / 4f), metres * q * 0.5f / World.Radius));
                    lo = Mathf.Min(lo, h);
                    hi = Mathf.Max(hi, h);
                }
            return hi - lo;
        }

        /// <summary>The ground made even within <paramref name="inner"/> metres of there, running out into what was there at <paramref name="outer"/> (before the planet's surface is made from it).</summary>
        public void Even(Vector3 there, float inner, float outer)
        {
            var side = Globe.Side(there);
            float to = Height(there);
            for (int i = 0; i < 8; i++) to += Height(Globe.Along(there, Globe.Turned(side, there, i * Mathf.PI / 4f), inner * 0.6f / World.Radius));
            to = Mathf.Max(to / 9f, 0.5f);
            float near = Mathf.Cos(outer / World.Radius);
            for (int f = 0; f < 6; f++)
                for (int r = 0; r < Corners; r++)
                    for (int c = 0; c < Corners; c++)
                    {
                        var d = Mirrored(Direction(f, r, c));
                        if (Vector3.Dot(d, there) < near) continue;
                        int k = (f * Corners + r) * Corners + c;
                        // (the sea stays the sea)
                        if (World.Look.Sea > 0f && _map[k] < World.Look.Sea) continue;
                        float t = Mathf.Clamp01((Globe.Between(d, there) * World.Radius - inner) / (outer - inner));
                        _height[k] = Mathf.Lerp(to, _height[k], t * t * (3f - 2f * t));
                    }
        }

        /// <summary>The highest ground within <paramref name="metres"/> of there.</summary>
        public float Highest(Vector3 d, float metres)
        {
            var a = Globe.Side(d);
            var b = Vector3.Cross(d, a);
            float h = Height(d), e = metres / World.Radius;
            for (int i = 0; i < 6; i++)
            {
                float w = i * Mathf.PI / 3f;
                h = Mathf.Max(h, Height((d + (a * Mathf.Cos(w) + b * Mathf.Sin(w)) * e).normalized));
            }
            return h;
        }
    }

    /// <summary>Ways over a ball.</summary>
    public static class Globe
    {
        /// <summary>Some direction along the ground at <paramref name="up"/>.</summary>
        public static Vector3 Side(Vector3 up) => Vector3.Cross(up, Mathf.Abs(up.y) < 0.8f ? Vector3.up : Vector3.right).normalized;

        /// <summary><paramref name="v"/> turned round the unit <paramref name="axis"/> by <paramref name="angle"/> (radians; seen along the axis as Unity turns: clockwise from above for "up").</summary>
        public static Vector3 Turned(Vector3 v, Vector3 axis, float angle)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            return v * c + Vector3.Cross(axis, v) * s + axis * (Vector3.Dot(axis, v) * (1f - c));
        }

        /// <summary>The way along the ground from <paramref name="up"/> toward another place.</summary>
        public static Vector3 Toward(Vector3 up, Vector3 other)
        {
            var t = other - up * Vector3.Dot(up, other);
            return t.sqrMagnitude < 1e-10f ? Side(up) : t.normalized;
        }

        /// <summary>The angle between two places (radians; good for tiny ones too).</summary>
        public static float Between(Vector3 a, Vector3 b) => 2f * Mathf.Asin(Mathf.Clamp01((a - b).magnitude * 0.5f));

        /// <summary>The place <paramref name="angle"/> further along <paramref name="ahead"/>.</summary>
        public static Vector3 Along(Vector3 up, Vector3 ahead, float angle) => (up * Mathf.Cos(angle) + ahead * Mathf.Sin(angle)).normalized;
    }
}
