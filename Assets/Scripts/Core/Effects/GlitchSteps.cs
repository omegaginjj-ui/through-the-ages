using System;
using System.Linq;
using TTA.Combat;
using UnityEngine;

namespace TTA.Effects
{
    // ---------- Quickhack queue ----------

    /// <summary>"QueueHack Instant|Loop N|Charged: step". The hack remembers the card's target.</summary>
    [Serializable] public sealed class QueueHack : EffectStep
    {
        public HackMode Mode; public int Turns = 1;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) =>
            c.State.Hacks.Queue(c.State, new Hack { Mode = Mode, TurnsLeft = Mode == HackMode.Loop ? Math.Max(1, Turns) : 1, Step = Step, Card = c.Card, Target = c.Target });
    }

    [Serializable] public sealed class FireQueue : EffectStep
    {
        public int Times = 1;
        public override void Apply(EffectContext c) => c.State.Hacks.FireAll(c.State, Times);
    }

    [Serializable] public sealed class NextHackTwice : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.Hacks.NextHackTwice = true;
    }

    [Serializable] public sealed class AddQueueSlot : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) => c.State.Hacks.Slots += Amount;
    }

    [Serializable] public sealed class IfQueue : EffectStep
    {
        public int AtLeast = 1; public bool Full;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c)
        {
            var q = c.State.Hacks;
            if (Full ? q.IsFull : q.Count >= AtLeast) Step?.Apply(c);
        }
    }

    [Serializable] public sealed class FillQueueWithLastHack : EffectStep
    {
        public override void Apply(EffectContext c)
        {
            var q = c.State.Hacks;
            if (q.LastQueued == null || q.LockedTurns > 0) return;
            var template = q.LastQueued;
            if (template.Mode == HackMode.Instant) { template = template.Copy(); template.Mode = HackMode.Charged; template.TurnsLeft = 1; }
            while (!q.IsFull) q.Queued.Add(template.Copy());
        }
    }

    [Serializable] public sealed class QueueFiresTwice : EffectStep
    {
        public override void Apply(EffectContext c) { foreach (var h in c.State.Hacks.Queued) h.FiresTwice = true; }
    }

    [Serializable] public sealed class LockQueue : EffectStep
    {
        public int Turns = 1;
        public override void Apply(EffectContext c) => c.State.Hacks.LockedTurns = Math.Max(c.State.Hacks.LockedTurns, Turns);
    }

    [Serializable] public sealed class StripGuard : EffectStep
    {
        public int Amount; public bool All;
        public override void Apply(EffectContext c)
        {
            var t = c.Target;
            if (t == null) return;
            int keep = All ? 0 : Math.Max(0, t.Block - Amount);
            t.ClearBlock(); t.GainBlock(keep);
        }
    }

    // ---------- Cyberware ----------

    /// <summary>"Install: step". Puts the card on the rack; the step's bonuses and triggers belong to it.</summary>
    [Serializable] public sealed class Install : EffectStep
    {
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c)
        {
            var item = c.State.Installs.Add(c.Card);
            var was = c.Install;
            c.Install = item;
            Step?.Apply(c);
            c.Install = was;
        }
    }

    [Serializable] public sealed class AttackBonus : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) { if (c.Install != null) c.Install.AttackBonus += Amount; else c.State.AttackBonus += Amount; }
    }

    [Serializable] public sealed class GuardBonus : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) { if (c.Install != null) c.Install.GuardBonus += Amount; else c.State.GuardBonus += Amount; }
    }

    [Serializable] public sealed class DiscountFirstCard : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) { if (c.Install != null) c.Install.FirstCardDiscount += Amount; else c.State.FirstCardDiscount += Amount; }
    }

    [Serializable] public sealed class InstallTriggersTwice : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.Installs.TriggersTwice = true;
    }

    /// <summary>Overdrive: every installed cyberware's triggered steps run N times (not doubled by Overdrive Core).</summary>
    [Serializable] public sealed class TriggerInstalled : EffectStep
    {
        public int Times = 1;
        public override void Apply(EffectContext c)
        {
            foreach (var item in c.State.Installs.Items.Where(i => i.Active).ToList())
                for (int n = 0; n < Times; n++)
                    foreach (var step in item.Triggered)
                    {
                        step?.Apply(new EffectContext(c.State, item.Card, c.Self, c.State.RandomEnemy()));
                        c.State.Queue.ResolveAll(c.State);
                    }
        }
    }

    [Serializable] public sealed class DestroyRandomInstalled : EffectStep
    {
        public int Count = 1;
        public override void Apply(EffectContext c)
        {
            for (int i = 0; i < Count; i++)
            {
                var active = c.State.Installs.Items.Where(x => x.Active).ToList();
                if (active.Count == 0) return;
                active[c.State.CombatRng.Range(0, active.Count)].Active = false;
            }
        }
    }

    [Serializable] public sealed class DealDamagePerInstalled : EffectStep
    {
        public int PerItem; public int Min;
        public override void Apply(EffectContext c)
        {
            int n = Math.Max(Min, PerItem * c.State.Installs.Count);
            if (n > 0) Hit(c, c.Target, n, null);
        }
    }

    [Serializable] public sealed class DealDamageIfInstalled : EffectStep
    {
        public int Base; public int Boosted; public int AtLeast;
        public override void Apply(EffectContext c) => Hit(c, c.Target, c.State.Installs.Count >= AtLeast ? Boosted : Base, null);
    }

    [Serializable] public sealed class GainGuardPerInstalled : EffectStep
    {
        public int PerItem;
        public override void Apply(EffectContext c)
        {
            int n = PerItem * c.State.Installs.Count;
            if (n > 0) c.State.Enqueue(new BlockAction(c.Self, n));
        }
    }

    // ---------- Cyberpsycho ----------

    [Serializable] public sealed class Psycho : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.Psycho.Add(Amount);
    }

    [Serializable] public sealed class Chill : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.Psycho.Add(-Amount);
    }

    /// <summary>Inside OnSnap: the snap that's happening keeps half the meter.</summary>
    [Serializable] public sealed class KeepHalfMeter : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.Psycho.KeepHalfNextSnap = true;
    }

    // ---------- Rage and HP (Solo) ----------

    [Serializable] public sealed class GainRage : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.Rage += Amount;
    }

    /// <summary>Marks that the card spends Rage. Rage already adds to an attack's first hit, so this only matters on non-attacks.</summary>
    [Serializable] public sealed class AddRage : EffectStep
    {
        public override void Apply(EffectContext c)
        {
            if (c.RageUsed || c.State.Rage == 0) return;
            c.RageUsed = true;
            c.RageSpent = c.State.Rage;
            Hit(c, c.Target, c.State.Rage, null);
        }
    }

    [Serializable] public sealed class KeepRage : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.KeepRage = true;
    }

    [Serializable] public sealed class GainGuardFromRage : EffectStep
    {
        public override void Apply(EffectContext c) { if (c.RageAtStart > 0) c.State.Enqueue(new BlockAction(c.Self, c.RageAtStart)); }
    }

    [Serializable] public sealed class LoseHP : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.PlayerLoseHp(Amount);
    }

    [Serializable] public sealed class GainEnergy : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) => c.State.Enqueue(new EnergyAction(Amount));
    }

    [Serializable] public sealed class NextCardTwice : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.NextCardTwice = true;
    }

    [Serializable] public sealed class NextAttackAddsHPLost : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.NextAttackAddsHpLost = true;
    }

    [Serializable] public sealed class GainGuardIfLostHP : EffectStep
    {
        public int Base; public int Boosted;
        public override void Apply(EffectContext c) => c.State.Enqueue(new BlockAction(c.Self, c.State.HpLostThisTurn > 0 ? Boosted : Base));
    }

    [Serializable] public sealed class GainGuardIfBelowHalf : EffectStep
    {
        public int Base; public int Boosted;
        public override void Apply(EffectContext c) => c.State.Enqueue(new BlockAction(c.Self, c.Self.Hp * 2 < c.Self.MaxHp ? Boosted : Base));
    }

    [Serializable] public sealed class DealDamageIfHitLastTurn : EffectStep
    {
        public int Base; public int Boosted;
        public override void Apply(EffectContext c) => Hit(c, c.Target, c.State.HitLastTurn ? Boosted : Base, null);
    }

    [Serializable] public sealed class DamageReduction : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c) => c.State.DamageReduction += Amount;
    }

    /// <summary>Split N evenly across living enemies; the remainder goes to the first ones.</summary>
    [Serializable] public sealed class DealDamageSplit : EffectStep
    {
        public int Total;
        public override void Apply(EffectContext c)
        {
            var foes = c.LivingEnemies.ToList();
            if (foes.Count == 0) return;
            for (int i = 0; i < foes.Count; i++) Hit(c, foes[i], Total / foes.Count + (i < Total % foes.Count ? 1 : 0), null);
        }
    }

    [Serializable] public sealed class LoseAllGuard : EffectStep
    {
        public override void Apply(EffectContext c) => c.Self.LoseAllBlock();
    }
}
