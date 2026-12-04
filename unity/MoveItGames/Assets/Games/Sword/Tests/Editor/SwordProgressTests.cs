using NUnit.Framework;

namespace MoveIt.Games.Sword.Tests
{
    public sealed class SwordProgressTests
    {
        [Test]
        public void EachDuel_OpensWhenTheOneBeforeIsWon_TheBestStarsAreKept()
        {
            var p = new SwordProgress();
            Assert.IsTrue(p.Unlocked(SwordDifficulty.Easy, 0));
            Assert.IsFalse(p.Unlocked(SwordDifficulty.Easy, 1));
            var lost = p.Record(SwordDifficulty.Easy, 0, false, 0);
            Assert.IsFalse(lost.Won);
            Assert.IsFalse(p.Unlocked(SwordDifficulty.Easy, 1));
            var r = p.Record(SwordDifficulty.Easy, 0, true, 2);
            Assert.IsTrue(r.FirstWin);
            Assert.AreEqual(2, r.NewStars);
            Assert.IsTrue(p.Unlocked(SwordDifficulty.Easy, 1));
            Assert.IsFalse(p.Unlocked(SwordDifficulty.Medium, 1), "each difficulty its own climb");
            Assert.AreEqual(1, p.Selected[0], "the map moves on to the next duel");
            p.Record(SwordDifficulty.Easy, 0, true, 1);
            Assert.AreEqual(2, p.StarsOf(SwordDifficulty.Easy, 0), "the best stars kept");
            Assert.AreEqual(2, p.Fights - 1);
        }

        [Test]
        public void AChampionBeaten_GivesItsBanner_AndItsSword_AndStarsOpenOutfits()
        {
            var p = new SwordProgress();
            Assert.IsFalse(p.SwordUnlocked(1));
            p.Record(SwordDifficulty.Medium, 0, true, 3);
            var second = p.Record(SwordDifficulty.Medium, 1, true, 3);
            Assert.Contains(1, second.NewOutfits, "6 stars: the second outfit");
            var r = p.Record(SwordDifficulty.Medium, 2, true, 3);
            Assert.IsTrue(r.Banner);
            Assert.AreEqual(1, r.NewSword, "the lake's champion's sword");
            Assert.IsTrue(p.Banner(SwordDifficulty.Medium, 0));
            Assert.IsTrue(p.SwordUnlocked(1));
            Assert.IsTrue(p.StageOpen(1), "two players may now duel on the ship");
            Assert.IsFalse(p.StageOpen(2));
            Assert.AreEqual(9, p.TotalStars);
            Assert.AreEqual(2, p.OutfitsUnlocked, "5 stars open the second outfit");
        }

        [Test]
        public void SavedAndLoaded_ItIsTheSame_AnUnknownSaveStartsOver()
        {
            var p = new SwordProgress { Outfit = 0, Difficulty = 1, Players = 2 };
            for (int i = 0; i < 5; i++) p.Record(SwordDifficulty.Medium, i, true, 1 + i % 3);
            p.Outfit = 1;
            p.Sword = 1;
            p.VersusStage = 1;
            var q = SwordProgress.Load(p.Save());
            Assert.AreEqual(p.Save(), q.Save());
            Assert.AreEqual(1, q.Sword);
            Assert.AreEqual(2, q.Players);
            Assert.AreEqual(0, SwordProgress.Load("b2;000").TotalStars, "another game's save");
            Assert.AreEqual(0, SwordProgress.Load("").TotalStars);
            Assert.AreEqual(0, SwordProgress.Load("s1;garbage;;;").TotalStars);
        }
    }
}
