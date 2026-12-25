using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// The camera's picture without its grain (the box sees dim evening rooms): each new frame is mixed with the last result where nothing moved, moving
    /// parts take the new frame at once. Only where the player is: the rest of the picture is never shown.
    /// </summary>
    public sealed class MirrorLook : System.IDisposable
    {
        readonly Material _prep;
        readonly Mesh _quad;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Vishu picture" };
        readonly MaterialPropertyBlock _props = new MaterialPropertyBlock();
        RenderTexture _a, _b, _meter;
        bool _aIsNewest;
        long _frame = long.MinValue;
        static readonly int MainId = Shader.PropertyToID("_MainTex"), PrevId = Shader.PropertyToID("_PrevTex"), RegionId = Shader.PropertyToID("_Region"),
            FaceAtId = Shader.PropertyToID("_FaceAt"), EaseId = Shader.PropertyToID("_Ease"), MeterId = Shader.PropertyToID("_TunduMeter");

        public MirrorLook(Material prep)
        {
            _prep = new Material(prep);
            _quad = new Mesh { name = "Picture quad" };
            _quad.SetVertices(new[] { new Vector3(0, 0), new Vector3(1, 0), new Vector3(1, 1), new Vector3(0, 1) });
            _quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            _quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        }

        /// <summary>The denoised picture (null until the first frame).</summary>
        public Texture Picture => _frame == long.MinValue ? null : (_aIsNewest ? _a : _b);

        public void Dispose()
        {
            if (_a != null) _a.Release();
            if (_b != null) _b.Release();
            if (_meter != null) _meter.Release();
            Object.Destroy(_prep);
            Object.Destroy(_quad);
            _cmd.Release();
        }

        static RenderTexture Make(RenderTexture rt, int w, int h, string name)
        {
            if (rt != null && rt.width == w && rt.height == h) return rt;
            if (rt != null) rt.Release();
            rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            rt.Create();
            return rt;
        }

        /// <summary>
        /// Measures the light the player stands in (Tundu/DressPerson brightens the picture by it): <paramref name="small"/> is the picture small with mip
        /// levels, <paramref name="face"/> where the face is in it (texture coordinates), <paramref name="ease"/> how much of the new measurement counts.
        /// </summary>
        public void Meter(Texture small, Vector2 face, float ease)
        {
            bool first = _meter == null || !_meter.IsCreated();
            if (first)
            {
                var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
                _meter = new RenderTexture(2, 1, 0, format, RenderTextureReadWrite.Linear) { name = "Light on the player", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                _meter.Create();
                Shader.SetGlobalTexture(MeterId, _meter);
            }
            _cmd.Clear();
            _props.Clear();
            _props.SetTexture(MainId, small);
            _props.SetVector(FaceAtId, new Vector4(Mathf.Clamp01(face.x), Mathf.Clamp01(face.y), 0f, 0f));
            _props.SetFloat(EaseId, first ? 1f : ease);
            _cmd.SetRenderTarget(_meter);
            _cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f));
            _cmd.DrawMesh(_quad, Matrix4x4.identity, _prep, 0, 1, _props);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        /// <summary>
        /// A camera frame is on the screen (its capture time tells a new one). <paramref name="shown"/>: the part of it the player is in (texture
        /// coordinates). What was outside it before is older: the mix tells it from the new frame as movement if the player goes there.
        /// </summary>
        public void NewFrame(Texture picture, long captureTime, Rect shown)
        {
            if (picture == null || captureTime == _frame) return;
            int w = picture.width, h = picture.height;
            bool first = _frame == long.MinValue || _a == null || _a.width != w || _a.height != h;
            _a = Make(_a, w, h, "Picture A");
            _b = Make(_b, w, h, "Picture B");
            var dst = _aIsNewest ? _b : _a;
            var prev = _aIsNewest ? _a : _b;
            float x0 = Mathf.Clamp01(shown.xMin), y0 = Mathf.Clamp01(shown.yMin), x1 = Mathf.Clamp01(shown.xMax), y1 = Mathf.Clamp01(shown.yMax);
            var region = first || x1 <= x0 || y1 <= y0 ? new Vector4(0f, 0f, 1f, 1f) : new Vector4(x0, y0, x1 - x0, y1 - y0);
            _cmd.Clear();
            _props.Clear();
            _props.SetTexture(MainId, picture);
            // the first frame (or a new size) has nothing to mix with: the frame itself is the previous one
            _props.SetTexture(PrevId, first ? picture : prev);
            _props.SetVector(RegionId, region);
            _cmd.SetRenderTarget(dst);
            _cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f));
            _cmd.DrawMesh(_quad, Matrix4x4.identity, _prep, 0, 0, _props);
            Graphics.ExecuteCommandBuffer(_cmd);
            _aIsNewest = dst == _a;
            _frame = captureTime;
        }
    }
}
