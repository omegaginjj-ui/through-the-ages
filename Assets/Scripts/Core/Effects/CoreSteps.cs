using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Combat;
using UnityEngine;

namespace TTA.Effects
{
    // ---------- Damage ----------

    [Serializable] public sealed class DealDamage : EffectStep
    {
        public int Amount; public string Element;
        public override void Apply(EffectContext c) => Hit(c, c.Target, Amount, Element);
    }

    [Serializable] public sealed class DealDamageAll : EffectStep
    {
        public int Amount; public string Element;
        public override void Apply(EffectContext c) => HitAll(c, Amount, Element);
    }

    [Serializable] public sealed class DealDamageRandom : EffectStep
    {
        public int Amount; public string Element;
        public override void Apply(EffectContext c)
        {
            var pick = c.State.RandomEnemy();
            if (c.InSequence) c.Target = pick;   // "DealDamageRandom 2 Fire + ApplyStatus Burn 1" hits one enemy
            Hit(c, pick, Amount, Element);
        }
    }

    [Serializable] public sealed class DealDamageOthers : EffectStep
    {
        public int Amount; public string Element;
        [Tooltip("0 = every other enemy")] public int Max;
        public override void Apply(EffectContext c)
        {
            var others = c.LivingEnemies.Where(e => e != c.Target).ToList();
            if (Max > 0) others = others.Take(Max).ToList();
            foreach (var e in others) Hit(c, e, Amount, Element);
        }
    }

    /// <summary>Chain: hits the target, then every other enemy in order.</summary>
    [Serializable] public sealed class DealDamageChain : EffectStep
    {
        public int Amount; public string Element;
        public override void Apply(EffectContext c)
        {
            Hit(c, c.Target, Amount, Element);
            foreach (var e in c.LivingEnemies.Where(e => e != c.Target).ToList()) Hit(c, e, Amount, Element);
        }
    }

    [Serializable] public sealed class DealDamageAllPerSpent : EffectStep
    {
        public int PerPip; public string Element;
        public override void Apply(EffectContext c) { if (c.LastSpent > 0) HitAll(c, PerPip * c.LastSpent, Element); }
    }

    [Serializable] public sealed class DealDamagePerConsumed : EffectStep
    {
        public int PerStack; public string Element;
        public override void Apply(EffectContext c) { if (c.LastConsumed > 0) Hit(c, c.Target, PerStack * c.LastConsumed, Element); }
    }

    [Serializable] public sealed class DealDamagePerPip : EffectStep
    {
        public string PipElement = "Any"; public int PerPip; public string Element;
        public override void Apply(EffectContext c) => Hit(c, c.Target, PerPip * c.State.Pips.Count(PipElement), Element);
    }

    [Serializable] public sealed class DealDamagePerCardsPlayed : EffectStep
    {
        public int PerCard; public string Element;
        public override void Apply(EffectContext c) => Hit(c, c.Target, PerCard * c.State.CardsPlayedThisTurn, Element);
    }

    /// <summary>Base damage, or Boosted if at least Threshold cards were played this turn (this one included).</summary>
    [Serializable] public sealed class DealDamageIfCardsPlayed : EffectStep
    {
        public int Base; public int Boosted; public int Threshold; public string Element;
        public override void Apply(EffectContext c) =>
            Hit(c, c.Target, c.State.CardsPlayedThisTurn >= Threshold ? Boosted : Base, Element);
    }

    [Serializable] public sealed class DealDamageAllFromGuard : EffectStep
    {
        public float Fraction = 0.5f; public string Element;
        public override void Apply(EffectContext c) => HitAll(c, (int)Math.Floor(c.Self.Block * Fraction), Element);
    }

    // ---------- Statuses ----------

    [Serializable] public sealed class ApplyStatus : EffectStep
    {
        public string Status; public int Stacks = 1;
        public override void Apply(EffectContext c)
        {
            if (c.Target != null) c.State.Enqueue(new StatusAction(c.Self, c.Target, Status, Stacks));
        }
    }

    [Serializable] public sealed class ApplyStatusAll : EffectStep
    {
        public string Status; public int Stacks = 1;
        public override void Apply(EffectContext c)
        {
            foreach (var e in c.LivingEnemies.ToList()) c.State.Enqueue(new StatusAction(c.Self, e, Status, Stacks));
        }
    }

    [Serializable] public sealed class ApplyStatusSelf : EffectStep
    {
        public string Status; public int Stacks = 1;
        public override void Apply(EffectContext c) => c.State.Enqueue(new StatusAction(c.Self, c.Self, Status, Stacks));
    }

    [Serializable] public sealed class MultiplyStatus : EffectStep
    {
        public string Status; public int Factor = 2;
        public override void Apply(EffectContext c)
        {
            int now = c.Target?.GetStatus(Status) ?? 0;
            if (now > 0) c.State.Enqueue(new StatusAction(c.Self, c.Target, Status, now * (Factor - 1)));
        }
    }

    [Serializable] public sealed class ConsumeStatus : EffectStep
    {
        public string Status;
        public override void Apply(EffectContext c)
        {
            c.LastConsumed = c.Target?.GetStatus(Status) ?? 0;
            if (c.LastConsumed > 0) c.Target.AddStatus(Status, -c.LastConsumed);
        }
    }

    // ---------- Guard, cards, energy ----------

