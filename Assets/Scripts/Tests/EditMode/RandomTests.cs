using System.Collections.Generic;
using NUnit.Framework;
using TTA.Run;

namespace TTA.Tests
{
    public class RandomTests
    {
        [Test]
        public void SameSeedSameSequence()
        {
            var a = new SeededRandom(42); var b = new SeededRandom(42);
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.NextULong(), b.NextULong());
        }

        [Test]
        public void StreamsAreIndependent()
        {
            var run1 = new RunRandom(7); var run2 = new RunRandom(7);
            run1.Stream(RunRandom.Combat).NextULong();   // extra combat roll in run 1 only
            Assert.AreEqual(run1.Stream(RunRandom.Map).NextULong(), run2.Stream(RunRandom.Map).NextULong());
        }

        [Test]
        public void SnapshotRestoresExactly()
        {
            var run = new RunRandom(99);
            run.Stream(RunRandom.Rewards).NextULong();
            var snap = run.Snapshot();
            var expected = run.Stream(RunRandom.Rewards).NextULong();
            var loaded = new RunRandom(99); loaded.Restore(snap);
            Assert.AreEqual(expected, loaded.Stream(RunRandom.Rewards).NextULong());
        }

        [Test]
        public void ShuffleIsDeterministic()
        {
            var a = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8 }; var b = new List<int>(a);
            new SeededRandom(5).Shuffle(a); new SeededRandom(5).Shuffle(b);
            CollectionAssert.AreEqual(a, b);
        }
    }
}
