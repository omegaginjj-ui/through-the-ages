using System.Collections.Generic;
using TTA.Run;

namespace TTA.Cards
{
    public sealed class DeckPiles
    {
        public const int MaxHand = 10;
        public readonly List<CardInstance> DrawPile;
        public readonly List<CardInstance> Hand = new List<CardInstance>();
        public readonly List<CardInstance> Discard = new List<CardInstance>();
        public readonly List<CardInstance> Exhaust = new List<CardInstance>();
        /// <summary>Taken out for this fight by The Static's Erase.</summary>
        public readonly List<CardInstance> Erased = new List<CardInstance>();

        public DeckPiles(IEnumerable<CardInstance> deck, SeededRandom shuffleRng)
        {
            DrawPile = new List<CardInstance>(deck);
            shuffleRng.Shuffle(DrawPile);
        }

        /// <summary>Draws up to count cards, reshuffling the discard pile when empty. Returns cards drawn.</summary>
        public int Draw(int count, SeededRandom shuffleRng)
        {
            int drawn = 0;
            for (int i = 0; i < count && Hand.Count < MaxHand; i++)
            {
                if (DrawPile.Count == 0)
                {
                    if (Discard.Count == 0) break;
                    DrawPile.AddRange(Discard);
                    Discard.Clear();
                    shuffleRng.Shuffle(DrawPile);
                }
                int top = DrawPile.Count - 1;
                Hand.Add(DrawPile[top]);
                DrawPile.RemoveAt(top);
                drawn++;
            }
            return drawn;
        }

        public void DiscardHand()
        {
            Discard.AddRange(Hand);
            Hand.Clear();
        }
    }
}
