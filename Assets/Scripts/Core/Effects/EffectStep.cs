using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Combat;

namespace TTA.Effects
{
    /// <summary>What a step needs while a card resolves. Also carries results between steps.</summary>
    public sealed class EffectContext
    {
        public readonly CombatState State;
        public readonly CardInstance Card;
        public readonly Combatant Self;
        public Combatant Target;

        /// <summary>Pips spent by the last SpendPips step.</summary>
        public int LastSpent;
        /// <summary>Stacks removed by the last ConsumeStatus step.</summary>
        public int LastConsumed;
        /// <summary>HP lost by enemies from this card so far.</summary>
        public int DamageDealt;
        /// <summary>The card's steps and which one is running (RepeatOnNext replays the ones before it).</summary>
        public System.Collections.Generic.IReadOnlyList<EffectStep> Steps = new EffectStep[0];
        public int StepIndex;
        /// <summary>Inside an "A + B" sequence: a random hit retargets the rest of it.</summary>
        public bool InSequence;
        /// <summary>Set while an Install: step runs, so bonuses and triggers belong to that cyberware.</summary>
        public Installed Install;
        public int RageAtStart;
        /// <summary>The gun an OnMount: trigger is about (Gun Kata).</summary>
        public MountedGun Gun;
        /// <summary>Hits this card has made (Mourning Wail) and enemies dead when it started (OnKill).</summary>
        public int Hits;
        public readonly int DeadAtStart;
        public bool RageUsed;
        /// <summary>Rage this card spent; only that much is removed afterwards, so Rage gained by the card stays.</summary>
        public int RageSpent;

        public EffectContext(CombatState state, CardInstance card, Combatant self, Combatant target)
        {
            State = state; Card = card; Self = self; Target = target;
            DeadAtStart = state.Enemies.Count(e => e.IsDead);
        }

        public IEnumerable<Combatant> LivingEnemies => State.LivingEnemies;
    }

    /// <summary>
    /// One line of card behaviour, e.g. "DealDamage 6 Fire". Serialized with [SerializeReference],
    /// so every subclass must be [Serializable] with a parameterless constructor.
    /// Steps enqueue GameActions; they don't change HP or statuses themselves.
    /// </summary>
    [Serializable]
    public abstract class EffectStep
    {
        public abstract void Apply(EffectContext ctx);

        protected static void Hit(EffectContext ctx, Combatant target, int amount, string element)
        {
            if (target == null || target.IsDead) return;
            var s = ctx.State;
            if (ctx.Card != null && ctx.Card.Definition.Type == Cards.CardType.Attack && ctx.Self == s.Player)
            {
                amount += s.AttackBonus + s.Installs.AttackBonus + (s.Divinity.Ascended ? DivinityTrack.AscendAttackBonus : 0);
                foreach (var (when, bonus) in s.ConditionalAttackBonus) if (when(s)) amount += bonus;
                if (!ctx.RageUsed)
                {
                    ctx.RageUsed = true;                       // Rage and "add HP lost" land on the card's first hit
                    amount += s.Rage;
                    ctx.RageSpent = s.Rage;
                    if (s.NextAttackAddsHpLost) { amount += s.HpLostThisTurn; s.NextAttackAddsHpLost = false; }
                    amount += s.NextAttackBonus; s.NextAttackBonus = 0;
                }
                if (s.Player.GetStatus(CombatState.Sapped) > 0) amount = (int)Math.Floor(amount * 0.75);   // Sapped: attacks deal 25% less
            }
            ctx.Hits++;
            s.Enqueue(new DamageAction(ctx.Self, target, amount, element) { OnResolved = lost => ctx.DamageDealt += lost });
        }

        protected static void HitAll(EffectContext ctx, int amount, string element)
        {
            foreach (var e in ctx.LivingEnemies.ToList()) Hit(ctx, e, amount, element);
        }
    }

    /// <summary>Steps that change what the card costs while it sits in hand.</summary>
    public interface ICostRule
    {
        int ModifyCost(CombatState state, int cost);
    }

    /// <summary>
    /// A step the parser did not recognise. Kept (not dropped) so the text survives a re-import,
    /// and warns when played so missing rules are easy to spot in playtests.
    /// </summary>
    [Serializable]
    public sealed class UnknownStep : EffectStep
    {
        public string Raw;
        public UnknownStep() { }
        public UnknownStep(string raw) { Raw = raw; }

        public override void Apply(EffectContext ctx) =>
            UnityEngine.Debug.LogWarning($"[{ctx.Card?.Id}] effect step not built yet: {Raw}");
    }
}
