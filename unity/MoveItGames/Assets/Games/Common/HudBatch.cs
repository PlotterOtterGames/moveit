using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MoveIt.Games
{
    /// <summary>
    /// An IMGUI interface's pictures (icons, bubbles, panels, frames) collected into one mesh and drawn in one go inside
    /// OnGUI, instead of one IMGUI draw each. On the box every IMGUI draw costs the main thread (IMGUI's layout of it) and
    /// the render thread (the Mali driver's work per draw): Vishu!'s ~140 picture draws a frame were ~30 % of its main
    /// thread and most of its render thread (2026-11-12). Words can join it too (<see cref="Text"/>: glyphs from a font's
    /// texture, after the pictures), else they stay IMGUI's.
    ///
    /// Drawn inside OnGUI's repaint, before the words, with IMGUI's blending: a game collects its pictures in a first pass
    /// over its HUD code, draws them (<see cref="Draw"/>), then runs the HUD code again for the words. Coordinates are
    /// IMGUI's (y down) before GUI.matrix; texture coordinates like
    /// <see cref="GUI.DrawTextureWithTexCoords(Rect, Texture, Rect)"/>'s (the rect's top shows the uv rect's top). Pictures
    /// come from two textures: the interface sheet and a shapes texture (<see cref="Image"/>, <see cref="Shape"/>).
    ///
    /// A picture shows its texture's colours times its colour (a tint, a word's colour) as given, on the box and in the
    /// editor alike, and translucent pieces blend in gamma as the art was painted: on the box the batch is drawn with the
    /// sRGB screen's encode switched off (<see cref="GammaBlend"/>), as the editor draws OnGUI, and the shader takes the
    /// texture's sample back to sRGB in both. Where a GPU can't switch the encode off, the shader takes the colour to
    /// linear instead (<see cref="SrgbScreen"/>): the same opaque colours, translucent pieces blended in linear. IMGUI's
    /// own pictures go through the encode: on the box a tinted one comes out pale (<see cref="Tint"/> gives GUI.color the
    /// batch's colour).
    /// </summary>
    public sealed class HudBatch : IDisposable
    {
        readonly Mesh _mesh;
        readonly Material _material;
        readonly List<Vector3> _verts = new List<Vector3>(1024);
        readonly List<Vector3> _uvs = new List<Vector3>(1024);
        readonly List<Color32> _colours = new List<Color32>(1024);
        readonly List<int> _tris = new List<int>(1536);

        public HudBatch(Texture sheet, Texture shapes)
        {
            var shader = Resources.Load<Shader>("TunduHudBatch");
            _material = new Material(shader) { name = "HUD batch", hideFlags = HideFlags.HideAndDontSave };
            _material.SetTexture("_MainTex", sheet);
            _material.SetTexture("_ShapeTex", shapes);
            _mesh = new Mesh { name = "HUD batch", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
        }

        static readonly int SrgbScreenId = Shader.PropertyToID("_SrgbScreen");
        static int _srgbScreen = -1, _gammaBlend = -1;

        /// <summary>
        /// Whether the HUD is drawn into a screen that encodes to sRGB what it is given: a player in linear colour space
        /// (the box: Android, OpenGL ES 3). There a picture's own colours come out right (its texture is decoded as it's
        /// read, then encoded again), but a colour's numbers are taken as linear and brightened by the encode: Pikturo!'s
        /// red paint dollop came out salmon pink beside the red stroke it paints, Superboks!'s navy plates a pale blue-grey,
        /// its health segments pastel (2026-11-20). The editor draws OnGUI in gamma, nothing encoded on the way out: a
        /// colour shows as given (a word's colour taken to linear came out far too dark: Pikturo!'s ink (59, 38, 71) as
        /// (11, 5, 16)), but a texture's sample still comes decoded, too dark unless encoded again (Pikturo!'s wood
        /// (223, 163, 101) as (182, 90, 32)). The batch itself is drawn there with the encode switched off where the GPU
        /// can (<see cref="GammaBlend"/>).
        /// </summary>
        public static bool SrgbScreen
        {
            get
            {
                if (_srgbScreen < 0)
                    _srgbScreen = !Application.isEditor && QualitySettings.activeColorSpace == ColorSpace.Linear ? 1 : 0;
                return _srgbScreen == 1;
            }
        }

        /// <summary>
        /// Whether the batch is drawn into the box's sRGB screen with its encode switched off, so that it blends in gamma,
        /// as the editor does and as the art was painted. With the encode on, translucent pieces blend in linear: a dark
        /// panel over a bright scene came out lighter (Gara!'s place panel, Night at 0.8 over the sky, (90, 93, 115)
        /// against the editor's (44, 55, 85); Zana!'s menu over the grass (64, 93, 63) against (37, 50, 60)), a soft
        /// shadow fainter, a glow wider (2026-11-21). Unity's GL.sRGBWrite does nothing on OpenGL ES (a grey drawn with it
        /// off came back encoded all the same on the box); the GPU needs GL_EXT_sRGB_write_control (the X98K Pro's
        /// Mali-G52 has it), switched by render events of the camera plugin around the batch's draw (srgb_write.cpp in
        /// libtundupose). Whether that works is seen once as the app starts: a pixel drawn each way
        /// (<see cref="SrgbWriteSwitches"/>). PerfLab's hudgamma=0 draws with the encode on.
        /// </summary>
        public static bool GammaBlend => _gammaBlend == 1 && PerfSwitches.Get("hudgamma") != "0";

#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("tundupose")] static extern IntPtr tundu_srgb_write_func();
        [DllImport("tundupose")] static extern int tundu_srgb_write_control();
        static IntPtr _srgbEvent;
#endif

        /// <summary>The screen's encode off (<paramref name="off"/>) or back to what it was: Unity's own switch (which
        /// keeps its state in step) and the plugin's render event, on the render thread in order with the draws.</summary>
        static void SrgbWrite(bool off, bool encode)
        {
            GL.sRGBWrite = !off && encode;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_srgbEvent != IntPtr.Zero) GL.IssuePluginEvent(_srgbEvent, off ? 0 : 1);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void TestScreen()
        {
            if (_gammaBlend >= 0 || !SrgbScreen) return;
            _gammaBlend = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            // the plugin's events are OpenGL ES calls (the box builds for OpenGL ES 3 first)
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3)
            {
                Debug.Log($"[HudBatch] {SystemInfo.graphicsDeviceType}, not OpenGL ES 3: HUD batches blend in linear");
                return;
            }
            try
            {
                _srgbEvent = tundu_srgb_write_func();
            }
            catch (Exception e)
            {
                Debug.Log($"[HudBatch] No sRGB switch in the camera plugin ({e.GetType().Name}): HUD batches blend in linear");
                return;
            }
#endif
            _gammaBlend = SrgbWriteSwitches(out string seen) ? 1 : 0;
            Debug.Log(_gammaBlend == 1
                ? $"[HudBatch] The screen's sRGB encode switches off ({seen}): HUD batches blend in gamma"
                : $"[HudBatch] The screen's sRGB encode doesn't switch off ({seen}): HUD batches blend in linear");
        }

        /// <summary>
        /// Whether the encode switches off here: a grey (128 of 255) is drawn into a 2 x 1 sRGB target once with the
        /// encode on and once with it off; read back they differ (188 against 128, or 128 against 55 where a read
        /// decodes) only if it switched. Run outside OnGUI (it changes the render target), once.
        /// </summary>
        static bool SrgbWriteSwitches(out string seen)
        {
            seen = "not drawn";
            var shader = Resources.Load<Shader>("TunduHudBatch");
            if (shader == null || !shader.isSupported) return false;
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat(SrgbScreenId, 0f);   // the colour as given: a word's quad over the white default font texture
            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(new List<Vector3> { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 1f, 0f), new Vector3(0f, 1f, 0f) });
            mesh.SetUVs(0, new List<Vector3> { new Vector3(0f, 0f, 2f), new Vector3(1f, 0f, 2f), new Vector3(1f, 1f, 2f), new Vector3(0f, 1f, 2f) });
            var grey = new Color32(128, 128, 128, 255);
            mesh.SetColors(new List<Color32> { grey, grey, grey, grey });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            var target = RenderTexture.GetTemporary(new RenderTextureDescriptor(2, 1, RenderTextureFormat.ARGB32, 0) { sRGB = true });
            var read = new Texture2D(2, 1, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            bool encode = GL.sRGBWrite, pushed = false, off = false;
            try
            {
                RenderTexture.active = target;
                GL.Clear(false, true, Color.clear);
                if (!material.SetPass(0)) return false;
                GL.PushMatrix();
                pushed = true;
                GL.LoadPixelMatrix(0f, 2f, 0f, 1f);
                Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
                SrgbWrite(true, encode);
                off = true;
                material.SetPass(0);   // a render event can leave Unity's state to be set again
                Graphics.DrawMeshNow(mesh, Matrix4x4.Translate(new Vector3(1f, 0f, 0f)));
                SrgbWrite(false, encode);
                off = false;
                read.ReadPixels(new Rect(0f, 0f, 2f, 1f), 0, 0, false);
                var px = read.GetPixels32();
                seen = $"grey 128 read back {px[0].r} encoded, {px[1].r} not";
#if UNITY_ANDROID && !UNITY_EDITOR
                seen += $"; GL_EXT_sRGB_write_control {tundu_srgb_write_control()}";
#endif
                return Mathf.Abs(px[0].r - px[1].r) > 30;
            }
            catch (Exception e)
            {
                seen = e.Message;
                return false;
            }
            finally
            {
                if (off) SrgbWrite(false, encode);
                if (pushed) GL.PopMatrix();
                GL.sRGBWrite = encode;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(read);
                UnityEngine.Object.Destroy(mesh);
                UnityEngine.Object.Destroy(material);
            }
        }

        /// <summary>
        /// A colour for a picture IMGUI draws beside the batch's (GUI.color): IMGUI takes a picture's tint as numbers to
        /// write, so on the box's sRGB screen it comes out pale; this is the colour that shows as <paramref name="c"/>
        /// there (in the editor <paramref name="c"/> itself). Not for IMGUI's words: it converts a label's colour itself.
        /// </summary>
        public static Color Tint(Color c) => SrgbScreen ? c.linear : c;

        public int Quads => _verts.Count / 4;

        public void Dispose()
        {
            UnityEngine.Object.Destroy(_mesh);
            UnityEngine.Object.Destroy(_material);
        }

        public void Clear()
        {
            _verts.Clear();
            _uvs.Clear();
            _colours.Clear();
            _tris.Clear();
            _texts.Clear();
        }

        /// <summary>A picture from the interface sheet (a negative width or height mirrors it, like IMGUI).</summary>
        public void Image(Rect r, Rect uv, Color tint) => Quad(r, uv, 0f, tint);

        /// <summary>A picture from the interface sheet turned <paramref name="degrees"/> about its rectangle's centre
        /// (clockwise on the screen, like a z rotation in GUI.matrix around that point).</summary>
        public void Image(Rect r, Rect uv, Color tint, float degrees)
        {
            if (degrees == 0f)
            {
                Quad(r, uv, 0f, tint);
                return;
            }
            var c = r.center;
            float a = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            Vector2 Turn(float x, float y)
            {
                float dx = x - c.x, dy = y - c.y;
                return new Vector2(c.x + dx * cos - dy * sin, c.y + dx * sin + dy * cos);
            }
            Quad(Turn(r.xMin, r.yMin), Turn(r.xMax, r.yMin), Turn(r.xMax, r.yMax), Turn(r.xMin, r.yMax), uv, 0f, tint);
        }

        /// <summary>A picture from the interface sheet turned <paramref name="degrees"/> (clockwise on the screen) about
        /// <paramref name="pivot"/>, any point (a charm swinging from its ring, a paddle raised from its handle).</summary>
        public void Image(Rect r, Rect uv, Color tint, float degrees, Vector2 pivot) => Picture(r, uv, tint, false, degrees, pivot);

        /// <summary>A picture from the interface sheet, or from the second texture (<paramref name="shapes"/>: a game may
        /// keep a second sheet of pictures there, Vishu!'s show), turned <paramref name="degrees"/> about
        /// <paramref name="pivot"/>. A negative width or height mirrors it.</summary>
        public void Picture(Rect r, Rect uv, Color tint, bool shapes, float degrees, Vector2 pivot)
        {
            float layer = shapes ? 1f : 0f;
            if (degrees == 0f)
            {
                Quad(r, uv, layer, tint);
                return;
            }
            float a = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            Vector2 Turned(float x, float y)
            {
                float dx = x - pivot.x, dy = y - pivot.y;
                return new Vector2(pivot.x + dx * cos - dy * sin, pivot.y + dx * sin + dy * cos);
            }
            Quad(Turned(r.xMin, r.yMin), Turned(r.xMax, r.yMin), Turned(r.xMax, r.yMax), Turned(r.xMin, r.yMax), uv, layer, tint);
        }

        /// <summary>A piece of the shapes texture.</summary>
        public void Shape(Rect r, Rect uv, Color tint) => Quad(r, uv, 1f, tint);

        /// <summary>Part of a picture as any four-cornered shape: its corners on the screen (top left, top right, bottom
        /// right, bottom left) and in the texture. For a shape that fills only part of its rectangle (a beam's cone):
        /// the empty rest isn't drawn, and on the box's GPU every pixel drawn costs, transparent or not. The texture's
        /// corners should be a scaled, turned copy of the screen's (two triangles, each mapped flat).</summary>
        public void Corners(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3,
                            Color tint, bool shapes) =>
            Quad(p0, p1, p2, p3, uv0, uv1, uv2, uv3, shapes ? 1f : 0f, tint);

        /// <summary>
        /// A shape stretched over <paramref name="r"/> in nine pieces, like an IMGUI style's background with a border:
        /// corners <paramref name="border"/> units on the screen, <paramref name="uvBorder"/> of the texture. Without its
        /// <paramref name="middle"/>: a frame (a clear middle would still be blended over everything inside it).
        /// <paramref name="fromSheet"/>: the picture is on the interface sheet, not the shapes texture.
        /// </summary>
        public void Nine(Rect r, float border, Rect uv, Vector2 uvBorder, Color tint, bool middle = true, bool fromSheet = false)
        {
            // (kept, not made anew: a HUD draws a dozen of these a frame)
            float[] xs = Four(_nineX, r.xMin, r.xMin + border, r.xMax - border, r.xMax);
            float[] ys = Four(_nineY, r.yMin, r.yMin + border, r.yMax - border, r.yMax);
            float[] us = Four(_nineU, uv.xMin, uv.xMin + uvBorder.x, uv.xMax - uvBorder.x, uv.xMax);
            // the screen's top row shows the texture's top band
            float[] vs = Four(_nineV, uv.yMax, uv.yMax - uvBorder.y, uv.yMin + uvBorder.y, uv.yMin);
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    if (xs[i + 1] <= xs[i] || ys[j + 1] <= ys[j] || (!middle && i == 1 && j == 1)) continue;
                    Quad(new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]),
                         Rect.MinMaxRect(us[i], vs[j + 1], us[i + 1], vs[j]), fromSheet ? 0f : 1f, tint);
                }
        }

        readonly float[] _nineX = new float[4], _nineY = new float[4], _nineU = new float[4], _nineV = new float[4];

        static float[] Four(float[] into, float a, float b, float c, float d)
        {
            into[0] = a;
            into[1] = b;
            into[2] = c;
            into[3] = d;
            return into;
        }

        // ------------------------------------------------------------------------------------------------ words

        readonly List<(Rect r, string text, int size, FontStyle style, Color colour, TextAnchor anchor, RectOffset padding, float grow)> _texts =
            new List<(Rect, string, int, FontStyle, Color, TextAnchor, RectOffset, float)>();
        Font _font;

        // The font's line as IMGUI lays it out (Unity's LegacyRuntime font, Arial's metrics): the ascender and descender
        // as shares of the size; a line is centred by them, not by its glyphs.
        const float Ascender = 0.905f, Descender = 0.212f;

        /// <summary>
        /// Words drawn by the batch, after all its pictures (in the order they came): one line of <paramref name="font"/>'s
        /// glyphs, rasterised at the size they take on the screen and laid out in <paramref name="r"/> like an IMGUI label
        /// with that <paramref name="anchor"/> and <paramref name="padding"/> (the style's). <paramref name="grow"/> scales
        /// the line about its anchor without rasterising another size (a pop).
        /// </summary>
        public void Text(Font font, Rect r, string text, int size, FontStyle style, Color colour, TextAnchor anchor,
                         RectOffset padding = null, float grow = 1f)
        {
            if (font == null || string.IsNullOrEmpty(text) || colour.a <= 0f) return;
            _font = font;
            _texts.Add((r, text, size, style, colour, anchor, padding, grow));
        }

        /// <summary>The words' glyphs, once every text's characters are in the font's texture (asking for some can
        /// rebuild it, which moves the glyphs asked for before: IMGUI's widths are measured first, which asks for the
        /// characters at the HUD's size). <paramref name="scale"/>: screen pixels per HUD unit.</summary>
        void AddTexts(float scale)
        {
            if (_texts.Count == 0 || _font == null) return;
            _lineWidths.Clear();
            foreach (var t in _texts) _lineWidths.Add(ImguiWidth(t.text, t.size, t.style));
            RequestCharacters(scale);
            for (int i = 0; i < _texts.Count; i++) Glyphs(_texts[i], _lineWidths[i], scale);
            _texts.Clear();
        }

        /// <summary>
        /// Every line's characters asked of the font's texture before any glyph is looked up, each character once a frame
        /// per size and style (one request a size and style: a request per line was ~1.2 % of Vrapo!'s main thread on the
        /// box, its HUD repeating the same few characters, 2026-12-04).
        /// </summary>
        void RequestCharacters(float scale)
        {
            _wanted.Clear();
            foreach (var t in _texts)
            {
                var key = (Px(t.size, scale), t.style);
                if (!_wanted.TryGetValue(key, out var chars)) _wanted[key] = chars = Chars(_wanted.Count);
                foreach (char c in t.text) chars.Add(c);
            }
            foreach (var pair in _wanted)
            {
                _request.Clear();
                foreach (char c in pair.Value) _request.Append(c);
                pair.Value.Clear();
                _font.RequestCharactersInTexture(_request.ToString(), pair.Key.Item1, pair.Key.Item2);
            }
        }

        HashSet<char> Chars(int index)
        {
            while (_charSets.Count <= index) _charSets.Add(new HashSet<char>());
            return _charSets[index];
        }

        readonly Dictionary<(int, FontStyle), HashSet<char>> _wanted = new Dictionary<(int, FontStyle), HashSet<char>>();
        readonly List<HashSet<char>> _charSets = new List<HashSet<char>>();
        readonly System.Text.StringBuilder _request = new System.Text.StringBuilder(128);

        readonly List<float> _lineWidths = new List<float>(64);
        readonly Dictionary<LineShape, float> _imguiWidths = new Dictionary<LineShape, float>();

        /// <summary>
        /// A line as IMGUI measures it: its text with every digit counted as a 0 (the font's digits are all as wide:
        /// tabular figures), its size and style. A score or a clock changes every frame and was measured every frame
        /// (GUIStyle.CalcSize, ~3 % of Vrapo!'s main thread on the box, 2026-12-04); now each shape of it once.
        /// </summary>
        readonly struct LineShape : IEquatable<LineShape>
        {
            public readonly string Text;
            public readonly int Size;
            public readonly FontStyle Style;
            readonly int _hash;

            public LineShape(string text, int size, FontStyle style)
            {
                Text = text;
                Size = size;
                Style = style;
                int h = size * 31 + (int)style;
                foreach (char c in text) h = h * 31 + Shape(c);
                _hash = h;
            }

            static char Shape(char c) => c >= '0' && c <= '9' ? '0' : c;

            public bool Equals(LineShape other)
            {
                if (_hash != other._hash || Size != other.Size || Style != other.Style || Text.Length != other.Text.Length) return false;
                for (int i = 0; i < Text.Length; i++)
                    if (Shape(Text[i]) != Shape(other.Text[i])) return false;
                return true;
            }

            public override bool Equals(object obj) => obj is LineShape other && Equals(other);
            public override int GetHashCode() => _hash;

            /// <summary>The text as measured: its digits as 0s.</summary>
            public string Measured()
            {
                bool digits = false;
                foreach (char c in Text) digits |= c >= '1' && c <= '9';
                if (!digits) return Text;
                var chars = Text.ToCharArray();
                for (int i = 0; i < chars.Length; i++) chars[i] = Shape(chars[i]);
                return new string(chars);
            }
        }
        GUIStyle _measure;
        Font _measured;

        /// <summary>
        /// How wide IMGUI lays the line out, in HUD units: IMGUI places a label's glyphs by their advances at the HUD's
        /// size (before GUI.matrix scales them to the screen), and its synthesised bold a little wider than
        /// GetCharacterInfo's advances say. Laid out by those advances at the screen's size the batch's lines came out ~10 %
        /// narrower than IMGUI's on the box (Zana!'s menu at a 0.75 screen scale, 2026-11-17 night; the glyphs themselves
        /// the same height). Remembered per line (the HUD's lines rarely change).
        /// </summary>
        float ImguiWidth(string text, int size, FontStyle style)
        {
            if (_measured != _font)
            {
                _imguiWidths.Clear();
                _measured = _font;
            }
            var key = new LineShape(text, size, style);
            if (_imguiWidths.TryGetValue(key, out float w)) return w;
            _measure ??= new GUIStyle { wordWrap = false, padding = new RectOffset(), margin = new RectOffset(), border = new RectOffset() };
            _measure.font = _font;
            _measure.fontSize = size;
            _measure.fontStyle = style;
            w = _measure.CalcSize(new GUIContent(key.Measured())).x;
            if (_imguiWidths.Count >= 1024) _imguiWidths.Clear();
            _imguiWidths[key] = w;
            return w;
        }

        static int Px(int size, float scale) => Mathf.Max(4, Mathf.RoundToInt(size * scale));

        readonly List<(bool found, CharacterInfo info)> _glyphs = new List<(bool, CharacterInfo)>(64);

        void Glyphs((Rect r, string text, int size, FontStyle style, Color colour, TextAnchor anchor, RectOffset padding, float grow) t,
                    float imguiWidth, float scale)
        {
            int px = Px(t.size, scale);
            float width = 0f;
            _glyphs.Clear();
            foreach (char c in t.text)
            {
                bool found = _font.GetCharacterInfo(c, out var ci, px, t.style);
                _glyphs.Add((found, ci));
                if (found) width += ci.advance;
            }
            // IMGUI's line width: the advances spread to it (the glyphs keep their size)
            float spread = width > 0f && imguiWidth > 0f ? imguiWidth * scale / width : 1f;
            width *= spread;
            // as given: on the box the shader takes it to linear like every colour of the batch, as IMGUI does a label's
            // there (written as given it came out paler: ZJARR's (255, 188, 139) as (255, 223, 195)); in the editor IMGUI
            // writes a label's colour as given too
            var colour = t.colour;
            // the box the line is aligned in (the style's padding inside the rect), in screen pixels
            var r = t.r;
            if (t.padding != null)
                r = new Rect(r.x + t.padding.left, r.y + t.padding.top, r.width - t.padding.horizontal, r.height - t.padding.vertical);
            float k = t.grow;
            float w = width * k, ascent = Ascender * px * k, height = (Ascender + Descender) * px * k;
            float x0 = r.x * scale, x1 = r.xMax * scale, y0 = r.y * scale, y1 = r.yMax * scale;
            int column = (int)t.anchor % 3, row = (int)t.anchor / 3;
            float x = column == 0 ? x0 : column == 1 ? (x0 + x1 - w) * 0.5f : x1 - w;
            float top = row == 0 ? y0 : row == 1 ? (y0 + y1 - height) * 0.5f : y1 - height;
            // whole pixels on the screen: the glyphs were rasterised for them
            x = Mathf.Round(x);
            float baseline = Mathf.Round(top + ascent);
            float inv = 1f / scale;
            foreach (var (found, ci) in _glyphs)
            {
                if (!found) continue;
                if (ci.maxX > ci.minX && ci.maxY > ci.minY)
                {
                    // each glyph on a whole pixel (the spread advances aren't whole), unless the line is popping
                    float gx = k == 1f ? Mathf.Round(x) : x;
                    float left = (gx + ci.minX * k) * inv, right = (gx + ci.maxX * k) * inv;
                    float up = (baseline - ci.maxY * k) * inv, down = (baseline - ci.minY * k) * inv;
                    Quad(new Vector2(left, up), new Vector2(right, up), new Vector2(right, down), new Vector2(left, down),
                         ci.uvTopLeft, ci.uvTopRight, ci.uvBottomRight, ci.uvBottomLeft, 2f, colour);
                }
                x += ci.advance * spread * k;
            }
        }

        // ------------------------------------------------------------------------------------------------ quads

        void Quad(Rect r, Rect uv, float layer, Color tint)
        {
            float x0 = r.x, x1 = r.x + r.width, y0 = r.y, y1 = r.y + r.height;
            Quad(new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), uv, layer, tint);
        }

        /// <summary>A quad from its corners: top left (the uv rect's top left), top right, bottom right, bottom left.</summary>
        void Quad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Rect uv, float layer, Color tint) =>
            Quad(p0, p1, p2, p3, new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin),
                 new Vector2(uv.xMin, uv.yMin), layer, tint);

        /// <summary>A quad from its corners and each corner's texture coordinates (a font's glyphs can lie turned).</summary>
        void Quad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, float layer, Color tint)
        {
            int n = _verts.Count;
            _verts.Add(p0);
            _verts.Add(p1);
            _verts.Add(p2);
            _verts.Add(p3);
            _uvs.Add(new Vector3(uv0.x, uv0.y, layer));
            _uvs.Add(new Vector3(uv1.x, uv1.y, layer));
            _uvs.Add(new Vector3(uv2.x, uv2.y, layer));
            _uvs.Add(new Vector3(uv3.x, uv3.y, layer));
            Color32 c = tint;
            _colours.Add(c);
            _colours.Add(c);
            _colours.Add(c);
            _colours.Add(c);
            _tris.Add(n);
            _tris.Add(n + 1);
            _tris.Add(n + 2);
            _tris.Add(n);
            _tris.Add(n + 2);
            _tris.Add(n + 3);
        }

        /// <summary>Draws what was collected, in the order it came (call during OnGUI's repaint, with GUI.matrix).</summary>
        public void Draw(Matrix4x4 guiMatrix)
        {
            AddTexts(guiMatrix.m11);
            if (_verts.Count == 0) return;
            if (_font != null) _material.SetTexture("_FontTex", _font.material.mainTexture);
            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_colours);
            _mesh.SetTriangles(_tris, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e6f, 1e6f, 10f));
            // the box with its screen's encode switched off draws exactly as the editor does (the colour as given, the
            // sample back to sRGB, blended in gamma); with it on, the colour goes in linear
            bool gamma = GammaBlend, encode = GL.sRGBWrite;
            _material.SetFloat(SrgbScreenId, SrgbScreen && !gamma ? 1f : 0f);
            if (gamma) SrgbWrite(true, encode);
            if (_material.SetPass(0))
            {
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);   // IMGUI's screen: y down
                Graphics.DrawMeshNow(_mesh, guiMatrix);
                GL.PopMatrix();
            }
            if (gamma) SrgbWrite(false, encode);
        }
    }
}
