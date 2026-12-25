namespace MoveIt.Games.Blade
{
    /// <summary>
    /// How a computer duellist fights: Wii's record (Resort's `Cpu/Sp2SwfCpuData.exbin`, 100 ranked duellists: docs/wii-sword.md
    /// "The computer") turned into seconds. Wii's ladder: every duellist attacks about as often; the strong ones are strong
    /// because they guard, strike back out of a block, feint and wind up quickly.
    /// </summary>
    public sealed class CpuStyle
    {
        public string Name = "";
        /// <summary>Wii's rank (99 the weakest, 0 the strongest).</summary>
        public int Rank;
        /// <summary>Attacks in reach while free: Wii's chance of 0.04 × swingFreq a frame (60 Hz), as a rate a second.</summary>
        public float AttackRate;
        /// <summary>Its tell: the sword drawn back and held before it lunges (s). Wii's (30 + 90 × backSwingLength degrees at
        /// 1 + 9 × backSwingSpeed a frame, then backSwingWait frames) plus <see cref="BladeRoster.CameraLag"/>.</summary>
        public float Tell;
        /// <summary>Its cuts' speed in Wii's measure at the moment they land (a weak one's ~12, medium; the strong ones'
        /// heavy).</summary>
        public float SwingSpeed;
        /// <summary>Between attacks it stands behind a guard this share of the time (Wii's defenseShare against postureShare),
        /// choosing again every <see cref="HoldSeconds"/> (Wii's defenseFrame / postureFrame).</summary>
        public float GuardShare, HoldSeconds;
        /// <summary>Guards when it sees a cut coming (Wii's defenseFreq), getting that guard across it this often (Wii's reactive
        /// guard follows the player's sword at its defenseSpeed; ours: its defenseFollowShare as the share that gets across in time),
        /// in this long (ours: a camera between).</summary>
        public float DefendRate, DefendFollow, Reaction;
        /// <summary>Between attacks, a guard it holds lies across the other's sword this share of the time, turning after it (Wii's
        /// defenseFollowShare against defenseRandomShare; else a line of its own), and a stance answers the other's sword's lean
        /// this share (Wii's postureFollowShare; the picture only). Read and measured on 2026-12-17.</summary>
        public float GuardFollow, StanceFollow;
        /// <summary>Recoiling from a blocked cut, it raises its guard again (late in the recoil) this often (Wii's
        /// staggerDefenseFreq).</summary>
        public float StaggerDefense;
        /// <summary>How fast its guard turns after the other's sword, a share of <see cref="BladeRules.GuardTurnRate"/> (ours,
        /// from Wii's defenseSpeed).</summary>
        public float TurnShare = 1f;
        /// <summary>Strikes back after its guard stopped a cut (Wii's counterFreq).</summary>
        public float CounterRate;
        /// <summary>Its attacks: feints, combos of up to <see cref="ComboMax"/> cuts <see cref="ComboWait"/> s apart (Wii's).</summary>
        public float FeintShare, ComboShare, ComboWait;
        public int ComboMax = 1;
        /// <summary>Walks round the other this much of the time (ours: Wii's drift).</summary>
        public float Circling = 0.5f;

        /// <summary>Cutting by the arrow (Wii's makiwariResponse, makiwariSpeed, backSwingWait in frames; how often it cuts the wrong
        /// way: ours).</summary>
        public float SliceResponse, SliceSpeed, SliceWait = 10f, SliceWrong = 0.05f;

        public CpuStyle Clone() => (CpuStyle)MemberwiseClone();
    }

    public static class BladeRoster
    {
        /// <summary>A person sees a tell through the camera this much later than a remote's player would (ours).</summary>
        public const float CameraLag = 0.18f;

        static float Rate(float swingFreq) => 60f * 0.04f * swingFreq;
        static float Tell(float length, float speed, float wait) => ((30f + 90f * length) / (1f + 9f * speed) + wait) / 60f + CameraLag;

        /// <summary>Seven of Wii's ranks, weakest first: its records 99, 82, 64, 47, 33, 22 and 8 (the fields as read; names ours,
        /// and the last one's feints: Wii's rank 0's).</summary>
        public static readonly CpuStyle[] Opponents =
        {
            new CpuStyle { Name = "Ari", SliceResponse = 0f, SliceSpeed = 0f, SliceWait = 20f, SliceWrong = 0.12f, Rank = 99, AttackRate = Rate(0.1f), Tell = Tell(0.5f, 0f, 20f), SwingSpeed = 12f,
                GuardShare = 0.75f, HoldSeconds = 1f, DefendRate = 0.1f, DefendFollow = 0f, Reaction = 0.4f, CounterRate = 0.1f,
                GuardFollow = 0f, StanceFollow = 0f, StaggerDefense = 0f, TurnShare = 0.25f,
                ComboShare = 0f, Circling = 0.4f },
            new CpuStyle { Name = "Bora", SliceResponse = 0.0847f, SliceSpeed = 0.0847f, SliceWait = 15f, SliceWrong = 0.1f, Rank = 82, AttackRate = Rate(0.4f), Tell = Tell(0.5f, 0.2f, 15f), SwingSpeed = 13.5f,
                GuardShare = 0.75f, HoldSeconds = 1f, DefendRate = 0.2f, DefendFollow = 0f, Reaction = 0.3f, CounterRate = 0.1f,
                GuardFollow = 0f, StanceFollow = 0f, StaggerDefense = 0.3f, TurnShare = 0.48f,
                ComboShare = 0f },
            new CpuStyle { Name = "Niko", SliceResponse = 0.1695f, SliceSpeed = 0.1695f, SliceWait = 15f, SliceWrong = 0.08f, Rank = 64, AttackRate = Rate(0.4f), Tell = Tell(0.5f, 0.5f, 15f), SwingSpeed = 15f,
                GuardShare = 0.75f, HoldSeconds = 1f, DefendRate = 0.3f, DefendFollow = 0f, Reaction = 0.2f, CounterRate = 0.2f,
                GuardFollow = 0f, StanceFollow = 0f, StaggerDefense = 0.7f, TurnShare = 0.78f,
                ComboShare = 0.25f, ComboMax = 2, ComboWait = 20f / 60f },
            new CpuStyle { Name = "Lea", SliceResponse = 0.2458f, SliceSpeed = 0.2458f, SliceWait = 15f, SliceWrong = 0.06f, Rank = 47, AttackRate = Rate(0.4f), Tell = Tell(0.5f, 0.5f, 15f), SwingSpeed = 16f,
                GuardShare = 0.5f, HoldSeconds = 0.83f, DefendRate = 0.4f, DefendFollow = 0.25f, Reaction = 0.15f, CounterRate = 0.4f,
                GuardFollow = 0.25f, StanceFollow = 0.25f, StaggerDefense = 0.7f, TurnShare = 1f,
                ComboShare = 0.35f, ComboMax = 2, ComboWait = 18f / 60f },   // (Wii's 47 has no combos: without them she was easier than Niko)
            new CpuStyle { Name = "Tomi", SliceResponse = 0.2966f, SliceSpeed = 0.2966f, SliceWait = 10f, SliceWrong = 0.05f, Rank = 33, AttackRate = Rate(0.4f), Tell = Tell(0.5f, 0.5f, 10f), SwingSpeed = 18f,
                GuardShare = 1f, HoldSeconds = 0.75f, DefendRate = 0.5f, DefendFollow = 0.4f, Reaction = 0.12f, CounterRate = 0.5f,
                GuardFollow = 0.4f, StanceFollow = 0.5f, StaggerDefense = 0.8f, TurnShare = 1f,
                ComboShare = 1f, ComboMax = 2, ComboWait = 15f / 60f },
            new CpuStyle { Name = "Dea", SliceResponse = 0.4037f, SliceSpeed = 0.31f, SliceWait = 10f, SliceWrong = 0.04f, Rank = 22, AttackRate = Rate(0.4f), Tell = Tell(0.5f, 0.75f, 10f), SwingSpeed = 20f,
                GuardShare = 1f, HoldSeconds = 0.67f, DefendRate = 0.5f, DefendFollow = 0.5f, Reaction = 0.1f, CounterRate = 1f,
                GuardFollow = 0.5f, StanceFollow = 0.5f, StaggerDefense = 0.8f, TurnShare = 1f,
                FeintShare = 0.25f, ComboShare = 0.25f, ComboMax = 3, ComboWait = 10f / 60f },
            new CpuStyle { Name = "Maks", SliceResponse = 0.43f, SliceSpeed = 0.33f, SliceWait = 10f, SliceWrong = 0.03f, Rank = 8, AttackRate = Rate(0.4f), Tell = Tell(0.5f, 0.85f, 10f), SwingSpeed = 22f,
                GuardShare = 0.75f, HoldSeconds = 0.67f, DefendRate = 0.7f, DefendFollow = 0.5f, Reaction = 0.1f, CounterRate = 1f,
                GuardFollow = 0.5f, StanceFollow = 0f, StaggerDefense = 1f, TurnShare = 1f,
                FeintShare = 0.2f, ComboShare = 0.75f, ComboMax = 2, ComboWait = 15f / 60f },
        };
    }
}
