using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// Superboks!'s own lettering (the general polish of 2026-12-07): words laid out from the glyph pictures in the HUD's
    /// sheet (tools/boxing/lettering.py: Shpata!'s stroke alphabet leant forward like a comic's action lettering, heavier,
    /// an ink outline and a 3D block with halftone dots; every glyph twice: the white set the HUD tints, the gold set as it
    /// is). Shpata!'s <c>SwordLettering</c> with Superboks!'s spacing (the two games keep their own copies). Capitals only:
    /// a word is upper-cased (Albanian's Ë and Ç included). Each glyph is a quad handed to the caller, so the words join
    /// the HUD's one draw; a word can pop in letter by letter, bounce and wave.
    /// </summary>
    public sealed class BoxingLettering
    {
        public enum Align { Left, Center, Right }

        struct Glyph
        {
            public Rect Uv;
            public float W, H, Ox, Oy, Adv;
        }

        readonly Dictionary<(char, bool), Glyph> _glyphs = new Dictionary<(char, bool), Glyph>();
        readonly float _ppe = 112f, _track = 0.06f, _space = 0.42f;

        [Serializable]
        sealed class Json
        {
            public int[] size;
            public SpriteJson[] sprites;
            public float ppe, track, space;
            public GlyphJson[] glyphs;
        }

        [Serializable]
        sealed class SpriteJson
        {
            public string name;
            public int[] rect;
        }

        [Serializable]
        sealed class GlyphJson
        {
            public string ch, set, name;
            public float adv, ox, oy;
        }

        public bool Ready => _glyphs.Count > 0;

        public BoxingLettering(TextAsset json)
        {
            if (json == null) return;
            var data = JsonUtility.FromJson<Json>(json.text);
            if (data?.glyphs == null || data.sprites == null || data.size == null || data.size.Length < 2) return;
            if (data.ppe > 0f) _ppe = data.ppe;
            if (data.track > 0f) _track = data.track;
            if (data.space > 0f) _space = data.space;
            var rects = new Dictionary<string, int[]>();
            foreach (var s in data.sprites) if (s.rect != null && s.rect.Length == 4) rects[s.name] = s.rect;
            float w = data.size[0], h = data.size[1];
            foreach (var g in data.glyphs)
            {
                if (string.IsNullOrEmpty(g.ch) || !rects.TryGetValue(g.name, out var r)) continue;
                // half a pixel in from each side (no bleeding of the next picture when filtered)
                var uv = new Rect((r[0] + 0.5f) / w, 1f - (r[1] + r[3] - 0.5f) / h, (r[2] - 1f) / w, (r[3] - 1f) / h);
                _glyphs[(g.ch[0], g.set == "gold")] = new Glyph { Uv = uv, W = r[2], H = r[3], Ox = g.ox, Oy = g.oy, Adv = g.adv };
            }
        }

        static char Upper(char c) => char.ToUpperInvariant(c);

        /// <summary>The word's width on the screen with capitals <paramref name="cap"/> high (px).</summary>
        public float Width(string text, float cap, float track = -1f)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float k = cap / _ppe, tr = track < 0f ? _track : track, x = 0f;
            bool any = false;
            foreach (char raw in text)
            {
                char c = Upper(raw);
                if (c == ' ') { x += _space * _ppe * k; continue; }
                if (!_glyphs.TryGetValue((c, false), out var g)) continue;
                x += (g.Adv + tr) * _ppe * k;
                any = true;
            }
            return any ? x - tr * _ppe * k : x;
        }

        /// <summary>
        /// Draws <paramref name="text"/> with its capitals' middle at <paramref name="at"/>.y and its left end, middle or
        /// right end at <paramref name="at"/>.x (<paramref name="align"/>), capitals <paramref name="cap"/> high.
        /// <paramref name="gold"/>: the gold set (drawn as it is, the tint's alpha only); else the white set times
        /// <paramref name="tint"/>. <paramref name="age"/> (s since the word came; &lt; 0: no pop): each letter pops in
        /// 0.035 s after the one before, overshooting; <paramref name="bounce"/>: letters up and down by turns (a share of
        /// the cap); <paramref name="wave"/>: a wave running along them (a share of the cap, with <paramref name="time"/>).
        /// <paramref name="quad"/> gets each glyph: its rectangle on the screen (y down), its uv rectangle, its colour and
        /// a turn (degrees).
        /// </summary>
        public void Draw(string text, Vector2 at, float cap, Color tint, Align align, bool gold, Action<Rect, Rect, Color, float> quad,
                         float age = -1f, float bounce = 0f, float wave = 0f, float time = 0f, float track = -1f, float tilt = 0f)
        {
            if (string.IsNullOrEmpty(text) || quad == null || cap <= 0.5f) return;
            float k = cap / _ppe, tr = track < 0f ? _track : track;
            float width = Width(text, cap, tr);
            float x = align == Align.Left ? at.x : align == Align.Center ? at.x - width * 0.5f : at.x - width;
            float top = at.y - cap * 0.5f;
            var colour = gold ? new Color(1f, 1f, 1f, tint.a) : tint;
            int i = 0;
            foreach (char raw in text)
            {
                char c = Upper(raw);
                if (c == ' ') { x += _space * _ppe * k; i++; continue; }
                if (!_glyphs.TryGetValue((c, gold), out var g)) { i++; continue; }
                float s = 1f, a = 1f;
                if (age >= 0f)
                {
                    float t = age - i * 0.035f;
                    if (t <= 0f) { x += (g.Adv + tr) * _ppe * k; i++; continue; }
                    s = t < 0.09f ? Mathf.Lerp(0.2f, 1.25f, t / 0.09f) : t < 0.18f ? Mathf.Lerp(1.25f, 1f, (t - 0.09f) / 0.09f) : 1f;
                    a = Mathf.Clamp01(t / 0.06f);
                }
                float dy = bounce * cap * (i % 2 == 0 ? -1f : 1f) + wave * cap * Mathf.Sin(time * 7f - i * 0.7f);
                float cx = x + g.Adv * _ppe * k * 0.5f, cy = top + cap * 0.5f + dy;
                var r = new Rect(x - g.Ox * k, top - g.Oy * k + dy, g.W * k, g.H * k);
                if (s != 1f)
                    r = new Rect(cx + (r.x - cx) * s, cy + (r.y - cy) * s, r.width * s, r.height * s);
                var col = colour;
                col.a *= a;
                quad(r, g.Uv, col, tilt * (i % 2 == 0 ? -1f : 1f));
                x += (g.Adv + tr) * _ppe * k;
                i++;
            }
        }
    }
}
