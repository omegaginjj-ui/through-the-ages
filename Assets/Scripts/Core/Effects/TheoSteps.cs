using System;
using System.Linq;
using TTA.Combat;
using UnityEngine;

namespace TTA.Effects
{
    [Serializable] public sealed class GainDivinity : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) => c.State.Divinity.Gain(c.State, Amount);
    }

    [Serializable] public sealed class GainDivinityNextTurn : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) => c.State.Divinity.PendingNextTurn += Amount;
    }

    [Serializable] public sealed class DealDamagePerDivinity : EffectStep
    {
        public int Per = 1;
        public override void Apply(EffectContext c) { int n = Per * c.State.Divinity.Value; if (n > 0) Hit(c, c.Target, n, null); }
    }

    [Serializable] public sealed class DealDamageAllPerDivinity : EffectStep
    {
        public int Per = 1;
        public override void Apply(EffectContext c) { int n = Per * c.State.Divinity.Value; if (n > 0) HitAll(c, n, null); }
    }

    /// <summary>"WhileDivinity N: AttackBonus M" (Unconquered Sun).</summary>
    [Serializable] public sealed class WhileDivinity : EffectStep
    {
        public int AtLeast = 5; public int AttackBonus;
        public override void Apply(EffectContext c)
        {
            int n = AtLeast;
            c.State.ConditionalAttackBonus.Add((s => s.Divinity.Value >= n || s.Divinity.Ascended, AttackBonus));
        }
    }

    [Serializable] public sealed class Ascend : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.Divinity.Ascend(c.State);
    }

    [Serializable] public sealed class AscensionLength : EffectStep
    {
        public int Extra = 1;
        public override void Apply(EffectContext c)
        {
            c.State.Divinity.AscensionLength += Extra;
            if (c.State.Divinity.Ascended) c.State.Divinity.AscendedTurnsLeft += Extra;
        }
    }

    [Serializable] public sealed class KeepHalfDivinityAfterAscend : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.Divinity.KeepHalfAfter = true;
    }

    [Serializable] public sealed class SummonShade : EffectStep
    {
        public int Damage = 3, Turns = 3;
        public override void Apply(EffectContext c) => c.State.Shades.Summon(Damage, Turns);
    }

    [Serializable] public sealed class ShadeBonus : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.Shades.Bonus += Amount;
    }

    /// <summary>"TrialDamageThisTurn N: step": checked at the end of your turn.</summary>
    [Serializable] public sealed class TrialDamageThisTurn : EffectStep
    {
        public int Damage;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c)
        {
            var s = c.State; var card = c.Card; int need = Damage; var step = Step;
            s.TurnEndChecks.Add(() =>
            {
                bool met = s.DamageDealtThisTurn >= need;
                s.Log(new CombatEvent(CombatEventKind.Trial, s.Player.Id, s.Player.Id, s.DamageDealtThisTurn, met ? "complete" : "failed"));
                if (met) step?.Apply(new EffectContext(s, card, s.Player, s.RandomEnemy()));
            });
        }
    }

    /// <summary>"If you lost no HP last turn" (the enemy turn before this one).</summary>
    [Serializable] public sealed class DealDamageIfUnhurt : EffectStep
    {
        public int Base, Boosted;
        public override void Apply(EffectContext c) => Hit(c, c.Target, c.State.HpLostLastTurn == 0 ? Boosted : Base, null);
    }

    [Serializable] public sealed class IfUnhurtLastTurn : EffectStep
    {
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) { if (c.State.HpLostLastTurn == 0) Step?.Apply(c); }
    }

    /// <summary>"If you lose no HP this turn": checked when the round ends, after the enemy turn.</summary>
    [Serializable] public sealed class IfUnhurtThisTurn : EffectStep
    {
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c)
        {
            var s = c.State; var card = c.Card; var step = Step;
            s.RoundEndChecks.Add(() => { if (s.HpLostThisTurn == 0) step?.Apply(new EffectContext(s, card, s.Player, null)); });
        }
    }

    [Serializable] public sealed class DealDamageIfNoGuard : EffectStep
    {
        public int Base, Boosted;
        public override void Apply(EffectContext c) => Hit(c, c.Target, c.Target != null && c.Target.Block == 0 ? Boosted : Base, null);
    }

    [Serializable] public sealed class DealDamageIfBelowHalf : EffectStep
    {
        public int Base, Boosted;
        public override void Apply(EffectContext c) => Hit(c, c.Target, c.Self.Hp * 2 < c.Self.MaxHp ? Boosted : Base, null);
    }

    [Serializable] public sealed class HealPerHit : EffectStep
    {
        public int PerHit = 1;
        public override void Apply(EffectContext c) { if (c.Hits > 0) c.State.Enqueue(new HealAction(c.Self, PerHit * c.Hits)); }
    }

    [Serializable] public sealed class HealFromDamage : EffectStep
    {
        public float Fraction = 0.5f;
        public override void Apply(EffectContext c) { int n = (int)Math.Floor(c.DamageDealt * Fraction); if (n > 0) c.State.Enqueue(new HealAction(c.Self, n)); }
    }

    [Serializable] public sealed class DealDamagePerHPLostFight : EffectStep
    {
        public float Per = 0.5f;
        public override void Apply(EffectContext c) { int n = (int)Math.Floor(c.State.HpLostFight * Per); if (n > 0) Hit(c, c.Target, n, null); }
    }

    [Serializable] public sealed class OnceDeathSave : EffectStep
    {
        public int Hp = 10;
        public override void Apply(EffectContext c) { c.State.DeathSaves = 1; c.State.DeathSaveHp = Hp; }
    }

    /// <summary>"OnKill: step": runs if this card has killed an enemy so far.</summary>
    [Serializable] public sealed class OnKill : EffectStep
    {
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) { if (c.State.Enemies.Count(e => e.IsDead) > c.DeadAtStart) Step?.Apply(c); }
    }

    [Serializable] public sealed class NextAttackBonus : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.NextAttackBonus += Amount;
    }

    [Serializable] public sealed class DrawNextTurn : EffectStep
    {
        public int Count = 1;
        public override void Apply(EffectContext c) => c.State.Enqueue(new DrawAction(Count) { Timing = ActionTiming.AfterTurns, Turns = 1 });
    }
}
