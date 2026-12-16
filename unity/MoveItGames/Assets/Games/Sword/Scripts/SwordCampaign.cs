using System;

namespace MoveIt.Games.Sword
{
    /// <summary>How hard the climb is, chosen before it (the other Tundu games' three).</summary>
    public enum SwordDifficulty { Easy, Medium, Hard }

    /// <summary>
    /// A cut of the sword: the hero's three (<see cref="Chop"/>, <see cref="Slash"/>, <see cref="Cleave"/>, read from the
    /// sword hand's way by <see cref="DuelMoves"/>) and the opponents' (they also thrust, sweep at the legs, and the
    /// champions have a power attack each). Every cut has its answer, the same every time, after Switch Sports' Chambara
    /// (a guard only stops a swing that crosses it) and Wii Sports Resort's Swordplay:
    /// <list type="bullet">
    /// <item>a <b>chop</b> comes down from above: a <b>flat</b> shield over the head stops it; a step or a lean aside
    /// escapes it;</item>
    /// <item>a <b>slash</b> comes across from a side: an <b>upright</b> shield in front stops it; ducking under it escapes;</item>
    /// <item>a <b>thrust</b> comes straight at the chest: the upright shield stops it; a lean or a duck escapes;</item>
    /// <item>a <b>sweep</b> goes at the legs, under any shield: jump;</item>
    /// <item>the <b>power attacks</b> go through any shield: dodge each the way its swing shows.</item>
    /// </list>
    /// </summary>
    public enum Cut
    {
        /// <summary>Down from above (one hand).</summary>
        Chop,
        /// <summary>Across from a side (<see cref="DuelAttack.Side"/>).</summary>
        Slash,
        /// <summary>The hero's two-handed chop (both hands down together): it breaks a guard or a cover.</summary>
        Cleave,
        /// <summary>A stab straight ahead (the opponents').</summary>
        Thrust,
        /// <summary>Low across, at the legs: only a jump escapes it.</summary>
        Sweep,
        /// <summary>Power: a huge two-handed slam from above: step aside.</summary>
        Smash,
        /// <summary>Power: a spinning slash at head height: duck.</summary>
        Spin,
        /// <summary>Power: a charging thrust from across the platform: step aside.</summary>
        Lunge,
        /// <summary>Magic: a glowing ball thrown at the hero: swing at it to send it back, or step aside.</summary>
        Bolt,
        /// <summary>Power: the dragon's fire sweeping across at head height: duck.</summary>
        Fire,
    }

    /// <summary>A shield's place: none, <b>high</b> (held flat over the head: stops chops), <b>front</b> (held upright in
    /// front: stops slashes and thrusts). The opponents' stance guard and the hero's shield pose alike.</summary>
    public enum Guard { Open, High, Front }

