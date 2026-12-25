using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Paint
{
    /// <summary>
    /// The room round the paper (2026-12-24): a child's painting corner (art/paint/studio.py, one picture: the light sheet of paper is in it, in its light),
    /// the living paintbrush (<see cref="PaintPal"/>), and the photos one saves, hung in the two frames on the wall.
    ///
    /// <b>Nobody there</b>: the tools slide away, and on an untouched sheet the character writes the game's name with its hair, then waves. <b>Somebody comes</b>:
    /// it leaps to its corner under the tools, they slide in, and until the first stroke it shows what to do: its arm goes up. Then it watches the hand.
    /// </summary>
    public sealed partial class PaintGame
    {
        /// <summary>The room's picture is this much wider than a 16:9 screen (HUD px); its middle is the screen's.</summary>
        const float RoomWidth = 2240f, RoomMiddle = 960f;
        /// <summary>The frames on its wall (HUD px on a 16:9 screen; studio.py FRAMES).</summary>
        static readonly Rect[] Frames = { new Rect(1756f, 178f, 136f, 102f), new Rect(1756f, 334f, 136f, 102f) };
        const float CelebrateSeconds = 4.5f;
        /// <summary>Behind everything: the room's wall (a camera without a picture yet).</summary>
        static readonly Color WallColor = Hex("#EBD3A3");

        /// <summary>Somebody is in front of the camera, or was a moment ago (without a camera: the mouse or a key moved).</summary>
        public bool Someone { get; private set; }
        /// <summary>The tools stay out although nobody is there (tests, measuring).</summary>
        public bool StayOpen { get; set; }
        /// <summary>Nobody there and nothing painted: the character writes the name.</summary>
        public bool TitleShows => !Someone && CurrentMode == Mode.Paper && _sheet == 0 && !_touchedSheet;

        PaintPal _pal;
        Transform _roomQuad, _palShadow, _flyer;
        readonly Transform[] _wall = new Transform[2];
        readonly Material[] _wallMats = new Material[2];
        Material _roomMat, _palShadowMat, _flyerMat;
        /// <summary>The photos on the wall, the newest first.</summary>
        readonly List<Texture> _photos = new List<Texture>();
        float _someoneUntil, _in, _arrivedAt = -99f, _flyAt = -99f;
        bool _touchedSheet;
        Rect _flyFrom;

        void StartRoom()
        {
            _aloneSince = Time.unscaledTime;
            _roomMat = new Material(backgroundMaterial);
            _roomMat.SetTexture("_BaseMap", roomTexture != null ? roomTexture : Texture2D.whiteTexture);
            _roomMat.SetColor("_BaseColor", roomTexture != null ? Color.white : WallColor);
            _roomQuad = CreateQuad("Room", _roomMat, -5);
            for (int i = 0; i < _wall.Length; i++)
            {
                _wallMats[i] = new Material(backgroundMaterial);
                _wall[i] = CreateQuad($"Photo {i + 1} on the wall", _wallMats[i], -4);
                _wall[i].gameObject.SetActive(false);
            }
            _flyerMat = new Material(backgroundMaterial);
            _flyer = CreateQuad("Photo flying to the wall", _flyerMat, 6);
            _flyer.gameObject.SetActive(false);
            LoadWall();

            if (palModel != null && palMaterial != null)
            {
                _pal = new PaintPal(palModel, palMaterial, transform);
                _palShadowMat = new Material(lineArtMaterial);
                _palShadowMat.SetColor("_BaseColor", Color.white);
                _palShadow = CreateQuad("Pal's shadow", _palShadowMat, 10);
            }
            ReadName();
        }

        void EndRoom()
        {
            _pal?.Destroy();
            foreach (var m in new[] { _roomMat, _palShadowMat, _flyerMat, _wallMats[0], _wallMats[1] })
                if (m != null) Destroy(m);
            foreach (var t in _photos) Drop(t);
            _photos.Clear();
            foreach (var s in _name)
            {
                s.Now.Mesh.Destroy();
                s.Old.Mesh.Destroy();
            }
        }

        static void Drop(Texture t)
        {
            if (t is RenderTexture rt) rt.Release();
            if (t != null) Destroy(t);
        }

        void UpdateRoom(Body body, float dt)
        {
            float now = Time.unscaledTime, cx = _guiWidth * 0.5f;
            UpdatePresence(body, now);
            _in = Mathf.MoveTowards(_in, Someone && !Celebrating ? 1f : 0f, dt / 0.45f);
            Place(_roomQuad, new Rect(cx - RoomWidth * 0.5f, 0f, RoomWidth, GameHud.Height));
            UpdateName(dt);
            UpdateWall(now, cx);
            UpdatePal(now, dt, cx);
            if (Alone > AloneSeconds && !_nameTip.HasValue) BoxGraphics.MayRest();
        }

        /// <summary>A picture was just finished: the tools make room, the character jumps for joy beside it.</summary>
        bool Celebrating => Time.unscaledTime < _celebrateUntil;

        /// <summary>After this long with nobody there the character just stands, and the box may rest (<see cref="BoxGraphics.MayRest"/>).</summary>
        const float AloneSeconds = 90f;
        float _aloneSince;
        float Alone => Someone ? 0f : Time.unscaledTime - _aloneSince;

        void UpdatePresence(Body body, float now)
        {
            bool moved = body != null || StayOpen;
            if (!moved && Keyboard.current != null && Keyboard.current.anyKey.isPressed) moved = true;
            if (!moved && UsingMouse && Mouse.current != null && Application.isFocused && (Mouse.current.delta.ReadValue().sqrMagnitude > 4f || Mouse.current.leftButton.isPressed)) moved = true;
            if (moved) _someoneUntil = now + (body != null ? 3f : 12f);
            bool someone = now < _someoneUntil;
            if (someone == Someone) return;
            Someone = someone;
            _aloneSince = now;
            if (someone)
            {
                _arrivedAt = now;
                _pal?.Wave(1.7f);
            }
            Debug.Log($"[Paint] {(someone ? "Somebody is there" : "Nobody is there")}");
        }

        // ---------------------------------------------------------------- the character

        void UpdatePal(float now, float dt, float cx)
        {
            if (_pal == null) return;
            bool finished = Celebrating;
            Hand painting = null, shown = null;
            foreach (var h in _hands)
            {
                if (!h.CursorVisible) continue;
                shown ??= h;
                if (h.Pen.State == PenState.Painting) painting ??= h;
            }
            var watched = painting ?? shown;

            if (CurrentMode == Mode.Camera)   // (the child is the picture there)
            {
                _pal.Tip = null;
                _pal.GoTo(new Vector2(cx - 712f, GameHud.Height + 330f), 274f);
                if (!_pal.Leaping) _pal.Visible = false;
            }
            else
            {
                _pal.Visible = true;
                _pal.Tip = _nameTip;
                if (!_nameTip.HasValue)
                {
                    if (Someone && !finished) _pal.GoTo(new Vector2(cx - 712f, 1050f), 274f);
                    else _pal.GoTo(new Vector2(cx - 742f, 1050f), 530f);
                }
            }
            _pal.Look = Someone && !finished && watched != null ? watched.Cursor : (Vector2?)null;
            _pal.Paint = _nameTip.HasValue ? _nameColour
                : Tool == PaintTool.Rainbow ? Color.HSVToRGB(Mathf.Repeat(now * 0.4f, 1f), 0.75f, 1f) : Palette[ColorIndex];
            if (!Someone && !_nameTip.HasValue && Mathf.Repeat(now, 7f) < 0.05f) _pal.Wave(2.2f);

            // what to do, shown instead of told: an arm goes up (with two hands the switch's first)
            float up = 0f, first = 0f;
            if (Someone && !finished && watched == null && (StrokeCount == 0 ? now - _arrivedAt > 1.4f : now - _lastPaintAt > 6f))
            {
                float t = Mathf.Repeat(now, 3.2f);
                float Rise(float from, float to) => Mathf.Clamp01((t - from) / 0.35f) * Mathf.Clamp01((to - t) / 0.35f);
                up = Rise(Switched ? 0.9f : 0.4f, 2.5f);
                first = Switched ? Rise(0.3f, 2.5f) : 0f;
            }
            bool right = !Switched || RightHanded;
            _pal.RaiseRight = right ? up : first;
            _pal.RaiseLeft = right ? first : up;

            _pal.Update(dt, ToWorld, PerPixel);

            bool stands = _pal.Visible && !_nameTip.HasValue;
            if (_palShadow.gameObject.activeSelf != stands) _palShadow.gameObject.SetActive(stands);
            if (!stands || !MakeHud() || !_ui.TryGetValue("floor", out var uv)) return;
            _palShadowMat.SetTexture("_BaseMap", uiSheet);
            _palShadowMat.SetTextureScale("_BaseMap", uv.size);
            _palShadowMat.SetTextureOffset("_BaseMap", uv.position);
            float air = Mathf.Clamp01(_pal.Air / (0.4f * _pal.Size)), wide = _pal.Size * (0.60f - 0.16f * air);
            _palShadowMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.55f - 0.35f * air));
            Place(_palShadow, Around(_pal.Feet + new Vector2(0f, -4f), wide, wide * 0.26f));
        }

        // ---------------------------------------------------------------- the name, written while nobody is there

        sealed class NameStroke
        {
            public int Colour;
            public readonly List<Vector2> Points = new List<Vector2>();   // canvas px
            public float Length;
            public bool Dot;
            public Layer Now = new Layer(), Old = new Layer();
        }

        readonly List<NameStroke> _name = new List<NameStroke>();
        static readonly (Color, Color)[] NameColours =
        {
            (Hex("#3C7DD2"), Hex("#F0654F")), (Hex("#2FA84F"), Hex("#FF9F1C")), (Hex("#7B61FF"), Hex("#FFC93C")), (Hex("#FF7EC8"), Hex("#31C6F4")),
        };
        int _nameStroke = -1, _nameRound;
        float _nameAlong, _nameHop, _nameHopSeconds, _nameDoneAt, _nameFade = 1f;
        Vector2 _nameFrom;
        Vector2? _nameTip;
        Color _nameColour;

        [Serializable]
        sealed class NameJson
        {
            public NameStrokeJson[] name;
        }

        [Serializable]
        sealed class NameStrokeJson
        {
            public int colour;
            public float[] points;
        }

        /// <summary>The name's strokes (tools/paint/hud_art.py: the same the logo is made of), laid out on the paper.</summary>
        void ReadName()
        {
            _name.Clear();
            var data = uiJson != null ? JsonUtility.FromJson<NameJson>(uiJson.text) : null;
            if (data?.name == null) return;
            float x1 = data.name.Max(s => s.points.Where((_, i) => i % 2 == 0).Max());
            float u = _paperCanvas.Width * 0.80f / x1, x0 = _paperCanvas.Width * 0.10f, y0 = _paperCanvas.Height * 0.5f - 0.5f * u;
            foreach (var s in data.name)
            {
                var n = new NameStroke { Colour = s.colour };
                for (int i = 0; i + 1 < s.points.Length; i += 2) n.Points.Add(new Vector2(x0 + s.points[i] * u, y0 - s.points[i + 1] * u));
                // the t's bar: the brush's dry end is most of so short a stroke, so it goes further than the logo's
                Vector2 first = n.Points[0], end = n.Points[n.Points.Count - 1];
                if (n.Points.Count == 2 && Mathf.Abs(end.y - first.y) < 0.2f * (end.x - first.x) && end.x - first.x > 0.2f * u)
                {
                    n.Points[0] = Vector2.LerpUnclamped(first, end, -0.10f);
                    n.Points[1] = Vector2.LerpUnclamped(first, end, 1.42f);
                }
                n.Length = StrokeShaper.Length(n.Points);
                if (n.Length < 0.1f * u)   // a dot: a tiny round
                {
                    var c = n.Points[0];
                    n.Points.Clear();
                    for (int i = 0; i <= 32; i++) n.Points.Add(c + new Vector2(Mathf.Cos(i * Mathf.PI / 16f), Mathf.Sin(i * Mathf.PI / 16f)) * 0.045f * u);
                    n.Dot = true;
                    n.Length = StrokeShaper.Length(n.Points);
                }
                foreach (var l in new[] { n.Now, n.Old })
                    l.Style = new PaintRibbon.Style
                    {
                        Width = (n.Dot ? 0.22f : 0.27f) * u, Texture = StrokeTexture.Paint, Closed = n.Dot, RainbowPeriod = 900f, Linear = QualitySettings.activeColorSpace == ColorSpace.Linear,
                    };
                _name.Add(n);
            }
        }

        void UpdateName(float dt)
        {
            _nameTip = null;
            if (_name.Count == 0 || _stroke == null) return;
            if (!TitleShows || _pal == null)
            {
                if (_nameStroke < 0) return;
                _nameFade -= dt / 0.35f;   // somebody came: it makes room
                if (_nameFade <= 0f || CurrentMode != Mode.Paper || _sheet != 0 || _touchedSheet)
                {
                    _nameStroke = -1;
                    _nameFade = 1f;
                    foreach (var s in _name)
                    {
                        s.Now.Mesh.Clear();
                        s.Old.Mesh.Clear();
                    }
                }
                // (premultiplied paint: all four fade together, as numbers)
                _canvasMat.SetVector("_BaseColor", Vector4.one * _nameFade);
                ShowName();
                return;
            }
            if (_nameStroke < 0) BeginName(_paper.position + new Vector2(-330f, _paper.height + 260f), 0.9f);
            if (_nameFade < 1f)   // they left again before it was gone
            {
                _nameFade = Mathf.Min(1f, _nameFade + dt / 0.35f);
                _canvasMat.SetVector("_BaseColor", Vector4.one * _nameFade);
            }

            if (_nameStroke < _name.Count)
            {
                var s = _name[_nameStroke];
                _nameColour = s.Colour == 0 ? NameColours[_nameRound % NameColours.Length].Item1 : NameColours[_nameRound % NameColours.Length].Item2;
                if (_nameHop > 0f)
                {
                    _nameHop = Mathf.Max(0f, _nameHop - dt / _nameHopSeconds);
                    float k = Mathf.SmoothStep(0f, 1f, 1f - _nameHop);
                    var to = CanvasToHud(s.Points[0]);
                    _nameTip = Vector2.Lerp(_nameFrom, to, k) - new Vector2(0f, Mathf.Sin(k * Mathf.PI) * Mathf.Clamp(Vector2.Distance(_nameFrom, to) * 0.3f, 14f, 170f));
                }
                else
                {
                    _nameAlong = Mathf.Min(s.Length, _nameAlong + 1000f * dt);
                    var tip = Part(s, _nameAlong);
                    _nameTip = CanvasToHud(tip);
                    if (_nameAlong >= s.Length)
                    {
                        _nameFrom = _nameTip.Value;
                        _nameStroke++;
                        _nameAlong = 0f;
                        _nameHop = 1f;
                        if (_nameStroke < _name.Count)
                            _nameHopSeconds = 0.13f + Vector2.Distance(tip, _name[_nameStroke].Points[0]) / 2600f;
                        else
                        {
                            _nameDoneAt = Time.unscaledTime;
                            _nameTip = null;
                            _pal.Wave(3.5f);
                        }
                    }
                }
            }
            else if (Time.unscaledTime - _nameDoneAt > 18f && Alone < AloneSeconds)   // once more, in other paints over the old ones
            {
                foreach (var s in _name)
                {
                    (s.Now, s.Old) = (s.Old, s.Now);
                    s.Now.Mesh.Clear();
                }
                _nameRound++;
                BeginName(_pal.Feet - new Vector2(-0.1f, 1f) * _pal.Size, 0.7f);
            }
            ShowName();
        }

        void BeginName(Vector2 from, float seconds)
        {
            _nameStroke = 0;
            _nameAlong = 0f;
            _nameHop = 1f;
            _nameHopSeconds = seconds;
            _nameFrom = from;
        }

        void ShowName()
        {
            if (_nameStroke < 0) return;
            for (int i = _nameStroke; i < _name.Count; i++)
                if (!_name[i].Old.Mesh.Empty) Canvas.ShowLive(_name[i].Old.Mesh.Mesh, _stroke);
            for (int i = 0; i <= _nameStroke && i < _name.Count; i++)
                if (!_name[i].Now.Mesh.Empty) Canvas.ShowLive(_name[i].Now.Mesh.Mesh, _stroke);
        }

        /// <summary>A stroke of the name as far as it's written: its ribbon made, its end returned.</summary>
        Vector2 Part(NameStroke s, float along)
        {
            _path.Clear();
            _path.Add(s.Points[0]);
            float left = along;
            for (int i = 1; i < s.Points.Count && left > 0f; i++)
            {
                float d = Vector2.Distance(s.Points[i - 1], s.Points[i]);
                _path.Add(d <= left ? s.Points[i] : Vector2.Lerp(s.Points[i - 1], s.Points[i], left / d));
                left -= d;
            }
            var end = _path[_path.Count - 1];
            if (_path.Count < 2) return end;
            s.Now.Style.Color = _nameColour;
            Densify(_path, s.Now.Style.Width * 0.3f, s.Now.Path);
            s.Now.Mesh.Set(s.Now.Path, s.Now.Style, null, _paperCanvas.Width, _paperCanvas.Height);
            return end;
        }

        // ---------------------------------------------------------------- the photos on the wall

        const int WallWidth = 292, WallHeight = 220;   // twice a frame

        string WallDir => Path.Combine(PhotoDir, "wall");

        /// <summary>The last two photos saved, from their small copies.</summary>
        void LoadWall()
        {
            if (!Directory.Exists(WallDir)) return;
            foreach (string f in Directory.GetFiles(WallDir, "*.jpg").OrderByDescending(f => f).Take(_wall.Length))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
                if (t.LoadImage(File.ReadAllBytes(f), false)) _photos.Add(t);
                else Destroy(t);
            }
        }

        /// <summary>A photo just taken: a small copy of it flies from the paper into the first frame, what hung there moves down.</summary>
        void Hang(RenderTexture photo)
        {
            // half and half again (one step down would leave out most of its pixels), the middle 4:3 of a wide one
            var a = RenderTexture.GetTemporary(photo.width / 2, photo.height / 2, 0, photo.format, RenderTextureReadWrite.sRGB);
            Graphics.Blit(photo, a);
            float show = Mathf.Min(1f, WallWidth / (float)WallHeight * photo.height / photo.width);
            var small = new RenderTexture(WallWidth, WallHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Photo on the wall", wrapMode = TextureWrapMode.Clamp };
            var b = RenderTexture.GetTemporary(a.width / 2, a.height / 2, 0, photo.format, RenderTextureReadWrite.sRGB);
            Graphics.Blit(a, b);
            Graphics.Blit(b, small, new Vector2(show, 1f), new Vector2((1f - show) * 0.5f, 0f));
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
            _photos.Insert(0, small);
            while (_photos.Count > _wall.Length + 1)
            {
                Drop(_photos[_photos.Count - 1]);
                _photos.RemoveAt(_photos.Count - 1);
            }
            _flyAt = Time.unscaledTime;
            _flyFrom = CurrentMode == Mode.Paper ? _paper : new Rect(0f, 0f, _guiWidth, GameHud.Height);
            _pal?.Hop(0.22f);

            var read = new Texture2D(WallWidth, WallHeight, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = small;
            read.ReadPixels(new Rect(0, 0, WallWidth, WallHeight), 0, 0, false);
            RenderTexture.active = active;
            byte[] jpg = read.EncodeToJPG(90);
            Destroy(read);
            string dir = WallDir, file = Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.jpg");
            Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    File.WriteAllBytes(file, jpg);
                    foreach (string old in Directory.GetFiles(dir, "*.jpg").OrderByDescending(f => f).Skip(2)) File.Delete(old);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Paint] The wall's copy of the photo wasn't kept: {e.Message}");
                }
            });
        }

        void UpdateWall(float now, float cx)
        {
            const float Fly = 1.05f, Stay = 1.6f;
            bool paper = CurrentMode == Mode.Paper;
            float t = (now - _flyAt) / Fly;
            bool flying = t < (paper ? 1f : 1f + Stay);
            if (_flyer.gameObject.activeSelf != flying) _flyer.gameObject.SetActive(flying);
            if (flying && _photos.Count > 0)
            {
                // over the room into its frame; over the camera's picture into the corner, where it stays a moment
                var to = paper ? new Rect(Frames[0].x - RoomMiddle + cx, Frames[0].y, Frames[0].width, Frames[0].height)
                    : new Rect(_guiWidth - WallWidth - 40f, GameHud.Height - WallHeight - 40f, WallWidth, WallHeight);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                var size = Vector2.Lerp(_flyFrom.size, to.size, k);
                var at = Vector2.Lerp(_flyFrom.center, to.center, k) - new Vector2(0f, Mathf.Sin(k * Mathf.PI) * 60f);
                _flyerMat.SetTexture("_BaseMap", _photos[0]);
                Place(_flyer, Around(at, size.x, size.y));
                _flyer.rotation = Quaternion.AngleAxis(Mathf.Sin(k * Mathf.PI) * -7f, Vector3.forward);
            }
            for (int i = 0; i < _wall.Length; i++)
            {
                int photo = i + (flying ? 1 : 0);
                bool on = paper && photo < _photos.Count;
                if (_wall[i].gameObject.activeSelf != on) _wall[i].gameObject.SetActive(on);
                if (!on) continue;
                _wallMats[i].SetTexture("_BaseMap", _photos[photo]);
                Place(_wall[i], new Rect(Frames[i].x - RoomMiddle + cx, Frames[i].y, Frames[i].width, Frames[i].height));
            }
        }

        // ---------------------------------------------------------------- a stroke without a hand

        /// <summary>Draws along points of the screen (HUD pixels) with the tool, colour and size chosen, as a hand would (the tests).</summary>
        public void DrawAlong(IReadOnlyList<Vector2> hud, float seconds = 1.2f)
        {
            var hand = _right;
            if (Shaped && Tool != PaintTool.Fill)
            {
                float start = Time.unscaledTime - seconds;
                hand.Recorder.Begin(hud[0], start, _scale);
                for (int i = 1; i < hud.Count; i++) hand.Recorder.Add(hud[i], start + seconds * i / (hud.Count - 1f));
                FinishStroke(hand, lifted: true);
                hand.Recorder.Clear();
                hand.LivePath.Clear();
                return;
            }
            PushUndo();
            StrokeCount++;
            if (Tool == PaintTool.Fill)
            {
                FillAt(hand, HudToCanvas(hud[0]));
                return;
            }
            hand.Stroke.Begin(Canvas, Settings, HudToCanvas(hud[0]));
            for (int i = 1; i < hud.Count; i++) hand.Stroke.MoveTo(Canvas, Settings, HudToCanvas(hud[i]), seconds / hud.Count);
            hand.Stroke.End(Canvas, Settings);
            Sparkle(hand);
        }
    }
}
