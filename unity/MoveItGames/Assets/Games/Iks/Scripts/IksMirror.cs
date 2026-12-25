using MoveIt.Games.Paint;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.Rendering;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Iks
{
    /// <summary>
    /// The booth and its mirror: the camera's picture (cleaned and lit as in Pikturo!'s camera mode), framed on who plays and held still while a page is
    /// painted, and the photos taken of it. View space is the bodies' (<see cref="Body"/>); booth pixels are the screen's.
    /// </summary>
    public sealed class IksMirror
    {
        const float Aspect = 4f / 3f;
        /// <summary>The camera's picture is shown at most this much bigger than it is.</summary>
        const float Closest = 1f / 1.65f;

        readonly IksKit _kit;
        readonly Mesh _booth, _view;
        readonly Material _boothMat, _viewMat;
        readonly MeshRenderer _viewR;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Iks photo" };
        CameraFeed _feed;
        PaintCameraLook _look;
        int _widthBefore;
        bool _framed;
        float _imageAspect = Aspect;

        /// <summary>The part of the camera's picture in the mirror (view space).</summary>
        public Rect Crop { get; private set; } = new Rect(0f, 0f, Aspect, 1f);
        public bool Live => _feed != null && _feed.IsLive;
        /// <summary>The camera's time of the picture on the screen (seconds; 0: none).</summary>
        public double ShownAt => Live ? _feed.CaptureTime / 1000.0 : 0;
        /// <summary>Hold the picture of this moment (camera seconds; 0: go on).</summary>
        public double Hold { set { if (_feed != null) _feed.ShowAt = value > 0 ? (long)System.Math.Round(value * 1000.0) : 0; } }
        public float Fade { get; private set; }

        public IksMirror(IksKit kit, Transform root)
        {
            _kit = kit;
            _booth = Quad("Booth");
            Lay(_booth, IksKit.Booth, new Rect(0f, 0f, 1f, 1f));
            _boothMat = new Material(kit.picture);
            _boothMat.SetTexture("_MainTex", kit.booth);
            var b = new GameObject("Booth");
            b.transform.SetParent(root, false);
            IksKit.Plain(b, _booth, _boothMat, 0);
            _view = Quad("Mirror");
            _viewMat = new Material(kit.picture);
            var v = new GameObject("Mirror");
            v.transform.SetParent(root, false);
            _viewR = IksKit.Plain(v, _view, _viewMat, 1);
            _viewR.enabled = false;
            _widthBefore = CameraFeed.RequestWidth;
            CameraFeed.RequestWidth = 1024;
        }

        public void Destroy()
        {
            Show(false);
            CameraFeed.RequestWidth = _widthBefore;
            _look?.Dispose();
            Object.Destroy(_booth);
            Object.Destroy(_view);
            Object.Destroy(_boothMat);
            Object.Destroy(_viewMat);
            _cmd.Release();
        }

        static Mesh Quad(string name)
        {
            var m = new Mesh { name = name };
            m.MarkDynamic();
            m.SetVertices(new Vector3[4]);
            m.SetUVs(0, new Vector2[4]);
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            return m;
        }

        static readonly Vector3[] Corners = new Vector3[4];
        static readonly Vector2[] Uvs = new Vector2[4];

        /// <summary><paramref name="at"/> y down, <paramref name="uv"/> y up (its width may be negative: mirrored).</summary>
        static void Lay(Mesh m, Rect at, Rect uv)
        {
            Corners[0] = new Vector3(at.xMin, at.yMin);
            Corners[1] = new Vector3(at.xMax, at.yMin);
            Corners[2] = new Vector3(at.xMax, at.yMax);
            Corners[3] = new Vector3(at.xMin, at.yMax);
            Uvs[0] = new Vector2(uv.x, uv.y + uv.height);
            Uvs[1] = new Vector2(uv.x + uv.width, uv.y + uv.height);
            Uvs[2] = new Vector2(uv.x + uv.width, uv.y);
            Uvs[3] = new Vector2(uv.x, uv.y);
            m.SetVertices(Corners);
            m.SetUVs(0, Uvs);
        }

        /// <summary>The camera's picture is wanted (or let go).</summary>
        public void Show(bool on)
        {
            if (on == (_feed != null)) return;
            if (on)
            {
                _feed = CameraFeed.Request();
                _feed.History = 8;         // (a jump's photo is chosen afterwards)
                _feed.ShowAt = 0;
            }
            else
            {
                _feed.History = 1;
                _feed.ShowAt = 0;
                CameraFeed.Release();
                _feed = null;
            }
        }

        public Vector2 Px(Vector2 view) => new Vector2(
            IksKit.Mirror.x + (view.x - Crop.xMin) / Crop.width * IksKit.Mirror.width,
            IksKit.Mirror.y + (1f - (view.y - Crop.yMin) / Crop.height) * IksKit.Mirror.height);

        /// <summary>Booth pixels of a view unit (a picture's height).</summary>
        public float PerUnit => IksKit.Mirror.height / Crop.height;

        /// <summary>Where a page may be painted (view space).</summary>
        public Rect Room
        {
            get
            {
                float m = 26f / PerUnit;
                return new Rect(Crop.x + m, Crop.y + m, Crop.width - 2f * m, Crop.height - 2f * m);
            }
        }

        /// <summary>
        /// Once a frame, before the bodies are read: the newest picture. <paramref name="players"/> who is framed (the first <paramref name="count"/>);
        /// <paramref name="still"/>: the frame stays where it is.
        /// </summary>
        public void Tick(IksPlayer[] players, int count, bool still, bool shown, float dt)
        {
            if (_feed != null) _feed.Pump();
            bool live = Live && _feed.HasFrame;
            if (live) _imageAspect = _feed.Aspect;
            Follow(players, count, still, dt);
            Fade = Mathf.MoveTowards(Fade, live && shown ? 1f : 0f, dt / 0.35f);
            bool on = Fade > 0f && _feed != null && _feed.HasFrame;
            if (_viewR.enabled != on) _viewR.enabled = on;
            if (!on) return;
            var body = players[0].Body;
            var face = body != null ? (Vector2)body.Joints[(int)Joint.Nose] : new Vector2(_imageAspect * 0.5f, 0.62f);
            var c = Crop;
            var part = new Rect(1f - c.xMax / _imageAspect, c.yMin, c.width / _imageAspect, c.height);
            if (_look == null && _kit.cameraClean != null && _kit.cameraGrade != null) _look = new PaintCameraLook(_kit.cameraClean, _kit.cameraGrade);
            _viewMat.SetTexture("_MainTex", _look != null ? _look.Show(_feed, new Vector2(1f - face.x / _imageAspect, face.y), part) : _feed.Texture);
            _viewMat.SetFloat("_Fade", Mathf.SmoothStep(0f, 1f, Fade));
            Lay(_view, IksKit.Mirror, new Rect(1f - c.xMin / _imageAspect, c.yMin, -c.width / _imageAspect, c.height));
        }

        void Follow(IksPlayer[] players, int count, bool still, float dt)
        {
            Rect to;
            Vector2 low = default, high = default;
            int seen = 0;
            for (int k = 0; k < count; k++)
            {
                if (!players[k].Frame(out var a, out var b)) continue;
                low = seen == 0 ? a : Vector2.Min(low, a);
                high = seen == 0 ? b : Vector2.Max(high, b);
                seen++;
            }
            if (seen > 0)
            {
                // two people need room on both sides of each
                float tall = high.y - low.y, wide = count > 1 ? high.x - low.x + 5.0f * players[0].Unit : 0f;
                float h = Mathf.Max(Closest, Mathf.Max(tall, wide / Aspect));
                to = Fit((low.x + high.x) * 0.5f, high.y - h * 0.5f, h);
            }
            else if (_framed) return;
            else to = Fit(_imageAspect * 0.5f, 0.5f, 1f);
            if (!_framed)
            {
                Crop = to;
                _framed = seen > 0;
                return;
            }
            if (still) return;
            // (small moves of the player are left alone: a mirror stands still)
            var now = Crop;
            float far = Mathf.Max(Vector2.Distance(to.center, now.center) / now.height, Mathf.Abs(to.height / now.height - 1f));
            if (far > 0.05f) _moving = true;
            else if (far < 0.008f) _moving = false;
            if (!_moving) return;
            float e = 1f - Mathf.Exp(-dt / 0.35f);
            Crop = new Rect(Vector2.Lerp(now.position, to.position, e), Vector2.Lerp(now.size, to.size, e));
        }
        bool _moving;

        /// <summary>Nobody is framed any more: whoever comes next is, at once.</summary>
        public void Forget() => _framed = false;

        Rect Fit(float cx, float cy, float height)
        {
            float h = Mathf.Min(height, 1f), w = h * Aspect;
            if (w > _imageAspect) { w = _imageAspect; h = w / Aspect; }
            return new Rect(Mathf.Clamp(cx - w * 0.5f, 0f, _imageAspect - w), Mathf.Clamp(cy - h * 0.5f, 0f, 1f - h), w, h);
        }

        // ---- photos

        static Matrix4x4 Looks => Matrix4x4.Ortho(IksKit.Mirror.xMin, IksKit.Mirror.xMax, IksKit.Mirror.yMax, IksKit.Mirror.yMin, -10f, 10f);

        /// <summary>What the mirror shows, with this paint on it (and the body, where there is no camera).</summary>
        public void Take(IksPrint print, IksInk ink, Material paint, IksSprites doll)
        {
            _cmd.Clear();
            _cmd.SetRenderTarget(print.Photo);
            _cmd.ClearRenderTarget(false, true, new Color(0.93f, 0.95f, 0.91f));
            _cmd.SetViewProjectionMatrices(Matrix4x4.identity, Looks);
            _cmd.DrawMesh(_booth, Matrix4x4.identity, _boothMat, 0, 0);
            if (_viewR.enabled) _cmd.DrawMesh(_view, Matrix4x4.identity, _viewMat, 0, 0);
            if (doll != null) _cmd.DrawMesh(doll.Mesh, Matrix4x4.identity, doll.Material, 0, 0);
            _cmd.DrawMesh(ink.Mesh, Matrix4x4.identity, paint, 0, 0);
            _cmd.GenerateMips(print.Photo);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        /// <summary>More paint on a photo.</summary>
        public void Stamp(IksPrint print, IksInk ink, Material paint)
        {
            _cmd.Clear();
            _cmd.SetRenderTarget(print.Photo);
            _cmd.SetViewProjectionMatrices(Matrix4x4.identity, Looks);
            _cmd.DrawMesh(ink.Mesh, Matrix4x4.identity, paint, 0, 0);
            _cmd.GenerateMips(print.Photo);
            Graphics.ExecuteCommandBuffer(_cmd);
        }
    }
}
