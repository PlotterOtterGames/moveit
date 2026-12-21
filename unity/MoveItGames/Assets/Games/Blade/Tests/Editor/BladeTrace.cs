using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>One match second by second: where the duellists stand, what they do (a diagnostic, Explicit).</summary>
    public class BladeTrace
    {
        [Test, Explicit]
        public void Trace()
        {
            var duel = new BladeDuel();
            var me = new BladePerson(BladePerson.Styles["good"], 0, 100);
            var cpu = new BladeCpu(BladeRoster.Opponents[0].Clone(), 1, 7);
            float next = 0f;
            string line = "";
            duel.OnEvent += e => { if (e.Kind == DuelEventKind.Hit || e.Kind == DuelEventKind.RingOut || e.Kind == DuelEventKind.TimeUp || e.Kind == DuelEventKind.Blocked) line += $" [{e.Kind}{e.Duellist}]"; };
            while (duel.Phase != DuelPhase.Over && duel.Time < 60f)
            {
                me.Think(duel, 1f / 30f); cpu.Think(duel, 1f / 30f); duel.Step(1f / 30f);
                if (duel.Time >= next)
                {
                    next += 0.5f;
                    var a = duel.Duellists[0]; var b = duel.Duellists[1];
                    Debug.Log($"{duel.Time,5:0.0} r{duel.Round} me r={a.FromMiddle:0.00} {a.Stance,-9} cpu r={b.FromMiddle:0.00} {b.Stance,-9} gap {duel.Gap:0.00}{line}");
                    line = "";
                }
            }
        }
    }
}
