using System.Linq;
using NUnit.Framework;
using TTA.Cards;
using TTA.Combat;
using TTA.Game;
using TTA.Run;

namespace TTA.Tests
{
    /// <summary>Plays Lyra's starter deck against every test encounter with a simple bot: the fight must finish without errors.</summary>
    public class SandboxTests
    {
        [Test]
        public void LyraStarterFightsFinish([Values(1UL, 2UL, 3UL)] ulong seed)
        {
            var bolt = TestKit.Card("lyra.ember_bolt", 1, "DealDamage 6 Fire; AddPip Fire 1");
            var ward = TestKit.Card("lyra.tide_ward", 1, "GainGuard 5; AddPip Water 1", CardType.Skill);
            var prism = TestKit.Card("lyra.prism_burst", 1, "ByHighestPip: Fire=DealDamageAll 6 Fire | Water=Heal 6 | Earth=GainGuard 10 | Lightning=DealDamageChain 4 Lightning | None=DealDamage 6", CardType.Skill);
            var thunderhead = TestKit.Card("lyra.thunderhead", 1, "ApplyStatusAll Soaked 1; DealDamageAll 3 Lightning; AddPip Water 1; AddPip Lightning 1");
            var deck = new[] { bolt, bolt, bolt, bolt, ward, ward, ward, ward, prism, thunderhead };

            foreach (var specs in TestEnemies.Encounters.Values)
            {
                int uid = 1;
                var foes = specs.Select((s, i) => new Combatant(s.Id + i, s.Hp)).ToList();
                var state = new CombatState(new Combatant("lyra", 70), foes, deck.Select(d => new CardInstance(uid++, d)), new RunRandom(seed));
                for (int i = 0; i < foes.Count; i++) state.SetBrain(foes[i], new EnemyBrain(specs[i].Moves, specs[i].Loop));
                for (int turn = 0; turn < 40 && !state.IsOver; turn++)
                {
                    state.StartPlayerTurn();
                    foreach (var c in state.Deck.Hand.ToList())
                        if (!state.IsOver && c.CurrentCost(state) <= state.Energy) state.PlayCard(c, state.LivingEnemies.FirstOrDefault());
                    if (!state.IsOver) state.EndPlayerTurn();
                }
                Assert.IsTrue(state.IsOver, "fight should end within 40 turns");
            }
        }
    }
}
