using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// How Showdown's enemies look (2026-12-08): the chibis with the sword fighters' pieces, in each place's clothes like its
    /// crowd (art/sword/crowd.py): the lake's cadets of the castle guard with wooden swords and round shields, the cove's
    /// pirates in stripes and bandanas with cutlasses, the castle's guards in steel, the Dragon Knight's shadow knights in
    /// violet-black with horns. Each kind reads at a glance, as Wii's colour per kind does: soldiers small in the place's
    /// colour (two of them), brutes big and round with a great sword, the long-legged ones tall and shieldless with a
    /// thrusting rapier, the guards behind a big shield. The boss is the place's champion (<see cref="SwordLooks.Opponent"/>).
    /// </summary>
    public static class ShowdownLooks
    {
        public readonly struct Enemy
        {
            public readonly string Key;
            public readonly ChibiLook Look;
            public readonly SwordLooks.Kit Sword, Shield;
            public readonly float Scale;
            public Enemy(string key, ChibiLook look, SwordLooks.Kit sword, SwordLooks.Kit shield, float scale)
            {
                Key = key; Look = look; Sword = sword; Shield = shield; Scale = scale;
            }
        }

        static SwordLooks.Kit K(string mesh, params (int, string, float)[] colours)
        {
            // the round shield's dome is mostly its "back" region (seen from the front too): coloured as its face (on the box
            // the clouds' violet bucklers came out the default wood brown, 2026-12-12)
            if (mesh == "Shield_Round")
                foreach (var (region, hex, gloss) in colours)
                    if (region == SwordLooks.Face) return new SwordLooks.Kit(mesh, SwordLooks.Table(Append(colours, (SwordLooks.Back, hex, gloss))));
            return new SwordLooks.Kit(mesh, SwordLooks.Table(colours));
        }

        static (int, string, float)[] Append((int, string, float)[] a, (int, string, float) b)
        {
            var r = new (int, string, float)[a.Length + 1];
            a.CopyTo(r, 0);
            r[a.Length] = b;
            return r;
        }
        static readonly SwordLooks.Kit None = new SwordLooks.Kit(null, null);

        /// <summary>How many looks a kind has (the soldiers two, the rest one).</summary>
        public static int Variants(EnemyKind kind) => kind == EnemyKind.Soldier ? 2 : 1;

        /// <summary>Kind <paramref name="kind"/>'s look <paramref name="variant"/> at place <paramref name="place"/>.</summary>
        public static Enemy For(int place, EnemyKind kind, int variant)
        {
            variant %= Variants(kind);
            string key = $"sd{place}_{kind}_{variant}";
            const int Blade = SwordLooks.Blade, Guard = SwordLooks.Guard, Grip = SwordLooks.Grip, Pommel = SwordLooks.Pommel, Face = SwordLooks.Face,
                      Rim = SwordLooks.Rim, Emblem = SwordLooks.Emblem, Boss = SwordLooks.Boss, Edge = SwordLooks.Edge, Fuller = SwordLooks.Fuller;
            switch (place)
            {
                case 0:   // the lake: the castle guard's cadets, wooden swords, round wooden shields
                {
                    var wood = K("Sword_Wood", (Blade, "#C9925A", 0.2f), (Edge, "#D2A06A", 0.2f), (Fuller, "#B98450", 0.2f), (Guard, "#9A6234", 0.2f),
                                 (Grip, "#5A3420", 0.1f), (Pommel, "#9A6234", 0.2f));
                    switch (kind)
                    {
                        case EnemyKind.Soldier:
                            return new Enemy(key, Look(key, variant == 0 ? "Short" : null, variant == 0 ? "Headband" : "KnightHelm", null, "Armor", "Pants",
                                    "#5A3420", variant == 0 ? "#31A6C4" : "#2E6FE8", "#B98450", "#8A5A36", "#4E3424", "#B9BDCC"),
                                wood, K("Shield_Round", (Face, "#B9844F", 0.2f), (Rim, "#8C98AE", 0.6f), (Boss, "#C9D3E2", 0.7f), (Emblem, "#2E6FE8", 0.3f)), 0.86f);
                        case EnemyKind.Brute:
                            return new Enemy(key, Look(key, null, "Bucket", "Beard", "Armor", "Pants", "#7A4526", "#2E6FE8", "#C9D3E2", "#8C98AE", "#3A2E28", "#8C98AE"),
                                K("Sword_Great", (Guard, "#8A5A36", 0.3f), (Pommel, "#8A5A36", 0.3f)),
                                K("Shield_Round", (Face, "#9A6234", 0.2f), (Rim, "#5A6072", 0.6f), (Boss, "#C9D3E2", 0.7f), (Emblem, "#FFC93C", 0.4f)), 1.08f);
                        case EnemyKind.Tall:
                            return new Enemy(key, Look(key, "Spiky", "Headband", null, "Jacket", "Pants", "#2A1A14", "#3E9A4E", "#FFC93C", "#2A6A38", "#5A3420", "#E8403A"),
                                K("Sword_Rapier", (Guard, "#B98450", 0.5f), (Grip, "#5A3420", 0.2f)), None, 1.0f);
                        default:
                            return new Enemy(key, Look(key, null, "KnightHelm", null, "Armor", "Pants", "#2E6FE8", "#2E6FE8", "#C9D3E2", "#FFC93C", "#24305E", "#C9D3E2"),
                                K("Sword_Hero"), K("Shield_Crown", (Face, "#2E6FE8", 0.3f), (Rim, "#FFC93C", 0.8f), (Emblem, "#FFFFFF", 0.5f)), 0.94f);
                    }
                }
                case 1:   // the cove: pirates
                {
                    var cutlass = K("Sword_Cutlass", (Guard, "#C9A24A", 0.6f), (Grip, "#1E1A2C", 0.2f));
                    switch (kind)
                    {
                        case EnemyKind.Soldier:
                            return new Enemy(key, Look(key, variant == 0 ? "Short" : "Shaggy", "Bandana", null, variant == 0 ? "Checkered" : "Tee", "Pants",
                                    "#3A2418", variant == 0 ? "#E8403A" : "#F2F2F2", "#24305E", "#E8403A", "#24305E", variant == 0 ? "#E8403A" : "#31A6C4", variant == 1 ? "EyePatch" : null),
                                cutlass, K("Shield_Round", (Face, "#8C98AE", 0.5f), (Rim, "#5A6072", 0.6f), (Boss, "#C9D3E2", 0.7f), (Emblem, "#E8403A", 0.3f)), 0.86f);
                        case EnemyKind.Brute:
                            return new Enemy(key, Look(key, "Shaggy", "Bandana", "Beard", "Jacket", "Pants", "#B23A3A", "#7A4526", "#FFC93C", "#24305E", "#2A2238", "#2E2450"),
                                K("Sword_Great", (Guard, "#C9A24A", 0.5f)),
                                K("Shield_Round", (Face, "#7A4526", 0.2f), (Rim, "#C9A24A", 0.7f), (Boss, "#C9A24A", 0.7f), (Emblem, "#F2F2F2", 0.3f)), 1.1f);
                        case EnemyKind.Tall:
                            return new Enemy(key, Look(key, "Pony", "Bandana", null, "Tee", "Pants", "#1E1A2C", "#31A6C4", "#F2F2F2", "#24305E", "#24305E", "#FFC93C"),
                                K("Sword_Rapier", (Guard, "#C9A24A", 0.6f)), None, 1.0f);
                        default:
                            return new Enemy(key, Look(key, "Short", "PirateHat", null, "Jacket", "Pants", "#2A1A14", "#2E2450", "#FFC93C", "#1E1A2C", "#1E1A2C", "#1E1A2C"),
                                cutlass, K("Shield_Skull", (Face, "#2A2238", 0.3f), (Rim, "#C9A24A", 0.7f), (Emblem, "#F2F2F2", 0.4f)), 0.95f);
                    }
                }
                case 2:   // the castle at night: the guard
                {
                    var steel = K("Sword_Hero", (Guard, "#8C98AE", 0.7f), (Pommel, "#8C98AE", 0.7f));
                    switch (kind)
                    {
                        case EnemyKind.Soldier:
                            return new Enemy(key, Look(key, variant == 0 ? "Spiky" : null, variant == 0 ? null : "KnightHelm", null, "Armor", "Pants",
                                    "#3A2418", variant == 0 ? "#7B4FB5" : "#B23A3A", "#C9D3E2", "#FFC93C", "#2E2450", "#C9D3E2"),
                                steel, K("Shield_Round", (Face, variant == 0 ? "#7B4FB5" : "#B23A3A", 0.3f), (Rim, "#C9D3E2", 0.7f), (Boss, "#FFC93C", 0.7f)), 0.88f);
                        case EnemyKind.Brute:
                            return new Enemy(key, Look(key, null, "KnightHelm", null, "Armor", "SpacePants", "#56607A", "#56607A", "#C9D3E2", "#2A2238", "#2A2238", "#8C98AE"),
                                K("Sword_Great", (Guard, "#2A2238", 0.5f), (Pommel, "#2A2238", 0.5f)),
                                K("Shield_Crown", (Face, "#56607A", 0.4f), (Rim, "#C9D3E2", 0.8f), (Emblem, "#B23A3A", 0.5f)), 1.1f);
                        case EnemyKind.Tall:
                            return new Enemy(key, Look(key, "Long", "Headband", null, "Jacket", "Pants", "#2A1A14", "#7B4FB5", "#FFC93C", "#3A2E5C", "#3A2E5C", "#FFC93C"),
                                K("Sword_Rapier", (Guard, "#FFC93C", 0.8f), (Grip, "#7B4FB5", 0.2f)), None, 1.0f);
                        default:
                            return new Enemy(key, Look(key, null, "KnightHelm", null, "Armor", "Pants", "#8C98AE", "#B23A3A", "#C9D3E2", "#FFC93C", "#2A2238", "#C9D3E2"),
                                steel, K("Shield_Crown", (Face, "#B23A3A", 0.3f), (Rim, "#FFC93C", 0.8f), (Emblem, "#FFFFFF", 0.5f)), 0.95f);
                    }
                }
                default:  // the clouds: the Dragon Knight's shadow knights
                {
                    var dark = K("Sword_Dragon", (Blade, "#B8A8E8", 0.8f), (Fuller, "#7B4FB5", 0.6f), (Guard, "#2A2238", 0.5f), (Pommel, "#2A2238", 0.5f));
                    switch (kind)
                    {
                        case EnemyKind.Soldier:
                            return new Enemy(key, Look(key, "Spiky", null, "DevilHorns", "Armor", "Pants", "#2A2238", variant == 0 ? "#3A2E5C" : "#5A1E2E", "#8C98AE", "#7DF2FF",
                                    "#1E1A2C", "#2A2238"),
                                dark, K("Shield_Round", (Face, variant == 0 ? "#3A2E5C" : "#5A1E2E", 0.3f), (Rim, "#8C98AE", 0.7f), (Boss, "#7DF2FF", 0.6f)), 0.88f);
                        case EnemyKind.Brute:
                            return new Enemy(key, Look(key, null, "KnightHelm", "DevilHorns", "Armor", "SpacePants", "#2A2238", "#1E1A2C", "#B23A3A", "#FF5A2E", "#2A2238", "#2A2238"),
                                K("Sword_Great", (Blade, "#B8A8E8", 0.8f), (Guard, "#B23A3A", 0.5f)),
                                K("Shield_Dragon", (Face, "#2A2238", 0.4f), (Rim, "#B23A3A", 0.7f), (Emblem, "#FF5A2E", 0.5f)), 1.12f);
                        case EnemyKind.Tall:
                            return new Enemy(key, Look(key, "Shaggy", null, "DevilHorns", "Robe", "Pants", "#1E1A2C", "#3A2E5C", "#7DF2FF", "#1E1A2C", "#1E1A2C", "#2A2238", "Mask"),
                                K("Sword_Rapier", (Blade, "#B8A8E8", 0.8f), (Guard, "#7DF2FF", 0.5f)), None, 1.02f);
                        default:
                            return new Enemy(key, Look(key, null, "KnightHelm", "DevilHorns", "Armor", "Pants", "#2A2238", "#3A2E5C", "#8C98AE", "#7DF2FF", "#1E1A2C", "#2A2238"),
                                dark, K("Shield_Dragon", (Face, "#3A2E5C", 0.4f), (Rim, "#8C98AE", 0.8f), (Emblem, "#7DF2FF", 0.5f)), 0.96f);
                    }
                }
            }
        }

        /// <summary>A chibi in a place's clothes: hair, hat, ears, top, bottom, then the hair's, the top's, its accent's, its
        /// trim's, the trousers' and the hat's colours, an accessory.</summary>
        static ChibiLook Look(string name, string hair, string hat, string ears, string top, string bottom, string hairColour, string topColour,
                              string accent, string trim, string trousers, string hatColour, string accessory = null)
        {
            var look = new ChibiLook { Name = name, Hair = hair, Hat = hat, Ears = ears, Top = top, Bottom = bottom, Shoes = "HighTops", Accessory = accessory }
                .Paint("hair", hairColour).Paint("top", topColour).Paint("top_accent", accent).Paint("top_trim", trim)
                .Paint("bottom", trousers).Paint("bottom_accent", trousers).Paint("shoes", "#3A2418").Paint("shoes_accent", trim)
                .Paint("soles", "#2A2D3E");
            if (hat != null) look.Paint("hat", hatColour).Paint("hat_accent", trim);
            if (ears == "Beard") look.Paint("ears", hairColour);
            else if (ears != null) look.Paint("ears", "#F2F2F2").Paint("ears_inner", "#B23A3A");
            if (accessory != null) look.Paint("acc", "#1E1A2C").Paint("acc_accent", "#1E1A2C");
            return look;
        }
    }
}
