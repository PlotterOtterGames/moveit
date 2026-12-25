using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>Who is drawn how (2026-12-25): a boxer looks as art/boks/boxers.blend has the person of that name; from there also the colour
    /// of their gloves (boks_people.txt), which their trails and their health on the screen have too.</summary>
    public static class RingLooks
    {
        /// <summary>The two people who play: red and blue.</summary>
        public static readonly string[] Yours = { "You", "You2" };

        static readonly Dictionary<string, Color> _gloves = new Dictionary<string, Color>();

        public static void Read(TextAsset people)
        {
            _gloves.Clear();
            foreach (var line in people.text.Split('\n'))
            {
                int i = line.LastIndexOf(' ');
                if (i > 0 && ColorUtility.TryParseHtmlString(line.Substring(i + 1).Trim(), out var c)) _gloves[line.Substring(0, i)] = c;
            }
        }

        public static Color Gloves(string name) => _gloves.TryGetValue(name, out var c) ? c : Color.magenta;

        /// <summary>The same for the screen: nobody's so dark that it can't be told from what is behind it.</summary>
        public static Color Bar(string name)
        {
            var c = Gloves(name);
            float light = c.r * 0.3f + c.g * 0.55f + c.b * 0.15f;
            return light < 0.42f ? Color.Lerp(c, Color.white, (0.42f - light) * 1.3f) : c;
        }
    }

    /// <summary>The columns of boks_faces.png (tools/boks/faces.py).</summary>
    public enum RingFace { Looking, Blinking, Hurt, Glad, Punching, Sorry, Dizzy }
}
