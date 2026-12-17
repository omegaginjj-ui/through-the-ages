using System.Linq;
using NUnit.Framework;
using TTA.Cards;
using TTA.Combat;
using TTA.Effects;

namespace TTA.Tests
{
    public class CardTests
    {
        [Test]
        public void ParserBuildsKnownSteps()
        {
            var r = EffectParser.Parse("DealDamage 8 Fire; IfStatus Burn: ApplyStatus Burn 2; AddPip Fire 1");
            Assert.AreEqual(0, r.Warnings.Count, string.Join("\n", r.Warnings));
            Assert.IsInstanceOf<DealDamage>(r.Steps[0]);
            Assert.IsInstanceOf<IfStatus>(r.Steps[1]);
            Assert.IsInstanceOf<AddPip>(r.Steps[2]);   // the colon wraps one step only
        }

        [Test]
        public void ParserKeepsUnknownSteps()
        {
            var r = EffectParser.Parse("DealDamage 3 Lightning; OnReaction: RepeatOnNext");
            Assert.IsInstanceOf<UnknownStep>(r.Steps[1]);
            Assert.AreEqual(1, r.Warnings.Count);
        }

        [Test]
        public void EmberBoltDealsDamageAndAddsPip()
        {
            var s = TestKit.Fight(3, 1); s.StartPlayerTurn();
            Assert.IsTrue(TestKit.Play(s, TestKit.Card("lyra.ember_bolt", 1, "DealDamage 6 Fire; AddPip Fire 1")));
            Assert.AreEqual(44, s.Enemies[0].Hp);
            Assert.AreEqual(1, s.Pips.Count("Fire"));
            Assert.AreEqual(2, s.Energy);
        }

        [Test]
        public void ScorchChecksBurnAfterEarlierSteps()
        {
            var s = TestKit.Fight(3, 1); s.StartPlayerTurn();
            s.Enemies[0].AddStatus("Burn", 1);
            TestKit.Play(s, TestKit.Card("lyra.scorch", 1, "DealDamage 8 Fire; IfStatus Burn: ApplyStatus Burn 2"));
            Assert.AreEqual(3, s.Enemies[0].GetStatus("Burn"));
        }

        [Test]
        public void InfernoSpendsPipsForAoe()
        {
            var s = TestKit.Fight(3, 2); s.StartPlayerTurn();
            s.Pips.Add("Fire", 3);
            TestKit.Play(s, TestKit.Card("lyra.inferno", 2, "SpendPips Fire all; DealDamageAllPerSpent 4 Fire"));
            Assert.IsTrue(s.Enemies.All(e => e.Hp == 38));
            Assert.AreEqual(0, s.Pips.Count("Fire"));
        }

        [Test]
        public void PipsCapAtFourAndOldestFades()
        {
            var tray = new PipTray();
            tray.Add("Fire", 1); tray.Add("Water", 4);
            Assert.AreEqual(0, tray.Count("Fire"));
            tray.FadeOldest();
            Assert.AreEqual(3, tray.Count("Water"));
        }

        [Test]
        public void SunforgeCostDropsPerPip()
        {
            var s = TestKit.Fight(3, 1); s.StartPlayerTurn();
            var c = TestKit.Instance(TestKit.Card("lyra.sunforge", 3, "CostReducePerPip Fire 1; DealDamage 30 Fire"));
            s.Pips.Add("Fire", 2);
            Assert.AreEqual(1, c.CurrentCost(s));
        }

        [Test]
        public void BlazingFocusAddsPipEachTurn()
        {
            var s = TestKit.Fight(3, 1); s.StartPlayerTurn();
            TestKit.Play(s, TestKit.Card("lyra.blazing_focus", 1, "OnTurnStart: AddPip Fire 1", CardType.Power));
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(1, s.Pips.Count("Fire"));
        }

        [Test]
        public void PrismBurstPicksHighestPip()
        {
            var s = TestKit.Fight(3, 1); s.StartPlayerTurn();
            s.Pips.Add("Earth", 2); s.Pips.Add("Fire", 1);
            TestKit.Play(s, TestKit.Card("lyra.prism_burst", 1,
                "ByHighestPip: Fire=DealDamageAll 6 Fire | Water=Heal 6 | Earth=GainGuard 10 | Lightning=DealDamageChain 4 Lightning",
                CardType.Skill));
            Assert.AreEqual(10, s.Player.Block);
        }

        [Test]
        public void MutatedCardRunsBothHalves()
        {
            var s = TestKit.Fight(3, 1); s.StartPlayerTurn();
            var c = TestKit.Instance(TestKit.Card("lyra.spark", 1, "DealDamage 5 Lightning"));
            c.Mutate(TestKit.Card("glitch.ping", 0, "ApplyStatus Exposed 1"));
            s.Deck.Hand.Add(c);
            s.PlayCard(c, s.Enemies[0]);
            Assert.AreEqual(45, s.Enemies[0].Hp);
            Assert.AreEqual(1, s.Enemies[0].GetStatus("Exposed"));
        }

        [Test]
        public void SameSeedSameFight()
        {
            string Run(ulong seed)
            {
                var deck = Enumerable.Range(0, 10).Select(i => TestKit.Card("c" + i, 0, "DealDamageRandom 3 Fire")).ToArray();
                var s = TestKit.Fight(seed, 3, deck);
                for (int t = 0; t < 3; t++)
                {
                    s.StartPlayerTurn();
                    foreach (var c in s.Deck.Hand.ToList()) s.PlayCard(c, s.Enemies[0]);
                    s.EndPlayerTurn();
                }
                return string.Join("|", s.Events);
            }
            Assert.AreEqual(Run(11), Run(11));
            Assert.AreNotEqual(Run(11), Run(12));
        }
    }
}
