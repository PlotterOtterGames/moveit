using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>
    /// Zana!'s screen: no words but her name. A small person shows what to do, a moon and a number which night it is, golden bells how it went. While one
    /// plays there is nothing but the signs the shadows wear and the wand, whose star fills.
    /// </summary>
    public sealed class ZanaHud
    {
        readonly ZanaPaint _p;
        public ZanaHud(ZanaPaint paint) => _p = paint;

        /// <summary>In with a spring: 0 .. a bit over 1 .. 1.</summary>
        public static float Pop(float t) => t <= 0f ? 0f : 1f - Mathf.Exp(-t * 10f) * Mathf.Cos(t * 15f);
        public static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        void Mid(in Pic p, float x, float y, float size, float alpha = 1f, float turn = 0f, bool flipped = false) => _p.Put(p, new Vector2(x, y), size, alpha, turn, null, 0f, flipped ? -1f : 1f);

        // ---- before a night

        /// <summary>Her name, the night chosen with its bells, one or two players.</summary>
        public void Title(float w, float age, ZanaProgress progress, int night, bool two, float changed)
        {
            float x = Mathf.Max(400f, w * 0.215f);
            Mid(ZanaSheet.Name, x, 235f + 5f * Mathf.Sin(age * 1.5f), 0.74f * Pop(age * 0.9f), 1f, 1.2f * Mathf.Sin(age * 1.0f));
            Night(x, 508f, night, 0.92f * Pop((age - 0.25f) * 1.1f) * (1f + 0.16f * Mathf.Max(0f, 1f - changed * 5f)));
            bool before = night > 1, next = night < progress.Open;
            float nudge = 5f * Mathf.Sin(age * 4f);
            if (before) Mid(ZanaSheet.Before, x - 168f - nudge, 508f, 0.66f, Ease((age - 0.5f) * 3f));
            if (next) Mid(ZanaSheet.Next, x + 168f + nudge, 508f, 0.66f, Ease((age - 0.5f) * 3f));
            int bells = progress.Bells(night);
            if (progress.Open > 1)
                for (int i = 0; i < 3; i++) Mid(i < bells ? ZanaSheet.Bell : ZanaSheet.BellNot, x + (i - 1) * 78f, 622f + (i == 1 ? 8f : 0f), 0.56f, (i < bells ? 1f : 0.75f) * Ease((age - 0.5f - 0.08f * i) * 4f), i < bells ? 5f * Mathf.Sin(age * 2.2f + i) : 0f);
            float a = Ease((age - 0.6f) * 3f);
            Mid(ZanaSheet.One, x - 66f, 800f, two ? 0.52f : 0.70f, a * (two ? 0.55f : 1f));
            Mid(ZanaSheet.Two, x + 66f, 800f, two ? 0.70f : 0.52f, a * (two ? 1f : 0.55f));
        }

        void Night(float x, float y, int night, float size)
        {
            float n = ZanaPaint.Wide(night, size), m = ZanaSheet.Moon.W * size, all = m + n + 4f * size;
            Mid(ZanaSheet.Moon, x - all * 0.5f + m * 0.5f, y, size);
            _p.Number(night, new Vector2(x + all * 0.5f - n * 0.5f, y), size);
        }

        /// <summary>The night's number as it begins.</summary>
        public void Begins(float w, float age, int night)
        {
            float gone = Ease((age - 1.5f) / 0.3f);
            if (gone >= 1f) return;
            // (where the title had it: she isn't covered by it)
            float s = 1.35f * Pop(age * 1.1f) * (1f + 0.15f * gone), x = Mathf.Max(400f, w * 0.215f), y = 508f;
            float n = ZanaPaint.Wide(night, s), m = ZanaSheet.Moon.W * s, all = m + n;
            Mid(ZanaSheet.Moon, x - all * 0.5f + m * 0.5f, y, s, 1f - gone);
            _p.Number(night, new Vector2(x + all * 0.5f - n * 0.5f, y), s, 1f - gone);
        }

        // ---- while one plays

        /// <summary>The clock is full: both arms up.</summary>
        public void ArmsUp(float w, float time, float alpha)
        {
            bool second = Mathf.Repeat(time, 0.8f) > 0.34f;
            float x = w * 0.5f, y = 930f;
            _p.Put(ZanaSheet.Glow, new Vector2(x, y), 2.6f + 0.3f * Mathf.Sin(time * 6f), 0.55f * alpha, 0f, ZanaFx.Gold, 0.8f);
            Mid(second ? ZanaSheet.Both : ZanaSheet.Stand, x, y, 0.92f * (second ? 1.06f : 1f), alpha);
        }

        // ---- after

        /// <summary>A night is won: its bells ring in one after another.</summary>
        public void Won(float w, float age, int night, int bells)
        {
            float x = w * 0.5f;
            Night(x - 425f, 930f, night, 1.0f * Pop((age - 0.2f) * 1.1f));
            for (int i = 0; i < 3; i++)
            {
                float t = age - 0.7f - 0.45f * i;
                bool on = i < bells;
                Mid(on ? ZanaSheet.Bell : ZanaSheet.BellNot, x + (i - 1) * 190f, 930f + (i == 1 ? 18f : 0f), 1.25f * (on ? Pop(t * 1.2f) : Ease(t * 4f)), on ? 1f : 0.8f * Ease(t * 4f), on ? 16f * Mathf.Exp(-Mathf.Max(0f, t) * 1.6f) * Mathf.Sin(t * 14f) : 0f);
            }
        }

        // ---- the way in (as Vrapo!'s)

        /// <summary>What is needed to go on: come before the television, stand still while the beads fill, a step back or to a side, both hands up.</summary>
        public void Gate(BodyInput input, float x, float y, float time, float size = 1f)
        {
            var g = input != null ? input.Gestures : null;
            if (g != null) g.PlacementShownFrame = Time.frameCount;
            bool second = Mathf.Repeat(time, 1.1f) > 0.5f;
            switch (input == null ? GateState.NoService : PlayerGate.State(input))
            {
                case GateState.NoService:
                    Mid(Application.isMobilePlatform ? ZanaSheet.Ok : ZanaSheet.Enter, x, y + (second ? 6f : 0f), size * (second ? 0.94f : 1f));
                    return;
                case GateState.NoPlayer:
                    Mid(second ? ZanaSheet.Come : ZanaSheet.Telly, x, y, size);
                    return;
                case GateState.Calibrating:
                    Beads(x, y, size, g.CalibrationProgress);
                    return;
                default:
                    if (g != null && g.Placement.Blocks) Place(g.Placement.Issue, x, y, size, second);
                    else Mid(second ? ZanaSheet.Both : ZanaSheet.Stand, x, y, size * (second ? 1.05f : 1f));
                    return;
            }
        }

        void Beads(float x, float y, float size, float part)
        {
            Mid(ZanaSheet.Stand, x, y, size);
            const int beads = 12;
            for (int i = 0; i < beads; i++)
            {
                float a = i / (float)beads * Mathf.PI * 2f;
                bool on = i < part * beads;
                Mid(on ? ZanaSheet.BeadOn : ZanaSheet.Bead, x + Mathf.Sin(a) * 138f * size, y + 6f - Mathf.Cos(a) * 138f * size, size * (on ? 0.95f : 0.7f));
            }
        }

        /// <summary>One of two players at the way in.</summary>
        public void GateOf(PlayerSlots.Slot s, bool tooClose, float x, float y, float time, float size)
        {
            bool second = Mathf.Repeat(time + s.Index * 0.4f, 1.1f) > 0.5f;
            if (!s.Present) Mid(second ? ZanaSheet.Come : ZanaSheet.Telly, x, y, size, 0.9f);
            else if (s.Ready) Mid(ZanaSheet.Both, x, y, size * 1.08f);
            else if (tooClose) Mid(second ? ZanaSheet.Step : ZanaSheet.Stand, x, y, size, 1f, 0f, s.Index == 0);
            else if (!s.Calibrated)
            {
                if (s.Placement.Blocks) Place(s.Placement.Issue, x, y, size, second);
                else Beads(x, y, size, s.CalibrationProgress);
            }
            else Mid(second ? ZanaSheet.Both : ZanaSheet.Stand, x, y, size);
        }

        void Place(PlacementIssue issue, float x, float y, float size, bool second)
        {
            switch (issue)
            {
                case PlacementIssue.StepBack: Mid(second ? ZanaSheet.Back : ZanaSheet.Come, x, y, size); break;
                case PlacementIssue.MoveLeft: Mid(second ? ZanaSheet.Step : ZanaSheet.Stand, x - (second ? 16f : 0f), y, size, 1f, 0f, true); break;
                case PlacementIssue.MoveRight: Mid(second ? ZanaSheet.Step : ZanaSheet.Stand, x + (second ? 16f : 0f), y, size); break;
            }
        }

        /// <summary>About to leave the camera's picture while playing: the same figures at the side one is leaving by.</summary>
        public void Edge(BodyInput input, float w, float time)
        {
            if (input == null || input.UsingKeyboard || PlayerGate.State(input) != GateState.Ready) return;
            var g = input.Gestures;
            var check = g.InPlay;
            if (check.Issue is PlacementIssue.None or PlacementIssue.ComeCloser || g.Body == null) return;
            if (g.Body.SampleTime - check.IssueSince < (check.Issue == PlacementIssue.StepBack ? 0.6 : 0.25)) return;
            float x = check.Issue == PlacementIssue.MoveLeft ? w - 190f : check.Issue == PlacementIssue.MoveRight ? 190f : w * 0.5f;
            Place(check.Issue, x, 820f, 1.1f, Mathf.Repeat(time, 0.8f) > 0.35f);
        }
    }
}
