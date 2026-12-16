using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// The boxers' faces for the HUD (2026-11-19 overhaul: Wii Sports Boxing shows each boxer's face by their stamina):
    /// each boxer drawn once into a small texture by a camera of its own, looking at its head from the front, nothing but
    /// that boxer in it (a layer of its own while it's drawn), the background clear. Drawn again only when told
    /// (<see cref="Forget"/>: a new opponent, another outfit or gloves). The HUD shows them round (Tundu/Portrait).
    /// </summary>
    public sealed class Portraits : System.IDisposable
    {
        const int Size = 256, Layer = 31;
        readonly RenderTexture[] _rt = new RenderTexture[2];
        RenderTexture _atlas;
        Material _round;

        /// <summary>
        /// Both faces cut round into one texture (the polish of 2026-12-07, after Shpata!'s: the hero's the left half, the
        /// opponent's the right, <see cref="Uv"/>), which the HUD's batch draws as its second texture: the faces in their
        /// true colours on the box (drawn by IMGUI they came out pale there) and in the batch's one draw. Made at once,
        /// empty until drawn.
        /// </summary>
        public RenderTexture Atlas
        {
            get
            {
                if (_atlas == null)
                {
                    _atlas = new RenderTexture(Size * 2, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    {
                        name = "Portraits", antiAliasing = 1, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear,
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    _atlas.Create();
                    var prev = RenderTexture.active;
                    RenderTexture.active = _atlas;
                    GL.Clear(false, true, new Color(0f, 0f, 0f, 0f));
                    RenderTexture.active = prev;
                }
                return _atlas;
            }
        }

        /// <summary>Boxer <paramref name="index"/>'s place in the atlas (uv: x right, y up).</summary>
        public static Rect Uv(int index) => new Rect(index * 0.5f + 0.5f / (Size * 2f), 0.5f / Size, 0.5f - 1f / (Size * 2f), 1f - 1f / Size);

        /// <summary>Whether boxer <paramref name="index"/>'s face is in the atlas yet.</summary>
        public bool Has(int index) => _done[index] && _round != null;
        readonly bool[] _done = new bool[2];
        Camera _cam;

        /// <summary>The portrait of boxer <paramref name="index"/> (0 the hero, 1 the opponent), null until drawn.</summary>
        public Texture this[int index] => _done[index] ? _rt[index] : null;

        /// <summary>Boxer <paramref name="index"/> looks different now: draw it again.</summary>
        public void Forget(int index) => _done[index] = false;

        /// <summary>Draws boxer <paramref name="index"/>'s portrait if it isn't drawn yet.</summary>
        public void Ensure(int index, BoxerView boxer, Camera main)
        {
            // not before its first pose: a boxer made this frame stands in the model's import pose, its head near the floor
            // (the camera looked at the canvas: the opponents' portraits came out empty)
            if (_done[index] || boxer == null || boxer.Chibi == null || !boxer.Posed || !boxer.gameObject.activeInHierarchy) return;
            if (_cam == null)
            {
                var go = new GameObject("Portrait camera") { hideFlags = HideFlags.HideAndDontSave };
                _cam = go.AddComponent<Camera>();
                _cam.enabled = false;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _cam.cullingMask = 1 << Layer;
                _cam.fieldOfView = 26f;
                _cam.nearClipPlane = 0.05f;
                _cam.farClipPlane = 6f;
                _cam.allowHDR = false;
                _cam.allowMSAA = false;
            }
            if (_rt[index] == null)
            {
                _rt[index] = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    // no MSAA: on the box's OpenGL ES an MSAA texture is made single-sampled and URP's pass asking for two
                    // samples logged an error at every portrait (found 2026-11-25 with Shpata!'s copy of this code)
                    name = index == 0 ? "Hero portrait" : "Opponent portrait", antiAliasing = 1,
                };
                _rt[index].Create();
            }
            // the head from the front, a little from above, its shoulders in
            var head = boxer.HeadPosition;
            var forward = boxer.transform.forward;
            float scale = boxer.Size;
            _cam.transform.position = head + forward * 1.45f * scale + Vector3.up * 0.12f * scale;
            _cam.transform.LookAt(head + Vector3.down * 0.08f * scale);
            _cam.targetTexture = _rt[index];
            var renderers = boxer.GetComponentsInChildren<Renderer>();
            var layers = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                layers[i] = renderers[i].gameObject.layer;
                renderers[i].gameObject.layer = Layer;
            }
            // the hero is drawn see-through in the fight: the portrait shows it solid
            Material[] over = null;
            bool low = boxer.Chibi.Low;
            if (boxer.Chibi.OverrideMaterials != null)
            {
                over = boxer.Chibi.OverrideMaterials;
                boxer.Chibi.OverrideMaterials = null;
                boxer.Chibi.Low = false;
            }
            // a boxer made this frame has no colours yet (its own LateUpdate sets them, maybe after this one)
            boxer.Chibi.ApplyNow();
            _cam.Render();
            if (over != null)
            {
                boxer.Chibi.OverrideMaterials = over;
                boxer.Chibi.Low = low;
            }
            for (int i = 0; i < renderers.Length; i++) renderers[i].gameObject.layer = layers[i];
            _cam.targetTexture = null;
            _done[index] = true;
            Compose(index);
        }

        /// <summary>Face <paramref name="index"/> cut round into its half of the atlas (Shpata!'s shader,
        /// Resources/TunduPortraitAtlas).</summary>
        void Compose(int index)
        {
            if (_round == null)
            {
                var shader = Resources.Load<Shader>("TunduPortraitAtlas");
                if (shader == null) return;
                _round = new Material(shader) { name = "Portrait atlas", hideFlags = HideFlags.HideAndDontSave };
            }
            var atlas = Atlas;
            var prev = RenderTexture.active;
            RenderTexture.active = atlas;
            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Viewport(new Rect(index * Size, 0f, Size, Size));
            _round.SetTexture("_MainTex", _rt[index]);
            _round.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0f, 0f); GL.Vertex3(0f, 0f, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(0f, 1f, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(1f, 1f, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(1f, 0f, 0f);
            GL.End();
            GL.PopMatrix();
            RenderTexture.active = prev;
            atlas.GenerateMips();
        }

        public void Dispose()
        {
            for (int i = 0; i < 2; i++)
                if (_rt[i] != null)
                {
                    _rt[i].Release();
                    Object.Destroy(_rt[i]);
                }
            if (_atlas != null)
            {
                _atlas.Release();
                Object.Destroy(_atlas);
            }
            if (_round != null) Object.Destroy(_round);
            if (_cam != null) Object.Destroy(_cam.gameObject);
        }
    }
}
