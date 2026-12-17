using System;
using TTA.Cards;
using TTA.Combat;
using UnityEngine;

namespace TTA.Effects
{
    public enum TriggerKind { TurnStart, TurnEnd, PlayCard, PlayCost0, ApplyStatus, HackFire, Snap, LoseHp, Mount, SpendCells, Hit, HitWithGuard, AttackedOnce, GainDivinity, Ascend, EnemyDeathThisTurn }

    /// <summary>
    /// "On...:" in the sheet. Playing the card (usually a power) starts listening for the rest of the fight;
    /// each time the event fires, the inner step runs with a fresh context.
    /// </summary>
    [Serializable]
    public sealed class OnTrigger : EffectStep
    {
        public TriggerKind When;
        [Tooltip("For ApplyStatus: which status (e.g. Burn)")]
        public string Status;
        [SerializeReference] public EffectStep Step;

        public override void Apply(EffectContext c)
        {
            var state = c.State; var card = c.Card; var self = c.Self; var install = c.Install;
            install?.Triggered.Add(Step);
            void Run(Combatant target, MountedGun gun = null)
            {
                if (install != null && !install.Active) return;      // burnt out or replaced
                int times = install != null && state.Installs.TriggersTwice ? 2 : 1;
                for (int i = 0; i < times; i++)
                {
                    var ctx = new EffectContext(state, card, self, target) { Gun = gun };
                    Step?.Apply(ctx);
                }
            }

            switch (When)
            {
                case TriggerKind.TurnStart: state.Hooks.TurnStarted += s => Run(null); break;
                case TriggerKind.TurnEnd: state.Hooks.TurnEnded += s => Run(null); break;
                case TriggerKind.PlayCard:
                    state.Hooks.CardPlayed += (s, played) => { if (played != card) Run(s.RandomEnemy()); };
                    break;
                case TriggerKind.PlayCost0:
                    state.Hooks.CardPlayed += (s, played) => { if (played != card && played.BaseCost == 0) Run(s.RandomEnemy()); };
                    break;
                case TriggerKind.HackFire: state.Hooks.HackFired += (s, h) => Run(h.Target); break;
                case TriggerKind.Snap: state.Hooks.Snapped += s => Run(null); break;
                case TriggerKind.LoseHp: state.Hooks.PlayerLostHp += (s, n) => Run(null); break;
                case TriggerKind.Mount: state.Hooks.GunMounted += (s, g) => Run(g.Target, g); break;
                case TriggerKind.SpendCells: state.Hooks.CellsSpent += (s, n) => Run(null); break;
                case TriggerKind.Hit: state.Hooks.PlayerHit += (s, e, guard) => Run(e); break;
                case TriggerKind.HitWithGuard: state.Hooks.PlayerHit += (s, e, guard) => { if (guard) Run(e); }; break;
                case TriggerKind.AttackedOnce:
                {
                    int turn = state.Turn; bool done = false;           // this turn (and the enemy turn after it) only
                    state.Hooks.PlayerHit += (s, e, guard) => { if (!done && s.Turn == turn) { done = true; Run(e); } };
                    break;
                }
                case TriggerKind.GainDivinity: state.Hooks.DivinityGained += (s, n) => Run(null); break;
                case TriggerKind.Ascend: state.Hooks.Ascended += s => Run(null); break;
                case TriggerKind.EnemyDeathThisTurn:
                {
                    int turn = state.Turn;
                    state.Hooks.EnemyDied += (s, e) => { if (s.Turn == turn) Run(s.RandomEnemy()); };
                    break;
                }
                case TriggerKind.ApplyStatus:
                    state.Hooks.StatusApplied += (s, src, dst, status, stacks) =>
                    {
                        if (src == self && dst != self && status == Status) Run(dst);
                    };
                    break;
            }
        }
    }

    /// <summary>Ashen Crown: whenever you apply the status, apply Bonus more. Used inside OnTrigger ApplyStatus.</summary>
    [Serializable]
    public sealed class AddStatusBonus : EffectStep
    {
        public string Status; public int Bonus = 1;
        public override void Apply(EffectContext c)
        {
            // Applied directly (not queued as a StatusAction) so it can't trigger itself again.
            if (c.Target != null && !c.Target.IsDead) c.Target.AddStatus(Status, Bonus);
        }
    }
}
