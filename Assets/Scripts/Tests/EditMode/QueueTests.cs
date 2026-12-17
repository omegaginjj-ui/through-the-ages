using NUnit.Framework;
using TTA.Combat;

namespace TTA.Tests
{
    public class QueueTests
    {
        [Test]
        public void AfterTurnsWaitsThenFiresOnce()
        {
            var s = TestKit.Fight(1, 1);
            s.Enqueue(new DamageAction(s.Player, s.Enemies[0], 5) { Timing = ActionTiming.AfterTurns, Turns = 1 });
            s.Queue.ResolveAll(s);
            Assert.AreEqual(50, s.Enemies[0].Hp, "should not fire yet");
            s.StartPlayerTurn();
            Assert.AreEqual(45, s.Enemies[0].Hp);
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(45, s.Enemies[0].Hp, "fires only once");
        }

        [Test]
        public void EveryTurnRepeatsForItsTurns()
        {
            var s = TestKit.Fight(1, 1);
            s.Enqueue(new DamageAction(s.Player, s.Enemies[0], 2) { Timing = ActionTiming.EveryTurn, Turns = 2 });
            for (int i = 0; i < 4; i++) { s.StartPlayerTurn(); s.EndPlayerTurn(); }
            Assert.AreEqual(46, s.Enemies[0].Hp);
        }

        [Test]
        public void BlockAbsorbsDamageFirst()
        {
            var s = TestKit.Fight(1, 1);
            s.Enqueue(new BlockAction(s.Enemies[0], 4));
            s.Enqueue(new DamageAction(s.Player, s.Enemies[0], 10));
            s.Queue.ResolveAll(s);
            Assert.AreEqual(44, s.Enemies[0].Hp);
            Assert.AreEqual(0, s.Enemies[0].Block);
        }
    }
}
