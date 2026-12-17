using System;
using System.Collections.Generic;

namespace TTA.Combat
{
    /// <summary>
    /// Events that statuses, relics and powers listen to. Listeners enqueue actions;
    /// they never change state directly, so ordering stays in the queue.
    /// </summary>
    public sealed class CombatHooks
    {
        public event Action<CombatState> TurnStarted;
        public event Action<CombatState> TurnEnded;
        public event Action<CombatState, Cards.CardInstance> CardPlayed;
        public event Action<CombatState, Combatant, Combatant, int> DamageDealt;
        public event Action<CombatState, Combatant, Combatant, string, int> StatusApplied;
        public event Action<CombatState, Combatant, Combatant, string> ReactionTriggered;
        public event Action<CombatState, Hack> HackFired;
        public event Action<CombatState> Snapped;
        public event Action<CombatState, int> PlayerLostHp;
        public event Action<CombatState, int> CellsSpent;
        public event Action<CombatState, MountedGun> GunMounted;
        /// <summary>An enemy hit the player: attacker, whether the player had Guard.</summary>
        public event Action<CombatState, Combatant, bool> PlayerHit;
        public event Action<CombatState, Combatant> EnemyDied;
        public event Action<CombatState, int> DivinityGained;
        public event Action<CombatState> Ascended;

        public void RaiseTurnStarted(CombatState s) => TurnStarted?.Invoke(s);
        public void RaiseTurnEnded(CombatState s) => TurnEnded?.Invoke(s);
        public void RaiseCardPlayed(CombatState s, Cards.CardInstance c) => CardPlayed?.Invoke(s, c);
        public void RaiseDamageDealt(CombatState s, Combatant src, Combatant dst, int amount) => DamageDealt?.Invoke(s, src, dst, amount);
        public void RaiseReaction(CombatState s, Combatant src, Combatant dst, string reaction) => ReactionTriggered?.Invoke(s, src, dst, reaction);
        public void RaiseHackFired(CombatState s, Hack h) => HackFired?.Invoke(s, h);
        public void RaiseSnap(CombatState s) => Snapped?.Invoke(s);
        public void RaisePlayerLostHp(CombatState s, int amount) => PlayerLostHp?.Invoke(s, amount);
        public void RaiseCellsSpent(CombatState s, int n) => CellsSpent?.Invoke(s, n);
        public void RaiseGunMounted(CombatState s, MountedGun g) => GunMounted?.Invoke(s, g);
        public void RaisePlayerHit(CombatState s, Combatant attacker, bool hadGuard) => PlayerHit?.Invoke(s, attacker, hadGuard);
        public void RaiseEnemyDied(CombatState s, Combatant e) => EnemyDied?.Invoke(s, e);
        public void RaiseDivinityGained(CombatState s, int n) => DivinityGained?.Invoke(s, n);
        public void RaiseAscended(CombatState s) => Ascended?.Invoke(s);
        public void RaiseStatusApplied(CombatState s, Combatant src, Combatant dst, string status, int stacks) => StatusApplied?.Invoke(s, src, dst, status, stacks);
    }

    /// <summary>
    /// Ordered number modifiers (relics, statuses, difficulty). Each one gets the running value.
    /// </summary>
    public sealed class CombatModifiers
    {
        public delegate int DamageModifier(Combatant source, Combatant target, int amount);
        public delegate int BlockModifier(Combatant target, int amount);

        public readonly List<DamageModifier> Damage = new List<DamageModifier>();
        public readonly List<BlockModifier> Block = new List<BlockModifier>();

        public int ModifyDamage(Combatant source, Combatant target, int amount)
        {
            foreach (var m in Damage) amount = m(source, target, amount);
            return Math.Max(0, amount);
        }

        public int ModifyBlock(Combatant target, int amount)
        {
            foreach (var m in Block) amount = m(target, amount);
            return Math.Max(0, amount);
        }
    }
}
