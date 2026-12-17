using System.Linq;
using NUnit.Framework;
using TTA.Cards;
using TTA.Combat;
using TTA.Effects;

namespace TTA.Tests
{
    public class GlitchTests
    {
        private static CombatState Ready(int enemies = 1)
        {
            var s = TestKit.Fight(5, enemies); s.StartPlayerTurn(); s.Energy = 99;
            return s;
        }

        [Test]
        public void InstantHackFiresAtOnceAndStripsGuard()
        {
            var s = Ready(); var e = s.Enemies[0];
            e.GainBlock(6);
            TestKit.Play(s, TestKit.Card("glitch.backdoor_exe", 1, "QueueHack Instant: StripGuard 4 + DealDamage 4", CardType.Skill));
            Assert.AreEqual(0, e.Block);
            Assert.AreEqual(48, e.Hp);
            Assert.AreEqual(0, s.Hacks.Count);
        }

        [Test]
        public void ChargedFiresNextTurnLoopRepeats()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("glitch.meltdown_exe", 1, "QueueHack Charged: DealDamage 12", CardType.Skill));
            TestKit.Play(s, TestKit.Card("glitch.cyberworm", 1, "QueueHack Loop 3: DealDamage 3", CardType.Skill));
            Assert.AreEqual(50, e.Hp);
            for (int t = 0; t < 4; t++) { s.EndPlayerTurn(); s.StartPlayerTurn(); }
            Assert.AreEqual(50 - 12 - 9, e.Hp);
            Assert.AreEqual(0, s.Hacks.Count);
        }

        [Test]
        public void FullQueueFiresOldest()
        {
            var s = Ready(); var e = s.Enemies[0];
            var hack = TestKit.Card("hack", 1, "QueueHack Charged: DealDamage 5", CardType.Skill);
            for (int i = 0; i < 4; i++) TestKit.Play(s, hack);
            Assert.AreEqual(3, s.Hacks.Count);
            Assert.AreEqual(45, e.Hp);
        }

        [Test]
        public void TotalBlackoutFiresTwiceThenLocks()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("glitch.cyberworm", 1, "QueueHack Loop 3: DealDamage 3", CardType.Skill));
            TestKit.Play(s, TestKit.Card("glitch.total_blackout", 0, "FireQueue All Twice; LockQueue 2", CardType.Skill));
            Assert.AreEqual(44, e.Hp);
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(44, e.Hp, "locked");
        }

        [Test]
        public void InstallBonusesAndOverdriveCore()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("glitch.forearm_blades", 1, "Install: AttackBonus 2", CardType.Power));
            TestKit.Play(s, TestKit.Card("glitch.blade_flurry", 1, "Repeat 2: DealDamage 5"));
            Assert.AreEqual(36, e.Hp);                         // 7 x 2
            TestKit.Play(s, TestKit.Card("glitch.overdrive_core", 2, "InstallTriggersTwice", CardType.Power));
            TestKit.Play(s, TestKit.Card("jab", 0, "DealDamage 1"));
            Assert.AreEqual(31, e.Hp);                         // 1 + 4
        }

        [Test]
        public void FifthInstallReplacesOldest()
        {
            var s = Ready();
            var plate = TestKit.Card("glitch.subdermal_plating", 1, "Install: OnTurnStart: GainGuard 4", CardType.Power);
            TestKit.Play(s, plate);
            for (int i = 0; i < 4; i++) TestKit.Play(s, TestKit.Card("ware" + i, 0, "Install: GuardBonus 0", CardType.Power));
            Assert.AreEqual(4, s.Installs.Count);
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(0, s.Player.Block, "plating was replaced");
        }

        [Test]
        public void DaemonInstallQueuesLoopEachTurn()
        {
            var s = Ready();
            TestKit.Play(s, TestKit.Card("glitch.chromed_daemon", 1, "Install: OnTurnStart: QueueHack Loop 2: DealDamage 2", CardType.Power));
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(1, s.Hacks.Count);
        }

        [Test]
        public void MeterSnapsAndGivesUltimate()
        {
            var s = Ready();
            s.Psycho.Enabled = true;
            s.Psycho.Ultimates["Solo"] = TestKit.Card("glitch.red_mist", 0, "DealDamageSplit 18", CardType.Attack);
            var jack = TestKit.Card("glitch.knuckle_jack", 1, "DealDamage 1");
            jack.Playstyle = "Solo";
            TestKit.Play(s, TestKit.Card("glitch.no_future", 3, "Psycho 100", CardType.Skill));
            TestKit.Play(s, jack);
            Assert.AreEqual(100, s.Psycho.Meter);
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(0, s.Psycho.Meter);
            Assert.IsTrue(s.Deck.Hand.Any(c => c.Id == "glitch.red_mist"));
        }

        [Test]
        public void NoSnapAtOrBelowFifty()
        {
            var s = Ready();
            s.Psycho.Enabled = true;
            TestKit.Play(s, TestKit.Card("x", 0, "Psycho 45", CardType.Skill));
            for (int t = 0; t < 10; t++) { s.EndPlayerTurn(); s.StartPlayerTurn(); }
            Assert.IsFalse(s.Events.Any(e => e.Kind == CombatEventKind.Snap));
        }

        [Test]
        public void RageAddsToFirstHitThenResets()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("glitch.take_the_hit", 1, "GainGuard 4; GainRage 3", CardType.Skill));
            TestKit.Play(s, TestKit.Card("glitch.gutter_slam", 1, "DealDamage 5; AddRage"));
            Assert.AreEqual(42, e.Hp);
            Assert.AreEqual(0, s.Rage);
        }

        [Test]
        public void LosingHpFeedsSoloCards()
        {
            var s = Ready();
            TestKit.Play(s, TestKit.Card("glitch.berserker_loop", 1, "OnLoseHP: GainRage 3", CardType.Power));
            TestKit.Play(s, TestKit.Card("glitch.brawl", 1, "DealDamage 6; LoseHP 1; GainRage 3"));
            Assert.AreEqual(6, s.Rage);
            TestKit.Play(s, TestKit.Card("glitch.grit", 1, "GainGuardIfLostHP 5 9", CardType.Skill));
            Assert.AreEqual(9, s.Player.Block);
        }

        [Test]
        public void TimeDilatorPlaysNextCardTwice()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("glitch.time_dilator", 1, "NextCardTwice", CardType.Skill));
            TestKit.Play(s, TestKit.Card("hit", 1, "DealDamage 8"));
            Assert.AreEqual(34, e.Hp);
        }

        [Test]
        public void RedMistSplitsAndLeavesYouOpen()
        {
            var s = Ready(3);
            s.Player.GainBlock(10);
            var foe = s.Enemies[0];
            s.SetBrain(foe, new EnemyBrain(new[] { new Intent { Kind = IntentKind.Attack, Amount = 5 } }));
            TestKit.Play(s, TestKit.Card("glitch.red_mist", 0, "DealDamageSplit 18; LoseAllGuard; ApplyStatusSelf Vulnerable 1"));
            Assert.IsTrue(s.Enemies.All(x => x.Hp == 44));
            s.EndPlayerTurn();
            Assert.AreEqual(60, s.Player.Hp);
        }
    }
}
