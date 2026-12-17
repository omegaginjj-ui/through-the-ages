using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Run;

namespace TTA.Combat
{
    /// <summary>
    /// Everything about one fight. Pure C#: no MonoBehaviours, so it runs in tests and replays.
    /// </summary>
    public sealed class CombatState
    {
        public const int StartingEnergy = 3;
        public const int HandSize = 5;

        public readonly Combatant Player;
        public readonly List<Combatant> Enemies;
        public readonly DeckPiles Deck;
        public readonly ActionQueue Queue = new ActionQueue();
        public readonly CombatHooks Hooks = new CombatHooks();
        public readonly CombatModifiers Modifiers = new CombatModifiers();
        public readonly PipTray Pips = new PipTray();
        public readonly List<CombatEvent> Events = new List<CombatEvent>();

        /// <summary>Shuffles only. Kept apart from combat rolls so shuffles replay the same.</summary>
        public readonly SeededRandom ShuffleRng;
        /// <summary>Random targets, enemy intents, Glitch's snap chance.</summary>
        public readonly SeededRandom CombatRng;

        public int Energy;
        public int Turn;
        public int CardsPlayedThisTurn;
        /// <summary>"Your next Fire card costs N less": element tag to discount, used up by the next matching card.</summary>
        public readonly Dictionary<string, int> NextCardDiscount = new Dictionary<string, int>();

        public CombatState(Combatant player, IEnumerable<Combatant> enemies, IEnumerable<CardInstance> deck, RunRandom rng)
        {
            Player = player;
            Enemies = enemies.ToList();
            ShuffleRng = rng.Stream(RunRandom.Shuffle);
            CombatRng = rng.Stream(RunRandom.Combat);
            Deck = new DeckPiles(deck, ShuffleRng);
        }

        public bool IsOver => Player.IsDead || Enemies.All(e => e.IsDead);
        public bool Won => !Player.IsDead && Enemies.All(e => e.IsDead);
        public IEnumerable<Combatant> LivingEnemies => Enemies.Where(e => !e.IsDead);

        public void Log(CombatEvent e) => Events.Add(e);
        public void Enqueue(GameAction a) => Queue.Enqueue(a);

        public Combatant RandomEnemy()
        {
            var living = LivingEnemies.ToList();
            return living.Count == 0 ? null : living[CombatRng.Range(0, living.Count)];
        }

        public void StartPlayerTurn()
        {
            Turn++;
            CardsPlayedThisTurn = 0;
            Player.ClearBlock();
            Energy = StartingEnergy;
            Log(new CombatEvent(CombatEventKind.TurnStart, Player.Id, Player.Id, Turn));
            Queue.TickTurnStart();
            Hooks.RaiseTurnStarted(this);
            Enqueue(new DrawAction(HandSize));
            Queue.ResolveAll(this);
        }

        public void EndPlayerTurn()
        {
            Hooks.RaiseTurnEnded(this);
            Queue.ResolveAll(this);
            Pips.FadeOldest();
            Deck.DiscardHand();
            Log(new CombatEvent(CombatEventKind.TurnEnd, Player.Id, Player.Id, Turn));
        }

        /// <summary>Plays a card from hand. Returns false if it can't be paid for.</summary>
        public bool PlayCard(CardInstance card, Combatant target)
        {
            int cost = card.CurrentCost(this);
            if (!Deck.Hand.Contains(card) || cost > Energy) return false;
            Energy -= cost;
            Deck.Hand.Remove(card);
            CardsPlayedThisTurn++;
            Log(new CombatEvent(CombatEventKind.CardPlayed, Player.Id, target?.Id, cost, card.Id));

            card.UseDiscount(this);

            // Steps resolve one at a time, so "If the target is Burning" sees the step before it.
            var ctx = new Effects.EffectContext(this, card, Player, target);
            foreach (var step in card.Effects)
            {
                step?.Apply(ctx);
                Queue.ResolveAll(this);
                if (IsOver) break;
            }
            Hooks.RaiseCardPlayed(this, card);
            Queue.ResolveAll(this);

            if (card.Definition.Type == CardType.Power) return true;          // powers stay in play
            if (card.Definition.Exhaust) Deck.Exhaust.Add(card); else Deck.Discard.Add(card);
            return true;
        }
    }
}
