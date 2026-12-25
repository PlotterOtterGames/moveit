using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>A photo on its paper: kept only here, while one plays (never written anywhere), and moved about by <see cref="Go"/>.</summary>
    public sealed class IksPrint
    {
        public readonly RenderTexture Photo;
        /// <summary>0 painted, 1 clean, 2 golden.</summary>
        public int How;
        public Vector2 At;
        /// <summary>The paper's width (booth pixels) and how it lies (degrees, clockwise).</summary>
        public float Wide, Turn;
        public float Alpha = 1f;
        /// <summary>It comes out of the slot: nothing of it shows above this height of the booth.</summary>
        public float From = -1e6f;

        readonly GameObject _go;
        readonly MeshRenderer _r;
        readonly MaterialPropertyBlock _props = new MaterialPropertyBlock();
        static Mesh _quad;
        static readonly int Main = Shader.PropertyToID("_MainTex"), Paper = Shader.PropertyToID("_Paper"), Shape = Shader.PropertyToID("_Shape"), There = Shader.PropertyToID("_Alpha"), Top = Shader.PropertyToID("_Top");

        Vector2 _fromAt, _toAt;
        float _fromWide, _toWide, _fromTurn, _toTurn, _t = 1f, _seconds, _wait;
        bool _spring;

        /// <summary>The border round the picture, as a part of the paper's width.</summary>
        const float Border = 0.036f;

        public IksPrint(Material material, Transform parent, int width, int height)
        {
            if (_quad == null)
            {
                _quad = new Mesh { name = "Print", hideFlags = HideFlags.HideAndDontSave };
                _quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) });
                _quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            }
            Photo = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Photo", useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            Photo.Create();
            _go = new GameObject("Print");
            _go.transform.SetParent(parent, false);
            _r = IksKit.Plain(_go, _quad, material, 6);
        }

        public void Destroy()
        {
            Photo.Release();
            Object.Destroy(Photo);
            Object.Destroy(_go);
        }

        public int Order { set => _r.sortingOrder = value; }
        public bool Moves => _t < 1f;

        public void Put(Vector2 at, float wide, float turn)
        {
            At = _toAt = at;
            Wide = _toWide = wide;
            Turn = _toTurn = turn;
            _t = 1f;
        }

        /// <summary>Goes there in that time, after a moment; <paramref name="spring"/>: a little too far and back.</summary>
        public void Go(Vector2 at, float wide, float turn, float seconds, float wait = 0f, bool spring = false)
        {
            _fromAt = At;
            _fromWide = Wide;
            _fromTurn = Turn;
            _toAt = at;
            _toWide = wide;
            _toTurn = turn;
            _seconds = seconds;
            _wait = wait;
            _spring = spring;
            _t = 0f;
        }

        public Vector2 To => _toAt;

        public void Tick(float dt)
        {
            if (_t < 1f)
            {
                if (_wait > 0f) _wait -= dt;
                else
                {
                    _t = Mathf.Min(1f, _t + dt / Mathf.Max(0.01f, _seconds));
                    float k = _spring ? 1f + 2.2f * Mathf.Pow(_t - 1f, 3f) + 1.2f * Mathf.Pow(_t - 1f, 2f) : _t * _t * (3f - 2f * _t);
                    At = Vector2.LerpUnclamped(_fromAt, _toAt, k);
                    Wide = Mathf.LerpUnclamped(_fromWide, _toWide, k);
                    Turn = Mathf.LerpUnclamped(_fromTurn, _toTurn, k);
                }
            }
            bool on = Alpha > 0.004f && Wide > 2f;
            if (_r.enabled != on) _r.enabled = on;
            if (!on) return;
            var t = _go.transform;
            t.localPosition = At;
            t.localRotation = Quaternion.Euler(0f, 0f, Turn);
            float b = Border * Wide;
            _props.SetTexture(Main, Photo);
            _props.SetColor(Paper, How == 2 ? IksKit.Gold : IksKit.Cream);
            _props.SetVector(Shape, new Vector4(Wide, High(Wide), b, Mathf.Max(8f, Wide * 0.035f)));
            _props.SetFloat(There, Alpha);
            _props.SetFloat(Top, From - At.y);
            _r.SetPropertyBlock(_props);
        }

        /// <summary>The paper's height for its width (the picture on it 4:3).</summary>
        public static float High(float wide) => (wide - 2f * Border * wide) * 0.75f + 2f * Border * wide;

        /// <summary>A place of the photo (0 .. 1, y down) on the screen, and how big a booth pixel of the mirror is there.</summary>
        public Vector2 Of(Vector2 p01, out float scale)
        {
            float w = Wide * (1f - 2f * Border);
            scale = w / IksKit.Mirror.width;
            float a = Turn * Mathf.Deg2Rad, x = (p01.x - 0.5f) * w, y = (p01.y - 0.5f) * w * 0.75f;
            return At + new Vector2(x * Mathf.Cos(a) - y * Mathf.Sin(a), x * Mathf.Sin(a) + y * Mathf.Cos(a));
        }
    }
}
