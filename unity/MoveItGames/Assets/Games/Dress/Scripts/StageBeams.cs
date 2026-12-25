using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// The show's two spotlights: soft cones from the stage's top corners, swaying slowly, behind the player. Plain shapes with their light in the
    /// corners (no picture): as pictures over everything they cost the box 3.3 ms a frame at a hot box's clocks. A child of the room's quad, so they
    /// stay on it through the judges' lens too.
    /// </summary>
    sealed class StageBeams
    {
        const int Beams = 2;
        /// <summary>Across a beam (-1..1 of its half width) and along it (0..1 of its length): where its corners are.</summary>
        static readonly float[] Across = { -1f, -0.62f, -0.28f, 0f, 0.28f, 0.62f, 1f }, Along = { 0f, 0.045f, 0.09f, 0.38f, 0.68f, 0.79f, 0.9f, 1f };
        const float Length = 1270f, TopHalf = 15f, FootHalf = 181f, Sway = 7f, Lean = 27f;
        /// <summary>How bright in a beam's middle (linear, over the dark velvet).</summary>
        const float Bright = 0.11f;

        readonly GameObject _go;
        readonly Material _material;
        readonly Mesh _mesh;
        readonly Vector3[] _corners = new Vector3[Beams * 7 * 8];
        readonly Color[] _light = new Color[Beams * 7 * 8];
        float _shown = -1f;

        public StageBeams(Transform room, Material fx, int queue)
        {
            _go = new GameObject("Spotlights");
            _go.transform.SetParent(room, false);
            _go.transform.localPosition = new Vector3(0f, 0f, -0.5f);
            _material = new Material(fx) { renderQueue = queue, mainTexture = Texture2D.whiteTexture };
            _mesh = new Mesh { name = "Spotlights" };
            _mesh.MarkDynamic();
            var tris = new int[Beams * 6 * 7 * 6];
            int n = 0;
            for (int b = 0; b < Beams; b++)
                for (int y = 0; y < 7; y++)
                    for (int x = 0; x < 6; x++)
                    {
                        int i = (b * 8 + y) * 7 + x;
                        tris[n++] = i; tris[n++] = i + 7; tris[n++] = i + 1;
                        tris[n++] = i + 1; tris[n++] = i + 7; tris[n++] = i + 8;
                    }
            _mesh.vertices = _corners;
            _mesh.uv = new Vector2[_corners.Length];
            _mesh.colors = _light;
            _mesh.triangles = tris;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = _go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            _go.SetActive(false);
        }

        /// <summary>This frame's beams, <paramref name="on"/> 0..1 bright; <paramref name="width"/>: the screen's, 1080 high.</summary>
        public void Show(bool show, float on, float width)
        {
            show &= on > 0.01f;
            if (_go.activeSelf != show) _go.SetActive(show);
            if (!show) return;
            float sway = Mathf.Sin(Time.unscaledTime * 0.7f) * Sway;
            for (int b = 0; b < Beams; b++)
            {
                float a = (b == 0 ? -1f : 1f) * (Lean + sway) * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                Vector2 from = new Vector2(width * (b == 0 ? 0.2f : 0.8f), -60f);
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 7; x++)
                    {
                        float down = Along[y] * Length, aside = Across[x] * Mathf.Lerp(TopHalf, FootHalf, Along[y]);
                        _corners[(b * 8 + y) * 7 + x] = new Vector3((from.x + aside * cos - down * sin) / width - 0.5f, 0.5f - (from.y + aside * sin + down * cos) / 1080f, 0f);
                    }
            }
            _mesh.SetVertices(_corners);
            if (_shown == on) return;
            _shown = on;
            for (int i = 0; i < _light.Length; i++)
            {
                float y = Along[i / 7 % 8], middle = 1f - Mathf.Abs(Across[i % 7]);
                float along = Mathf.Clamp01(y / 0.09f) * Mathf.Clamp01((1f - y) / 0.32f);
                _light[i] = new Color(1f, 0.83f, 0.60f, Bright * on * Mathf.Pow(middle, 2f) * Mathf.Pow(along, 1.3f));
            }
            _mesh.SetColors(_light);
        }

        public void Dispose()
        {
            Object.Destroy(_material);
            Object.Destroy(_mesh);
            Object.Destroy(_go);
        }
    }
}
