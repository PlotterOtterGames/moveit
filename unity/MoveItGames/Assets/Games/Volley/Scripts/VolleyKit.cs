using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>Volejboll!'s models, pictures and materials, given by the scene (Editor/VolleySceneBuilder.cs). The models are art/volley's: every object in
    /// them is one mesh, found by its name; players.blend is made to be changed by hand (its README).</summary>
    [Serializable]
    public sealed class VolleyKit
    {
        public GameObject people, beach;
        public Texture2D ui;
        public Material folk, shadow, ball, place, far, watchers, sand, sea, sky, net, effects;

        readonly Dictionary<(GameObject, string), Mesh> _found = new Dictionary<(GameObject, string), Mesh>();

        public Mesh MeshOf(GameObject model, string name)
        {
            if (_found.TryGetValue((model, name), out var mesh)) return mesh;
            if (model != null)
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                    _found[(model, f.name)] = f.sharedMesh;
            _found.TryGetValue((model, name), out mesh);
            if (mesh == null) Debug.LogWarning($"[Volley] no {name} in {(model != null ? model.name : "nothing")}");
            return mesh;
        }

        /// <summary>One of a model's pieces in the scene.</summary>
        public Transform Put(GameObject model, string name, Transform parent, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshOf(model, name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            Plain(r);
            return go.transform;
        }

        /// <summary>No shadows, probes or motion: nothing the shaders here read.</summary>
        public static void Plain(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
        }
    }
}