    /// <summary>
    /// One opponent: who it is and the one thing it teaches, on top of what its place in the climb makes it
    /// (<see cref="SwordLevel"/>: the multipliers here are 1 for "as strong as its place says").
    /// </summary>
    public sealed class OpponentProfile
    {
        public string Id = "", Name = "", Title = "";
        /// <summary>Its stage (0 = the lake .. 3 = the clouds) and its place there (0, 1, 2 = the stage's champion).</summary>
        public int Stage, Index;
        public bool Champion => Index == SwordCampaign.FightsPerStage - 1;
        public bool Final => Stage == SwordCampaign.Stages.Length - 1 && Champion;
        /// <summary>Its tells' length (more = slower, easier to read).</summary>
        public float Tell = 1f;
        /// <summary>How much its tells' length varies from cut to cut (the wizard's odd rhythm).</summary>
        public float TellJitter = 0.12f;
        /// <summary>How often it attacks.</summary>
        public float Aggression = 1f;
        /// <summary>How heavy it is: the hero's cuts push it back this much less (1.4 = an armoured knight).</summary>
        public float Weight = 1f;
        /// <summary>How far its cuts push the hero.</summary>
        public float Power = 1f;
        /// <summary>Which guard it holds while it waits, as weights.</summary>
        public float OpenGuard = 1f, HighGuard = 1f, FrontGuard = 1f;
        /// <summary>How often a cut is followed by another.</summary>
        public float Combo = 1f;
        /// <summary>How often it blocks or sidesteps the hero's cuts, how often it strikes back after that.</summary>
        public float Defense = 1f, Counter = 1f;
        /// <summary>Of its defences, the share that are sidesteps rather than blocks.</summary>
        public float Slip = 0.3f;
        /// <summary>How often it feints, against its rank's (<see cref="SwordLevel.FeintShare"/>).</summary>
        public float Feint = 1f;
        /// <summary>It hides behind its shield after this many cuts in a row (0 = the level's own).</summary>
        public int CoverAfter;
        /// <summary>Its ordinary cuts and how often each (relative).</summary>
        public (Cut cut, float weight)[] Moves = { (Cut.Chop, 3f), (Cut.Slash, 1f) };
        /// <summary>Its power attacks (a champion's): one of them instead of an ordinary cut now and then.</summary>
        public Cut[] Specials = Array.Empty<Cut>();
        /// <summary>A drummer's fixed rhythm: <see cref="Moves"/> in order, again and again, on a steady beat.</summary>
        public bool Rhythm;
        /// <summary>It learns the hero's favourite cut and guards against it (the hero's shadow).</summary>
        public bool Mirror;
        /// <summary>It shows off after landing a cut (open for a moment: a free hit).</summary>
        public float Taunt = 0.25f;
        /// <summary>Drawn this big (1 = the hero's size).</summary>
        public float Scale = 1f;

        /// <summary>Its number in the climb (0 .. <see cref="SwordCampaign.Fights"/> - 1).</summary>
        public int Number => Stage * SwordCampaign.FightsPerStage + Index;
    }

    /// <summary>A place in the climb and the three who duel there.</summary>
    public sealed class SwordStage
    {
        public string Id = "";
        public OpponentProfile[] Opponents = Array.Empty<OpponentProfile>();
    }

    /// <summary>
    /// The climb (2026-11-24 overhaul, the user: "a complete polish of the sword game ... I don't like the current
    /// gameplay, I want it more like the box game"): Superboks!'s course, four places higher and stranger each time, three
    /// duels each, the third the place's champion with a power attack; every duel on a platform over water, pushed off it
    /// = the round lost (Wii Sports Resort's Swordplay). Each opponent teaches one thing:
    /// <list type="number">
    /// <item><b>the lake</b> (Liqeni, a summer morning by the castle): Bardhi (cut, raise the shield over the head against a
    /// chop), Dea (her shield flat over her head: cut across; her slashes: the shield in front, or duck), Gjergji (the
    /// Smash: step aside);</item>
    /// <item><b>the ship</b> (Anija, pirates at sunset): Tamburi (a drummer's fixed beat, with sweeps: jump), Sirena (hides
    /// behind her shield: the two-handed chop breaks it), Mjekërkuqi (the Spin: duck);</item>
    /// <item><b>the castle</b> (Kalaja, at night): Hekurani (heavy, his shield goes where he was hit: mix the cuts), Ylli
    /// (the fencer: sidesteps and strikes back: wait for his cut, dodge it, then hit), the Queen (the Lunge: step
    /// aside);</item>
    /// <item><b>the clouds</b> (Retë, the dragon's peak): the wizard (magic balls to swing back, an odd rhythm), Hija (the
    /// hero's shadow: guards against the hero's favourite cut), the Dragon Knight (the dragon's fire: duck; the Smash).</item>
    /// </list>
    /// How strong each is comes from its place and the difficulty (<see cref="SwordLevel.StrengthOf"/>).
    /// </summary>
    public static class SwordCampaign
    {
        public const int FightsPerStage = 3;

        static (Cut, float)[] M(params (Cut, float)[] moves) => moves;

