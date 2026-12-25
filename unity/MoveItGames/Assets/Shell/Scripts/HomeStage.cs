using System;
using System.Collections.Generic;
using MoveIt.Games;
using UnityEngine;

namespace MoveIt.Shell
{
    /// <summary>
    /// The row of cards in the chosen game's world. The cards are a ring: five stand whole on the screen, the chosen one in the middle and nearest; whoever is on it moves and steps out of it.
    /// Another game chosen: the ring turns and the new world opens out of its card. Everything is a few flat quads in screen pixels (1080 high, x from the middle, y up).
    /// </summary>
    public sealed class HomeStage
    {
        const float CardW = 440f, CardH = 587f, Room = 62f, Corner = 30f, Rim = 13f;
        /// <summary>Where the floor is at a card's size: farther ones stand higher (the horizon is at 400).</summary>
        const float Horizon = 400f, Floor = 305f;
        const float WorldW = 1920f, WorldH = 1080f, WorldZoom = 0.965f;
        static readonly float[] StandsAt = { 0f, 411f, 728f, 1010f, 1230f };
        static readonly float[] SizeAt = { 1f, 0.685f, 0.60f, 0.55f, 0.52f };

        static readonly Color Cream = Hex("#FFF9EC"), CreamSide = Hex("#DCCBAA"), Grape = Hex("#7B61FF"), GrapeSide = Hex("#5641C4");

        sealed class Card
        {
            public HomeGame Game;
            public Transform Board, Figure;
            public MeshRenderer BoardShow, FigureShow;
            public MaterialPropertyBlock BoardLook, FigureLook;
            public Texture2D Loop;
            public ResourceRequest Loading;
            public float Time;
            public bool Moving;
            /// <summary>Counted along the ring from the chosen card: -1 its left neighbour, 1 its right one.</summary>
            public float From;
            public float Rise;      // 1 = under the screen
        }

        readonly HomeKit _kit;
        readonly Camera _cam;
        readonly Material _world;
        readonly Mesh _worldMesh;
        readonly GameObject _root;
        readonly List<Card> _cards = new List<Card>();
        readonly List<Mesh> _meshes = new List<Mesh>();
        float _at, _speed;                      // where the ring has turned to, in cards
        int _chosen;
        Card _shown, _next;                     // the world behind, the one that opens
        float _opening, _settled, _corner;
        Vector4 _open;
        bool _dark;                             // nothing behind yet: the night the box starts in
        Texture2D _night;
        float _lean, _away, _awayTo, _push, _clock;
        float _width = 1920f;

        public HomeStage(HomeKit kit, Camera cam)
        {
            _kit = kit;
            _cam = cam;
            _root = new GameObject("Stage");
            _world = new Material(kit.world);
            _worldMesh = Quad(1f, 1f);
            Show(_worldMesh, _world, "World", -1000);
        }

