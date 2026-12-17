using System;
using System.Collections.Generic;
using System.Linq;

namespace TTA.Combat
{
    public enum IntentKind { Attack, Block, Buff, Debuff, Steps }

    /// <summary>
    /// One thing an enemy can do on its turn, shown to the player in advance. Sheet enemies use Name + Steps
    /// ("Thornlash: Attack 7"); the older Kind/Amount form is kept for quick test enemies.
    /// </summary>
    [Serializable]
    public sealed class Intent
    {
        public IntentKind Kind;
        public int Amount;
        public int Times = 1;
        public string Status;
        public string Name;
        /// <summary>Shown this many turns before it fires (warning cue).</summary>
        public int Telegraph;
        [UnityEngine.SerializeReference] public List<EnemyStep> Steps = new List<EnemyStep>();

        public bool UsesSteps => Steps != null && Steps.Count > 0;

        public string Show(CombatState s, Combatant self)
        {
            if (UsesSteps) return $"{Name}: {string.Join(" + ", Steps.Select(x => x.Show(s, self)).Where(t => !string.IsNullOrEmpty(t)))}";
            return ToString();
        }

        public override string ToString() =>
            UsesSteps || Kind == IntentKind.Steps ? (Name ?? "Nothing") :
            Kind == IntentKind.Attack ? (Times > 1 ? $"Attack {Amount}x{Times}" : $"Attack {Amount}") : $"{Kind} {Status} {Amount}".Replace("  ", " ");
    }

    /// <summary>
    /// An enemy's move list. Loop goes in order (optionally from a random start); otherwise picks at random
    /// with no immediate repeat. Moves are planned ahead with the brain's own random stream, so the screen
    /// can show telegraphed moves early without changing the fight's other rolls.
    /// </summary>
    public sealed class EnemyBrain
    {
        public readonly List<Intent> Moves;
        public readonly bool Loop;
        public bool RandomStart;
        /// <summary>Phase 2 (at half HP): a one-off move, then these join the cycle.</summary>
        public Intent Phase2Move;
        public List<Intent> Phase2Adds = new List<Intent>();
        public bool Phase2Done;

        private readonly List<Intent> plan = new List<Intent>();
        private Run.SeededRandom own;
        private int index = -1;
        /// <summary>One-off moves ahead of the plan, front first (Falter in front of a pending Crescendo).</summary>
        private readonly List<Intent> overrides = new List<Intent>();

        public Intent Next => overrides.Count > 0 ? overrides[0] : plan.Count > 0 ? plan[0] : null;

        /// <summary>True if this move is waiting in the one-off queue.</summary>
        public bool HasPending(Intent intent) => overrides.Contains(intent);

        public EnemyBrain(IEnumerable<Intent> moves, bool loop = true)
        {
            Moves = moves.ToList();
            Loop = loop;
        }

        /// <summary>The move k turns ahead (0 = next). Used for Telegraph warnings.</summary>
        public Intent Peek(int k)
        {
            while (plan.Count <= k && Moves.Count > 0) plan.Add(Roll());
            return k < plan.Count ? plan[k] : null;
        }

        /// <summary>Puts a one-off move in front of everything else (phase 2, Crescendo, Falter). Moves already queued wait behind it.</summary>
        public void Override(Intent intent) => overrides.Insert(0, intent);

        public void ChooseNext(Run.SeededRandom rng)
        {
            if (own == null)
            {
                own = new Run.SeededRandom(rng.NextULong());
                if (RandomStart && Moves.Count > 0) index = own.Range(0, Moves.Count) - 1;
            }
            else if (overrides.Count > 0) overrides.RemoveAt(0);
            else if (plan.Count > 0) plan.RemoveAt(0);
            Peek(0);
        }

        public void EnterPhase2()
        {
            if (Phase2Done) return;
            Phase2Done = true;
            Moves.AddRange(Phase2Adds);
            plan.Clear();
            if (Phase2Move != null) overrides.Insert(0, Phase2Move);
            Peek(0);
        }

        private Intent Roll()
        {
            if (Loop || Moves.Count == 1) { index = (index + 1) % Moves.Count; return Moves[index]; }
            int pick = own.Range(0, Moves.Count - 1);
            index = pick >= index && index >= 0 ? pick + 1 : pick;
            return Moves[index];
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
