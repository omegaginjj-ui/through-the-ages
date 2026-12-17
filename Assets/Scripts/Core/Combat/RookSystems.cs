using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Effects;

namespace TTA.Combat
{
    /// <summary>Rook's reactor. +PerTurn cells at the start of each turn, up to Max; cells stay between turns.</summary>
    public sealed class PowerCells
    {
        public bool Enabled;
        public int Held;
        public int BaseMax = 5;
        public int BasePerTurn = 1;

        public int Max(CombatState s) => BaseMax + s.Tech.Values.Where(t => t.Active).Sum(t => t.MaxCellsBonus);
        public int PerTurn(CombatState s) => Math.Max(BasePerTurn, s.Tech.Values.Where(t => t.Active).Select(t => t.CellsPerTurn).DefaultIfEmpty(0).Max());

        public void Gain(CombatState s, int n) => Held = Math.Min(Max(s), Held + Math.Max(0, n));

        /// <summary>Spends up to n (int.MaxValue = all). Returns how many were spent.</summary>
        public int Spend(CombatState s, int n)
        {
            int spent = Math.Min(Held, n);
            Held -= spent;
            if (spent > 0) s.Hooks.RaiseCellsSpent(s, spent);
            return spent;
        }
    }

    /// <summary>A gun on a hardpoint. Fires at the end of each turn and uses 1 ammo; at 0 it goes to the discard pile.</summary>
    public sealed class MountedGun
    {
        public string Name;
        public CardInstance Card;           // null for tokens (Field Mount's Autogun)
        public EffectStep Step;
        public int Ammo, MaxAmmo;
        public Combatant Target;
    }

    public sealed class Hardpoints
    {
        public readonly List<MountedGun> Guns = new List<MountedGun>();
        public int BaseSlots = 2;
        public bool InfiniteAmmo;
        public bool MountedThisTurn;

        public int Slots(CombatState s) => Math.Max(BaseSlots, s.Tech.Values.Where(t => t.Active).Select(t => t.Hardpoints).DefaultIfEmpty(0).Max());

        public void Mount(CombatState s, MountedGun gun)
        {
            while (Guns.Count >= Slots(s)) Remove(s, Guns[0]);
            Guns.Add(gun);
            MountedThisTurn = true;
            s.Log(new CombatEvent(CombatEventKind.Mount, s.Player.Id, gun.Target?.Id, gun.Ammo, gun.Name));
            s.Hooks.RaiseGunMounted(s, gun);
        }

        public bool Holds(CardInstance card) => Guns.Any(g => g.Card == card);

        public void Fire(CombatState s, MountedGun gun, bool useAmmo)
        {
            if (!Guns.Contains(gun) || s.IsOver) return;
            var target = gun.Target != null && !gun.Target.IsDead ? gun.Target : s.RandomEnemy();
            s.Log(new CombatEvent(CombatEventKind.GunFire, s.Player.Id, target?.Id, gun.Ammo, gun.Name));
            gun.Step?.Apply(new EffectContext(s, gun.Card, s.Player, target));
            s.Queue.ResolveAll(s);
            if (useAmmo && !InfiniteAmmo && --gun.Ammo <= 0) Remove(s, gun);
        }

        public void FireAll(CombatState s, int times)
        {
            foreach (var gun in Guns.ToList())
                for (int i = 0; i < times; i++) Fire(s, gun, true);
        }

        private void Remove(CombatState s, MountedGun gun)
        {
            Guns.Remove(gun);
            if (gun.Card != null) s.Deck.Discard.Add(gun.Card);
        }
    }
}
