using System.Collections.Generic;
using MoveIt.Motion;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// The map's games (2026-12-08, after Wii Sports Resort's Swordplay: docs/wii-sword.md): its first row "Loja" chooses the
    /// duel (the climb, <see cref="SwordProgress.Game"/> 0), Speed Slice (1) or Showdown (2), each a solo mode with its own
    /// files (Showdown: SwordGame.Showdown.cs, SwordGame.ShowdownHud.cs; Speed Slice: its session's). The shared frame calls
    /// into the modes here: Showdown's methods are its own partial file's; Speed Slice's are <c>partial void</c> hooks, so
    /// the game compiles with or without its files.
    /// </summary>
    public sealed partial class SwordGame
    {
        /// <summary>The game chosen on the map (0 the duel, 1 Speed Slice, 2 Showdown).</summary>
        public int Game => _progress.Game;

        // Speed Slice's hooks (implemented in its own partial files)
        /// <summary>The map's start with Speed Slice chosen (both hands up, OK; <paramref name="alone"/>: one of two players
        /// raised their hands with nobody else in view).</summary>
        partial void SliceBegin(bool alone);
        /// <summary>The scene's start (Speed Slice's progress; PerfLab's <c>game=slice</c>).</summary>
        partial void SliceStart();
        /// <summary>The map's players for Speed Slice (0 against the computer, 1 two players side by side).</summary>
        partial void SliceMapMode(ref int mode);
        /// <summary>Speed Slice's extra map rows (its players, its rival), right after the game's row.</summary>
        partial void SliceRows(List<Row> rows);
        /// <summary>← → on a row of Speed Slice's (<paramref name="handled"/>: done, the sound and the save included).</summary>
        partial void SliceMenu(Row row, int step, ref bool handled);
        /// <summary>The opponent the map shows with Speed Slice chosen (its rival).</summary>
        partial void SliceMapFoe(ref OpponentProfile foe);
        /// <summary>The map's rival row with Speed Slice chosen.</summary>
        partial void SliceRowLine(UnityEngine.Rect panel, int i);
        /// <summary><see cref="Phase.Slice"/>'s frame (Update).</summary>
        partial void SliceFrame(float dt);
        /// <summary>A camera sample's cuts while <see cref="Phase.Slice"/> is on (read by <see cref="DuelMoves"/>; their times
        /// are capture times, as in ReadBody).</summary>
        partial void SliceCuts(Body body, List<SwordCut> cuts);
        /// <summary>The camera while <see cref="Phase.Slice"/> is on (UpdateCamera returns after it).</summary>
        partial void SliceCamera(float dt);
        /// <summary>The HUD while <see cref="Phase.Slice"/> is on.</summary>
        partial void SliceHud(float w);
        /// <summary>The map with Speed Slice chosen: its card (instead of the duel's) and its scroll (instead of the climb).</summary>
        partial void SliceMapCard(UnityEngine.Rect card);
        partial void SliceMapScroll(float w);
        /// <summary>Glows each frame while <see cref="Phase.Slice"/> is on.</summary>
        partial void SliceGlows();
    }
}
