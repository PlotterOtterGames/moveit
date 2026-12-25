using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// Vishu!'s interface art, as made by tools/dress/hud_art.py: the mirror's sheet (icons, the vanity frame, letters), the show's sheet (the runway, the
    /// judges, the cover: drawn by the HUD batch as its second texture) and the particle shapes. The garments are <see cref="Wardrobe"/>'s.
    /// </summary>
    public sealed class OutfitArt
    {
        [Serializable] sealed class RectJson
        {
            public string name;
            public float[] rect;
        }

        [Serializable] sealed class UiJson
        {
            public float[] size, showSize;
            public RectJson[] rects, show;
        }

        public Texture2D Ui, Show, Fx;
        readonly Dictionary<string, Rect> _ui = new Dictionary<string, Rect>(), _show = new Dictionary<string, Rect>();

        /// <summary>A named image of the interface sheet as texture coordinates (for GUI.DrawTextureWithTexCoords).</summary>
        public Rect UiRect(string name) => _ui.TryGetValue(name, out var r) ? r : new Rect(0, 0, 0, 0);

        public bool HasUi(string name) => _ui.ContainsKey(name);

        /// <summary>A named image of the show's sheet as texture coordinates.</summary>
        public Rect ShowRect(string name) => _show.TryGetValue(name, out var r) ? r : new Rect(0, 0, 0, 0);

        public bool HasShow(string name) => _show.ContainsKey(name);

        public static OutfitArt Load(TextAsset uiJson, Texture2D ui, Texture2D fx, Texture2D show = null)
        {
            var art = new OutfitArt { Ui = ui, Fx = fx, Show = show };
            if (uiJson == null) return art;
            var json = JsonUtility.FromJson<UiJson>(uiJson.text);
            foreach (var r in json.rects) art._ui[r.name] = Uv(r.rect, json.size[0], json.size[1]);
            if (json.show != null && json.showSize != null && json.showSize.Length == 2)
                foreach (var r in json.show) art._show[r.name] = Uv(r.rect, json.showSize[0], json.showSize[1]);
            return art;
        }

        /// <summary>Pixel rect (y down) -> texture coordinates (y up).</summary>
        static Rect Uv(float[] r, float w, float h) => new Rect(r[0] / w, 1f - (r[1] + r[3]) / h, r[2] / w, r[3] / h);
    }
}