        public void Dispose()
        {
            foreach (var c in _cards) Free(c);
            foreach (var m in _meshes) UnityEngine.Object.Destroy(m);
            UnityEngine.Object.Destroy(_world);
            if (_night != null) UnityEngine.Object.Destroy(_night);
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        public int Count => _cards.Count;
        /// <summary>Whether what shows at a place of the screen (from its middle, from its top) is dark there: the old world, or the next one where its window has come.</summary>
        public bool DarkAt(float x, float fromTop)
        {
            var c = _dark ? null : _shown;
            if (_next != null)
            {
                float qx = Mathf.Abs(x - _open.x) - _open.z + _corner, qy = Mathf.Abs(1080f - fromTop - _open.y) - _open.w + _corner;
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - _corner;
                if (d < 0f) c = _next;
            }
            return c == null || (x < 0f ? c.Game.DarkLeft : c.Game.DarkRight);
        }
        public bool Turning => Mathf.Abs(Wrapped(_at - _chosen)) > 0.02f;

        /// <summary>The games in the row (a hidden one leaves it), and which is chosen.</summary>
        public void Set(IReadOnlyList<HomeGame> games, int chosen)
        {
            foreach (var c in _cards)
            {
                Free(c);
                UnityEngine.Object.Destroy(c.Board.gameObject);
                UnityEngine.Object.Destroy(c.Figure.gameObject);
            }
            _cards.Clear();
            _next = null;
            for (int i = 0; i < games.Count; i++)
            {
                var g = games[i];
                var f = HomePictures.All[g.Picture];
                var c = new Card { Game = g, BoardLook = new MaterialPropertyBlock(), FigureLook = new MaterialPropertyBlock() };
                float w = CardW + 2 * Room, h = CardH + 2 * Room;
                c.BoardShow = Show(Quad(w, h, new Rect(-w / 2f, -h / 2f, w, h)), _kit.card, g.Name, 0);
                c.Board = c.BoardShow.transform;
                // the figure's quad: every place any of its pictures takes
                Rect all = f.StillAt;
                foreach (var r in f.At) all = Rect.MinMaxRect(Mathf.Min(all.xMin, r.xMin), Mathf.Min(all.yMin, r.yMin), Mathf.Max(all.xMax, r.xMax), Mathf.Max(all.yMax, r.yMax));
                var mesh = Quad(1f, 1f, all, new Rect((all.x - 0.5f) * CardW, (all.y - 0.5f) * CardH, all.width * CardW, all.height * CardH));
                c.FigureShow = Show(mesh, _kit.figure, g.Name + " figure", 1);
                c.Figure = c.FigureShow.transform;
                _cards.Add(c);
            }
            _chosen = Mathf.Clamp(chosen, 0, Mathf.Max(0, _cards.Count - 1));
            _at = _chosen;
            _speed = 0f;
            _shown = _cards.Count > 0 ? _cards[_chosen] : null;
            _opening = 0f;
            _settled = 1f;
        }

        /// <summary>The box starts in the dark, the cards under the screen.</summary>
        public void Night()
        {
            _dark = true;
            _next = null;
            foreach (var c in _cards) c.Rise = 50f;
        }

        /// <summary>The chosen game's world opens out of the middle.</summary>
        public void OpenFromNight()
        {
            if (!_dark || _cards.Count == 0) return;
            _next = _cards[_chosen];
            _opening = 0f;
        }

        public void Choose(int index)
        {
            if (index == _chosen || _cards.Count == 0) return;
            _chosen = index;
            _settled = 0f;
        }

        /// <summary>The cards out of the way (a panel is open) or back.</summary>
        public void PutAway(bool away) => _awayTo = away ? 1f : 0f;
        /// <summary>The cards come up one after another (the first look, or back from a game).</summary>
        public void ComeUp(float wait = 0f)
        {
            for (int i = 0; i < _cards.Count; i++) _cards[i].Rise = 1f + wait + 0.13f * Mathf.Abs(Wrapped(i - _chosen));
        }
        /// <summary>0 .. 1: into the chosen game: its card comes at us, the others drop.</summary>
        public float Push { set => _push = value; }
        /// <summary>The player's place beside the middle, torso lengths: the figures and the pictures behind them shift against each other.</summary>
        public float Lean { private get; set; }
        public bool Still { private get; set; }

        float Wrapped(float d)
        {
            int n = Mathf.Max(1, _cards.Count);
            d = Mathf.Repeat(d + n / 2f, n) - n / 2f;
            return d;
        }

        static float Along(float[] t, float d)
        {
            d = Mathf.Min(Mathf.Abs(d), t.Length - 1.001f);
            int i = (int)d;
            float k = d - i;
            // through the stations with an even speed at each (Catmull-Rom; the first one mirrored)
            float p0 = i == 0 ? 2f * t[0] - t[1] : t[i - 1], p1 = t[i], p2 = t[i + 1], p3 = i + 2 < t.Length ? t[i + 2] : 2f * t[i + 1] - t[i];
            return 0.5f * (2f * p1 + (p2 - p0) * k + (2f * p0 - 5f * p1 + 4f * p2 - p3) * k * k + (3f * p1 - p0 - 3f * p2 + p3) * k * k * k);
        }

        /// <summary>Where a card stands now, in screen pixels from the top: its middle, its size, how much it shows.</summary>
        public bool Place(int index, out Vector2 middle, out float size, out float shows)
        {
            middle = default;
            size = shows = 0f;
            if (index < 0 || index >= _cards.Count) return false;
            Stand(_cards[index], out float x, out float foot, out size, out shows);
            middle = new Vector2(x, foot - size * CardH / 2f);
            return shows > 0.01f;
        }

        void Stand(Card c, out float x, out float foot, out float size, out float shows)
        {
            float d = c.From, a = Mathf.Abs(d);
            x = Mathf.Sign(d) * Mathf.Abs(Along(StandsAt, a));
            if (a < 1f) x = d * Mathf.Abs(Along(StandsAt, a)) / Mathf.Max(a, 1e-4f);
            size = Along(SizeAt, a);
            foot = Horizon + Floor * size;
            shows = Mathf.Clamp01((2.75f - a) / 0.5f);
            // up from below
            float r = Mathf.Clamp01(c.Rise);
            foot += 1030f * r * r * (3f - 2f * r);
            // out of the way: down, the nearest first
            float away = Mathf.Clamp01(_away * 1.35f - 0.16f * a);
            away = away * away * (3f - 2f * away);
            foot += 1100f * away;
            // into the game: this card grows over the screen, the others drop
            if (_push > 0f)
            {
                float k = _push * _push * (3f - 2f * _push);
                if (a < 0.5f)
                {
                    size *= 1f + 2.6f * k;
                    foot = Mathf.Lerp(foot, 540f + size * CardH / 2f, k);
                }
                else foot += 1150f * k * (2f - k);      // (away before the big one lets the world through)
            }
        }

        // ------------------------------------------------------------------------------------------------ every frame

        public void Update(float width, float dt)
        {
            _width = width;
            _cam.orthographicSize = 540f;
            _cam.transform.position = new Vector3(0f, 540f, -10f);
            if (!Still) _clock += dt;
            // the ring turns like something with weight that is held: quick, never past its place
            float to = _at + Wrapped(_chosen - _at);
            _at = Mathf.SmoothDamp(_at, to, ref _speed, 0.115f, 60f, dt);
            if (Mathf.Abs(to - _at) < 0.0015f) (_at, _speed) = (to, 0f);
            _lean = Mathf.Lerp(_lean, Mathf.Clamp(Lean, -1f, 1f), 1f - Mathf.Exp(-dt * 7f));
            _away = Mathf.MoveTowards(_away, _awayTo, dt / 0.34f);
            _settled += dt;
            float sway = _lean + 0.30f * Mathf.Sin(_clock * 0.55f);

            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                c.From = Wrapped(i - _at);
                if (c.Rise > 0f && c.Rise < 40f) c.Rise = Mathf.Max(0f, c.Rise - dt / 0.42f);
            }
            Worlds(dt, sway);
            for (int i = 0; i < _cards.Count; i++) Draw(_cards[i], i, dt, sway);
        }

