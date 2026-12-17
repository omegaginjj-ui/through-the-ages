using System.Linq;
using NUnit.Framework;
using TTA.Cards;
using TTA.Combat;
using TTA.Effects;

namespace TTA.Tests
{
    public class ReactionTests
    {
        private static CombatState Ready(int enemies)
        {
            var s = TestKit.Fight(3, enemies); s.StartPlayerTurn(); s.Energy = 99;
            return s;
        }

        [Test]
        public void FireThenLightningIsThunderfire()
        {
            var s = Ready(1);
            TestKit.Play(s, TestKit.Card("lyra.starfire_lance", 2, "DealDamage 8 Fire; ApplyStatus Burn 1; DealDamage 8 Lightning"));
            Assert.AreEqual(24, s.Enemies[0].Hp);   // 8 + 8 + 10 burst
            Assert.IsTrue(s.Events.Any(e => e.Kind == CombatEventKind.Reaction && e.Detail == "Thunderfire"));
        }

        [Test]
        public void SteamHalvesBurnRoundingDown()
        {
            var s = Ready(1);
            TestKit.Play(s, TestKit.Card("lyra.steam_cloud", 1, "ApplyStatusAll Burn 3; ApplyStatusAll Soaked 1", CardType.Skill));
            var e = s.Enemies[0];
            Assert.AreEqual(2, e.GetStatus(ReactionRules.Steamed));
            Assert.AreEqual(1, e.GetStatus("Burn"));
            Assert.AreEqual(0, e.GetStatus("Soaked"));
        }

        [Test]
        public void SameElementDoesNotReact()
        {
            var s = Ready(1);
            TestKit.Play(s, TestKit.Card("lyra.ember_bolt", 1, "DealDamage 6 Fire"));
            TestKit.Play(s, TestKit.Card("lyra.ember_bolt", 1, "DealDamage 6 Fire"));
            Assert.AreEqual(38, s.Enemies[0].Hp);
            Assert.AreEqual(0, s.Enemies[0].GetStatus("Burn"));   // plain hits leave no mark
        }

        [Test]
        public void ChainSparkFollowsReactions()
        {
            var s = Ready(3);
            foreach (var e in s.Enemies) e.AddStatus("Soaked", 1);
            TestKit.Play(s, TestKit.Card("lyra.chain_spark", 0, "DealDamage 3 Lightning; OnReaction: RepeatOnNext"));
            Assert.AreEqual(3, s.Reactions.ThisCard);
            Assert.IsTrue(s.Enemies.All(e => e.GetStatus("Soaked") == 0));
            Assert.AreEqual(new[] { 44, 41, 38 }, s.Enemies.Select(e => e.Hp).ToArray());
        }

        [Test]
        public void ThunderclapDrawsPerReaction()
        {
            var s = Ready(2);
            foreach (var e in s.Enemies) e.AddStatus("Grounded", 1);
            TestKit.Play(s, TestKit.Card("lyra.thunderclap", 1, "DealDamageAll 4 Lightning; DrawPerReaction 1"));
            Assert.AreEqual(2, s.Reactions.ThisCard);
            Assert.IsTrue(s.Enemies.All(e => e.GetStatus(ReactionRules.Shattered) == 2));
        }

        [Test]
        public void BurnTicksOnEnemyTurn()
        {
            var s = Ready(1);
            s.Enemies[0].AddStatus("Burn", 3);
            s.EndPlayerTurn();
            Assert.AreEqual(47, s.Enemies[0].Hp);
            Assert.AreEqual(2, s.Enemies[0].GetStatus("Burn"));
        }

        [Test]
        public void EnemyAttacksFollowIntentAndStatuses()
        {
            var s = Ready(1);
            var foe = s.Enemies[0];
            s.SetBrain(foe, new EnemyBrain(new[] { new Intent { Kind = IntentKind.Attack, Amount = 10 } }));
            Assert.AreEqual("Attack 10", s.IntentOf(foe).ToString());
            foe.AddStatus(ReactionRules.Mired, 1);
            s.EndPlayerTurn();
            Assert.AreEqual(65, s.Player.Hp);           // halved by Mire
            s.StartPlayerTurn();
            foe.AddStatus("Frozen", 1);
            s.EndPlayerTurn();
            Assert.AreEqual(65, s.Player.Hp);           // cancelled by Frozen
            s.StartPlayerTurn(); s.EndPlayerTurn();
            Assert.AreEqual(55, s.Player.Hp);
        }

