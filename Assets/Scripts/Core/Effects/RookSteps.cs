using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Combat;
using UnityEngine;

namespace TTA.Effects
{
    // ---------- Cells ----------

    [Serializable] public sealed class GainCells : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) => c.State.Cells.Gain(c.State, Amount);
    }

    [Serializable] public sealed class SpendCells : EffectStep
    {
        public int Amount = int.MaxValue;
        public override void Apply(EffectContext c) => c.LastSpent = c.State.Cells.Spend(c.State, Amount);
    }

    /// <summary>Orbital Uplink: costs 1 less per cell, up to N; the cells are spent when it's played.</summary>
    [Serializable] public sealed class SpendCellsForCost : EffectStep, ICostRule
    {
        public int UpTo = 1;
        public int ModifyCost(CombatState s, int cost) => cost - Math.Min(UpTo, s.Cells.Held);
        public override void Apply(EffectContext c) =>
            c.LastSpent = c.State.Cells.Spend(c.State, Math.Min(UpTo, c.Card?.BaseCost ?? UpTo));
    }

    [Serializable] public sealed class IfCells : EffectStep
    {
        public int AtLeast = 1;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) { if (c.State.Cells.Held >= AtLeast) Step?.Apply(c); }
    }

    /// <summary>"You may spend N cells to deal more": spends them automatically when you have them.</summary>
    [Serializable] public sealed class DealDamageIfSpendCells : EffectStep
    {
        public int Base, Boosted, Cells = 1;
        public override void Apply(EffectContext c)
        {
            bool pay = c.State.Cells.Held >= Cells;
            if (pay) c.State.Cells.Spend(c.State, Cells);
            Hit(c, c.Target, pay ? Boosted : Base, null);
        }
    }

    [Serializable] public sealed class DealDamagePerCell : EffectStep
    {
        public int PerCell;
        public override void Apply(EffectContext c) { int n = PerCell * c.State.Cells.Held; if (n > 0) Hit(c, c.Target, n, null); }
    }

    [Serializable] public sealed class DealDamagePerSpent : EffectStep
    {
        public int PerCell;
        public override void Apply(EffectContext c) { if (c.LastSpent > 0) Hit(c, c.Target, PerCell * c.LastSpent, null); }
    }

    [Serializable] public sealed class GainGuardPerSpent : EffectStep
    {
        public int PerCell;
        public override void Apply(EffectContext c) { if (c.LastSpent > 0) c.State.Enqueue(new BlockAction(c.Self, PerCell * c.LastSpent)); }
    }

    [Serializable] public sealed class GainGuardPerCell : EffectStep
    {
        public int PerCell;
        public override void Apply(EffectContext c) { int n = PerCell * c.State.Cells.Held; if (n > 0) c.State.Enqueue(new BlockAction(c.Self, n)); }
    }

    // ---------- Tech (slot bonuses; also usable outside tech) ----------

    [Serializable] public sealed class MaxCells : EffectStep
    {
        public int Bonus;
        public override void Apply(EffectContext c) { if (c.Install != null) c.Install.MaxCellsBonus += Bonus; else c.State.Cells.BaseMax += Bonus; }
    }

    [Serializable] public sealed class CellsPerTurn : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) { if (c.Install != null) c.Install.CellsPerTurn = Amount; else c.State.Cells.BasePerTurn = Amount; }
    }

    [Serializable] public sealed class HardpointSlots : EffectStep
    {
        public int Slots = 2;
        public override void Apply(EffectContext c) { if (c.Install != null) c.Install.Hardpoints = Slots; else c.State.Guns.BaseSlots = Slots; }
    }

    /// <summary>"Tech Core|Legs: steps" wraps every step after it. A new tech in the same slot replaces the old one.</summary>
    [Serializable] public sealed class Tech : EffectStep
    {
        public string Slot = "Core";
        [SerializeReference] public List<EffectStep> Steps = new List<EffectStep>();
        public override void Apply(EffectContext c)
        {
            if (c.State.Tech.TryGetValue(Slot, out var old)) old.Active = false;
            var item = new Installed { Card = c.Card, Slot = Slot };
            c.State.Tech[Slot] = item;
            var was = c.Install;
            c.Install = item;
            foreach (var step in Steps) { step?.Apply(c); c.State.Queue.ResolveAll(c.State); }
            c.Install = was;
        }
    }

    // ---------- Guns ----------

    /// <summary>"Mount Ammo N: step" (gun cards) and "MountToken Name Ammo N: step" (no card).</summary>
    [Serializable] public sealed class Mount : EffectStep
    {
        public int Ammo = 1;
        [Tooltip("Token name; empty = mount this card")] public string Token;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) =>
            c.State.Guns.Mount(c.State, new MountedGun
            {
                Name = string.IsNullOrEmpty(Token) ? c.Card?.Id : Token,
                Card = string.IsNullOrEmpty(Token) ? c.Card : null,
                Step = Step, Ammo = Ammo, MaxAmmo = Ammo, Target = c.Target,
            });
    }

    [Serializable] public sealed class FireGuns : EffectStep
    {
        public int Times = 1;
        public override void Apply(EffectContext c) => c.State.Guns.FireAll(c.State, Times);
    }

    [Serializable] public sealed class FireThatGunFree : EffectStep
    {
        public override void Apply(EffectContext c) { if (c.Gun != null) c.State.Guns.Fire(c.State, c.Gun, false); }
    }

    [Serializable] public sealed class AddAmmo : EffectStep
    {
        public int Amount = 1;
        public override void Apply(EffectContext c) { foreach (var g in c.State.Guns.Guns) g.Ammo += Amount; }
    }

    [Serializable] public sealed class RefillAmmo : EffectStep
    {
        public override void Apply(EffectContext c) { foreach (var g in c.State.Guns.Guns) g.Ammo = Math.Max(g.Ammo, g.MaxAmmo); }
    }

    [Serializable] public sealed class InfiniteAmmo : EffectStep
    {
        public override void Apply(EffectContext c) => c.State.Guns.InfiniteAmmo = true;
    }

    [Serializable] public sealed class IfGuns : EffectStep
    {
        public int AtLeast = 1;
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c) { if (c.State.Guns.Guns.Count >= AtLeast) Step?.Apply(c); }
    }

    [Serializable] public sealed class DealDamageAllPerGun : EffectStep
    {
        public int PerGun;
        public override void Apply(EffectContext c) { int n = PerGun * c.State.Guns.Guns.Count; if (n > 0) HitAll(c, n, null); }
    }

    [Serializable] public sealed class DealDamageIfMountedThisTurn : EffectStep
    {
        public int Base, Boosted;
        public override void Apply(EffectContext c) => Hit(c, c.Target, c.State.Guns.MountedThisTurn ? Boosted : Base, null);
    }

    // ---------- Targeting and Guard damage ----------

    /// <summary>"... Target=MostHP": runs the step against the living enemy with the most HP.</summary>
    [Serializable] public sealed class TargetMostHp : EffectStep
    {
        [SerializeReference] public EffectStep Step;
        public override void Apply(EffectContext c)
        {
            var was = c.Target;
            c.Target = c.LivingEnemies.OrderByDescending(e => e.Hp).FirstOrDefault();
            Step?.Apply(c);
            c.Target = was;
        }
    }

    [Serializable] public sealed class DealDamagePierce : EffectStep
    {
        public int Amount;
        public override void Apply(EffectContext c)
        {
            if (c.Target == null || c.Target.IsDead) return;
            c.State.Enqueue(new DamageAction(c.Self, c.Target, Amount) { Pierce = true, OnResolved = lost => c.DamageDealt += lost });
        }
    }

    [Serializable] public sealed class DealDamageIfGuard : EffectStep
    {
        public int Base, Boosted, Guard;
        public override void Apply(EffectContext c) => Hit(c, c.Target, c.Self.Block >= Guard ? Boosted : Base, null);
    }

    [Serializable] public sealed class DealDamageFromGuard : EffectStep
    {
        public float Factor = 1f;
        public override void Apply(EffectContext c) { int n = (int)Math.Floor(c.Self.Block * Factor); if (n > 0) Hit(c, c.Target, n, null); }
    }

    /// <summary>Payback Cannon: x times the HP and Guard you lost last round.</summary>
    [Serializable] public sealed class DealDamageFromLostLastTurn : EffectStep
    {
        public float Factor = 1f;
        public override void Apply(EffectContext c)
        {
            int n = (int)Math.Floor((c.State.HpLostLastTurn + c.State.GuardLostLastTurn) * Factor);
            if (n > 0) Hit(c, c.Target, n, null);
        }
    }
}
