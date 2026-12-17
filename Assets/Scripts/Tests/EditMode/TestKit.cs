using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Combat;
using TTA.Effects;
using TTA.Run;
using UnityEngine;

namespace TTA.Tests
{
    /// <summary>Builds cards and fights straight from sheet-style effects text.</summary>
    public static class TestKit
    {
        private static int nextUid = 1;

        public static CardDefinition Card(string id, int cost, string effects, CardType type = CardType.Attack, params string[] tags)
        {
            var def = ScriptableObject.CreateInstance<CardDefinition>();
            def.Id = id; def.Cost = cost; def.Type = type; def.EffectsSource = effects;
            def.Tags = tags.ToList();
            def.Effects = EffectParser.Parse(effects).Steps;
            return def;
        }

        public static CardInstance Instance(CardDefinition def) => new CardInstance(nextUid++, def);

        public static CombatState Fight(ulong seed, int enemies, params CardDefinition[] deck)
        {
            var foes = Enumerable.Range(0, enemies).Select(i => new Combatant("enemy" + i, 50));
            var cards = deck.Select(Instance).ToList();
            return new CombatState(new Combatant("lyra", 70), foes, cards, new RunRandom(seed));
        }

        /// <summary>Puts a fresh copy of the card in hand and plays it.</summary>
        public static bool Play(CombatState s, CardDefinition def, Combatant target = null)
        {
            var c = Instance(def);
            s.Deck.Hand.Add(c);
            return s.PlayCard(c, target ?? s.Enemies[0]);
        }
    }
}
