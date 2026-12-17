using System;
using System.Collections.Generic;
using System.Linq;

namespace TTA.Combat
{
    /// <summary>
    /// Lyra's elemental reactions (Game Design rules, How to use tab).
    /// Each element has a mark: Fire = Burn, Water = Soaked, Earth = Grounded, Lightning = Charged.
    /// An elemental hit (or a mark being applied) on an enemy that carries a mark of a different
    /// element triggers that pair's reaction and uses the old mark up (Burn is halved, rounding down). A hit that doesn't react
    /// leaves its own mark (1 stack) if the enemy doesn't have it yet.
    /// Reaction damage never triggers another reaction.
    /// </summary>
    public sealed class ReactionRules
    {
        public enum BurnUse { Remove, Halve }

        public const string Burn = "Burn", Soaked = "Soaked", Grounded = "Grounded", Charged = "Charged";
        public const string Steamed = "Steamed", Mired = "Mired", Shattered = "Shattered";

        public static readonly Dictionary<string, string> MarkOf = new Dictionary<string, string>
        {
            ["Fire"] = Burn, ["Water"] = Soaked, ["Earth"] = Grounded, ["Lightning"] = Charged,
        };
        public static readonly Dictionary<string, string> ElementOf = MarkOf.ToDictionary(kv => kv.Value, kv => kv.Key);

        /// <summary>What a reaction does to Burn: halve it, rounding down (Game Design, after Balance report 1).</summary>
        public BurnUse BurnOnReaction = BurnUse.Halve;
        /// <summary>Elemental hits leave their mark. Balance proposes off (marks only from cards that apply them); waiting on Game Design.</summary>
        public bool HitsLeaveMarks = true;
        /// <summary>Reaction numbers (Game Design owns them; Balance tunes them).</summary>
        public int MagmaDamage = 6, MagmaBurn = 3, ThunderfireDamage = 10, StormwaterDamage = 5;
        /// <summary>Set by Elemental Convergence: the next card triggers every reaction it can.</summary>
        public bool NextCardAllReactions;
        internal bool AllReactionsThisCard;

        /// <summary>Reactions caused by the card being played right now (Thunderclap, Chain Spark).</summary>
        public int ThisCard;

        public static string ReactionName(string a, string b)
        {
            var pair = new HashSet<string> { a, b };
            if (pair.SetEquals(new[] { "Fire", "Water" })) return "Steam";
            if (pair.SetEquals(new[] { "Fire", "Earth" })) return "Magma";
            if (pair.SetEquals(new[] { "Fire", "Lightning" })) return "Thunderfire";
            if (pair.SetEquals(new[] { "Water", "Earth" })) return "Mire";
            if (pair.SetEquals(new[] { "Water", "Lightning" })) return "Stormwater";
            if (pair.SetEquals(new[] { "Earth", "Lightning" })) return "Shatter";
            return null;
        }

        /// <summary>Called after an elemental hit lands. Returns true if a reaction happened.</summary>
        internal bool OnElementHit(CombatState s, Combatant source, Combatant target, string element)
        {
            if (element == null || !MarkOf.ContainsKey(element) || target == null || target.IsDead) return false;
            if (TryReact(s, source, target, element)) return true;
            if (HitsLeaveMarks && target.GetStatus(MarkOf[element]) == 0) target.AddStatus(MarkOf[element], 1);
            return false;
        }

        /// <summary>
        /// Called before a mark status is applied. Returns true if it reacted instead
        /// (the new mark is then used up and not applied).
        /// </summary>
        internal bool OnMarkApplied(CombatState s, Combatant source, Combatant target, string status)
        {
            if (!ElementOf.TryGetValue(status, out var element) || target == null || target == s.Player) return false;
            return TryReact(s, source, target, element);
        }

        private bool TryReact(CombatState s, Combatant source, Combatant target, string element)
        {
            var others = ElementOf.Where(kv => kv.Value != element && target.GetStatus(kv.Key) > 0).Select(kv => kv.Value).ToList();
            if (others.Count == 0) return false;
            if (!AllReactionsThisCard) others = others.Take(1).ToList();   // oldest-listed mark first: Burn, Soaked, Grounded, Charged
            foreach (var other in others)
            {
                UseMark(target, MarkOf[other]);
                Fire(s, source, target, ReactionName(element, other));
            }
            return true;
        }

        private void UseMark(Combatant target, string mark)
        {
            int stacks = target.GetStatus(mark);
            int remove = mark == Burn && BurnOnReaction == BurnUse.Halve ? stacks - stacks / 2 : stacks;
            target.AddStatus(mark, -remove);
        }

        private void Fire(CombatState s, Combatant source, Combatant target, string reaction)
        {
            ThisCard++;
            s.Log(new CombatEvent(CombatEventKind.Reaction, source?.Id, target.Id, 0, reaction));
            switch (reaction)
            {
                case "Steam": target.AddStatus(Steamed, 2); break;                   // deals 25% less for 2 turns
                case "Magma":
                    s.Queue.EnqueueFront(new StatusAction(source, target, Burn, MagmaBurn) { IsReaction = true });
                    s.Queue.EnqueueFront(new DamageAction(source, target, MagmaDamage, "Fire") { IsReaction = true });
                    break;
                case "Thunderfire": s.Queue.EnqueueFront(new DamageAction(source, target, ThunderfireDamage, null) { IsReaction = true }); break;
                case "Mire": target.AddStatus(Mired, 1); break;                      // next attack deals half
                case "Stormwater":
                    foreach (var e in s.LivingEnemies.Where(e => e.GetStatus(Soaked) > 0 || e == target).ToList())
                        s.Queue.EnqueueFront(new DamageAction(source, e, StormwaterDamage, "Lightning") { IsReaction = true });
                    break;
                case "Shatter": target.AddStatus(Shattered, 2); break;               // takes 50% more for 2 turns
            }
            s.Hooks.RaiseReaction(s, source, target, reaction);
        }

        /// <summary>Built-in damage modifiers for reaction statuses.</summary>
        internal static void Install(CombatModifiers m)
        {
            m.Damage.Add((src, dst, amount) => dst != null && dst.GetStatus(Shattered) > 0 ? (int)Math.Floor(amount * 1.5) : amount);
            m.Damage.Add((src, dst, amount) => src != null && src.GetStatus(Steamed) > 0 ? (int)Math.Floor(amount * 0.75) : amount);
        }
    }
}
