using System.Runtime.InteropServices;
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>A planet's ground as corners: six faces of a cube blown up into a ball.</summary>
    public static class PlanetBall
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Corner { public Vector3 At; public Color32 Normal, Colour; public Vector4 Uv; }

        /// <summary>The triangles of an even patch of corners.</summary>
        public static ushort[] Triangles(int wide, int patches, bool turned)
        {
            var t = new ushort[patches * (wide - 1) * (wide - 1) * 6];
            int k = 0;
            for (int f = 0; f < patches; f++)
                for (int r = 0; r < wide - 1; r++)
                    for (int c = 0; c < wide - 1; c++)
                    {
                        int a = (f * wide + r) * wide + c, b = a + 1, d = a + wide, e = d + 1;
                        t[k++] = (ushort)a; t[k++] = (ushort)(turned ? b : d); t[k++] = (ushort)(turned ? d : b);
                        t[k++] = (ushort)b; t[k++] = (ushort)(turned ? e : d); t[k++] = (ushort)(turned ? d : e);
                    }
            return t;
        }
    }
}
