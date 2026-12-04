using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// How everyone and everything in Shpata! looks (the overhaul of 2026-11-24): the hero's outfits (opened by stars), the
    /// swords (the hero's own and each place champion's, won by beating them), the climb's twelve opponents with their swords
    /// and shields (chibis: art/chibi with the sword fighters' pieces; art/sword/swords.py's kit), and each place's light
    /// (Tundu/Place's globals, the sun, the air, the water). The kit's regions are swords.py's REGIONS (keep in step).
    /// </summary>
    public static class SwordLooks
    {
        // ------------------------------------------------------------------ the sword kit's colour regions

        public const int Blade = 0, Edge = 1, Fuller = 2, Guard = 3, Grip = 4, Pommel = 5, Gem = 6, Face = 7, Rim = 8, Emblem = 9,
                         Boss = 10, Back = 11, Strap = 12, Glow = 13, Dark = 14, Light = 15;

        static Color C(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        /// <summary>A kit's colour table (linear, gloss in alpha) from region colours (sRGB hex) and a gloss; the regions not
        /// given take swords.py's preview colours.</summary>
        public static Vector4[] Table(params (int region, string hex, float gloss)[] colours)
        {
            var t = new Vector4[24];
            void Set(int r, string hex, float gloss)
            {
                var l = C(hex).linear;
                t[r] = new Vector4(l.r, l.g, l.b, gloss);
            }
            Set(Blade, "#D6DEEA", 0.85f); Set(Edge, "#F4F7FF", 0.95f); Set(Fuller, "#9FAAC0", 0.6f); Set(Guard, "#FFC93C", 0.7f);
            Set(Grip, "#7A4526", 0.15f); Set(Pommel, "#FFC93C", 0.7f); Set(Gem, "#E8403A", 0.9f); Set(Face, "#2E6FE8", 0.3f);
            Set(Rim, "#C9D3E2", 0.75f); Set(Emblem, "#FFC93C", 0.6f); Set(Boss, "#FFC93C", 0.8f); Set(Back, "#9A6234", 0.15f);
            Set(Strap, "#5A3420", 0.1f); Set(Glow, "#7DF2FF", 0.2f); Set(Dark, "#2A2238", 0.3f); Set(Light, "#FFF6C8", 0.3f);
            for (int i = 16; i < 24; i++) t[i] = new Vector4(0.5f, 0.5f, 0.5f, 0.1f);
            foreach (var (region, hex, gloss) in colours) Set(region, hex, gloss);
            return t;
        }

        /// <summary>A sword or a shield: the kit's mesh and its colours.</summary>
        public readonly struct Kit
        {
            public readonly string Mesh;
            public readonly Vector4[] Colours;
            public Kit(string mesh, Vector4[] colours) { Mesh = mesh; Colours = colours; }
            public bool None => string.IsNullOrEmpty(Mesh);
        }

        static Kit K(string mesh, params (int, string, float)[] colours) => new Kit(mesh, Table(colours));

        // ------------------------------------------------------------------ the hero

        /// <summary>The hero's outfits: the tunic, the armour (breastplate and pauldrons), its trim, the cape. The first is the
        /// hero's own.</summary>
        public static readonly (string name, string tunic, string armour, string trim, string cape, string trousers)[] Outfits =
        {
            ("Kalorës", "#2E6FE8", "#C9D3E2", "#FFC93C", "#E8403A", "#24305E"),
            ("Pylli", "#3E9A4E", "#B98450", "#FFC93C", "#2A6A38", "#5A3420"),
            ("Zjarri", "#E8403A", "#FFC93C", "#FFF2A8", "#FF8A3D", "#5A1E2E"),
            ("Deti", "#31C6F4", "#E8F2FF", "#2E6FE8", "#1E6AB8", "#24305E"),
            ("Nata", "#2E2450", "#8C98AE", "#7DF2FF", "#5A3E8C", "#1E1A2C"),
            ("Mbreti", "#7B4FB5", "#FFC93C", "#FFFFFF", "#E8403A", "#3A2E5C"),
            ("Akulli", "#E8F2FF", "#9FD8FF", "#31C6F4", "#31C6F4", "#56607A"),
            ("Dragoi", "#1E1A2C", "#FFC93C", "#FF5A2E", "#B23A3A", "#2A2238"),
        };

        public static ChibiLook Hero(int outfit)
        {
            var o = Outfits[Mathf.Clamp(outfit, 0, Outfits.Length - 1)];
            return new ChibiLook { Name = "Hero", Hair = "Spiky", Top = "Armor", Bottom = "Pants", Shoes = "HighTops" }
                .Paint("hair", "#5A3420").Paint("top", o.tunic).Paint("top_accent", o.armour).Paint("top_trim", o.trim)
                .Paint("bottom", o.trousers).Paint("bottom_accent", o.trousers).Paint("shoes", "#5A3420").Paint("shoes_accent", o.trim)
                .Paint("soles", "#2A2D3E");
        }

        /// <summary>Player 2's knight (versus and together): the same knight in sky blue and silver, a sky cape.</summary>
        public static ChibiLook Player2() =>
            new ChibiLook { Name = "Player2", Hair = "Fluffy", Top = "Armor", Bottom = "Pants", Shoes = "HighTops" }
                .Paint("hair", "#2A1A14").Paint("top", "#31C6F4").Paint("top_accent", "#E8F2FF").Paint("top_trim", "#2E6FE8")
                .Paint("bottom", "#24305E").Paint("bottom_accent", "#24305E").Paint("shoes", "#3A2418").Paint("shoes_accent", "#E8F2FF")
                .Paint("soles", "#2A2D3E");

        public static Color Cape(int outfit) => C(Outfits[Mathf.Clamp(outfit, 0, Outfits.Length - 1)].cape);
        public static Color Player2Cape => C("#2E6FE8");

        /// <summary>The see-through hero's glow: the tunic's colour, lighter.</summary>
        public static Color GhostGlow(int outfit) => Color.Lerp(C(Outfits[Mathf.Clamp(outfit, 0, Outfits.Length - 1)].tunic), Color.white, 0.55f);

        /// <summary>The hero's swords: its own, then each place champion's (won by beating them).</summary>
        public static Kit HeroSword(int sword) => sword switch
        {
            1 => K("Sword_Great", (Guard, "#2E6FE8", 0.6f), (Pommel, "#2E6FE8", 0.6f), (Gem, "#FFC93C", 0.9f)),
            2 => K("Sword_Cutlass", (Guard, "#FFC93C", 0.8f), (Grip, "#1E1A2C", 0.2f), (Gem, "#31C6F4", 0.9f)),
            3 => K("Sword_Rapier", (Guard, "#FFC93C", 0.8f), (Grip, "#7B4FB5", 0.2f), (Pommel, "#FFC93C", 0.8f), (Gem, "#FF5AD2", 0.9f)),
            4 => K("Sword_Dragon", (Blade, "#E8F2FF", 0.9f), (Fuller, "#FFC93C", 0.8f), (Guard, "#FFC93C", 0.8f), (Glow, "#FFE15A", 0.2f),
                   (Dark, "#7A4526", 0.3f), (Grip, "#5A1E2E", 0.2f), (Gem, "#31C6F4", 0.9f)),
            _ => K("Sword_Hero"),
        };

        /// <summary>The hero's shield: round, the outfit's colours, a star.</summary>
        public static Kit HeroShield(int outfit, bool player2 = false)
        {
            if (player2) return K("Shield_Sun", (Face, "#31C6F4", 0.3f), (Rim, "#E8F2FF", 0.8f), (Emblem, "#FFFFFF", 0.5f), (Boss, "#2E6FE8", 0.7f));
            var o = Outfits[Mathf.Clamp(outfit, 0, Outfits.Length - 1)];
            return K("Shield_Sun", (Face, o.tunic, 0.3f), (Rim, o.armour, 0.8f), (Emblem, o.trim, 0.6f), (Boss, o.trim, 0.8f));
        }

        // ------------------------------------------------------------------ the opponents

        /// <summary>One opponent's look: the chibi, its sword and shield (none for the wizard), a cape (champions), its colour
        /// in the HUD.</summary>
        public readonly struct Foe
        {
            public readonly ChibiLook Look;
            public readonly Kit Sword, Shield;
            public readonly Color? Cape;
            public readonly Color Colour;
            public Foe(ChibiLook look, Kit sword, Kit shield, Color? cape, Color colour)
            {
                Look = look; Sword = sword; Shield = shield; Cape = cape; Colour = colour;
            }
        }

        public static Foe Opponent(string id)
        {
            switch (id)
            {
                case "bardhi":   // the cadet: a training sword, a wooden round shield, a simple helmet
                    return new Foe(new ChibiLook { Name = id, Hair = null, Hat = "KnightHelm", Top = "Armor", Bottom = "Pants", Shoes = "HighTops" }
                            .Paint("hair", "#2E6FE8").Paint("hat", "#B9BDCC").Paint("hat_accent", "#8C98AE").Paint("top", "#2E6FE8")
                            .Paint("top_accent", "#B98450").Paint("top_trim", "#8A5A36").Paint("bottom", "#5A3420").Paint("bottom_accent", "#5A3420")
                            .Paint("shoes", "#5A3420").Paint("shoes_accent", "#B98450"),
                        K("Sword_Wood", (Blade, "#C9925A", 0.2f), (Guard, "#9A6234", 0.2f), (Grip, "#5A3420", 0.1f), (Pommel, "#9A6234", 0.2f),
                          (Edge, "#D2A06A", 0.2f), (Fuller, "#B98450", 0.2f)),
                        K("Shield_Round", (Face, "#B9844F", 0.2f), (Rim, "#8C98AE", 0.6f), (Boss, "#C9D3E2", 0.7f), (Emblem, "#2E6FE8", 0.3f)),
                        null, C("#2E6FE8"));
                case "dea":      // quick: a red ponytail under a headband, a green leather tunic, a rapier and a little buckler
                    return new Foe(new ChibiLook { Name = id, Hair = "Pony", Hat = "Headband", Top = "Armor", Bottom = "Skirt", Shoes = "HighTops" }
                            .Paint("hair", "#C0392B").Paint("hair_accent", "#FFC93C").Paint("hat", "#3E9A4E").Paint("hat_accent", "#FFC93C")
                            .Paint("top", "#3E9A4E").Paint("top_accent", "#B98450").Paint("top_trim", "#FFC93C").Paint("bottom", "#2A6A38")
                            .Paint("bottom_accent", "#FFC93C").Paint("shoes", "#5A3420").Paint("shoes_accent", "#FFC93C"),
                        K("Sword_Rapier", (Guard, "#C9D3E2", 0.8f), (Grip, "#3E9A4E", 0.2f), (Pommel, "#C9D3E2", 0.8f), (Gem, "#3E9A4E", 0.9f)),
                        K("Shield_Round", (Face, "#3E9A4E", 0.3f), (Rim, "#FFC93C", 0.8f), (Boss, "#FFC93C", 0.8f), (Emblem, "#FFFFFF", 0.4f)),
                        null, C("#3E9A4E"));
                case "gjergji":  // the guards' captain: a plumed helmet, blue and gold armour, a cape, the great sword, the crown shield
                    return new Foe(new ChibiLook { Name = id, Hair = null, Hat = "KnightHelm", Top = "Armor", Bottom = "Pants", Shoes = "SpaceBoots" }
                            .Paint("hair", "#E8403A").Paint("hat", "#C9D3E2").Paint("hat_accent", "#FFC93C").Paint("top", "#2E6FE8")
                            .Paint("top_accent", "#C9D3E2").Paint("top_trim", "#FFC93C").Paint("bottom", "#24305E").Paint("bottom_accent", "#FFC93C")
                            .Paint("shoes", "#C9D3E2").Paint("shoes_accent", "#FFC93C").Paint("soles", "#2E3446"),
                        K("Sword_Great", (Guard, "#FFC93C", 0.8f), (Pommel, "#FFC93C", 0.8f), (Gem, "#2E6FE8", 0.9f)),
                        K("Shield_Crown", (Face, "#2E6FE8", 0.3f), (Rim, "#FFC93C", 0.8f), (Emblem, "#FFC93C", 0.7f), (Boss, "#F4F2F8", 0.7f)),
                        C("#E8403A"), C("#FFC93C"));
                case "tamburi":  // the ship's drummer: a red bandana, a striped sailor's shirt, a cutlass, a pot-lid of a shield
                    return new Foe(new ChibiLook { Name = id, Hair = "Short", Hat = "Bandana", Top = "Checkered", Bottom = "Pants", Shoes = "HighTops" }
                            .Paint("hair", "#2A1A14").Paint("hat", "#E8403A").Paint("hat_accent", "#F4F2F8").Paint("top", "#F4F2F8")
                            .Paint("top_accent", "#2E6FE8").Paint("top_trim", "#2E6FE8").Paint("bottom", "#B98450").Paint("bottom_accent", "#8A5A36")
                            .Paint("shoes", "#3A2418").Paint("shoes_accent", "#FFC93C"),
                        K("Sword_Cutlass", (Guard, "#B9BDCC", 0.7f), (Grip, "#5A3420", 0.2f)),
                        K("Shield_Round", (Face, "#8C98AE", 0.7f), (Rim, "#56607A", 0.7f), (Boss, "#3A3E5C", 0.7f), (Emblem, "#8C98AE", 0.6f)),
                        null, C("#E8403A"));
                case "sirena":   // the sea's: long teal hair, a shell crown, a scaled top and a fin skirt, a thin sword, a shell shield
                    return new Foe(new ChibiLook { Name = id, Hair = "Long", Hat = "Tiara", Top = "FairyTop", Bottom = "PetalSkirt", Shoes = "FairyBoots" }
                            .Paint("hair", "#1FB5A8").Paint("hair_accent", "#7DF2FF").Paint("hat", "#FFB0C8").Paint("hat_accent", "#FFFFFF")
                            .Paint("top", "#31C6F4").Paint("top_accent", "#7DF2FF").Paint("top_trim", "#FFB0C8").Paint("bottom", "#1FB5A8")
                            .Paint("bottom_accent", "#7DF2FF").Paint("shoes", "#1FB5A8").Paint("shoes_accent", "#FFB0C8"),
                        K("Sword_Rapier", (Blade, "#E8F8FF", 0.9f), (Guard, "#FFB0C8", 0.8f), (Grip, "#1FB5A8", 0.2f), (Pommel, "#FFB0C8", 0.8f),
                          (Gem, "#7DF2FF", 0.9f)),
                        K("Shield_Sun", (Face, "#FFB0C8", 0.4f), (Rim, "#FFFFFF", 0.8f), (Emblem, "#1FB5A8", 0.5f), (Boss, "#7DF2FF", 0.8f)),
                        null, C("#1FB5A8"));
                case "mjekerkuqi":  // Redbeard: the pirate captain's hat, an eye patch, a red beard, a red coat, a cutlass, the skull shield
                    return new Foe(new ChibiLook { Name = id, Hair = "Shaggy", Hat = "PirateHat", Ears = "Beard", Top = "Jacket", Bottom = "Pants",
                                                  Shoes = "HighTops", Accessory = "EyePatch" }
                            .Paint("hair", "#C0392B").Paint("ears", "#C0392B").Paint("ears_inner", "#A0301F").Paint("hat", "#1E1A2C")
                            .Paint("hat_accent", "#FFC93C").Paint("top", "#B23A3A").Paint("top_accent", "#FFC93C").Paint("top_trim", "#F4F2F8")
                            .Paint("bottom", "#1E1A2C").Paint("bottom_accent", "#1E1A2C").Paint("shoes", "#3A2418").Paint("shoes_accent", "#FFC93C")
                            .Paint("acc", "#1E1A2C").Paint("acc_accent", "#3A3048"),
                        K("Sword_Cutlass", (Guard, "#FFC93C", 0.8f), (Grip, "#1E1A2C", 0.2f), (Gem, "#E8403A", 0.9f)),
                        K("Shield_Skull", (Face, "#1E1A2C", 0.3f), (Rim, "#FFC93C", 0.8f), (Emblem, "#F4F2F8", 0.5f)),
                        C("#B23A3A"), C("#B23A3A"));
                case "hekurani":   // the iron knight: steel from head to toe, a black plume, the great sword
                    return new Foe(new ChibiLook { Name = id, Hair = null, Hat = "KnightHelm", Top = "Armor", Bottom = "SpacePants", Shoes = "SpaceBoots" }
                            .Paint("hair", "#1E1A2C").Paint("hat", "#8C98AE").Paint("hat_accent", "#56607A").Paint("top", "#56607A")
                            .Paint("top_accent", "#9FAAC0").Paint("top_trim", "#3A3E5C").Paint("bottom", "#8C98AE").Paint("bottom_accent", "#56607A")
                            .Paint("shoes", "#8C98AE").Paint("shoes_accent", "#56607A").Paint("soles", "#2E3446"),
                        K("Sword_Great", (Guard, "#3A3E5C", 0.7f), (Pommel, "#3A3E5C", 0.7f), (Gem, "#31C6F4", 0.9f)),
                        K("Shield_Crown", (Face, "#56607A", 0.6f), (Rim, "#9FAAC0", 0.8f), (Emblem, "#C9D3E2", 0.7f), (Boss, "#C9D3E2", 0.7f), (Gem, "#31C6F4", 0.9f)),
                        null, C("#8C98AE"));
                case "ylli":       // the fencer: blond, a white and blue fencing jacket, a rapier, a small buckler
                    return new Foe(new ChibiLook { Name = id, Hair = "Spiky", Top = "Jacket", Bottom = "Pants", Shoes = "HighTops" }
                            .Paint("hair", "#F2C94C").Paint("top", "#F4F2F8").Paint("top_accent", "#2E6FE8").Paint("top_trim", "#FFC93C")
                            .Paint("bottom", "#F4F2F8").Paint("bottom_accent", "#2E6FE8").Paint("shoes", "#2E6FE8").Paint("shoes_accent", "#F4F2F8"),
                        K("Sword_Rapier", (Guard, "#FFC93C", 0.8f), (Grip, "#2E6FE8", 0.2f), (Pommel, "#FFC93C", 0.8f), (Gem, "#31C6F4", 0.9f)),
                        K("Shield_Round", (Face, "#F4F2F8", 0.4f), (Rim, "#2E6FE8", 0.7f), (Boss, "#FFC93C", 0.8f), (Emblem, "#2E6FE8", 0.4f)),
                        null, C("#31C6F4"));
                case "mbreteresha":   // the warrior queen: a crown on long dark hair, gold and purple armour, a purple cape
                    return new Foe(new ChibiLook { Name = id, Hair = "Long", Hat = "Crown", Top = "Armor", Bottom = "Skirt", Shoes = "SpaceBoots" }
                            .Paint("hair", "#2A1A14").Paint("hair_accent", "#7B4FB5").Paint("hat", "#FFC93C").Paint("hat_accent", "#E8403A")
                            .Paint("top", "#7B4FB5").Paint("top_accent", "#FFC93C").Paint("top_trim", "#F4F2F8").Paint("bottom", "#5A3E8C")
                            .Paint("bottom_accent", "#FFC93C").Paint("shoes", "#FFC93C").Paint("shoes_accent", "#7B4FB5").Paint("soles", "#3A2E5C"),
                        K("Sword_Great", (Blade, "#F4F7FF", 0.9f), (Guard, "#FFC93C", 0.9f), (Pommel, "#FFC93C", 0.9f), (Gem, "#7B4FB5", 0.9f)),
                        K("Shield_Crown", (Face, "#7B4FB5", 0.3f), (Rim, "#FFC93C", 0.8f), (Emblem, "#FFC93C", 0.8f), (Boss, "#F4F2F8", 0.7f), (Gem, "#E8403A", 0.9f)),
                        C("#7B4FB5"), C("#7B4FB5"));
                case "magjistari":    // the wizard of the clouds: a starry hat and robe, a white beard, a staff (no shield)
                    return new Foe(new ChibiLook { Name = id, Hair = "Shaggy", Hat = "WizardHat", Ears = "Beard", Top = "Robe", Bottom = "Pants", Shoes = "HighTops" }
                            .Paint("hair", "#F4F2F8").Paint("ears", "#F4F2F8").Paint("ears_inner", "#E4E0EA").Paint("hat", "#2E2E8C")
                            .Paint("hat_accent", "#FFE15A").Paint("top", "#2E2E8C").Paint("top_accent", "#FFE15A").Paint("top_trim", "#7DF2FF")
                            .Paint("bottom", "#2E2E8C").Paint("bottom_accent", "#2E2E8C").Paint("shoes", "#5A3E8C").Paint("shoes_accent", "#FFE15A"),
                        K("Staff_Wizard", (Grip, "#7A4526", 0.15f), (Glow, "#7DF2FF", 0.2f), (Gem, "#FFE15A", 0.9f), (Guard, "#FFE15A", 0.8f)),
                        default, null, C("#5A5AE8"));
                case "hija":          // the hero's shadow: the hero's own knight, all violet-black, its eyes glowing
                    return new Foe(new ChibiLook { Name = id, Hair = "Spiky", Top = "Armor", Bottom = "Pants", Shoes = "HighTops" }
                            .Paint("skin", "#9A8FB8").Paint("blush", "#7B6FA0").Paint("hair", "#1E1A2C").Paint("top", "#2E1450")
                            .Paint("top_accent", "#3A2E5C").Paint("top_trim", "#FF5AD2").Paint("bottom", "#1E1A2C").Paint("bottom_accent", "#1E1A2C")
                            .Paint("shoes", "#1E1A2C").Paint("shoes_accent", "#FF5AD2"),
                        K("Sword_Hero", (Blade, "#3A3048", 0.8f), (Edge, "#FF5AD2", 0.9f), (Fuller, "#2A2238", 0.6f), (Guard, "#5A3E8C", 0.7f),
                          (Pommel, "#5A3E8C", 0.7f), (Gem, "#FF5AD2", 0.9f), (Grip, "#1E1A2C", 0.2f)),
                        K("Shield_Sun", (Face, "#2E1450", 0.3f), (Rim, "#5A3E8C", 0.7f), (Emblem, "#FF5AD2", 0.5f), (Boss, "#FF5AD2", 0.8f)),
                        C("#2E1450"), C("#7B4FB5"));
                case "dragoi":        // the Dragon Knight: a horned helmet, dark red and black armour, wings, a tail, the dragon sword
                    return new Foe(new ChibiLook { Name = id, Hair = null, Hat = "KnightHelm", Ears = "DevilHorns", Top = "Armor", Bottom = "SpacePants",
                                                  Shoes = "SpaceBoots", Back = "DevilWings" }
                            .Paint("hair", "#FF5A2E").Paint("hat", "#3A2238").Paint("hat_accent", "#FFC93C").Paint("ears", "#F4F2F8")
                            .Paint("ears_inner", "#C9C2B0").Paint("top", "#5A1E2E").Paint("top_accent", "#2A2238").Paint("top_trim", "#FFC93C")
                            .Paint("bottom", "#2A2238").Paint("bottom_accent", "#5A1E2E").Paint("shoes", "#2A2238").Paint("shoes_accent", "#FFC93C")
                            .Paint("soles", "#1E1A2C").Paint("back", "#5A1E2E").Paint("back_accent", "#FF5A2E"),
                        K("Sword_Dragon"),
                        K("Shield_Dragon", (Face, "#5A1E2E", 0.4f), (Dark, "#2A2238", 0.3f), (Emblem, "#FFC93C", 0.7f), (Glow, "#FF5A2E", 0.2f)),
                        C("#2A2238"), C("#FF5A2E"));
                default:
                    return new Foe(ChibiLook.CapKid(), K("Sword_Hero"), K("Shield_Round"), null, C("#E8403A"));
            }
        }

        // ------------------------------------------------------------------ the places' light

        /// <summary>A place's light: the key light (from behind the camera, so the opponent's face is lit, whatever the
        /// sky's sun does), the air, Tundu/Place's globals (see the shader) and the water's. Colours in sRGB.</summary>
        public sealed class Theme
        {
            public Color Sun, Ambient, Shade, Sky, Bounce, Rim, RimShade, Haze, HazeFar, Background, Foam = Color.white;
            public float SunIntensity = 1.1f, SunPitch = 40f, SunYaw = 20f, RimStrength = 0.35f, Night;
            /// <summary>Tundu/Place's haze: start, end (m), most, how fast it thins with height.</summary>
            public Vector4 Fog = new Vector4(30f, 160f, 0.6f, 0.02f);
            /// <summary>The water: wave height (m), glint, the sky in it at grazing angles, the ripples' scale.</summary>
            public Vector4 Water = new Vector4(0.05f, 0.6f, 0.55f, 1f);
            /// <summary>The crowd: the share of the seats taken, and its light (Tundu/Crowd's tint).</summary>
            public float Crowd = 0.85f;
            public Color CrowdTint = Color.white;
        }

        public static readonly Theme[] Places =
        {
            // the lake on a summer morning: a fresh warm sun, cool blue shade, the water's light from below
            new Theme
            {
                Sun = C("#FFF4DE"), SunIntensity = 1.15f, SunPitch = 40f, SunYaw = -38f, Ambient = C("#9FB4D8"), Shade = C("#6A80C0"), Sky = C("#A8D4FF"),
                Bounce = C("#7EC8C8"), Rim = C("#FFFFFF"), RimShade = C("#8AA8E0"), RimStrength = 0.3f, Haze = C("#CDEBFF"), HazeFar = C("#B8DCF6"),
                Fog = new Vector4(35f, 220f, 0.7f, 0.012f), Night = 0f, Background = C("#8CCBFF"), Water = new Vector4(0.05f, 0.7f, 0.5f, 1f),
                Crowd = 0.9f, CrowdTint = C("#FFF4E8"),
            },
            // the cove at sunset: a warm orange light from the side, violet shade, the sunset on every edge
            new Theme
            {
                Sun = C("#FFC89A"), SunIntensity = 1.12f, SunPitch = 26f, SunYaw = 34f, Ambient = C("#B89AB0"), Shade = C("#5A4A8A"), Sky = C("#B08ACA"),
                Bounce = C("#8A5A78"), Rim = C("#FFAA6A"), RimShade = C("#7A5AA0"), RimStrength = 0.55f, Haze = C("#F0A890"), HazeFar = C("#C88AA8"),
                Fog = new Vector4(28f, 170f, 0.62f, 0.015f), Night = 0.5f, Background = C("#D86A9A"), Water = new Vector4(0.06f, 1.0f, 0.65f, 1.1f),
                Foam = C("#FFE8DA"), Crowd = 0.85f, CrowdTint = C("#F0C4B4"),
            },
            // the castle at night: the torches' warm light from the side, deep blue shade, the moon's rim
            new Theme
            {
                Sun = C("#FFC88A"), SunIntensity = 1.0f, SunPitch = 34f, SunYaw = -30f, Ambient = C("#5A6AA8"), Shade = C("#2E3A7A"), Sky = C("#4A5AA8"),
                Bounce = C("#2A3460"), Rim = C("#AAC4FF"), RimShade = C("#5A6AC0"), RimStrength = 0.6f, Haze = C("#1E2850"), HazeFar = C("#141A40"),
                Fog = new Vector4(20f, 110f, 0.6f, 0.03f), Night = 1f, Background = C("#141A40"), Water = new Vector4(0.035f, 0.9f, 0.45f, 1.3f),
                Foam = C("#C8D8FF"), Crowd = 0.9f, CrowdTint = C("#9AA4D0"),
            },
            // above the clouds at dusk: a golden low light, lilac shade, pink haze
            new Theme
            {
                Sun = C("#FFE0B0"), SunIntensity = 1.12f, SunPitch = 24f, SunYaw = 30f, Ambient = C("#B8A0D8"), Shade = C("#6A5AB0"), Sky = C("#C8A8F0"),
                Bounce = C("#F2B8D8"), Rim = C("#FFD8F0"), RimShade = C("#8A6AD0"), RimStrength = 0.5f, Haze = C("#F2C0E0"), HazeFar = C("#D8A8E8"),
                Fog = new Vector4(30f, 200f, 0.72f, 0.008f), Night = 0.25f, Background = C("#B07ADC"),
            },
        };
    }
}
