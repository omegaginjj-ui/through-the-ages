using System;
using System.Linq;
using TTA.Combat;
using UnityEngine;

namespace TTA.Effects
{
    /// <summary>"OnReaction: Step": runs the step if this card has caused a reaction so far.</summary>
    [Serializable] public sealed class OnReaction : EffectStep
    {
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) { if (c.State.Reactions.ThisCard > 0) Step?.Apply(c); }
    }

    /// <summary>
    /// Chain Spark: replays the card's earlier steps on the next enemy. Keeps going while each
    /// replay causes a new reaction, and never hits the same enemy twice.
    /// </summary>
    [Serializable] public sealed class RepeatOnNext : EffectStep
    {
        public override void Apply(EffectContext c)
        {
            var before = c.Steps.Take(c.StepIndex).ToList();
            var hit = new System.Collections.Generic.HashSet<Combatant> { c.Target };
            var original = c.Target;
            while (!c.State.IsOver)
            {
                var next = c.State.LivingEnemies.FirstOrDefault(e => !hit.Contains(e));
                if (next == null) break;
                hit.Add(next);
                int reactions = c.State.Reactions.ThisCard;
                c.Target = next;
                foreach (var step in before) { step?.Apply(c); c.State.Queue.ResolveAll(c.State); }
                if (c.State.Reactions.ThisCard == reactions) break;
            }
            c.Target = original;
        }
    }

    [Serializable] public sealed class DrawPerReaction : EffectStep
    {
        public int PerReaction = 1;
        public override void Apply(EffectContext c)
        {
            int n = PerReaction * c.State.Reactions.ThisCard;
            if (n > 0) c.State.Enqueue(new DrawAction(n));
        }
    }

    [Serializable] public sealed class NextCardAllReactions : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.Reactions.NextCardAllReactions = true;
    }

    [Serializable] public sealed class RetainGuard : EffectStep
    {
        public int UpTo;
        public override void Apply(EffectContext c) => c.State.RetainGuardNextTurn = Math.Max(c.State.RetainGuardNextTurn, UpTo);
    }

    [Serializable] public sealed class SetGuardDecay : EffectStep
    {
        public string Mode = "Half";
        public override void Apply(EffectContext c) => c.State.GuardDecaysHalf = Mode.Equals("Half", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Cost floor (Sunforge never drops below N). Applied after every other cost change.</summary>
    [Serializable] public sealed class MinCost : EffectStep
    {
        public int Floor;
        public override void Apply(EffectContext c) { }
    }
}
