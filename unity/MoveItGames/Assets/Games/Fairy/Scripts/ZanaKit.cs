using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Fairy
{
    /// <summary>What the scene brings (Editor/ZanaSceneBuilder.cs fills it in).</summary>
    [Serializable]
    public sealed class ZanaKit
    {
        public GameObject zana, folk;
        /// <summary>The garden by <see cref="Hour"/>: all of it, and what stands before everybody.</summary>
        public Texture2D[] back, front;
        /// <summary>The cells of the garden's grid that have anything of <see cref="front"/> in them.</summary>
        public bool[] frontCells;
        public Texture2D light, sheet, wings;
        public Material plate, toy, ink, wing;

        /// <summary>No lamps, no shadows, no probes.</summary>
        public static void Plain(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
        }
    }
}
