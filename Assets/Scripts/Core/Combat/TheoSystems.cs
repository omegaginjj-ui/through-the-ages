using System;
using System.Collections.Generic;
using System.Linq;

namespace TTA.Combat
{
    /// <summary>
    /// Theo's Divinity (Game Design rules, How to use). Fights start at 3; +1 at the start of each turn;
    /// at 10 he Ascends for 2 turns (attacks +3, +3 on each Guard gain, first card each turn costs 1 less),
    /// then Divinity resets to 0 (or half, with Apotheosis).
    /// </summary>
    public sealed class DivinityTrack
    {
        public bool Enabled;
        public int Value;
        public int Max = 10, StartValue = 3, PerTurn = 1;
        public int AscensionLength = 2;
        public bool KeepHalfAfter;
        public int AscendedTurnsLeft;
        public int PendingNextTurn;
        public const int AscendAttackBonus = 3, AscendGuardBonus = 3, AscendFirstCardDiscount = 1;

        public bool Ascended => AscendedTurnsLeft > 0;

        public void Enable() { Enabled = true; Value = StartValue; }

        public void Gain(CombatState s, int n)
        {
            if (n <= 0 || Ascended) return;
            Value = Math.Min(Max, Value + n);
            s.Hooks.RaiseDivinityGained(s, n);
            if (Value >= Max) Ascend(s);
        }

        public void Ascend(CombatState s)
        {
            if (Ascended) return;
            AscendedTurnsLeft = AscensionLength;
            s.Log(new CombatEvent(CombatEventKind.Ascend, s.Player.Id, s.Player.Id, AscensionLength));
            s.Hooks.RaiseAscended(s);
        }

        internal void TurnStart(CombatState s)
        {
            if (!Enabled) return;
            int gain = PerTurn + PendingNextTurn;
            PendingNextTurn = 0;
            Gain(s, gain);
        }

        internal void TurnEnd(CombatState s)
        {
            if (!Ascended || --AscendedTurnsLeft > 0) return;
            Value = KeepHalfAfter ? Value / 2 : 0;
        }
    }

    public sealed class Shade
    {
        public int Damage, TurnsLeft;
    }

    /// <summary>Up to 5 Shades. At the end of your turn each deals its damage to a random enemy, then counts down.</summary>
    public sealed class ShadeHost
    {
        public const int MaxShades = 5;
        public readonly List<Shade> Shades = new List<Shade>();
        public int Bonus;

        public void Summon(int damage, int turns)
        {
            if (Shades.Count >= MaxShades) Shades.RemoveAt(0);
            Shades.Add(new Shade { Damage = damage, TurnsLeft = turns });
        }

        internal void TurnEnd(CombatState s)
        {
            foreach (var shade in Shades.ToList())
            {
                var target = s.RandomEnemy();
                if (target == null) break;
                s.Log(new CombatEvent(CombatEventKind.Shade, s.Player.Id, target.Id, shade.Damage + Bonus));
                s.Enqueue(new DamageAction(s.Player, target, shade.Damage + Bonus));
                s.Queue.ResolveAll(s);
                if (--shade.TurnsLeft <= 0) Shades.Remove(shade);
            }
        }
    }
}
