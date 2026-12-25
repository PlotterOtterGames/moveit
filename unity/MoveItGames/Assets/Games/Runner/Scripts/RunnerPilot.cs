using System.Collections.Generic;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// Runs the course by itself: takes the emptiest lane before each row, jumps with the middle of the jump over what lies there, ducks in time.
    /// It proves that every course can be run (RunnerTrackTests, at every speed) and plays for the tests and the box's measurements. No engine.
    /// </summary>
    public static class RunnerPilot
    {
        public static (int lane, bool jump, bool duck) Decide(IReadOnlyList<Spawn> things, float distance, float speed, int lane)
        {
            // the next row: the nearest thing not yet behind him, and what stands beside it
            float next = float.MaxValue;
            for (int i = 0; i < things.Count; i++)
            {
                var s = things[i];
                if (s.Rule == Rule.Egg || distance > s.At + RunnerRules.SizeOf(s.Piece).To + RunnerRules.HalfDepth) continue;
                if (s.At < next) next = s.At;
            }
            if (next == float.MaxValue) return (lane, false, false);
            int best = lane;
            float least = float.MaxValue;
            for (int l = -1; l <= 1; l++)
            {
                float cost = System.Math.Abs(l - lane) * 0.3f;
                for (int i = 0; i < things.Count; i++)
                {
                    var s = things[i];
                    if (s.Rule == Rule.Egg || s.At < next - 0.1f || s.At > next + 3f || !s.Wide && s.Lane != l) continue;
                    cost += s.Rule == Rule.Dodge ? 100f : 1f;
                }
                if (cost < least) { least = cost; best = l; }
            }
            // (not across the row's own sides: on the way over only while there is time)
            if (best != lane && (next - distance) / speed > 1.4f) best = lane;
            for (int i = 0; i < things.Count; i++)
            {
                var s = things[i];
                if (s.At < next - 0.1f || s.At > next + 3f || !s.Wide && s.Lane != best) continue;
                float ahead = s.At - distance;
                if (s.Rule == Rule.Jump && ahead > 0f && ahead <= speed * RunnerRules.JumpTime * 0.5f) return (best, true, false);
                if (s.Rule == Rule.Duck && ahead < speed * 0.25f + 1f) return (best, false, true);
            }
            return (best, false, false);
        }
    }
}