        public static readonly SwordStage[] Stages =
        {
            new SwordStage
            {
                Id = "lake",
                Opponents = new[]
                {
                    // the cadet: slow chops, his shield mostly down (and upright when it's up: chop over it)
                    new OpponentProfile { Id = "bardhi", Name = "Bardhi", Title = "Kadeti", Tell = 1.3f, Aggression = 0.7f, Weight = 0.85f,
                        OpenGuard = 2f, HighGuard = 0f, FrontGuard = 1f, Combo = 0f, Defense = 0.3f, Counter = 0.2f,
                        Moves = M((Cut.Chop, 4f), (Cut.Slash, 1f)), Taunt = 0.1f },
                    // quick slashes from both sides, her shield flat over her head: cut across
                    new OpponentProfile { Id = "dea", Name = "Dea", Title = "e Shpejta", Tell = 1.0f, Aggression = 1.1f, Weight = 0.9f,
                        OpenGuard = 0.4f, HighGuard = 3f, FrontGuard = 0f, Defense = 0.9f, Counter = 0.8f,
                        Moves = M((Cut.Slash, 4f), (Cut.Chop, 1f), (Cut.Thrust, 1f)) },
                    // the lake's champion, the guards' captain: the Smash
                    new OpponentProfile { Id = "gjergji", Name = "Gjergji", Title = "Kapiteni", Weight = 1.1f, Power = 1.1f,
                        Moves = M((Cut.Chop, 2f), (Cut.Slash, 2f), (Cut.Thrust, 1f)), Specials = new[] { Cut.Smash },
                        Taunt = 0.5f, Scale = 1.08f },
                },
            },
            new SwordStage
            {
                Id = "ship",
                Opponents = new[]
                {
                    // the ship's drummer: chop, slash, sweep, on a beat, always the same (jump the sweep)
                    new OpponentProfile { Id = "tamburi", Name = "Tamburi", Title = "i Anijes", Rhythm = true, Taunt = 0f, Combo = 0f,
                        Defense = 0.4f, Counter = 0.3f, TellJitter = 0f, OpenGuard = 0.6f, HighGuard = 1f, FrontGuard = 1f,
                        Moves = M((Cut.Chop, 1f), (Cut.Slash, 1f), (Cut.Sweep, 1f), (Cut.Chop, 1f), (Cut.Thrust, 1f), (Cut.Sweep, 1f)) },
                    // she hides behind her shield: the two-handed chop breaks it; her thrusts
                    new OpponentProfile { Id = "sirena", Name = "Sirena", Title = "e Detit", CoverAfter = 2, OpenGuard = 0.6f, HighGuard = 0.5f,
                        FrontGuard = 2.5f, Defense = 1.1f, Moves = M((Cut.Thrust, 3f), (Cut.Slash, 1f), (Cut.Chop, 1f)) },
                    // the pirates' captain: the Spin, and sweeps
                    new OpponentProfile { Id = "mjekerkuqi", Name = "Mjekërkuqi", Title = "Kapiten Pirat", Weight = 1.15f, Power = 1.1f, Tell = 1.05f,
                        Defense = 0.7f, Moves = M((Cut.Slash, 2f), (Cut.Chop, 1f), (Cut.Sweep, 1f), (Cut.Thrust, 1f)), Specials = new[] { Cut.Spin },
                        Taunt = 0.4f, Scale = 1.12f },
                },
            },
            new SwordStage
            {
                Id = "castle",
                Opponents = new[]
                {
                    // an armoured knight: heavy, slow, his shield goes where he was hit (mix the cuts)
                    new OpponentProfile { Id = "hekurani", Name = "Hekurani", Title = "Kalorësi i Hekurt", Weight = 1.4f, Tell = 1.12f, Aggression = 0.85f,
                        OpenGuard = 0.3f, HighGuard = 1.5f, FrontGuard = 1.5f, Defense = 0.6f, Moves = M((Cut.Chop, 2f), (Cut.Slash, 2f), (Cut.Sweep, 0.5f)) },
                    // the fencer: sidesteps and strikes back (wait for his cut, dodge it, then hit)
                    new OpponentProfile { Id = "ylli", Name = "Ylli", Title = "Mjeshtri i Shpatës", Defense = 1.7f, Counter = 1.5f, Slip = 0.75f,
                        OpenGuard = 1.4f, Moves = M((Cut.Thrust, 2f), (Cut.Slash, 2f), (Cut.Chop, 1f)) },
                    // the castle's champion, the warrior queen: the Lunge
                    new OpponentProfile { Id = "mbreteresha", Name = "Mbretëresha", Title = "Luftëtare", Weight = 1.2f, Power = 1.15f, Defense = 1.1f,
                        Moves = M((Cut.Thrust, 2f), (Cut.Slash, 2f), (Cut.Chop, 1f), (Cut.Sweep, 0.5f)), Specials = new[] { Cut.Lunge },
                        Taunt = 0.4f, Scale = 1.12f },
                },
            },
            new SwordStage
            {
                Id = "clouds",
                Opponents = new[]
                {
                    // the wizard of the clouds: magic balls (swing them back) and an odd rhythm (watch the staff, not the clock)
                    new OpponentProfile { Id = "magjistari", Name = "Magjistari", Title = "i Reve", TellJitter = 0.38f, Aggression = 1.1f,
                        Moves = M((Cut.Bolt, 3f), (Cut.Slash, 1f), (Cut.Chop, 1f), (Cut.Sweep, 1f)) },
                    // the hero's shadow: guards against the hero's favourite cut (mix them up)
                    new OpponentProfile { Id = "hija", Name = "Hija", Title = "e Kalorësit", Mirror = true, Defense = 1.3f, Counter = 1.4f,
                        Moves = M((Cut.Chop, 2f), (Cut.Slash, 2f), (Cut.Thrust, 2f), (Cut.Sweep, 1f)) },
                    // the last: the Dragon Knight, the dragon's fire and the Smash
                    new OpponentProfile { Id = "dragoi", Name = "Kalorësi i Dragoit", Title = "", Weight = 1.35f, Power = 1.2f, Defense = 1.1f,
                        Moves = M((Cut.Chop, 2f), (Cut.Slash, 2f), (Cut.Thrust, 1f), (Cut.Sweep, 1f)),
                        Specials = new[] { Cut.Fire, Cut.Smash }, Taunt = 0.5f, Scale = 1.22f },
                },
            },
        };