        [Test]
        public void ThornsBurnBurnsAttacker()
        {
            var s = Ready(1);
            var foe = s.Enemies[0];
            s.SetBrain(foe, new EnemyBrain(new[] { new Intent { Kind = IntentKind.Attack, Amount = 1 } }));
            TestKit.Play(s, TestKit.Card("lyra.mirage_of_embers", 1, "ApplyStatusSelf Thorns_Burn 2", CardType.Skill));
            s.EndPlayerTurn();
            Assert.AreEqual(2, foe.GetStatus("Burn"));   // gained after this turn's tick
            s.StartPlayerTurn(); s.EndPlayerTurn();
            Assert.AreEqual(48, foe.Hp);                 // ticks next turn, before it attacks
        }

        [Test]
        public void BedrockKeepsGuard()
        {
            var s = Ready(1);
            TestKit.Play(s, TestKit.Card("lyra.bedrock", 1, "GainGuard 10; RetainGuard 6", CardType.Skill));
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(6, s.Player.Block);
        }

        [Test]
        public void MountainHeartHalvesGuard()
        {
            var s = Ready(1);
            TestKit.Play(s, TestKit.Card("lyra.mountain_heart", 2, "SetGuardDecay Half", CardType.Power));
            TestKit.Play(s, TestKit.Card("guard", 0, "GainGuard 9", CardType.Skill));
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(4, s.Player.Block);
        }

        [Test]
        public void SunforgeHasCostFloor()
        {
            var s = Ready(1);
            var c = TestKit.Instance(TestKit.Card("lyra.sunforge", 3, "CostReducePerPip Fire 1 Min 1; DealDamage 30 Fire"));
            s.Pips.Add("Fire", 4);
            Assert.AreEqual(1, c.CurrentCost(s));
        }

        [Test]
        public void PrismBurstNoneBranch()
        {
            var s = Ready(1);
            TestKit.Play(s, TestKit.Card("lyra.prism_burst", 1, "ByHighestPip: None=GainGuard 3 | Fire=DealDamageAll 6 Fire", CardType.Skill));
            Assert.AreEqual(3, s.Player.Block);
        }

        [Test]
        public void ConvergenceTriggersEveryReaction()
        {
            var s = Ready(1);
            var e = s.Enemies[0];
            e.AddStatus("Soaked", 1); e.AddStatus("Grounded", 1);
            TestKit.Play(s, TestKit.Card("lyra.rite_of_four", 2, "NextCardAllReactions", CardType.Skill));
            TestKit.Play(s, TestKit.Card("spark", 1, "DealDamage 1 Lightning"));
            Assert.AreEqual(2, s.Reactions.ThisCard);    // Stormwater and Shatter
        }

        [Test]
        public void RandomHitAndStatusLandOnSameEnemy()
        {
            var s = Ready(3);
            TestKit.Play(s, TestKit.Card("lyra.wildfire", 1, "Repeat 3: DealDamageRandom 2 Fire + ApplyStatus Burn 1"));
            foreach (var e in s.Enemies)
            {
                int hits = (50 - e.Hp) / 2;
                Assert.AreEqual(hits, e.GetStatus("Burn"), e.Id);
            }
        }

        [Test]
        public void AllLyraStepsParse()
        {
            var lines = new[]
            {
                "GainGuard 6; RetainGuard 6; AddPip Earth 1", "SetGuardDecay Half",
                "DealDamage 3 Lightning; OnReaction: RepeatOnNext; AddPip Lightning 1",
                "DealDamageAll 4 Lightning; DrawPerReaction 1; AddPip Lightning 1",
                "AddPip Fire 1; AddPip Water 1; AddPip Earth 1; AddPip Lightning 1; NextCardAllReactions",
                "CostReducePerPip Fire 1 Min 1; DealDamage 30 Fire; AddPip Fire 1", "MinCost 1",
            };
            var warnings = lines.SelectMany(l => EffectParser.Parse(l).Warnings).ToList();
            Assert.IsEmpty(warnings, string.Join("\n", warnings));
        }
    }
}
