using System;
using System.Collections.Generic;
using System.Linq;

namespace TTA.Combat
{
    public enum IntentKind { Attack, Block, Buff, Debuff }

    /// <summary>One thing an enemy can do on its turn, shown to the player in advance.</summary>
    [Serializable]
    public sealed class Intent
    {
        public IntentKind Kind;
        public int Amount;
        public int Times = 1;
        public string Status;

        public override string ToString() =>
            Kind == IntentKind.Attack ? (Times > 1 ? $"Attack {Amount}x{Times}" : $"Attack {Amount}") : $"{Kind} {Status} {Amount}".Replace("  ", " ");
    }

    /// <summary>An enemy's move list. Loop goes in order; otherwise picks at random (no immediate repeat).</summary>
    public sealed class EnemyBrain
    {
        public readonly List<Intent> Moves;
        public readonly bool Loop;
        public Intent Next { get; private set; }
        private int index = -1;

        public EnemyBrain(IEnumerable<Intent> moves, bool loop = true)
        {
            Moves = moves.ToList();
            Loop = loop;
        }

        public void ChooseNext(Run.SeededRandom rng)
        {
            if (Moves.Count == 0) { Next = null; return; }
            if (Loop || Moves.Count == 1) index = (index + 1) % Moves.Count;
            else
            {
                int pick = rng.Range(0, Moves.Count - 1);
                index = pick >= index && index >= 0 ? pick + 1 : pick;
            }
            Next = Moves[index];
        }
    }

    /// <summary>An enemy attack. Frozen cancels it, Mired halves it, Weaken subtracts; Thorns_Burn burns the attacker.</summary>
    public sealed class EnemyAttackAction : GameAction
    {
        public readonly Combatant Enemy;
        public readonly int Amount;
        public EnemyAttackAction(Combatant enemy, int amount) { Enemy = enemy; Amount = amount; }

        public override void Resolve(CombatState s)
        {
            if (Enemy.IsDead) return;
            if (Enemy.GetStatus("Frozen") > 0) { Enemy.AddStatus("Frozen", -1); return; }
            int amount = Amount;
            if (Enemy.GetStatus(ReactionRules.Mired) > 0) { amount /= 2; Enemy.AddStatus(ReactionRules.Mired, -1); }
            int weaken = Enemy.GetStatus("Weaken");
            if (weaken > 0) { amount = Math.Max(0, amount - weaken); Enemy.AddStatus("Weaken", -weaken); }
            bool hadGuard = s.Player.Block > 0;
            new DamageAction(Enemy, s.Player, amount).Resolve(s);
            s.Hooks.RaisePlayerHit(s, Enemy, hadGuard);
            int thorns = s.Player.GetStatus("Thorns_Burn");
            if (thorns > 0) s.Queue.EnqueueFront(new StatusAction(s.Player, Enemy, ReactionRules.Burn, thorns));
            int spikes = s.Player.GetStatus("Thorns");                          // Counter Battery: deal N back
            if (spikes > 0) s.Queue.EnqueueFront(new DamageAction(s.Player, Enemy, spikes) { IsReaction = true });
        }
    }
}
