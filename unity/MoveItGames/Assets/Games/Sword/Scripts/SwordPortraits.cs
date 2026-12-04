using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// The fighters' faces for the HUD (Superboks!'s, for <see cref="FighterView"/>): each drawn once into a small texture by
    /// a camera of its own, looking at its head from the front, nothing but that fighter in it (a layer of its own while it's
    /// drawn, its sword and shield hidden), the background clear. Drawn again only when told (<see cref="Forget"/>: a new
    /// opponent, another outfit).
    /// <para>The console polish (2026-11-25): both faces then cut round into one texture, <see cref="Atlas"/> (the hero's
    /// the left half, the opponent's the right: <see cref="Uv"/>), which the HUD's batch draws as its second texture, so the
    /// faces show in their true colours on the box (drawn by IMGUI they came out pale there) and in the batch's one
    /// draw.</para>
    /// </summary>
    public sealed class SwordPortraits : System.IDisposable
    {
        const int Size = 256, Layer = 31;
        readonly RenderTexture[] _rt = new RenderTexture[2];
        readonly bool[] _done = new bool[2];
        Camera _cam;
        RenderTexture _atlas;
        Material _round;

        /// <summary>Whether fighter <paramref name="index"/>'s face is in the atlas yet.</summary>
        public bool Has(int index) => _done[index];

        /// <summary>Both faces, cut round: the HUD batch's second texture (made at once, empty until drawn).</summary>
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

        /// <summary>Fighter <paramref name="index"/>'s place in the atlas (uv: x right, y up).</summary>
        public static Rect Uv(int index) => new Rect(index * 0.5f + 0.5f / (Size * 2f), 0.5f / Size, 0.5f - 1f / (Size * 2f), 1f - 1f / Size);

        public void Forget(int index) => _done[index] = false;

        public void Ensure(int index, FighterView fighter)
        {
            // not before its first pose: a fighter made this frame stands in the model's import pose
            if (_done[index] || fighter == null || fighter.Chibi == null || !fighter.Posed || !fighter.gameObject.activeInHierarchy) return;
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
                    // samples logged an error at every portrait (2026-11-25; Superboks!'s had it too)
                    name = index == 0 ? "Hero portrait" : "Opponent portrait", antiAliasing = 1,
                };
                _rt[index].Create();
            }
            var head = fighter.HeadPosition;
            var forward = fighter.transform.forward;
            float scale = fighter.Size;
            // the whole head with its helmet or hat (the knights are known by them), from the front, a little from above
            _cam.transform.position = head + forward * 1.9f * scale + Vector3.up * 0.18f * scale;
            _cam.transform.LookAt(head + Vector3.up * 0.02f * scale);
            _cam.targetTexture = _rt[index];
            var renderers = fighter.GetComponentsInChildren<Renderer>();
            var layers = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                layers[i] = renderers[i].gameObject.layer;
                renderers[i].gameObject.layer = Layer;
            }
            fighter.ShowKit(false);
            // the hero is drawn see-through in the duel: the portrait shows it solid
            Material[] over = null;
            bool low = fighter.Chibi.Low;
            if (fighter.Chibi.OverrideMaterials != null)
            {
                over = fighter.Chibi.OverrideMaterials;
                fighter.Chibi.OverrideMaterials = null;
                fighter.Chibi.Low = false;
            }
            fighter.Chibi.ApplyNow();
            _cam.Render();
            if (over != null)
            {
                fighter.Chibi.OverrideMaterials = over;
                fighter.Chibi.Low = low;
            }
            fighter.ShowKit(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].gameObject.layer = layers[i];
            _cam.targetTexture = null;
            _done[index] = true;
            Compose(index);
        }

        /// <summary>Face <paramref name="index"/> cut round into its half of the atlas (GL in a viewport of it).</summary>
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
