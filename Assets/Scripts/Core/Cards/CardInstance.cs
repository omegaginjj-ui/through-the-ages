using System.Collections.Generic;
using System.Linq;
using TTA.Combat;
using TTA.Effects;

namespace TTA.Cards
{
    /// <summary>
    /// A card in a run. Points at its definition and adds what happened to it during the run:
    /// mutations (cross-era fusions, unlimited). There is no mastery: cards never upgrade from plays.
    /// Saved as ids only: { uid, definition id, mutated-with ids }.
    /// </summary>
    public sealed class CardInstance
    {
        public readonly int Uid;
        public readonly CardDefinition Definition;
        public readonly List<CardDefinition> MutatedWith = new List<CardDefinition>();

        public CardInstance(int uid, CardDefinition definition)
        {
            Uid = uid;
            Definition = definition;
        }

        public string Id => Definition.Id;
        public bool IsMutated => MutatedWith.Count > 0;

        /// <summary>The card's own steps, then each fused card's steps in fusion order.</summary>
        public IEnumerable<EffectStep> Effects =>
            Definition.Effects.Concat(MutatedWith.SelectMany(m => m.Effects));

        /// <summary>A mutated card costs as much as its priciest part.</summary>
        public int BaseCost => MutatedWith.Select(m => m.Cost).Append(Definition.Cost).Max();

        public void Mutate(CardDefinition other) => MutatedWith.Add(other);

        public IEnumerable<string> Tags => Definition.Tags.Concat(MutatedWith.SelectMany(m => m.Tags)).Distinct();

        public int CurrentCost(CombatState state)
        {
            int cost = BaseCost;
            foreach (var rule in Effects.OfType<ICostRule>()) cost = rule.ModifyCost(state, cost);
            if (state.CardsPlayedThisTurn == 0)
                cost -= state.FirstCardDiscount + state.Installs.FirstCardDiscount + (state.Divinity.Ascended ? DivinityTrack.AscendFirstCardDiscount : 0);
            foreach (var kv in state.NextCardDiscount)
                if (Tags.Contains(kv.Key.ToLowerInvariant())) cost -= kv.Value;
            foreach (var floor in Effects.OfType<MinCost>()) cost = System.Math.Max(cost, floor.Floor);
            return cost < 0 ? 0 : cost;
        }

        /// <summary>Uses up any "next X card" discount this card matched.</summary>
        public void UseDiscount(CombatState state)
        {
            foreach (var key in state.NextCardDiscount.Keys.ToList())
                if (Tags.Contains(key.ToLowerInvariant())) state.NextCardDiscount.Remove(key);
        }

        public override string ToString() => IsMutated ? $"{Id}+{string.Join("+", MutatedWith.Select(m => m.Id))}" : Id;
    }
}