        void Worlds(float dt, float sway)
        {
            if (_shown == null) return;
            var chosen = _cards[_chosen];
            if (_next == null && _shown != chosen && !_dark && _settled > 0.05f)
            {
                _next = chosen;
                _opening = 0f;
            }
            if (_next != null)
            {
                // (somebody runs on through the row: what is opening makes haste)
                _opening += dt / (_next == chosen ? 0.52f : 0.20f);
                if (_opening >= 1f)
                {
                    _shown = _next;
                    _next = null;
                    _dark = false;
                }
            }
            float over = Mathf.Max(1f, _width / WorldW);
            var at = new Rect(-WorldW / 2f * over, 540f - WorldH / 2f * over, WorldW * over, WorldH * over);
            SetQuad(_worldMesh, at, new Rect(0f, 0f, 1f, 1f));
            float push = _push * _push * 0.30f, back = _away * 0.015f;
            Vector4 View(float zoom, float shift)
            {
                zoom = Mathf.Clamp(zoom, 0.3f, 0.995f);
                float room = 1f - zoom;
                return new Vector4(zoom, zoom, room * 0.5f + Mathf.Clamp(shift, -0.48f, 0.48f) * room, room * (0.45f + 0.10f * push));
            }
            _world.SetTexture("_A", _dark ? NightPicture : World(_shown));
            _world.SetVector("_ViewA", View(WorldZoom - push + back, sway * 0.30f));
            float px = 1080f / Mathf.Max(1, Screen.height);
            if (_next != null)
            {
                float k = _opening, e = 1f - Mathf.Pow(1f - k, 3f);
                Stand(_next, out float x, out float foot, out float size, out _);
                var from = _dark ? new Vector4(0f, 540f, 0f, 0f) : new Vector4(x, 1080f - foot + size * CardH / 2f, size * CardW / 2f - 8f, size * CardH / 2f - 8f);
                float w = Mathf.Max(_width, WorldW) / 2f + 60f;
                // (the window's sides run off the screen on both hands, wherever its card is)
                _open = new Vector4(Mathf.Lerp(from.x, 0f, e), Mathf.Lerp(from.y, 540f, e), Mathf.Lerp(from.z, w, e), Mathf.Lerp(from.w, 600f, e));
                _world.SetTexture("_B", World(_next));
                _world.SetVector("_ViewB", View(WorldZoom - 0.16f * (1f - e), sway * 0.30f));
                _world.SetVector("_Open", _open);
                _corner = Mathf.Lerp(Corner * size, 90f, e);
                _world.SetVector("_Shape", new Vector4(_corner, px, 1f, 10f));
                _world.SetColor("_Rim", new Color(Cream.r, Cream.g, Cream.b, Mathf.Clamp01(k * 8f) * Mathf.Clamp01((1f - k) * 5f)));
            }
            else _world.SetVector("_Shape", new Vector4(1f, px, 0f, 0f));
            float look = _away * _away * (3f - 2f * _away);
            _world.SetVector("_Look", new Vector4(look * 4.2f, look * 0.16f, 0f, 0f));
        }

