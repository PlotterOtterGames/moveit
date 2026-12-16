using static MoveIt.Games.CommonStrings;

namespace MoveIt.Games.Sword
{
    /// <summary>Shpata!-only UI text (shared text lives in <see cref="CommonStrings"/>). The overhaul of 2026-11-24: all of
    /// the Albanian needs the user's review.</summary>
    public static class SwordStrings
    {
        public static string Title => T("Shpata!", "Swords!");
        public static string Climb => T("Shtyji në ujë, deri te Kalorësi i Dragoit!", "Push them in, all the way to the Dragon Knight!");
        public static string Hero => T("TI", "YOU");
        public static string Player(int n) => T($"LOJTARI {n}", $"PLAYER {n}");
        public static string Us => T("NE", "US");
        public static string Ready => T("Gati!", "Ready!");

        // the waiting screen's menu
        public static string PlayersRow => T("Lojtarë", "Players");
        public static string DuelRow => T("Dueli", "Duel");
        public static string DifficultyRow => T("Vështirësia", "Difficulty");
        public static string OutfitRow => T("Veshja", "Outfit");
        public static string SwordRow => T("Shpata", "Sword");
        public static string PlaceRow => T("Vendi", "Place");
        public static string Players(int mode) => mode switch
        {
            1 => T("KUNDËR", "VERSUS"),
            2 => T("BASHKË", "TOGETHER"),
            _ => T("1 LOJTAR", "1 PLAYER"),
        };
        public static string VersusLine => T("Dy kalorës, një platformë: shtyje shokun në ujë!", "Two knights, one platform: push your friend in!");
        public static string TogetherLine => T("Një kalorës, dy lojtarë: të dy godasin, të dy mbrojnë!", "One knight, two players: both strike, both defend!");
        public static string Difficulty(SwordDifficulty d) => d switch
        {
            SwordDifficulty.Easy => T("LEHTË", "EASY"),
            SwordDifficulty.Medium => T("MESATARE", "MEDIUM"),
            _ => T("VËSHTIRË", "HARD"),
        };
        public static string DuelOf(int n, int total) => T($"Dueli {n} / {total}", $"Duel {n} / {total}");
        public static string MenuHint => T("↑ ↓ zgjidh rreshtin · ← → ndrysho · dy duart lart ose OK: në duel!",
                                           "↑ ↓ pick a row · ← → change · both hands up or OK: duel!");
        public static string Locked => T("Mund kundërshtarin e mëparshëm", "Beat the one before");
        public static string ChampionDuel => T("Kampioni i vendit!", "The place's champion!");

        // the four places of the climb
        public static string Stage(int stage) => stage switch
        {
            0 => T("Liqeni", "The Lake"),
            1 => T("Gjiri", "The Cove"),
            2 => T("Kalaja", "The Castle"),
            _ => T("Retë", "The Clouds"),
        };
        public static string StageLine(int stage) => stage switch
        {
            0 => T("Skela e fshatit, në mëngjes", "The village jetty, in the morning"),
            1 => T("Te anija e piratëve, në perëndim", "By the pirates' ship, at sunset"),
            2 => T("Ura e kalasë, natën", "The castle bridge, at night"),
            _ => T("Rrënojat mbi re", "The ruins above the clouds"),
        };
        /// <summary>Where a fighter pushed off ends up.</summary>
        public static string IntoThe(int stage) => stage == 3 ? T("Në re!", "Into the clouds!") : T("Në ujë!", "Into the water!");

        /// <summary>What beats each opponent (the map's card: the one thing it teaches).</summary>
        public static string Tip(string id) => id switch
        {
            "bardhi" => T("Mburojën e mban drejt: godite nga lart!", "He holds his shield upright: chop from above!"),
            "dea" => T("Mburoja i rri lart: godite anash!", "Her shield stays up: swing from the side!"),
            "gjergji" => T("Goditja e Madhe çan mburojat: anoju!", "The Big Smash breaks shields: lean away!"),
            "tamburi" => T("Lufton me ritëm: mësoje, dhe kërce kur fshin poshtë!", "He fights to a beat: learn it, and jump his low sweep!"),
            "sirena" => T("Fshihet pas mburojës: godite me dy duar!", "She hides behind her shield: chop with both hands!"),
            "mjekerkuqi" => T("Rrotullimi s'bllokohet: ulu ose anoju!", "The Spin can't be blocked: duck or lean!"),
            "hekurani" => T("Mburoja shkon aty ku e godet: ndryshoji goditjet!", "His shield goes where you hit: mix your cuts!"),
            "ylli" => T("Shmanget shpejt: prit goditjen e tij, pastaj godit", "Quick to dodge: wait for his cut, then hit"),
            "mbreteresha" => T("Hedhja vjen shpejt: anoju në çast!", "The Lunge comes fast: lean at the last moment!"),
            "magjistari" => T("Topin magjik kthehe me shpatë!", "Swing his magic ball back with your sword!"),
            "hija" => T("Mëson goditjen tënde të preferuar: ndryshoji", "It learns your favourite cut: mix them up"),
            "dragoi" => T("Zjarri vjen anash: anoju, pastaj godit!", "The fire comes from the side: lean, then hit!"),
            _ => "",
        };

