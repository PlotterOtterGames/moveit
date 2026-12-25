using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// Where the rules' places are drawn (2026-12-17). The rules box in a small space of their own (<see cref="RingRules"/>: 1.2 m
    /// apart, heads the size of a fist); on the screen the two stand as Wii's do, measured in Dolphin: 1.98 m apart, 1.46 m tall, a
    /// third of it the head, gloves nearly as big. Nobody has arms, so the way between them can be drawn longer than it is: a
    /// glove that meets a head in the rules meets it here. Only drawn: the rules know nothing of it.
    /// </summary>
    public static class RingStage
    {
        /// <summary>Between the two, drawn; the ring's middle is this far beyond the fight's (Wii's: they box on the person's side
        /// of it).</summary>
        public const float Apart = 1.98f, RingAhead = 1.6f;
        /// <summary>Across, and ahead: how much longer than the rules'.</summary>
        public const float Across = 1.5f, Ahead = Apart / RingRules.Distance;
        /// <summary>The rules' heights over this keep their size, lowered; below it they're pressed together down to the floor.</summary>
        const float Waist = 1f, Lower = 0.44f;

        // the boxer's measures (art/boks/boxers.py)
        public const float Hips = 0.58f, Head = 1.18f, TorsoLong = 0.36f, ThighLong = 0.2f, ShinLong = 0.2f, Ankle = 0.075f,
            HeadLow = 0.24f, HipOut = 0.076f, HipDown = 0.1f;

        public static float Height(float y) => y >= Waist ? y - Lower : y * (Waist - Lower) / Waist;

        /// <summary>A place in a fighter's own frame (x its right, z toward the other), drawn.</summary>
        public static Vector3 Own(Vector3 p) => new Vector3(p.x * Across, Height(p.y), p.z * Ahead);

        /// <summary>An own drawn place in the world: fighter 0 faces +z, fighter 1 back at it.</summary>
        public static Vector3 Place(int i, Vector3 own) =>
            i == 0 ? new Vector3(own.x, own.y, own.z - Apart * 0.5f) : new Vector3(-own.x, own.y, Apart * 0.5f - own.z);

        /// <summary>A place of the rules in the world.</summary>
        public static Vector3 World(int i, Vector3 p) => Place(i, Own(p));

        /// <summary>A direction of a fighter's frame in the world.</summary>
        public static Vector3 Way(int i, Vector3 d) => i == 0 ? d : new Vector3(-d.x, d.y, -d.z);
    }

    /// <summary>One of the three places the ladder goes through, as the scene holds it (art/boks/bake.py).</summary>
    [System.Serializable]
    public sealed class RingPlaceArt
    {
        public GameObject model;
        public Material stage;
        /// <summary>A white ball standing in this ring: how its light falls on a boxer.</summary>
        public Texture2D light;
    }

    /// <summary>The art Boks! is made of, as the scene holds it (RingSceneBuilder).</summary>
    [System.Serializable]
    public sealed class RingArt
    {
        /// <summary>Everybody (art/boks/boxers.blend), and what colour their gloves are.</summary>
        public GameObject boxers;
        public TextAsset people;
        /// <summary>The club, the square by the sea, the big night.</summary>
        public RingPlaceArt[] places;
        public Material body, gloves, depth, ghost, shade, crowd, effects, screenEffects;
        public Texture2D sheet;

        public static Mesh Piece(GameObject model, string name)
        {
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                if (f.name == name) return f.sharedMesh;
            Debug.LogError($"[Ring] no piece {name} in {model.name}");
            return null;
        }
    }
}