        Texture NightPicture
        {
            get
            {
                if (_night != null) return _night;
                _night = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                _night.SetPixels(new[] { HomePaint.Night, HomePaint.Night, HomePaint.Night, HomePaint.Night });
                _night.Apply(false, true);
                return _night;
            }
        }

        Texture World(Card c) => _kit.worlds != null && c.Game.Picture < _kit.worlds.Length && _kit.worlds[c.Game.Picture] != null ? _kit.worlds[c.Game.Picture] : Texture2D.grayTexture;

        void Draw(Card c, int index, float dt, float sway)
        {
            Stand(c, out float x, out float foot, out float size, out float shows);
            bool visible = shows > 0.01f && foot - size * (CardH + Room * 3f) < 1080f;
            c.BoardShow.enabled = c.FigureShow.enabled = visible;
            Move(c, index, dt, visible);
            if (!visible) return;
            float a = Mathf.Abs(c.From);
            int order = 100 - Mathf.RoundToInt(a * 20f) * 2;
            c.BoardShow.sortingOrder = order;
            c.FigureShow.sortingOrder = order + 1;
            var f = HomePictures.All[c.Game.Picture];
            float y = 1080f - foot + size * CardH / 2f;
            c.Board.localPosition = new Vector3(x, y, 0f);
            c.Board.localScale = new Vector3(size, size, 1f);
            // the picture behind shifts one way, who stands before it the other
            float shift = Mathf.Clamp(-sway, -1f, 1f) * (0.4f + 0.6f * Mathf.Clamp01(1f - a));
            float dark = Mathf.Clamp01(a) * 0.10f, px = 1080f / Mathf.Max(1, Screen.height) / size;
            Vector2 room = HomePictures.Room, whole = Vector2.one + 2f * room;
            var on = f.Card;
            var scale = new Vector2(on.width / whole.x, on.height / whole.y);
            var from = new Vector2(on.x + (room.x + shift * room.x * 0.45f) * scale.x, on.y + room.y * scale.y);
            bool pass = c.Game.Pass;
            var b = c.BoardLook;
            b.SetVector("_Uv", new Vector4(scale.x, scale.y, from.x, from.y));
            b.SetVector("_Half", new Vector4(CardW / 2f, CardH / 2f, Corner, Rim));
            float gone = 1f - Mathf.Clamp01((_push - 0.34f) / 0.26f);
            b.SetVector("_Look", new Vector4(px, shows * (a < 0.5f ? gone : 1f), dark, Mathf.Clamp01(1f - c.Rise * 2f) * (1f - _push)));
            b.SetColor("_Rim", pass ? Grape : Cream);
            b.SetColor("_Side", pass ? GrapeSide : CreamSide);
            c.BoardShow.SetPropertyBlock(b);

            c.Figure.localPosition = new Vector3(x + -shift * 9f * size, y, 0f);
            c.Figure.localScale = new Vector3(size, size, 1f);
            var l = c.FigureLook;
            if (c.Loop != null)
            {
                int n = f.Frames.Length, i = (int)(c.Time * c.Game.Fps) % Steps(c);
                if (i >= n) i = 2 * (n - 1) - i;
                l.SetTexture("_MainTex", c.Loop);
                l.SetVector("_At", V(f.At[i]));
                l.SetVector("_Uv", V(f.Frames[i]));
            }
            else
            {
                l.SetTexture("_MainTex", _kit.stills);
                l.SetVector("_At", V(f.StillAt));
                l.SetVector("_Uv", V(f.Still));
            }
            l.SetVector("_Look", new Vector4(shows * (a < 0.5f ? gone : 1f), dark, 0f, 0f));
            c.FigureShow.SetPropertyBlock(l);
        }

