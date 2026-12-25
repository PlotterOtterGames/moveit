using System;
using System.Collections.Generic;

namespace MoveIt.Games.Space
{
    /// <summary>What he has found: planets by their number, and the system he is in. Kept as one line of text.</summary>
    public sealed class GalaxyProgress
    {
        const string Kind = "g2";     // (another galaxy than the one before 2026-12-25)
        readonly HashSet<int> _found = new HashSet<int>();
        readonly Galaxy _galaxy;
        public int System { get; set; }

        public GalaxyProgress(Galaxy galaxy, string saved = null)
        {
            _galaxy = galaxy;
            System = galaxy.Home;
            // he lives on the first one
            _found.Add(galaxy.All[galaxy.Home].Planets[0].Id);
            if (string.IsNullOrEmpty(saved)) return;
            var p = saved.Split(';');
            if (p.Length < 3 || p[0] != Kind) return;
            if (int.TryParse(p[1], out int s) && s >= 0 && s < galaxy.All.Count) System = s;
            for (int i = 0; i + 1 < p[2].Length; i += 2)
            {
                int bits;
                try { bits = Convert.ToInt32(p[2].Substring(i, 2), 16); } catch (FormatException) { return; }
                for (int k = 0; k < 8; k++) if ((bits & 1 << k) != 0 && i / 2 * 8 + k < galaxy.Planets.Count) _found.Add(i / 2 * 8 + k);
            }
        }

        public int Found => _found.Count;
        public bool Has(int planet) => _found.Contains(planet);
        public bool Find(int planet) => _found.Add(planet);
        public bool Whole(StarSystem s) { foreach (var p in s.Planets) if (!Has(p.Id)) return false; return true; }
        public int Of(StarSystem s) { int n = 0; foreach (var p in s.Planets) if (Has(p.Id)) n++; return n; }
        public bool All => Found == _galaxy.Planets.Count;

        /// <summary>Where the journey goes on: the nearest system with something left to find (-1: he has found them all).</summary>
        public int Next(int from) => _galaxy.Nearest(from, s => !Whole(s));

        public string Save()
        {
            var bytes = new byte[(_galaxy.Planets.Count + 7) / 8];
            foreach (int i in _found) bytes[i / 8] |= (byte)(1 << i % 8);
            return $"{Kind};{System};{BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant()}";
        }
    }
}
