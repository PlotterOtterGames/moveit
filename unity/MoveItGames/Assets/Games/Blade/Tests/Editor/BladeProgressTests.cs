using NUnit.Framework;

namespace MoveIt.Games.Blade.Tests
{
    public class BladeProgressTests
    {
        [Test]
        public void TheLadder_OpensOneAfterTheOther_AndIsRemembered()
        {
            var p = new BladeProgress();
            Assert.AreEqual(0, p.DuelOpen);
            Assert.IsTrue(p.WonDuel(0));
            Assert.IsFalse(p.WonDuel(0), "again: nothing new");
            Assert.AreEqual(1, p.DuelOpen);
            Assert.IsTrue(p.WonCut(0));
            p.Quickest = 71;
            p.TaughtDuel = true;
            var q = BladeProgress.Load(p.Save());
            Assert.AreEqual(p.Save(), q.Save());
            Assert.IsTrue(q.TaughtDuel && !q.TaughtCut);
        }

        [Test]
        public void AllBeaten_TheLastStaysOpen_NonsenseStartsOver()
        {
            var p = new BladeProgress();
            for (int i = 0; i < 7; i++) p.WonDuel(i);
            Assert.AreEqual(7, p.Duel);
            Assert.AreEqual(6, p.DuelOpen);
            // what was saved while there was a road to walk
            var old = BladeProgress.Load("b1 1 2 58 1 1 0 0 0 0 0 0 0 0 0 0 0 0");
            Assert.AreEqual("b2 1 2 58 1 1", old.Save());
            foreach (var s in new[] { null, "", "b1 1 2", "b1 x 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0", "r9 1 1 1 1 1 1 1 1 1 1 1 1 1 1 1 1 1" })
                Assert.AreEqual(new BladeProgress().Save(), BladeProgress.Load(s).Save());
        }
    }
}
