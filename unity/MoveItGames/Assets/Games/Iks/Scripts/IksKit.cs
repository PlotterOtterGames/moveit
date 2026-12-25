using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Iks
{
    /// <summary>What the scene brings (Editor/IksSceneBuilder.cs fills it in), and where things are in the booth.</summary>
    [Serializable]
    public sealed class IksKit
    {
        /// <summary>The photo booth and its lit lamps (art/iks/booth.py), the paint and the screen's sheet (tools/iks).</summary>
        public Texture2D booth, lamps, ink, sheet;
        public Material picture, paint, sprite, print;
        /// <summary>The living paintbrush of Pikturo!.</summary>
        public GameObject pal;
        public Material palMaterial;
        /// <summary>The camera's picture as Pikturo!'s camera mode shows it.</summary>
        public Material cameraClean, cameraGrade;

        // Booth pixels: a 1920 x 1080 screen, y down; the picture goes on 160 to each side (art/iks/booth.py has the same numbers).
        public static readonly Rect Mirror = new Rect(312f, 64f, 1296f, 972f);
        public static readonly Rect Booth = new Rect(-160f, 0f, 2240f, 1080f);
        /// <summary>What iks_lamps.png shows.</summary>
        public static readonly Rect Lamps = new Rect(816f, 0f, 288f, 64f);
        public static readonly Vector2[] Lamp = { new Vector2(876f, 33f), new Vector2(960f, 33f), new Vector2(1044f, 33f) };
        /// <summary>Where the photos come out, and where the paintbrush stands.</summary>
        public static readonly Vector2 Slot = new Vector2(1764f, 66f), Stand = new Vector2(152f, 1046f);

        public static readonly Color Red = new Color32(240, 58, 48, 255), Green = new Color32(52, 178, 82, 255), Gold = new Color32(255, 201, 60, 255), Cream = new Color32(255, 250, 238, 255),
            Night = new Color32(44, 30, 58, 255);

        /// <summary>No lamps, no shadows, no probes.</summary>
        public static MeshRenderer Plain(GameObject go, Mesh mesh, Material material, int order)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
            return r;
        }
    }
}
