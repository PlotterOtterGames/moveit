using System;

namespace MoveIt.Games
{
    /// <summary>
    /// When a game's next frame should start, so that it's ready just before Android collects it for the TV
    /// (<see cref="FramePacer"/>; no engine in here: tested on the PC). Two rules. A frame never starts sooner than a frame's
    /// time after the one before: a game quicker than the screen would else always have a finished frame waiting in front of
    /// it, every one shown a refresh (17 ms) late. And when the frames keep lying there finished for longer than they need to,
    /// the next one starts that much later, once: what the player sees was then read from the camera that much later. A game
    /// that can't keep the screen's pace starts each frame as soon as it can, as without this.
    /// Times are ns on the clock the frame times come on.
    /// </summary>
    public sealed class PaceClock
    {
        /// <summary>How long a frame may lie finished before it's collected: enough for the frames that take a little longer
        /// than the others (<see cref="Keep"/>); more than <see cref="Loose"/> is given back.</summary>
        public const double Keep = 4.5e6, Loose = 7.5e6;
        /// <summary>Judged over this many shown frames, by the second shortest wait among them.</summary>
        public const int Judged = 10;
        /// <summary>A frame that starts late by less than this keeps the beat (the next isn't pushed back).</summary>
        const double SlightlyLate = 2e6;

        public double Refresh = 1e9 / 60;
        /// <summary>What the frame lay there for at the last count, and how often the beat was moved.</summary>
        public double Waited { get; private set; }
        public int Moves { get; private set; }

        readonly double[] _waits = new double[Judged], _sorted = new double[Judged];
        int _count;
        double _beat, _push;
        long _movedAt;
        bool _moving;

        /// <summary>The next frame's start: now, or later (sleep until then). <paramref name="refreshes"/>: how many of the
        /// screen's refreshes each frame is meant to stay (2 for a 30 fps game).</summary>
        public long Next(long now, int refreshes)
        {
            double each = refreshes * Refresh, due = _beat + each + _push;
            bool wait = due > now && due - now < 2 * each + Refresh;   // (further off: the first frame, or the clock jumped)
            _push = 0;
            _beat = wait || now - due < SlightlyLate && now >= due ? due : now;
            long start = wait ? (long)due : now;
            if (_moving)
            {
                _moving = false;
                _movedAt = start;
            }
            return start;
        }

        /// <summary>A frame was shown: when it had begun, when it was finished, when Android collected it.</summary>
        public void Shown(long begun, long ready, long collected)
        {
            if (_moving || begun < _movedAt) return;   // begun before the last move: it says nothing about now
            _waits[_count++ % Judged] = collected - ready;
            if (_count < Judged) return;
            Array.Copy(_waits, _sorted, Judged);
            Array.Sort(_sorted);
            Waited = _sorted[1];
            if (Waited > Loose)
            {
                _push = Math.Min(Waited - Keep, 1.5 * Refresh);
                _moving = true;
                Moves++;
                _count = 0;
            }
            else if (_count >= 2 * Judged) _count -= Judged;
        }
    }
}