        public static int Fights => Stages.Length * FightsPerStage;

        static SwordCampaign()
        {
            for (int s = 0; s < Stages.Length; s++)
                for (int i = 0; i < Stages[s].Opponents.Length; i++)
                {
                    Stages[s].Opponents[i].Stage = s;
                    Stages[s].Opponents[i].Index = i;
                }
        }

        /// <summary>The opponent of duel <paramref name="number"/> (0 = the lake's first).</summary>
        public static OpponentProfile Opponent(int number)
        {
            number = Math.Max(0, Math.Min(Fights - 1, number));
            return Stages[number / FightsPerStage].Opponents[number % FightsPerStage];
        }

        /// <summary>The opponent with id <paramref name="id"/> (null when there's none).</summary>
        public static OpponentProfile Find(string id)
        {
            foreach (var s in Stages)
                foreach (var o in s.Opponents)
                    if (o.Id == id) return o;
            return null;
        }

        /// <summary>A champion's power attack: a long glowing tell, called out by name, through any shield.</summary>
        public static bool IsPower(Cut c) => c is Cut.Smash or Cut.Spin or Cut.Lunge or Cut.Fire;

        /// <summary>Cuts that come from a side (<see cref="DuelAttack.Side"/> matters for drawing them).</summary>
        public static bool FromSide(Cut c) => c is Cut.Slash or Cut.Sweep or Cut.Spin or Cut.Fire;

        /// <summary>
        /// Whether a shield held at <paramref name="shield"/> stops <paramref name="cut"/> coming at its bearer: a flat
        /// shield over the head stops chops, an upright one in front stops slashes and thrusts (a guard stops a swing that
        /// crosses it: Chambara's rule); without <paramref name="exact"/> (the gentlest difficulty) any raised shield stops
        /// every ordinary cut. Sweeps go under shields, power attacks and magic through them.
        /// </summary>
        public static bool ShieldStops(Guard shield, Cut cut, bool exact)
        {
            if (shield == Guard.Open || IsPower(cut) || cut is Cut.Sweep or Cut.Bolt) return false;
            if (cut == Cut.Cleave) return false;   // the two-handed chop breaks a guard (Duel decides what that does)
            if (!exact) return true;
            return shield == Guard.High ? cut == Cut.Chop : cut is Cut.Slash or Cut.Thrust;
        }
    }
}
