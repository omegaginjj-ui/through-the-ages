using System.Collections.Generic;
using System.Linq;

namespace TTA.Combat
{
    /// <summary>
    /// Lyra's elemental pips: up to 4 slots, oldest first. At end of turn the oldest
    /// pip fades unless its element is protected. Other heroes simply never add pips.
    /// </summary>
    public sealed class PipTray
    {
        public const int Slots = 4;
        public readonly List<string> Pips = new List<string>();   // index 0 = oldest
        public readonly HashSet<string> NoFadeThisTurn = new HashSet<string>();
        public readonly HashSet<string> NeverFade = new HashSet<string>();

        public int Count(string element) => element == "Any" ? Pips.Count : Pips.Count(p => p == element);

        public void Add(string element, int amount)
        {
            for (int i = 0; i < amount; i++)
            {
                if (Pips.Count >= Slots) Pips.RemoveAt(0);   // full: newest pushes out oldest
                Pips.Add(element);
            }
        }

        /// <summary>Removes all pips of the element ("Any" = all). Returns how many were spent.</summary>
        public int SpendAll(string element)
        {
            int n = Count(element);
            if (element == "Any") Pips.Clear(); else Pips.RemoveAll(p => p == element);
            return n;
        }

        /// <summary>Highest count wins; a tie goes to the most recent pip.</summary>
        public string Highest()
        {
            if (Pips.Count == 0) return null;
            int best = Pips.GroupBy(p => p).Max(g => g.Count());
            for (int i = Pips.Count - 1; i >= 0; i--)
                if (Count(Pips[i]) == best) return Pips[i];
            return null;
        }

        public void FadeOldest()
        {
            for (int i = 0; i < Pips.Count; i++)
            {
                if (NoFadeThisTurn.Contains(Pips[i]) || NeverFade.Contains(Pips[i])) continue;
                Pips.RemoveAt(i);
                break;
            }
            NoFadeThisTurn.Clear();
        }
    }
}
