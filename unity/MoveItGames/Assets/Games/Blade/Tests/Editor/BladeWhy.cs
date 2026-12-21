using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>Where a match goes (a diagnostic, Explicit): every event counted by side for some people and opponents.</summary>
    public class BladeWhy
    {
        [Test, Explicit]
        public void WhatHappens()
        {
            foreach (var p in new[] { "child", "masher", "good" })
            foreach (int o in new[] { 0, 3, 5 })
            {
                var counts = new Dictionary<string, int>();
                float seconds = 0f;
                int won = 0;
                for (int run = 0; run < 6; run++)
                {
                    var duel = new BladeDuel();
                    var me = new BladePerson(BladePerson.Styles[p], 0, 100 + run);
                    var cpu = new BladeCpu(BladeRoster.Opponents[o].Clone(), 1, 7 + run);
                    duel.OnEvent += e => { string k = $"{e.Kind}{(e.Duellist >= 0 ? e.Duellist.ToString() : "")}{(e.Kind == DuelEventKind.Hit && e.Counter ? "c" : "")}"; counts[k] = counts.TryGetValue(k, out int n) ? n + 1 : 1; };
                    while (duel.Phase != DuelPhase.Over && duel.Time < 400f) { me.Think(duel, 1f / 30f); cpu.Think(duel, 1f / 30f); duel.Step(1f / 30f); }
                    seconds += duel.Time;
                    if (duel.Winner == 0) won++;
                }
                var keys = new List<string>(counts.Keys);
                keys.Sort();
                var line = $"{p} vs {BladeRoster.Opponents[o].Name}: won {won}/6, {seconds / 6f / 60f:0.0} min |";
                foreach (var k in keys) if (!k.StartsWith("Round") && !k.StartsWith("Fight") && !k.StartsWith("Match")) line += $" {k} {counts[k] / 6f:0.0}";
                Debug.Log(line);
            }
        }
    }
}
