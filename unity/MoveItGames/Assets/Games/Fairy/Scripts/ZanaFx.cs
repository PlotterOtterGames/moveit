using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>Everything that flies and shines for a moment: petals, golden stars, puffs of light, sparks, stars on their way to a rune, fireflies in the air. Pixels of a screen 1080 high.</summary>
    public sealed class ZanaFx
    {
        enum Way { Falls, Floats, Rings }

        struct Bit
        {
            public Pic Pic;
            public Vector2 At, Speed;
            public float Turn, Spin, Size, Grow, Age, Life, Pull, Drag, Light, Fade, Sway;
            public Color Tint;
        }

        struct Star
        {
            public Vector2 From, To, Mid;
            public float Age, Wait, Seconds;
            public Color Tint;
            public int Shadow, Tag;
        }

        struct Mote { public Vector2 At; public float Phase, Size, Quick; }

        readonly List<Bit> _bits = new List<Bit>(400);
        readonly List<Star> _stars = new List<Star>(16);
        readonly Mote[] _motes = new Mote[26];
        readonly System.Random _r = new System.Random(3);
        float _time;

        public static readonly Color Gold = new Color32(255, 206, 74, 255), Ink = new Color32(45, 30, 78, 255), Cream = new Color32(255, 248, 226, 255);
        /// <summary>A star reached its shadow: (shadow, tag, where).</summary>
        public System.Action<int, int, Vector2> Arrived;

        public ZanaFx()
        {
            for (int i = 0; i < _motes.Length; i++) _motes[i] = new Mote { At = new Vector2(U(0f, 1f), U(0.12f, 0.92f)), Phase = U(0f, 9f), Size = U(0.10f, 0.22f), Quick = U(0.5f, 1.2f) };
        }

        float U(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        Vector2 Out(float speed) { float a = U(0f, Mathf.PI * 2f); return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed; }

        public void Clear()
        {
            _bits.Clear();
            _stars.Clear();
        }

        static readonly Color[] Bloom = { new Color32(255, 150, 200, 255), new Color32(200, 160, 255, 255), new Color32(255, 246, 236, 255), new Color32(140, 200, 255, 255), new Color32(255, 214, 120, 255) };

        public void Petals(Vector2 at, int many, float speed = 420f, float size = 0.5f)
        {
            for (int i = 0; i < many; i++)
            {
                var v = Out(U(0.35f, 1f) * speed);
                _bits.Add(new Bit { Pic = ZanaSheet.Petal, At = at + v * 0.02f, Speed = v + new Vector2(0f, -speed * 0.35f), Turn = U(0f, 360f), Spin = U(-260f, 260f), Size = size * U(0.6f, 1.1f), Life = U(0.9f, 1.7f), Pull = 520f, Drag = 2.6f, Fade = 0.35f, Tint = Bloom[_r.Next(3)], Sway = U(20f, 60f) });
            }
        }

        /// <summary>Little golden stars that float up and away.</summary>
        public void Stars(Vector2 at, int many, float speed = 240f, float size = 0.6f)
        {
            for (int i = 0; i < many; i++)
                _bits.Add(new Bit { Pic = ZanaSheet.Spark, At = at + Out(U(0f, 40f)), Speed = Out(U(0.3f, 1f) * speed) + new Vector2(0f, -120f), Turn = U(0f, 72f), Spin = U(-160f, 160f), Size = size * U(0.45f, 1.05f), Life = U(0.9f, 1.9f), Pull = -30f, Drag = 1.8f, Fade = 0.4f, Tint = Color.white, Sway = U(20f, 60f) });
        }

        /// <summary>The spell is gone in a puff of coloured light.</summary>
        public void Pop(Vector2 at, float size, Color colour)
        {
            Flash(at, size * 1.1f, Color.Lerp(colour, Color.white, 0.55f), 0.36f);
            Ring(at, 0.25f * size, 1.35f * size, 0.42f, Color.Lerp(colour, Color.white, 0.45f));
            for (int i = 0; i < 8; i++)
            {
                var v = Out(U(180f, 430f) * Mathf.Sqrt(size));
                _bits.Add(new Bit { Pic = ZanaSheet.Puff, At = at + v * 0.06f, Speed = v, Turn = U(0f, 360f), Spin = U(-60f, 60f), Size = U(0.38f, 0.62f) * size, Grow = 0.35f * size, Life = U(0.38f, 0.62f), Pull = -60f, Drag = 5f, Fade = 0.8f, Tint = Color.Lerp(colour, Color.white, U(0.45f, 0.85f)) });
            }
        }

        public void Flash(Vector2 at, float size, Color tint, float seconds = 0.28f)
        {
            _bits.Add(new Bit { Pic = ZanaSheet.Glow, At = at, Size = size * 2.4f, Grow = size * 3f, Life = seconds, Fade = 1f, Light = 0.85f, Tint = tint });
            _bits.Add(new Bit { Pic = ZanaSheet.Star, At = at, Size = size * 1.5f, Grow = size * 2f, Turn = U(-20f, 20f), Spin = 90f, Life = seconds * 1.1f, Fade = 1f, Light = 0.9f, Tint = Color.white });
        }

        public void Ring(Vector2 at, float from, float to, float seconds, Color tint) =>
            _bits.Add(new Bit { Pic = ZanaSheet.Halo, At = at, Size = from, Grow = (to - from) / seconds, Life = seconds, Fade = 1f, Light = 0.7f, Tint = tint });

        public void Sparks(Vector2 at, int many, float speed, Color tint, float size = 0.32f)
        {
            for (int i = 0; i < many; i++)
                _bits.Add(new Bit { Pic = ZanaSheet.Star, At = at, Speed = Out(U(0.3f, 1f) * speed), Turn = U(0f, 90f), Spin = U(-120f, 120f), Size = size * U(0.6f, 1.3f), Life = U(0.35f, 0.75f), Pull = 160f, Drag = 2.5f, Fade = 0.7f, Light = 0.9f, Tint = tint });
        }

        /// <summary>What the wand leaves behind.</summary>
        public void Shed(Vector2 at, Vector2 speed, Color tint)
        {
            bool solid = U(0f, 1f) < 0.35f;
_bits.Add(new Bit { Pic = solid ? ZanaSheet.Spark : ZanaSheet.Star, At = at + Out(U(0f, 18f)), Speed = speed * 0.12f + Out(U(10f, 60f)), Turn = U(-40f, 40f), Spin = U(-90f, 90f), Size = solid ? U(0.16f, 0.30f) : U(0.14f, 0.30f), Life = U(0.5f, 1.1f), Pull = 60f, Drag = 1.5f, Fade = 0.7f, Light = solid ? 0f : 0.9f, Tint = solid ? Color.white : tint, Sway = 20f });
        }

        /// <summary>A star from the wand to a shadow; <see cref="Arrived"/> when it's there.</summary>
        public void Send(Vector2 from, Vector2 to, int shadow, int tag, float wait, Color tint)
        {
            var d = to - from;
            _stars.Add(new Star { From = from, To = to, Mid = (from + to) * 0.5f + new Vector2(-d.y, d.x) * U(-0.28f, 0.28f) + new Vector2(0f, -60f), Wait = wait, Seconds = Mathf.Clamp(d.magnitude / 5200f, 0.07f, 0.17f), Tint = tint, Shadow = shadow, Tag = tag });
        }

        /// <summary>Where a star goes moves with its shadow.</summary>
        public void Aim(System.Func<int, Vector2?> where)
        {
            for (int i = 0; i < _stars.Count; i++)
            {
                var s = _stars[i];
                var w = where(s.Shadow);
                if (w == null) continue;
                s.To = w.Value;
                _stars[i] = s;
            }
        }

        public void Tick(float dt, float width)
        {
            _time += dt;
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life)
                {
                    _bits[i] = _bits[_bits.Count - 1];
                    _bits.RemoveAt(_bits.Count - 1);
                    continue;
                }
                b.Speed *= Mathf.Exp(-b.Drag * dt);
                b.Speed.y += b.Pull * dt;
                b.At += b.Speed * dt;
                b.At.x += b.Sway * Mathf.Sin(b.Age * 5f + b.Spin) * dt;
                b.Turn += b.Spin * dt;
                b.Size += b.Grow * dt;
                _bits[i] = b;
            }
            for (int i = _stars.Count - 1; i >= 0; i--)
            {
                var s = _stars[i];
                if ((s.Wait -= dt) > 0f) { _stars[i] = s; continue; }
                s.Age += dt;
                _stars[i] = s;
                if (s.Age < s.Seconds) continue;
                _stars.RemoveAt(i);
                Arrived?.Invoke(s.Shadow, s.Tag, s.To);
            }
        }

        /// <summary>Fireflies over the meadow: more, and brighter, the darker it is.</summary>
        public void Motes(ZanaPaint p, float width, float dark)
        {
            for (int i = 0; i < _motes.Length; i++)
            {
                var m = _motes[i];
                float t = _time * m.Quick * 0.35f + m.Phase, on = Mathf.Clamp01(0.35f + 0.9f * Mathf.Sin(_time * m.Quick * 1.6f + m.Phase * 3f));
                var at = new Vector2(Mathf.Repeat(m.At.x + 0.03f * Mathf.Sin(t * 1.3f) + _time * 0.004f * m.Quick, 1f) * width, (m.At.y + 0.03f * Mathf.Sin(t * 2.1f)) * 1080f);
                float a = on * Mathf.Lerp(0.30f, 0.95f, dark);
                p.Put(ZanaSheet.Glow, at, m.Size * Mathf.Lerp(0.9f, 1.7f, dark), a, 0f, new Color(1f, 0.86f, 0.45f), 0.9f);
                p.Put(ZanaSheet.Dot, at, m.Size * 0.28f, a, 0f, new Color(1f, 0.97f, 0.8f), 0.4f);
            }
        }

        public void Draw(ZanaPaint p)
        {
            foreach (var b in _bits)
            {
                float left = 1f - b.Age / b.Life, a = Mathf.Clamp01(left / Mathf.Max(0.01f, b.Fade));
                p.Put(b.Pic, b.At, b.Size, a, b.Turn, b.Tint, b.Light);
            }
            foreach (var s in _stars)
            {
                if (s.Wait > 0f) continue;
                float t = Mathf.Clamp01(s.Age / s.Seconds);
                for (int k = 5; k >= 0; k--)
                {
                    float q = Mathf.Clamp01(t - k * 0.085f);
                    var at = Vector2.Lerp(Vector2.Lerp(s.From, s.Mid, q), Vector2.Lerp(s.Mid, s.To, q), q);
                    float f = 1f - k / 6f;
                    p.Put(ZanaSheet.Glow, at, 0.75f * f, 0.85f * f, 0f, s.Tint, 0.85f);
                    if (k == 0) p.Put(ZanaSheet.Star, at, 0.9f, 1f, s.Age * 500f, Color.white, 0.8f);
                }
            }
        }
    }
}
