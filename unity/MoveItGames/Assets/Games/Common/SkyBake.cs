using UnityEngine;

namespace MoveIt.Games
{
    /// <summary>
    /// Tundu/Sky drawn once into a map whenever its daylight is set, the sky then read from it (2026-12-04, the box's heat
    /// budget: worked out every pixel, the gradient, the sun's glow and the clouds' eight noise reads were ~13 % of Gara!'s
    /// GPU at the product's 600 MHz, the sky being half the picture in the 3D games outdoors). The same colours; the clouds
    /// hold still (they drifted at a few centimetres a second on the screen). PerfLab <c>skybake=0</c> works the sky out
    /// every pixel as before (read as the daylight is set).
    /// </summary>
    public static class SkyBake
    {
        const int Size = 1024;
        static readonly int SkyMapId = Shader.PropertyToID("_SkyMap");
        static RenderTexture _map;
        static Material _bake;

        /// <summary>Draws <paramref name="sky"/> (a Tundu/Sky material, a copy the game owns: the keyword and the map go
        /// on it) into the map and has it read from there. Call after its colours are set.</summary>
        public static void Bake(Material sky)
        {
            if (sky == null || !sky.HasProperty(SkyMapId)) return;
            if (PerfSwitches.Get("skybake") == "0")
            {
                sky.DisableKeyword("_SKY_BAKED");
                return;
            }
            if (_bake == null)
            {
                var shader = Shader.Find("Hidden/Tundu/SkyBake");
                if (shader == null || !shader.isSupported)
                {
                    sky.DisableKeyword("_SKY_BAKED");
                    return;
                }
                _bake = new Material(shader) { name = "Sky bake", hideFlags = HideFlags.HideAndDontSave };
            }
            if (_map == null || !_map.IsCreated())
            {
                if (_map != null) Object.Destroy(_map);
                // sRGB, so the gradient's dark end keeps its steps fine; mipmaps for the horizon, where the map is squeezed
                _map = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "Tundu Sky (baked)", useMipMap = true, autoGenerateMips = true, wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave,
                };
                _map.Create();
            }
            SkyNoise.Ensure();
            _bake.CopyPropertiesFromMaterial(sky);
            Graphics.Blit(null, _map, _bake);
            sky.SetTexture(SkyMapId, _map);
            sky.EnableKeyword("_SKY_BAKED");
        }
    }
}
