using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Effects;

namespace TTA.Combat
{
    public enum HackMode { Instant, Loop, Charged }

    /// <summary>A queued quickhack: what it does, who it was aimed at, and how long it lasts.</summary>
    public sealed class Hack
    {
        public HackMode Mode;
        public int TurnsLeft;          // Loop: fires left; Charged: 1
        public EffectStep Step;
        public CardInstance Card;
        public Combatant Target;
        public bool FiresTwice;

        public Hack Copy() => (Hack)MemberwiseClone();
    }

    /// <summary>
    /// Glitch's quickhack queue (Game Design rules, How to use). 3 slots; Instant fires at once,
    /// Loop N fires at the start of each of the next N turns, Charged fires at the start of the next turn.
    /// Queuing into a full queue fires the oldest hack first.
    /// </summary>
    public sealed class HackQueue
    {
        public readonly List<Hack> Queued = new List<Hack>();
        public int Slots = 3;
        public int LockedTurns;
        public bool NextHackTwice;
        public Hack LastQueued;

        public int Count => Queued.Count;
        public bool IsFull => Queued.Count >= Slots;

        public void Queue(CombatState s, Hack hack)
        {
            if (LockedTurns > 0) return;
            LastQueued = hack;
            if (hack.Mode == HackMode.Instant) { Fire(s, hack); return; }
            if (IsFull) { var oldest = Queued[0]; Queued.RemoveAt(0); Fire(s, oldest); }
            Queued.Add(hack);
        }

        /// <summary>Start of turn: Charged hacks go off once, Loop hacks go off and count down.</summary>
        public void TickTurnStart(CombatState s)
        {
            if (LockedTurns > 0) { LockedTurns--; return; }
            foreach (var hack in Queued.ToList()) FireQueued(s, hack);
        }

        /// <summary>Cascade / Total Blackout: fire everything now.</summary>
        public void FireAll(CombatState s, int times)
        {
            foreach (var hack in Queued.ToList())
                for (int i = 0; i < times && Queued.Contains(hack); i++) FireQueued(s, hack);
        }

        private void FireQueued(CombatState s, Hack hack)
        {
            Fire(s, hack);
            if (--hack.TurnsLeft <= 0) Queued.Remove(hack);
        }

        public void Fire(CombatState s, Hack hack)
        {
            int times = hack.FiresTwice ? 2 : 1;
            if (NextHackTwice) { times *= 2; NextHackTwice = false; }
            for (int i = 0; i < times && !s.IsOver; i++)
            {
                var target = hack.Target != null && !hack.Target.IsDead ? hack.Target : s.RandomEnemy();
                var ctx = new EffectContext(s, hack.Card, s.Player, target);
                hack.Step?.Apply(ctx);
                s.Queue.ResolveAll(s);
                s.Log(new CombatEvent(CombatEventKind.Hack, s.Player.Id, target?.Id, 0, hack.Mode.ToString()));
                s.Hooks.RaiseHackFired(s, hack);
            }
        }
    }

    /// <summary>One piece of installed cyberware: its bonuses and the triggered steps it runs.</summary>
    public sealed class Installed
    {
        public CardInstance Card;
        public bool Active = true;
        public int AttackBonus, GuardBonus, FirstCardDiscount;
        // Rook's tech uses the same holder: one per slot (Core, Legs), replaced by a new tech in that slot.
        public string Slot;
        public int MaxCellsBonus, CellsPerTurn, Hardpoints, RetainGuardEachTurn;
        /// <summary>The inner steps of its On...: triggers, for Overdrive's "trigger every cyberware".</summary>
        public readonly List<EffectStep> Triggered = new List<EffectStep>();
    }

    /// <summary>Glitch's cyberware rack. Up to 4; a 5th replaces the oldest. Overdrive Core doubles flat bonuses and triggers.</summary>
    public sealed class InstallRack
    {
        public const int Max = 4;
        public readonly List<Installed> Items = new List<Installed>();
        public bool TriggersTwice;

        public int Count => Items.Count(i => i.Active);
        int Mult => TriggersTwice ? 2 : 1;
        public int AttackBonus => Items.Where(i => i.Active).Sum(i => i.AttackBonus) * Mult;
        public int GuardBonus => Items.Where(i => i.Active).Sum(i => i.GuardBonus) * Mult;
        public int FirstCardDiscount => Items.Where(i => i.Active).Sum(i => i.FirstCardDiscount) * Mult;

        public Installed Add(CardInstance card)
        {
            var active = Items.Where(i => i.Active).ToList();
            if (active.Count >= Max) active[0].Active = false;
            var item = new Installed { Card = card };
            Items.Add(item);
            return item;
        }
    }

    /// <summary>
    /// Cyberpsycho meter. Each card adds 5 (Psycho N adds, Chill N removes). One roll at the end of
    /// Glitch's turn: snap chance = meter - 50 percent. A snap resets the meter and puts the ultimate
    /// for the last played card's playstyle into next turn's hand.
    /// </summary>
    public sealed class PsychoMeter
    {
        public bool Enabled;
        public int Meter;
        public int PerCard = 5;
        public int Threshold = 50;
        public bool KeepHalfNextSnap;
        public string LastPlaystyle;
        /// <summary>Playstyle to its generated ultimate (rarity 'ultimate' rows).</summary>
        public readonly Dictionary<string, CardDefinition> Ultimates = new Dictionary<string, CardDefinition>();

        public void Add(int n) => Meter = Math.Max(0, Math.Min(100, Meter + n));

        public double SnapChance => Math.Max(0, Meter - Threshold) / 100.0;

        internal void EndOfTurnRoll(CombatState s)
        {
            if (!Enabled || Meter <= Threshold || !s.CombatRng.Chance(SnapChance)) return;
            s.Log(new CombatEvent(CombatEventKind.Snap, s.Player.Id, s.Player.Id, Meter, LastPlaystyle));
            s.Hooks.RaiseSnap(s);
            Meter = KeepHalfNextSnap ? Meter / 2 : 0;
            KeepHalfNextSnap = false;
            if (LastPlaystyle != null && Ultimates.TryGetValue(LastPlaystyle, out var ult))
                s.NextTurnHand.Add(new CardInstance(-1, ult));
        }
    }
}
