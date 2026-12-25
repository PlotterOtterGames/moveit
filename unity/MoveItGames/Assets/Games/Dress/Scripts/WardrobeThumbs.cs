using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// The little pictures of the garments on the interface: the garments themselves, photographed once into one sheet (and again when their colour
    /// changes), so what one picks is what one gets. Drawn twice as big as shown, with smaller copies for smooth edges.
    /// </summary>
    public sealed class WardrobeThumbs : IDisposable
    {
        const int Cell = 192, Columns = 7, Rows = 6;
        readonly Wardrobe _wardrobe;
        readonly Material _garment;
        readonly RenderTexture _sheet;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Vishu wardrobe pictures" };
        readonly OutfitBody _rest = new OutfitBody();
        readonly Vector4[] _rows = new Vector4[OutfitBody.BoneCount * 3], _still = new Vector4[3];
        readonly int[] _shown = new int[Columns * Rows];
        static readonly int SwayId = Shader.PropertyToID("_DressSway");

        public Texture Sheet => _sheet;

        public WardrobeThumbs(Wardrobe wardrobe, Material garment)
        {
            _wardrobe = wardrobe;
            _garment = garment;
            _sheet = new RenderTexture(Cell * Columns, Cell * Rows, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Wardrobe pictures", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
            };
            for (int i = 0; i < _shown.Length; i++) _shown[i] = -1;
        }

        /// <summary>Where an item's picture is on the sheet.</summary>
        public static Rect Uv(Slot slot, int index) => new Rect((float)(int)slot / Columns, (float)index / Rows, 1f / Columns, 1f / Rows);

        /// <summary>Takes the pictures that are missing or changed colour (a couple a frame: the first time all of them). Call before the outfit is built:
        /// it uses the same bones.</summary>
        public void Update(DressLook look)
        {
            if (!_sheet.IsCreated())
            {
                _sheet.Create();
                for (int i = 0; i < _shown.Length; i++) _shown[i] = -1;
            }
            int taken = 0;
            for (int s = 0; s < Columns; s++)
                for (int k = 0; k < Rows; k++)
                {
                    var item = DressCatalog.Items[s][k];
                    int colour = look.Item[s] == k ? look.ColorOf((Slot)s) : item.Colors[0];
                    int cell = s * Rows + k;
                    if (_shown[cell] == colour) continue;
                    if (taken++ == 0) Begin();
                    Take((Slot)s, k, item.Id, colour);
                    _shown[cell] = colour;
                    if (taken >= 6) { s = Columns; break; }      // six a frame: the sheet fills in the first quarter second
                }
            if (taken == 0) return;
            Graphics.ExecuteCommandBuffer(_cmd);
            _sheet.GenerateMips();
        }

        void Begin()
        {
            _cmd.Clear();
            _cmd.SetRenderTarget(_sheet);
            _cmd.SetGlobalVectorArray(SwayId, _still);
            _cmd.SetGlobalFloat("_TunduAmbientOn", 0f);
        }

        void Take(Slot slot, int index, string id, int colour)
        {
            var item = _wardrobe.Get(id);
            if (item == null) return;
            // the garment as it was made, a little turned so its shape shows
            float yaw = slot == Slot.Head || slot == Slot.Face ? 0.32f : slot == Slot.Hand ? 0.45f : 0f;
            _rest.Rest(yaw);
            for (int i = 0; i < OutfitBody.BoneCount; i++)
            {
                var m = _rest.Bones[i];
                _rows[i * 3] = m.GetRow(0);
                _rows[i * 3 + 1] = m.GetRow(1);
                _rows[i * 3 + 2] = m.GetRow(2);
            }
            _cmd.SetGlobalVectorArray("_DressBones", _rows);
            Bounds(item, yaw, out Vector3 min, out Vector3 max);
            float size = Mathf.Max(max.x - min.x, max.y - min.y) * 1.08f;
            Vector3 c = (min + max) * 0.5f;
            var view = new Rect((int)slot * Cell, index * Cell, Cell, Cell);
            _cmd.SetViewport(view);
            _cmd.EnableScissorRect(view);
            _cmd.ClearRenderTarget(true, true, Color.clear);
            _cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(c.x - size * 0.5f, c.x + size * 0.5f, c.y - size * 0.5f, c.y + size * 0.5f, -20f, 20f));
            DressCatalog.Rgb(colour, out float r, out float g, out float b);
            foreach (var piece in item.pieces)
            {
                var m = OutfitRenderer.MakeMaterial(_garment, item, piece);
                OutfitRenderer.Colour(m, new Color(r, g, b), Finish.Plain);
                // the game's depth grows away from the viewer, the photographer's camera looks the other way
                _cmd.DrawMesh(_wardrobe.Mesh(piece), Matrix4x4.Scale(new Vector3(1f, 1f, -1f)), m, 0, 0);
                _used.Add(m);
            }
            _cmd.DisableScissorRect();
        }

        readonly System.Collections.Generic.List<Material> _used = new System.Collections.Generic.List<Material>();

        void Bounds(Wardrobe.Item item, float yaw, out Vector3 min, out Vector3 max)
        {
            min = Vector3.one * 1e6f;
            max = -min;
            foreach (var p in item.pieces)
                for (int i = 0; i < p.corners; i += 3)
                {
                    Vector3 q = _rest.Bones[0].MultiplyPoint3x4(_wardrobe.Corner(p, i));
                    min = Vector3.Min(min, q);
                    max = Vector3.Max(max, q);
                }
        }

        /// <summary>The materials of the last pictures (kept until their drawing is surely done).</summary>
        public void Tidy()
        {
            if (_used.Count == 0) return;
            foreach (var m in _used) UnityEngine.Object.Destroy(m);
            _used.Clear();
        }

        public void Dispose()
        {
            Tidy();
            _sheet.Release();
            _cmd.Release();
        }
    }
}
