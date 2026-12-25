using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>The camera over a duellist's shoulder, wherever the two may stand (art/blade/field.py's trees: thinner than 0.6 m at its
    /// height, 0.1 m off the middle).</summary>
    public class BladeShotsTests
    {
        static float FromTrunk(Vector3 p, float tree) => new Vector2(p.x, p.z - tree).magnitude;

        /// <summary>How far off the middle somebody may stand there (BladeDuel.Keep: the way narrows at the trees).</summary>
        static float Room(float z) => Mathf.Lerp(BladeRules.Side, BladeRules.SideAtTree, Mathf.InverseLerp(BladeRules.BackAt - BladeRules.Corner, BladeRules.BackAt, Mathf.Abs(z)));

        [Test]
        public void TheCamera_IsNeverInATree_NorLooksThroughOne()
        {
            float nearest = 9f, narrowest = 9f;
            string where = "", view = "";
            foreach (bool half in new[] { false, true })
                foreach (float s in new[] { -1f, 1f })                                       // whose shoulder
                    for (float back = -2.5f; back <= BladeRules.BackAt + 0.01f; back += 0.15f)
                        for (float x = -0.85f; x <= 0.86f; x += 0.085f)
                            for (float gap = 0.8f; gap <= 4.6f; gap += 0.38f)
                                for (float over = -0.85f; over <= 0.86f; over += 0.17f)
                                {
                                    var me = new Vector3(x, 0f, s * back);
                                    var other = new Vector3(over, 0f, s * (back - gap));
                                    if (Mathf.Abs(other.z) > BladeRules.BackAt || Mathf.Abs(x) > Room(me.z) + 0.01f || Mathf.Abs(over) > Room(other.z) + 0.01f) continue;
                                    var shot = BladeShots.Behind(me, (other - me).normalized, back, gap, half);
                                    foreach (float tree in new[] { -BladeRules.TreeAt, BladeRules.TreeAt })
                                    {
                                        float d = FromTrunk(shot.Eye, tree);
                                        if (d < nearest) { nearest = d; where = $"back {back:0.0} x {x:0.00} gap {gap:0.0} over {over:0.0} half {half}"; }
                                        // and nothing of a trunk between it and either of the two
                                        foreach (var who in new[] { me, other })
                                            for (float u = 0f; u < 0.9f; u += 0.05f)
                                            {
                                                float w = FromTrunk(Vector3.Lerp(shot.Eye, who, u), tree);
                                                if (w < narrowest) { narrowest = w; view = $"back {back:0.0} x {x:0.00} gap {gap:0.0} over {over:0.0} half {half} u {u:0.00}"; }
                                            }
                                    }
                                }
            Debug.Log($"[BladeTest] camera to a trunk's middle at least {nearest:0.00} m ({where}); its view past one {narrowest:0.00} m ({view})");
            Assert.Greater(nearest, 0.95f, where);
            Assert.Greater(narrowest, 0.55f, view);
        }
    }
}