        /// <summary>How many pictures once round is.</summary>
        static int Steps(Card c)
        {
            int n = HomePictures.All[c.Game.Picture].Frames.Length;
            return c.Game.Back ? 2 * (n - 1) : n;
        }

        /// <summary>The loop's sheet comes when its card is chosen, its neighbours' a little later, and goes when the row has moved on; a figure stops only where its still is.</summary>
        void Move(Card c, int index, float dt, bool visible)
        {
            float a = Mathf.Abs(Wrapped(index - _chosen));
            bool chosen = index == _chosen, wanted = chosen || a <= 1f && _settled > 0.6f || c.Moving;
            if (wanted && c.Loop == null && c.Loading == null && visible) c.Loading = Resources.LoadAsync<Texture2D>("Home/loop_" + HomePictures.All[c.Game.Picture].Game);
            if (c.Loading != null && c.Loading.isDone)
            {
                c.Loop = c.Loading.asset as Texture2D;
                c.Loading = null;
                c.Time = 0f;
            }
            if (c.Loop == null) return;
            int n = Steps(c);
            if (chosen && !Still) c.Moving = true;
            if (c.Moving)
            {
                float before = c.Time;
                c.Time += dt;
                if ((!chosen || Still) && (int)(before * c.Game.Fps / n) != (int)(c.Time * c.Game.Fps / n)) (c.Time, c.Moving) = (0f, false);
            }
            if (!c.Moving && a > 1f) Free(c);
        }

        static void Free(Card c)
        {
            if (c.Loop != null) Resources.UnloadAsset(c.Loop);
            c.Loop = null;
            c.Moving = false;
            c.Time = 0f;
        }

        /// <summary>Whether the chosen figure is moving (tests).</summary>
        public bool Alive => _cards.Count > 0 && _cards[_chosen].Moving;

        // ------------------------------------------------------------------------------------------------ pieces

        MeshRenderer Show(Mesh mesh, Material material, string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return r;
        }

        Mesh Quad(float w, float h, Rect? uv = null, Rect? at = null)
        {
            var m = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            _meshes.Add(m);
            SetQuad(m, at ?? new Rect(-w / 2f, -h / 2f, w, h), uv ?? new Rect(0f, 0f, 1f, 1f));
            return m;
        }

        static readonly Vector3[] Corners = new Vector3[4];
        static readonly Vector2[] Uvs = new Vector2[4];
        static readonly int[] Two = { 0, 2, 1, 0, 3, 2 };

        static void SetQuad(Mesh m, Rect r, Rect uv)
        {
            Corners[0] = new Vector3(r.xMin, r.yMin);
            Corners[1] = new Vector3(r.xMax, r.yMin);
            Corners[2] = new Vector3(r.xMax, r.yMax);
            Corners[3] = new Vector3(r.xMin, r.yMax);
            Uvs[0] = new Vector2(uv.xMin, uv.yMin);
            Uvs[1] = new Vector2(uv.xMax, uv.yMin);
            Uvs[2] = new Vector2(uv.xMax, uv.yMax);
            Uvs[3] = new Vector2(uv.xMin, uv.yMax);
            m.vertices = Corners;
            m.uv = Uvs;
            if (m.GetIndexCount(0) == 0) m.triangles = Two;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
        }

        static Vector4 V(Rect r) => new Vector4(r.x, r.y, r.width, r.height);
        static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;
    }
}