    [Serializable] public sealed class GainGuard : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.Enqueue(new BlockAction(c.Self, Amount));
    }

    [Serializable] public sealed class GainGuardPerPip : EffectStep
    {
        public string PipElement; public int PerPip = 1;
        public override void Apply(EffectContext c)
        {
            int n = c.State.Pips.Count(PipElement) * PerPip;
            if (n > 0) c.State.Enqueue(new BlockAction(c.Self, n));
        }
    }

    [Serializable] public sealed class GainGuardFromDamage : EffectStep
    {
        public float Fraction = 0.5f;
        public override void Apply(EffectContext c)
        {
            int n = (int)Math.Floor(c.DamageDealt * Fraction);
            if (n > 0) c.State.Enqueue(new BlockAction(c.Self, n));
        }
    }

    [Serializable] public sealed class Draw : EffectStep
    {
        public int Count = 1;
        public override void Apply(EffectContext c) => c.State.Enqueue(new DrawAction(Count));
    }

    [Serializable] public sealed class Heal : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.Enqueue(new HealAction(c.Self, Amount));
    }

    [Serializable] public sealed class GainEnergyNextTurn : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) =>
            c.State.Enqueue(new EnergyAction(Amount) { Timing = ActionTiming.AfterTurns, Turns = 1 });
    }

    [Serializable] public sealed class DiscountNext : EffectStep
    {
        public string Tag; public int Amount = 1;
        public override void Apply(EffectContext c)
        {
            c.State.NextCardDiscount.TryGetValue(Tag, out int had);
            c.State.NextCardDiscount[Tag] = had + Amount;
        }
    }

    // ---------- Pips (Lyra) ----------

    [Serializable] public sealed class AddPip : EffectStep
    {
        public string Element; public int Amount = 1;
        public override void Apply(EffectContext c) => c.State.Pips.Add(Element, Amount);
    }

    [Serializable] public sealed class SpendPips : EffectStep
    {
        public string Element = "Any";
        public override void Apply(EffectContext c) => c.LastSpent = c.State.Pips.SpendAll(Element);
    }

    [Serializable] public sealed class PreventFade : EffectStep
    {
        public string Element;
        public override void Apply(EffectContext c) => c.State.Pips.NoFadeThisTurn.Add(Element);
    }

    [Serializable] public sealed class PreventFadePermanent : EffectStep
    {
        public string Element;
        public override void Apply(EffectContext c) => c.State.Pips.NeverFade.Add(Element);
    }

    [Serializable] public sealed class CostReducePerPip : EffectStep, ICostRule
    {
        public string Element; public int PerPip = 1;
        [Tooltip("Never reduces below this (sheet: Min N)")] public int Min;
        public override void Apply(EffectContext c) { }
        public int ModifyCost(CombatState s, int cost) => cost <= Min ? cost : Math.Max(Min, cost - s.Pips.Count(Element) * PerPip);
    }

    [Serializable] public sealed class CostZeroIfPips : EffectStep, ICostRule
    {
        public string Element; public int AtLeast = 1;
        public override void Apply(EffectContext c) { }
        public int ModifyCost(CombatState s, int cost) => s.Pips.Count(Element) >= AtLeast ? 0 : cost;
    }

    // ---------- Control flow ----------

    public enum RepeatExtra { None, PerGun, PerThreeDivinity }

    [Serializable] public sealed class Repeat : EffectStep
    {
        public int Times = 2;
        [Tooltip("Repeat 3+Guns: / Repeat 3+DivinityDiv3:")] public RepeatExtra Extra;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c)
        {
            int times = Times + (Extra == RepeatExtra.PerGun ? c.State.Guns.Guns.Count : Extra == RepeatExtra.PerThreeDivinity ? c.State.Divinity.Value / 3 : 0);
            for (int i = 0; i < times && !c.State.IsOver; i++)
            {
                Step?.Apply(c);
                c.State.Queue.ResolveAll(c.State);
            }
        }
    }

    /// <summary>"A + B": several steps as one, sharing a target. The card's own target is restored after.</summary>
    [Serializable] public sealed class Sequence : EffectStep
    {
        [SerializeReference] public List<EffectStep> Steps = new List<EffectStep>();
        public override void Apply(EffectContext c)
        {
            var target = c.Target; bool was = c.InSequence;
            c.InSequence = true;
            foreach (var step in Steps) { step?.Apply(c); c.State.Queue.ResolveAll(c.State); }
            c.InSequence = was; c.Target = target;
        }
    }

    [Serializable] public sealed class IfStatus : EffectStep
    {
        public string Status;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) { if ((c.Target?.GetStatus(Status) ?? 0) > 0) Step?.Apply(c); }
    }

    [Serializable] public sealed class IfPip : EffectStep
    {
        public string Element; public int AtLeast = 1;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) { if (c.State.Pips.Count(Element) >= AtLeast) Step?.Apply(c); }
    }

    [Serializable] public sealed class ByHighestPip : EffectStep
    {
        [Serializable] public sealed class Branch
        {
            public string Element;
            [SerializeReference] public EffectStep Step;
        }
        public List<Branch> Branches = new List<Branch>();

        public override void Apply(EffectContext c)
        {
            var top = c.State.Pips.Highest() ?? "None";   // "None=" branch: no pips held
            Branches.FirstOrDefault(b => b.Element == top)?.Step?.Apply(c);
        }
    }
}
