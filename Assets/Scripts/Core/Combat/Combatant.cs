using System;
using System.Collections.Generic;

namespace TTA.Combat
{
    public sealed class Combatant
    {
        public string Id { get; }
        public int MaxHp { get; private set; }
        public int Hp { get; private set; }
        public int Block { get; private set; }
        public bool IsDead => Hp <= 0;

        /// <summary>Status name to stacks, e.g. "Burn" = 2.</summary>
        public readonly Dictionary<string, int> Statuses = new Dictionary<string, int>();

        public Combatant(string id, int maxHp)
        {
            Id = id;
            MaxHp = maxHp;
            Hp = maxHp;
        }

        public int GetStatus(string status) => Statuses.TryGetValue(status, out var stacks) ? stacks : 0;

        public void AddStatus(string status, int stacks)
        {
            int next = GetStatus(status) + stacks;
            if (next <= 0) Statuses.Remove(status); else Statuses[status] = next;
        }

        public void GainBlock(int amount) { Block += Math.Max(0, amount); }
        public void ClearBlock() { Block = 0; }

        /// <summary>Applies damage after block. Returns HP actually lost.</summary>
        public int TakeDamage(int amount)
        {
            amount = Math.Max(0, amount);
            int absorbed = Math.Min(Block, amount);
            Block -= absorbed;
            int lost = Math.Min(Hp, amount - absorbed);
            Hp -= lost;
            return lost;
        }

        /// <summary>HP loss that ignores Guard (Brawl, Bloodrush). Returns HP actually lost.</summary>
        public int LoseHp(int amount)
        {
            int lost = Math.Min(Hp, Math.Max(0, amount));
            Hp -= lost;
            return lost;
        }

        /// <summary>Cheat Death: back to this much HP.</summary>
        public void Revive(int hp) { Hp = Math.Max(1, Math.Min(MaxHp, hp)); }

        public void LoseAllBlock() { Block = 0; }

        public void Heal(int amount) { Hp = Math.Min(MaxHp, Hp + Math.Max(0, amount)); }
    }
}
