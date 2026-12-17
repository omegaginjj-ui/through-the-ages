using System.Collections.Generic;
using TTA.Cards;
using UnityEngine;

namespace TTA.Combat
{
    /// <summary>
    /// Cards enemies put in your deck (How to use row 71). Built in code, removed after the fight.
    /// Ash: unplayable; in hand at end of turn = take 2 damage and it Exhausts. Brine: unplayable, stays.
    /// Ink: costs 1, Exhaust, does nothing.
    /// </summary>
    public static class StatusCards
    {
        public const string Unplayable = "Unplayable";
        public const string AshId = "status.ash";
        public const int AshDamage = 2;
        static readonly Dictionary<string, CardDefinition> defs = new Dictionary<string, CardDefinition>();
        static int nextUid = -1000;

        public static CardDefinition Get(string name)
        {
            if (defs.TryGetValue(name, out var d)) return d;
            d = ScriptableObject.CreateInstance<CardDefinition>();
            d.Id = "status." + name.ToLowerInvariant();
            d.DisplayName = name;
            d.Playstyle = "status";
            d.Type = CardType.Skill;
            d.Target = CardTarget.Self;
            switch (name)
            {
                case "Ash": d.Keywords.Add(Unplayable); d.Text = "Unplayable. If this is in your hand at the end of your turn, take 2 damage and Exhaust it."; break;
                case "Brine": d.Keywords.Add(Unplayable); d.Text = "Unplayable."; break;
                case "Ink": d.Cost = 1; d.Keywords.Add("Exhaust"); d.Text = "Exhaust. Does nothing."; break;
                default: d.Keywords.Add(Unplayable); d.Text = name; break;
            }
            defs[name] = d;
            return d;
        }

        public static CardInstance Make(string name) => new CardInstance(nextUid--, Get(name));
        public static bool IsUnplayable(CardInstance c) => c.Definition.Keywords.Contains(Unplayable);
    }
}
