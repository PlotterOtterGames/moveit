using System;
using UnityEngine;

namespace MoveIt.Shell
{
    /// <summary>What the scene gives the home screen (HomeSceneBuilder): the pictures of art/home and tools/home, three materials (Shell/Shaders).</summary>
    [Serializable]
    public sealed class HomeKit
    {
        public Texture2D sheet, cards, stills, shelf;
        /// <summary>In the order of <see cref="HomePictures.All"/>.</summary>
        public Texture2D[] worlds = Array.Empty<Texture2D>();
        public Font font;
        public Material world, card, figure;
    }
}
