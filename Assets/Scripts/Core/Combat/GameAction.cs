using System;

namespace TTA.Combat
{
    /// <summary>
    /// When a queued action runs. Glitch's quickhack queue needs all three:
    /// instant hacks, hacks that replay every turn, and hacks that wait a turn.
    /// </summary>
    public enum ActionTiming { Now, EveryTurn, AfterTurns }

    public abstract class GameAction
    {
        public ActionTiming Timing = ActionTiming.Now;
        /// <summary>For AfterTurns: turns to wait. For EveryTurn: turns to repeat (0 = whole fight).</summary>
        public int Turns;

        public abstract void Resolve(CombatState state);

        /// <summary>A fresh copy, so a repeating action can run again without sharing state.</summary>
        public virtual GameAction Clone() => (GameAction)MemberwiseClone();
    }

    public sealed class DamageAction : GameAction
    {
        public readonly Combatant Source;
        public readonly Combatant Target;
        public readonly int BaseAmount;
        /// <summary>Fire, Water, Earth, Lightning... (null = plain). Reactions read this.</summary>
        public readonly string Element;
        /// <summary>Called with the HP actually lost, for "gain Guard equal to damage dealt" style cards.</summary>
        public Action<int> OnResolved;
        /// <summary>Damage made by a reaction: never reacts again.</summary>
        public bool IsReaction;
        /// <summary>Ignores Guard (Sabot Round).</summary>
        public bool Pierce;

        public DamageAction(Combatant source, Combatant target, int amount, string element = null)
        {
            Source = source; Target = target; BaseAmount = amount; Element = element;
        }

        public override void Resolve(CombatState state)
        {
            if (Target == null || Target.IsDead) return;
            int amount = BaseAmount;
            if (Source == state.Player && Target != state.Player)
            {
                int targeted = Target.GetStatus("Targeted");                  // Spotter Drone: next hit +N
                if (targeted > 0) { amount += targeted; Target.AddStatus("Targeted", -targeted); }
                if (Target.GetStatus("DoubleNextHit") > 0) { amount *= 2; Target.AddStatus("DoubleNextHit", -1); }
            }
            amount = state.Modifiers.ModifyDamage(Source, Target, amount);
            int blockBefore = Target.Block;
            int lost = Pierce ? Target.LoseHp(amount) : Target.TakeDamage(amount);
            if (Target == state.Player) state.GuardLostThisRound += blockBefore - Target.Block;
            else if (Source == state.Player) state.DamageDealtThisTurn += amount;
            if (Target == state.Player && Target.IsDead && state.DeathSaves > 0) { state.DeathSaves = 0; Target.Revive(state.DeathSaveHp); }
            if (Target == state.Player && Source != null) { state.HitThisRound = true; state.NotePlayerHpLost(lost); }
            state.Log(new CombatEvent(CombatEventKind.Damage, Source?.Id, Target.Id, lost, Element));
            OnResolved?.Invoke(lost);
            if (!IsReaction && Target != state.Player && !Target.IsDead) state.Reactions.OnElementHit(state, Source, Target, Element);
            state.Hooks.RaiseDamageDealt(state, Source, Target, lost);
            if (Target.IsDead)
            {
                state.Log(new CombatEvent(CombatEventKind.Death, Source?.Id, Target.Id, 0));
                if (Target != state.Player) state.Hooks.RaiseEnemyDied(state, Target);
            }
        }
    }

    public sealed class BlockAction : GameAction
    {
        public readonly Combatant Target;
        public readonly int Amount;

        public BlockAction(Combatant target, int amount) { Target = target; Amount = amount; }

        public override void Resolve(CombatState state)
        {
            int amount = state.Modifiers.ModifyBlock(Target, Amount);
            Target.GainBlock(amount);
            state.Log(new CombatEvent(CombatEventKind.Block, Target.Id, Target.Id, amount));
        }
    }

    public sealed class StatusAction : GameAction
    {
        public readonly Combatant Source;
        public readonly Combatant Target;
        public readonly string Status;
        public readonly int Stacks;
        public bool IsReaction;

        public StatusAction(Combatant source, Combatant target, string status, int stacks)
        {
            Source = source; Target = target; Status = status; Stacks = stacks;
        }

        public override void Resolve(CombatState state)
        {
            if (Target == null || Target.IsDead) return;
            if (!IsReaction && Stacks > 0 && state.Reactions.OnMarkApplied(state, Source, Target, Status)) return;
            Target.AddStatus(Status, Stacks);
            state.Log(new CombatEvent(CombatEventKind.Status, Source?.Id, Target.Id, Stacks, Status));
            state.Hooks.RaiseStatusApplied(state, Source, Target, Status, Stacks);
        }
    }

    public sealed class DrawAction : GameAction
    {
        public readonly int Count;
        public DrawAction(int count) { Count = count; }

        public override void Resolve(CombatState state)
        {
            int drawn = state.Deck.Draw(Count, state.ShuffleRng);
            state.Log(new CombatEvent(CombatEventKind.Draw, state.Player.Id, state.Player.Id, drawn));
        }
    }

    public sealed class HealAction : GameAction
    {
        public readonly Combatant Target;
        public readonly int Amount;
        public HealAction(Combatant target, int amount) { Target = target; Amount = amount; }

        public override void Resolve(CombatState state)
        {
            Target.Heal(Amount);
            state.Log(new CombatEvent(CombatEventKind.Heal, Target.Id, Target.Id, Amount));
        }
    }

    public sealed class EnergyAction : GameAction
    {
        public readonly int Amount;
        public EnergyAction(int amount) { Amount = amount; }

        public override void Resolve(CombatState state)
        {
            state.Energy = Math.Max(0, state.Energy + Amount);
            state.Log(new CombatEvent(CombatEventKind.Energy, state.Player.Id, state.Player.Id, Amount));
        }
    }
}
