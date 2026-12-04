using UnityEngine;

namespace MoveIt.Games
{
    /// <summary>
    /// White shapes for an IMGUI screen drawn into a <see cref="HudBatch"/> that has no interface sheet of its own (Tenis!'s
    /// and Volejboll!'s menus, 2026-11-27): a disc with an antialiased edge (rounded boxes and pills, in nine pieces) and a
    /// white block (plain boxes, sampled well inside so its edges never blur in). Made once.
    /// </summary>
    public static class HudShapes
    {
        const int Width = 160, Height = 128, DiscSize = 128;
        static Texture2D _texture;
        static Rect _disc, _white;

        public static Texture2D Texture
        {
            get
            {
                if (_texture == null) Make();
                return _texture;
            }
        }

        /// <summary>The disc's place in <see cref="Texture"/> (uv).</summary>
        public static Rect Disc
        {
            get
            {
                if (_texture == null) Make();
                return _disc;
            }
        }

        /// <summary>The white block's middle (uv).</summary>
        public static Rect White
        {
            get
            {
                if (_texture == null) Make();
                return _white;
            }
        }

        static void Make()
        {
            var px = new Color32[Width * Height];
            // the disc as Gara!'s HUD atlas draws its own (KartHudAtlas.Disc)
            float r = DiscSize * 0.5f;
            for (int j = 0; j < DiscSize; j++)
                for (int i = 0; i < DiscSize; i++)
                {
                    float d = Mathf.Sqrt((i + 0.5f - r) * (i + 0.5f - r) + (j + 0.5f - r) * (j + 0.5f - r));
                    px[j * Width + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - 1.5f - d) * 255f));
                }
            for (int j = 0; j < 16; j++)
                for (int i = 136; i < 152; i++)
                    px[j * Width + i] = new Color32(255, 255, 255, 255);
            _texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true)
            {
                name = "HUD shapes", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            _texture.SetPixels32(px);
            _texture.Apply(true, true);
            _disc = new Rect(0f, 0f, DiscSize / (float)Width, DiscSize / (float)Height);
            _white = new Rect(140f / Width, 4f / Height, 8f / Width, 8f / Height);
        }
    }

    /// <summary>Which pass of a batched IMGUI screen is being drawn: all with IMGUI (not batched), the batch's pictures (and
    /// its words), or what IMGUI still draws after the batch.</summary>
    public enum HudPaintPass { All, Pictures, Words }

    /// <summary>
    /// The pieces a menu is drawn with (plain boxes, rounded boxes, one-line bold words without an outline, a small
    /// picture), either with IMGUI (<see cref="Imgui"/>) or into a <see cref="HudBatch"/> made with <see cref="HudShapes"/>
    /// (a draw call for the whole menu instead of one per piece: ~0.16 ms of the box's render thread each). The screen
    /// draws itself twice when batched: once with <see cref="Pass"/> at <see cref="HudPaintPass.Pictures"/> (boxes and
    /// words go into the batch, which it then draws), once at <see cref="HudPaintPass.Words"/> (only what IMGUI keeps: the
    /// pictures that aren't on the shapes texture). On the box the batch shows colours as designed (the editor's), where
    /// IMGUI's tinted pictures came out pale (CLAUDE.md, the gotcha on OnGUI's colours).
    /// </summary>
    public sealed class HudPaint
    {
        /// <summary>IMGUI only, a draw per piece (as before).</summary>
        public static readonly HudPaint Imgui = new HudPaint(null);

        readonly HudBatch _batch;

        /// <summary>The pass being drawn (always <see cref="HudPaintPass.All"/> without a batch).</summary>
        public HudPaintPass Pass = HudPaintPass.All;

        public HudPaint(HudBatch batch) => _batch = batch;

        bool Batching => _batch != null && Pass != HudPaintPass.All;

        public void Box(Rect r, Color colour)
        {
            if (!Batching) GameHud.Box(r, colour);
            else if (Pass == HudPaintPass.Pictures) _batch.Image(r, HudShapes.White, colour);
        }

        /// <summary>A flat rounded box (<see cref="SportHud.Rounded"/>; a pill when the radius is half its height).</summary>
        public void Round(Rect r, Color colour, float radius)
        {
            if (!Batching)
            {
                SportHud.Rounded(r, colour, radius);
                return;
            }
            if (Pass != HudPaintPass.Pictures) return;
            var disc = HudShapes.Disc;
            float border = Mathf.Min(radius, r.height / 2f, r.width / 2f);
            _batch.Nine(r, border, disc, new Vector2(disc.width / 2f, disc.height / 2f), colour, true, true);
        }

        /// <summary>One line of bold words without an outline (<see cref="SportHud.Text(Rect, string, int, Color, TextAnchor, float, Color?, bool)"/>).</summary>
        public void Text(Rect r, string text, int size, Color colour, TextAnchor anchor)
        {
            if (!Batching) SportHud.Text(r, text, size, colour, anchor, 0f);
            else if (Pass == HudPaintPass.Pictures) SportHud.Text(_batch, r, text, size, colour, anchor, 0f);
        }

        /// <summary>Words with a drop shadow (two lines: the shadow 2, 3 units down and right).</summary>
        public void Label(Rect r, string text, int size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            Text(new Rect(r.x + 2f, r.y + 3f, r.width, r.height), text, size, new Color(0f, 0f, 0f, 0.65f * colour.a), anchor);
            Text(r, text, size, colour, anchor);
        }

        /// <summary>A small picture that isn't on the shapes texture (a cup won): IMGUI's, after the batch.</summary>
        public void Picture(Rect r, Texture texture, Color tint)
        {
            if (texture == null || Pass == HudPaintPass.Pictures) return;
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(r, texture);
            GUI.color = old;
        }

        /// <summary>True on the pass where IMGUI draws what isn't batched (not batched at all, or after the batch).</summary>
        public bool ImguiPass => Pass != HudPaintPass.Pictures;
    }
}
