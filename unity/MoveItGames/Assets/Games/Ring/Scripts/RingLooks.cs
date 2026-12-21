using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>Who looks how (2026-12-17): the person and the opponents as <see cref="RingRoster"/> has them. The hair is a piece
    /// of art/ring/boxers.py, the face a row of ring_faces.png (tools/ring/faces.py): keep their LOOKS and PEOPLE in step.</summary>
    public sealed class RingLook
    {
        public readonly string Hair;
        public readonly Color Skin, HairColour, Shorts;
        /// <summary>The face's row on the sheet (0 = the person's).</summary>
        public readonly int Row;

        RingLook(int row, string skin, string hair, string hairColour, string shorts)
        {
            Row = row;
            Hair = "Hair_" + hair;
            Skin = Hex(skin);
            HairColour = Hex(hairColour);
            Shorts = Hex(shorts);
        }

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;

        public static readonly RingLook You = new RingLook(0, "#E2A27C", "Short", "#3A2A26", "#1FA35A");

        static readonly RingLook[] Them =
        {
            new RingLook(1, "#F2BE9C", "Long", "#B9783A", "#F08BB0"),    // Arta
            new RingLook(2, "#E8AE88", "Side", "#6B4227", "#3D7FD0"),    // Dritan
            new RingLook(3, "#C98A62", "Tail", "#2B2024", "#8A4FC0"),    // Mira
            new RingLook(4, "#8A5638", "Curly", "#231A1A", "#F2B62C"),   // Genti
            new RingLook(5, "#F0BC98", "Spikes", "#C8552A", "#22A59A"),  // Lori
            new RingLook(6, "#D39A72", "Slick", "#2A2022", "#2B2B33"),   // Kampioni
            new RingLook(7, "#E6AC88", "King", "#A9A9B0", "#6C2BB0"),    // Mbreti
        };

        public static RingLook Opponent(int i) => Them[Mathf.Clamp(i, 0, Them.Length - 1)];

        public const int FaceRows = 8, FaceColumns = 4;
        /// <summary>Gloves: yours blue, theirs red (Wii's), and the trails behind them.</summary>
        public static readonly Color YourGlove = Hex("#1F3FD0"), TheirGlove = Hex("#D81F26");
    }

    public enum RingFace { Looking, Blinking, Hurt, Glad }

    /// <summary>How a stuff takes the light (Tundu/RingShine): how dark its shade is and of what colour, its sheen, how much of
    /// the lamps it mirrors. In step with art/ring/common.py's SHINE (the previews).</summary>
    public readonly struct RingStuff
    {
        public readonly Vector4 Dark, Shine;
        RingStuff(float r, float g, float b, float sheen, float gloss)
        {
            Dark = new Vector4(r, g, b, 0f);
            Shine = new Vector4(sheen, gloss, 0f, 0f);
        }

        public static readonly RingStuff
            Skin = new RingStuff(0.30f, 0.17f, 0.13f, 0.15f, 0.03f),
            Hair = new RingStuff(0.20f, 0.20f, 0.24f, 0.17f, 0.05f),
            Cloth = new RingStuff(0.16f, 0.20f, 0.28f, 0.10f, 0f),
            Leather = new RingStuff(0.16f, 0.16f, 0.22f, 0.10f, 0.75f),
            Pad = new RingStuff(0.18f, 0.18f, 0.24f, 0.05f, 0.45f);
    }
}
