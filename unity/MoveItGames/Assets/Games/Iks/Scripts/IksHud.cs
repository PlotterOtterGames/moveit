using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>
    /// Iks!'s screen: no words but its name. Each player's points over their half, on the curtain the photos still to come; at the way in the small white person of
    /// Vrapo! and Zana! shows each what to do.
    /// </summary>
    public sealed class IksHud
    {
        readonly IksSprites _p;
        public IksHud(IksSprites sprites) => _p = sprites;

        /// <summary>In with a spring: 0 .. a bit over 1 .. 1.</summary>
        public static float Pop(float t) => t <= 0f ? 0f : 1f - Mathf.Exp(-t * 10f) * Mathf.Cos(t * 15f);
        public static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        void Mid(in Pic p, float x, float y, float size, float alpha = 1f, float turn = 0f, bool flipped = false) => _p.Put(p, new Vector2(x, y), size, alpha, turn, null, 0f, flipped ? -1f : 1f);

        const float Side = 152f;

        /// <summary>On the title: this one is for two.</summary>
        public void ForTwo(float age) => Mid(IksSheet.Two, Side, 200f, 0.95f, Ease(age * 3f));

        /// <summary>Each their number over their half (whoever got points sees theirs jump), and the photos still to come on the curtain.</summary>
        public void Scores(int a, int b, int[] gained, int taken, float since)
        {
            float jump = Mathf.Exp(-since * 7f) * Mathf.Cos(since * 14f);
            _p.Number(a, new Vector2(IksKit.Mirror.xMin + 104f, 152f), 0.95f * (1f + 0.25f * gained[0] * jump));
            _p.Number(b, new Vector2(IksKit.Mirror.xMax - 104f, 152f), 0.95f * (1f + 0.25f * gained[1] * jump));
            for (int i = 0; i < IksRun.Photos; i++)
                Mid(i < taken ? IksSheet.BeadOn : IksSheet.Bead, Side + (i % 2 == 0 ? -34f : 34f), 130f + i / 2 * 62f, i < taken ? 1.35f : 1.1f);
        }

        /// <summary>All ten taken and still the same: the next one is for the crown.</summary>
        public void Decides(float time) => Mid(IksSheet.Crown, Side, 474f, 0.74f + 0.05f * Mathf.Sin(time * 5f), 1f, 4f * Mathf.Sin(time * 2.5f));

        /// <summary>After a match.</summary>
        public void After(float age, int a, int b, int winner)
        {
            for (int k = 0; k < 2; k++)
            {
                bool won = winner == k;
                float x = k == 0 ? 700f : 1220f, s = (won ? 1.5f : 1.05f) * Pop((age - 0.1f) * 1.1f);
                _p.Number(k == 0 ? a : b, new Vector2(x, 186f), s);
                if (won) Mid(IksSheet.Crown, x, 82f + 5f * Mathf.Sin(age * 3f), 0.8f * Pop((age - 0.6f) * 1.1f), 1f, 3f * Mathf.Sin(age * 2.2f));
            }
        }

        /// <summary>A step to that side.</summary>
        public void Aside(float x, float y, float time, float size, bool left)
        {
            float k = Mathf.Repeat(time, 0.9f) / 0.9f;
            Mid(k < 0.35f ? IksSheet.Stand : IksSheet.Step, x + (left ? -1f : 1f) * 34f * Ease((k - 0.35f) * 3f), y, size, 1f, 0f, left);
        }

        // ---- the way in (as Vrapo!'s and Zana!'s)

        /// <summary>No camera: the button.</summary>
        public void Press(float x, float y, float time, float size, float alpha = 1f)
        {
            bool second = Mathf.Repeat(time, 1.1f) > 0.5f;
            Mid(Application.isMobilePlatform ? IksSheet.Ok : IksSheet.Enter, x, y + (second ? 6f : 0f), size * (second ? 0.94f : 1f), alpha);
        }

        void Beads(float x, float y, float size, float part)
        {
            Mid(IksSheet.Stand, x, y, size);
            const int beads = 12;
            for (int i = 0; i < beads; i++)
            {
                float a = i / (float)beads * Mathf.PI * 2f;
                bool on = i < part * beads;
                Mid(on ? IksSheet.BeadOn : IksSheet.Bead, x + Mathf.Sin(a) * 138f * size, y + 6f - Mathf.Cos(a) * 138f * size, size * (on ? 0.95f : 0.7f));
            }
        }

        /// <summary>Back a little: they are too close to the camera.</summary>
        public void GoBack(float x, float y, float time, float size) => Place(PlacementIssue.StepBack, x, y, size, Mathf.Repeat(time, 1.1f) > 0.5f);

        /// <summary>A player at the way in: come before the television, stand still while the beads fill, a step back or to a side, both hands up.</summary>
        public void GateOf(PlayerSlots.Slot s, bool tooClose, float x, float y, float time, float size, float alpha = 1f)
        {
            bool second = Mathf.Repeat(time + s.Index * 0.4f, 1.1f) > 0.5f;
            if (!s.Present) Mid(second ? IksSheet.Come : IksSheet.Telly, x, y, size, alpha);
            else if (s.Ready) Mid(IksSheet.Both, x, y, size * 1.08f);
            else if (tooClose) Mid(second ? IksSheet.Step : IksSheet.Stand, x, y, size, 1f, 0f, s.Index == 0);
            else if (!s.Calibrated)
            {
                if (s.Placement.Blocks) Place(s.Placement.Issue, x, y, size, second);
                else Beads(x, y, size, s.CalibrationProgress);
            }
            else Mid(second ? IksSheet.Both : IksSheet.Stand, x, y, size);
        }

        void Place(PlacementIssue issue, float x, float y, float size, bool second)
        {
            switch (issue)
            {
                case PlacementIssue.StepBack: Mid(second ? IksSheet.Back : IksSheet.Come, x, y, size); break;
                case PlacementIssue.MoveLeft: Mid(second ? IksSheet.Step : IksSheet.Stand, x - (second ? 16f : 0f), y, size, 1f, 0f, true); break;
                case PlacementIssue.MoveRight: Mid(second ? IksSheet.Step : IksSheet.Stand, x + (second ? 16f : 0f), y, size); break;
            }
        }
    }
}
