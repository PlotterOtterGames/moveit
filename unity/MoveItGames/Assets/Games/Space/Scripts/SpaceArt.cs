using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>What the scene builder hands the game (Editor/SpaceSceneBuilder.cs).</summary>
    [Serializable]
    public sealed class SpaceArt
    {
        public GameObject kit;
        public TextAsset heights;
        public Texture2DArray faces;
        public Texture2D sheet;
        public Material thing, toy, sky, stars, air, ring, glow;

        Dictionary<string, Mesh> _meshes;

        byte[] _heights;
        /// <summary>The maps' heights (read once: a TextAsset copies them each time).</summary>
        public byte[] Heights => _heights ??= heights.bytes;

        /// <summary>A model of art/space/yjet.blend.</summary>
        public Mesh Of(string name)
        {
            if (_meshes == null)
            {
                _meshes = new Dictionary<string, Mesh>();
                foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true)) _meshes[f.sharedMesh.name.StartsWith("v_") ? f.sharedMesh.name.Substring(2) : f.name.Replace("v_", "")] = f.sharedMesh;
            }
            if (_meshes.TryGetValue(name, out var m)) return m;
            Debug.LogError($"[Space] no model {name}");
            return null;
        }
    }
}