        // the moves (the map's little figures)
        public static string MoveSwing => T("Godit anash", "Swing");
        public static string MoveChop => T("Nga lart", "Chop");
        public static string MoveShieldUp => T("Mburoja lart", "Shield up");
        public static string MoveShieldFront => T("Mburoja para", "Shield front");
        public static string MoveLean => T("Anoju", "Lean");
        public static string MoveJump => T("Kërce", "Jump");
        public static string MoveCleave => T("Me dy duar", "Two hands");
        public static string MoveSuper => T("Super", "Super");
        public static string KeyboardHelp => T("J L godit anash · K nga lart · I me dy duar · ↑ ↓ mburoja · ← → anoju · hapësira kërce · S super",
                                               "J L swing · K chop · I two hands · ↑ ↓ shield · ← → lean · space jump · S super");

        // the duel's calls
        public static string Round(int n) => T($"Raundi {n}", $"Round {n}");
        public static string FinalRound => T("Raundi vendimtar!", "The deciding round!");
        public static string Fight => T("Në duel!", "Duel!");
        public static string SuddenDeath => T("Platforma po shembet!", "The platform is crumbling!");
        public static string RoundTo(string who) => T($"Raundi: {who}", $"Round: {who}");
        public static string RoundYours => T("Raundi yt!", "Your round!");
        public static string RoundTheirs => T("Raundi i kundërshtarit", "The opponent's round");
        public static string Rest => T("Gati për raundin tjetër?", "Ready for the next round?");
        public static string Hit => T("Goditje!", "Hit!");
        public static string Blocked => T("Bllokim!", "Blocked!");
        public static string Dodged => T("Shmangie!", "Dodged!");
        public static string Counter => T("Kundërsulm!", "Counter!");
        public static string CoverBroken => T("E theve!", "Broken!");
        public static string GuardBroken => T("Mburoja ra!", "Shield down!");
        public static string Interrupted => T("E ndalove!", "Stopped it!");
        public static string Dizzy => T("Marramendje!", "Dizzy!");
        public static string Returned => T("Kthim!", "Sent back!");
        public static string Teeter => T("Kujdes buzën!", "Mind the edge!");
        public static string Clash => T("Shpatat u përplasën!", "Blades clash!");
        public static string Special(Cut c) => c switch
        {
            Cut.Smash => T("Goditja e Madhe!", "The Big Smash!"),
            Cut.Spin => T("Rrotullimi!", "The Spin!"),
            Cut.Lunge => T("Hedhja!", "The Lunge!"),
            Cut.Fire => T("Zjarri i Dragoit!", "Dragon Fire!"),
            Cut.Bolt => T("Top magjik!", "A magic ball!"),
            _ => "",
        };
        public static string PowerFull => T("Dy duart lart: SUPER!", "Both arms up: SUPER!");
        public static string Super => T("SUPER!", "SUPER!");
        public static string TwoHandsTip => T("Fshihet pas mburojës: godit me dy duar!", "It's hiding behind its shield: chop with both hands!");
        /// <summary>The opponent's blade turned mid wind-up (a feint, after Wii's Swordplay).</summary>
        public static string Feint => T("Fintë!", "Feint!");
        public static string FeintTip => T("Fintë! Shiko shpatën deri në fund.", "A feint! Watch the sword to the very end.");
        public static string HighShieldTip => T("Mburoja e ka lart: godite anash!", "Its shield is up: swing from the side!");
        public static string FrontShieldTip => T("Mburoja e ka para: godite nga lart!", "Its shield is in front: chop from above!");
        public static string JumpTip => T("Fshirja vjen poshtë: kërce!", "The sweep comes low: jump!");

        // the end
        public static string YouWon => T("Fitore!", "Victory!");
        public static string YouLost => T("Humbe!", "You lost!");
        public static string WeWon => T("Fituam!", "We won!");
        public static string PlayerWon(int n) => T($"Fitoi Lojtari {n}!", $"Player {n} wins!");
        public static string ByRingOut => T("E shtyve në ujë!", "Pushed into the water!");
        public static string StarWin => T("Fitore", "Victory");
        public static string StarDry => T("Pa rënë në ujë", "Stayed dry");
        public static string StarClean => T("Një raund pa u prekur", "A round untouched");
        public static string Cuts(int landed, int thrown) => T($"Goditje: {landed} / {thrown}", $"Cuts: {landed} / {thrown}");
        public static string Defences(int blocks, int dodges) => T($"Bllokime: {blocks} · Shmangie: {dodges}", $"Blocks: {blocks} · Dodges: {dodges}");
        public static string NextDuel => T("Dy duart lart: dueli tjetër!", "Both hands up: the next duel!");
        public static string TryAgain => T("Dy duart lart: provo sërish!", "Both hands up: try again!");
        public static string Rematch => T("Dy duart lart: revansh!", "Both hands up: a rematch!");
        public static string BackToMap => T("Shigjetat: te harta", "Arrows: back to the map");
        public static string NewPennant => T("Flamuri i kampionit!", "The champion's pennant!");
        public static string NewSword => T("Shpatë e re!", "A new sword!");
        public static string NewOutfit => T("Veshje e re!", "A new outfit!");
        public static string Champion => T("Kampion i të gjithëve!", "Champion of them all!");
    }
}
