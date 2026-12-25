using System.Collections.Generic;
using System.IO;
using MoveIt.Games;
using UnityEngine;
using static MoveIt.Games.CommonStrings;

namespace MoveIt.Shell
{
    /// <summary>A game with a card in the row.</summary>
    public sealed class HomeGame
    {
        public string Scene, Name;
        public HomePicture Title;
        /// <summary>How many can play: "1", "2", "1–2".</summary>
        public string Players;
        /// <summary>Its world is dark where the clock and the signs are: they're white there.</summary>
        public bool DarkLeft, DarkRight;
        /// <summary>Its figure's loop: so many pictures a second; the slow ones go to the end and back again.</summary>
        public float Fps;
        public bool Back;
        /// <summary>Its place in <see cref="HomePictures.All"/> and among the kit's worlds.</summary>
        public int Picture;
        /// <summary>Whether it opens now, and whether it is one of Game Pass's (<see cref="HomeGames.Look"/>).</summary>
        public Access Access;
        public bool Pass;
    }

    /// <summary>A game on the grown-ups' shelf: a small picture and its name.</summary>
    public readonly struct ShelfGame
    {
        public readonly string Scene, Name;
        public ShelfGame(string scene, string name) { Scene = scene; Name = name; }
    }

    /// <summary>
    /// The games the home screen shows (the user's split of 2026-12-25): six free ones and three of Game Pass in the row, a ring, so that the first look shows five free ones; the other
    /// seven only on the grown-ups' shelf (<see cref="HomeAdmin"/>).
    /// </summary>
    public static class HomeGames
    {
        public static readonly HomeGame[] Row =
        {
            new HomeGame { Scene = "Runner", Name = "Vrapo!", Title = HomeSheet.NameVrapo, Players = "1", Fps = 24f },
            new HomeGame { Scene = "Dress", Name = "Vishu!", Title = HomeSheet.NameVishu, Players = "1", Fps = 20f, Back = true },
            new HomeGame { Scene = "Paint", Name = "Pikturo!", Title = HomeSheet.NamePikturo, Players = "1", Fps = 20f },
            new HomeGame { Scene = "Blade", Name = "Dueli!", Title = HomeSheet.NameDueli, Players = "1–2", Fps = 24f, Back = true },
            new HomeGame { Scene = "Volley", Name = "Volejboll!", Title = HomeSheet.NameVolejboll, Players = "1–2", Fps = 22f },
            new HomeGame { Scene = "Arcade", Name = "Lunapark!", Title = HomeSheet.NameLunapark, Players = "1–2", Fps = 20f },
            new HomeGame { Scene = "Iks", Name = "Iks!", Title = HomeSheet.NameIks, Players = "2", Fps = 18f },
            new HomeGame { Scene = "Ring", Name = "Boks!", Title = HomeSheet.NameBoks, Players = "1–2", Fps = 18f, DarkLeft = true, DarkRight = true },
            new HomeGame { Scene = "Tennis", Name = "Tenis!", Title = HomeSheet.NameTenis, Players = "1–2", Fps = 24f },
        };

        public static readonly ShelfGame[] Shelf =
        {
            new ShelfGame("Fairy", "Zana!"), new ShelfGame("Space", "Yjet!"), new ShelfGame("Kart", "Gara!"), new ShelfGame("Sports", "Sporte!"),
            new ShelfGame("Bowling", "Bowling"), new ShelfGame("Boxing", "Superboks!"), new ShelfGame("Sword", "Shpata!"),
        };

        static HomeGames()
        {
            for (int i = 0; i < Row.Length; i++) Row[i].Picture = i;
        }

        static float _lookedAt = -10f;

        /// <summary>Asks for every game in the row what the catalog and Game Pass say now, four times a second (each question makes a string); at once after <see cref="LookAgain"/>.</summary>
        public static void Look()
        {
            float now = Time.unscaledTime;
            if (now - _lookedAt < 0.25f && now >= _lookedAt) return;
            _lookedAt = now;
            foreach (var g in Row)
            {
                g.Access = AccessTo(g.Scene);
                g.Pass = InPass(g.Scene);
            }
        }

        public static void LookAgain() => _lookedAt = -10f;

        /// <summary>Whether a game opens. In an admin's build Game Pass games do, unless the shelf's switch shows them as a family sees them.</summary>
        public static Access AccessTo(string scene)
        {
            var a = TunduCloud.AccessFor(scene);
            return a == Access.Locked && HomeAdmin.IsAdmin && !HomeAdmin.AsFamily ? Access.Play : a;
        }

        /// <summary>Whether a game is one of Game Pass's (the catalog's word, else the built-in one).</summary>
        public static bool InPass(string scene)
        {
            string id = GameAccess.IdOf(scene);
            IReadOnlyList<GameRule> catalog = TunduCloud.Catalog;
            for (int i = 0; catalog != null && i < catalog.Count; i++)
                if (catalog[i].Id == id) return catalog[i].Tier == GameTier.Pass;
            return GameAccess.DefaultTier(id) == GameTier.Pass;
        }
    }

    /// <summary>
    /// Whether whoever holds the remote is the developer: in the editor and in every ordinary build (BoxBuild writes Resources/Home/build.txt: "admin"; a release build "family"). On a
    /// family's box the shelf doesn't exist, unless a file "admin.on" lies beside the app's saves (put there over adb).
    /// </summary>
    public static class HomeAdmin
    {
        const string FamilyKey = "home.as_family";
        static bool? _admin;

        public static bool IsAdmin
        {
            get
            {
                if (_admin == null)
                {
                    var build = Resources.Load<TextAsset>("Home/build");
                    _admin = Application.isEditor || build != null && build.text.Trim() == "admin" || File.Exists(Path.Combine(Application.persistentDataPath, "admin.on"));
                }
                return _admin.Value;
            }
            set      // (tests see the screen as a family does)
            {
                _admin = value;
                HomeGames.LookAgain();
            }
        }

        /// <summary>Asks again what the build says.</summary>
        public static void Forget() => _admin = null;

        /// <summary>Game Pass games are locked for the developer too, to see what a family sees.</summary>
        public static bool AsFamily
        {
            get => PlayerPrefs.GetInt(FamilyKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(FamilyKey, value ? 1 : 0);
                PlayerPrefs.Save();
                HomeGames.LookAgain();
            }
        }
    }
}
