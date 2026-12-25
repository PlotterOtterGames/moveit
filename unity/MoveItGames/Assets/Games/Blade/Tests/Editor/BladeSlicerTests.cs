using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>The things of the square, cut any way: two closed halves, together what the whole was. (Needs Unity: not in the quick runner.)</summary>
    public class BladeSlicerTests
    {
        static Mesh Model(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/Games/Blade/Art/BladeThings.fbx"))
                if (o is Mesh m && m.name == name) return m;
            Assert.Fail("no " + name);
            return null;
        }

        static float Volume(Mesh m)
        {
            var at = m.vertices;
            var tri = m.triangles;
            float v = 0f;
            for (int i = 0; i < tri.Length; i += 3) v += Vector3.Dot(at[tri[i]], Vector3.Cross(at[tri[i + 1]], at[tri[i + 2]])) / 6f;
            return v;
        }

        /// <summary>How far the faces are from closing (the sum of their areas' vectors: nothing for a closed body).</summary>
        static float Open(Mesh m)
        {
            var at = m.vertices;
            var tri = m.triangles;
            Vector3 sum = Vector3.zero;
            float all = 0f;
            for (int i = 0; i < tri.Length; i += 3) { var c = Vector3.Cross(at[tri[i + 1]] - at[tri[i]], at[tri[i + 2]] - at[tri[i]]); sum += c; all += c.magnitude; }
            return sum.magnitude / all;
        }

        [Test]
        public void EveryThing_IsLit_ItsNormalsLookOut()
        {
            foreach (var look in BladeLooks.Things)
            {
                var m = BladeSlicer.Whole(Model(look.Piece));
                var n = m.normals;
                var at = m.vertices;
                Assert.AreEqual(at.Length, n.Length, look.Piece);
                int good = 0;
                foreach (var v in n) if (Mathf.Abs(v.magnitude - 1f) < 0.05f) good++;
                Assert.AreEqual(n.Length, good, look.Piece + ": normals of length one");
                var tri = m.triangles;
                int outward = 0;
                for (int i = 0; i < tri.Length; i += 3) if (Vector3.Dot(Vector3.Cross(at[tri[i + 1]] - at[tri[i]], at[tri[i + 2]] - at[tri[i]]), n[tri[i]] + n[tri[i + 1]] + n[tri[i + 2]]) >= 0f) outward++;
                Assert.Greater(outward, tri.Length / 3 * 0.97f, look.Piece + ": normals on the faces' side");
                Assert.Greater(Volume(m), 0.002f, look.Piece);
            }
        }

        [Test]
        public void CutAnyWay_TwoClosedHalves_MakeTheWhole()
        {
            var rng = new System.Random(5);
            foreach (var look in BladeLooks.Things)
            {
                var whole = BladeSlicer.Whole(Model(look.Piece));
                float all = Volume(whole);
                foreach (var way in new[] { Vector3.right, Vector3.up, new Vector3(1f, 1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(0.7f, 0.3f, 0.5f) })
                {
                    var made = BladeSlicer.Cut(whole, whole.bounds.center + Vector3.one * (0.01f * (float)rng.NextDouble()), way, look);
                    Assert.IsTrue(made.HasValue, look.Piece);
                    var (over, under) = made.Value;
                    string what = $"{look.Piece} along {way}";
                    Assert.Less(Open(over), 0.02f, what + ": the upper half is closed");
                    Assert.Less(Open(under), 0.02f, what + ": the lower half is closed");
                    Assert.AreEqual(all, Volume(over) + Volume(under), all * 0.02f, what);
                    Assert.Greater(Volume(over), all * 0.1f, what);
                    Assert.Greater(Volume(under), all * 0.1f, what);
                }
            }
        }
    }
}
