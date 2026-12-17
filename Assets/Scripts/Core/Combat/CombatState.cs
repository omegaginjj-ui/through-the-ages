using System;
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
        public readonly ReactionRules Reactions = new ReactionRules();
        /// <summary>Enemy move lists. An enemy without one does nothing on its turn.</summary>
        public readonly Dictionary<Combatant, EnemyBrain> Brains = new Dictionary<Combatant, EnemyBrain>();
        /// <summary>Sheet enemies: act scaling, names, helpers, hand-coded passives.</summary>
        public readonly EnemyRoster Roster = new EnemyRoster();

        // Player debuffs from enemies (How to use rows 65-71).
        public const string Sapped = "Sapped", Exposed = "Exposed", Rooted = "Rooted";

        // Glitch
        public readonly HackQueue Hacks = new HackQueue();
        public readonly InstallRack Installs = new InstallRack();
        public readonly PsychoMeter Psycho = new PsychoMeter();
        /// <summary>Cards that join the hand at the start of next turn (Glitch's ultimates).</summary>
        public readonly List<CardInstance> NextTurnHand = new List<CardInstance>();
        public int Rage;
        public bool KeepRage;
        public bool NextCardTwice;
        public bool NextAttackAddsHpLost;
        public int HpLostThisTurn, HpLostLastTurn;
        public bool HitLastTurn, HitThisRound;
        // Rook
        public readonly PowerCells Cells = new PowerCells();
        public readonly Hardpoints Guns = new Hardpoints();
        /// <summary>Rook's tech slots ("Core", "Legs"). Same holder type as cyberware.</summary>
        public readonly Dictionary<string, Installed> Tech = new Dictionary<string, Installed>();
        public int GuardLostThisRound, GuardLostLastTurn;

        // Theo
        public readonly DivinityTrack Divinity = new DivinityTrack();
        public readonly ShadeHost Shades = new ShadeHost();
        /// <summary>Bonuses that only count while a condition holds (Unconquered Sun).</summary>
        public readonly List<(Func<CombatState, bool> When, int AttackBonus)> ConditionalAttackBonus = new List<(Func<CombatState, bool>, int)>();
        /// <summary>Checks run when the round ends (after the enemy turn): "if you lose no HP this turn".</summary>
        public readonly List<Action> RoundEndChecks = new List<Action>();
        /// <summary>Checks run at the end of the player's turn: Trials.</summary>
        public readonly List<Action> TurnEndChecks = new List<Action>();
        public int DamageDealtThisTurn, HpLostFight, NextAttackBonus, DeathSaves, DeathSaveHp;

        /// <summary>Flat bonuses that aren't tied to installed cyberware.</summary>
        public int AttackBonus, GuardBonus, FirstCardDiscount, DamageReduction;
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
        /// <summary>Bedrock: keep up to this much Guard into the next turn (this turn only).</summary>
        public int RetainGuardNextTurn;
        /// <summary>Mountain Heart: Guard halves at turn start instead of expiring (rest of the fight).</summary>
        public bool GuardDecaysHalf;

        public CombatState(Combatant player, IEnumerable<Combatant> enemies, IEnumerable<CardInstance> deck, RunRandom rng)
        {
            Player = player;
            Enemies = enemies.ToList();
            ShuffleRng = rng.Stream(RunRandom.Shuffle);
            CombatRng = rng.Stream(RunRandom.Combat);
            Deck = new DeckPiles(deck, ShuffleRng);
            ReactionRules.Install(Modifiers);
            // Enemy Strength: +N to each enemy hit, before any multiplier.
            Modifiers.Damage.Add((src, dst, amount) => src != null && src != Player && dst == Player ? amount + src.GetStatus("Strength") : amount);
            // Exposed: the player takes 50% more damage from enemies.
            Modifiers.Damage.Add((src, dst, amount) => dst == Player && src != null && src != Player && Player.GetStatus(Exposed) > 0 ? (int)Math.Floor(amount * 1.5) : amount);
            Modifiers.Damage.Add((src, dst, amount) => dst == Player ? Math.Max(0, amount - DamageReduction) : amount);
            Modifiers.Damage.Add((src, dst, amount) => dst != null && dst.GetStatus("Vulnerable") > 0 ? amount * 2 : amount);
            Modifiers.Block.Add((dst, amount) => dst == Player ? amount + GuardBonus + Installs.GuardBonus + (Divinity.Ascended ? DivinityTrack.AscendGuardBonus : 0) : amount);
        }

        /// <summary>HP loss that skips Guard, tracked for Solo cards.</summary>
        public int PlayerLoseHp(int amount)
        {
            int lost = Player.LoseHp(amount);
            NotePlayerHpLost(lost);
            if (Player.IsDead && DeathSaves > 0) { DeathSaves = 0; Player.Revive(DeathSaveHp); }
            return lost;
        }

        internal void NotePlayerHpLost(int lost)
        {
            if (lost <= 0) return;
            HpLostThisTurn += lost;
            HpLostFight += lost;
            Log(new CombatEvent(CombatEventKind.HpLoss, Player.Id, Player.Id, lost));
            Hooks.RaisePlayerLostHp(this, lost);
        }

        /// <summary>
        /// Turns on the hero's own system before the first turn: Glitch's meter (pass her ultimates),
        /// Rook's reactor, Theo's Divinity. Lyra's pips need nothing.
        /// </summary>
        public void SetupHero(string hero, IEnumerable<CardDefinition> ultimates = null)
        {
            switch (hero?.ToLowerInvariant())
            {
                case "glitch":
                    Psycho.Enabled = true;
                    if (ultimates != null) foreach (var u in ultimates) Psycho.Ultimates[u.Playstyle] = u;
                    break;
                case "rook": Cells.Enabled = true; break;
                case "theo": Divinity.Enable(); break;
            }
        }

        public void SetBrain(Combatant enemy, EnemyBrain brain)
        {
            Brains[enemy] = brain;
            brain.ChooseNext(CombatRng);
        }

        public Intent IntentOf(Combatant enemy) => Brains.TryGetValue(enemy, out var b) ? b.Next : null;

        /// <summary>Helpers (chains, drones, escorts) don't keep a fight going; an enemy waiting to Resurface does.</summary>
        public bool EnemiesBeaten => Enemies.All(e => e.IsDead || Roster.Minions.Contains(e)) && Roster.PendingRevive.Count == 0;
        public bool IsOver => Player.IsDead || EnemiesBeaten;
        public bool Won => !Player.IsDead && EnemiesBeaten;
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
            int keep = GuardDecaysHalf ? Player.Block / 2 : 0;
            int retain = Math.Max(RetainGuardNextTurn, Tech.Values.Where(t => t.Active).Select(t => t.RetainGuardEachTurn).DefaultIfEmpty(0).Max());
            keep = Math.Max(keep, Math.Min(Player.Block, retain));
            Player.ClearBlock();
            Player.GainBlock(keep);
            RetainGuardNextTurn = 0;
            Player.Statuses.Remove("Thorns_Burn");
            Player.Statuses.Remove("Thorns");
            GuardLostLastTurn = GuardLostThisRound; GuardLostThisRound = 0;
            Guns.MountedThisTurn = false;
            if (Cells.Enabled) Cells.Gain(this, Cells.PerTurn(this));
            DamageDealtThisTurn = 0;
            if (Player.GetStatus("Vulnerable") > 0) Player.AddStatus("Vulnerable", -1);
            HitLastTurn = HitThisRound; HitThisRound = false;
            HpLostLastTurn = HpLostThisTurn; HpLostThisTurn = 0;
            Deck.Hand.AddRange(NextTurnHand); NextTurnHand.Clear();
            Energy = StartingEnergy;
            Log(new CombatEvent(CombatEventKind.TurnStart, Player.Id, Player.Id, Turn));
            Queue.TickTurnStart();
            Hacks.TickTurnStart(this);
            Divinity.TurnStart(this);
            Hooks.RaiseTurnStarted(this);
            Roster.OnPlayerTurnStart(this);
            Enqueue(new DrawAction(Player.GetStatus(Rooted) > 0 ? HandSize - 1 : HandSize));
            Queue.ResolveAll(this);
        }

        public void EndPlayerTurn()
        {
            Hooks.RaiseTurnEnded(this);
            Queue.ResolveAll(this);
            Guns.FireAll(this, 1);
            Shades.TurnEnd(this);
            foreach (var check in TurnEndChecks.ToList()) check();
            TurnEndChecks.Clear();
            Queue.ResolveAll(this);
            Divinity.TurnEnd(this);
            Pips.FadeOldest();
            Psycho.EndOfTurnRoll(this);
            // Ash: 2 damage for each one still in hand, then it's gone.
            foreach (var ash in Deck.Hand.Where(c => c.Definition.Id == StatusCards.AshId).ToList())
            {
                Enqueue(new DamageAction(null, Player, StatusCards.AshDamage));
                Queue.ResolveAll(this);
                Deck.Hand.Remove(ash);
                Deck.Exhaust.Add(ash);
            }
            Deck.DiscardHand();
            Log(new CombatEvent(CombatEventKind.TurnEnd, Player.Id, Player.Id, Turn));
            EnemyTurn();
        }

        /// <summary>
        /// Burn ticks first (end of the player's turn, so a Burn kill saves you a hit), then each
        /// living enemy acts on its shown intent, then timed statuses count down and new intents are chosen.
        /// </summary>
        public void EnemyTurn()
        {
            // Debuffs applied during this enemy turn last through the player's next turn.
            var debuffsHeld = new[] { Sapped, Exposed, Rooted }.Where(d => Player.GetStatus(d) > 0).ToList();

            foreach (var enemy in LivingEnemies.ToList())
            {
                int burn = enemy.GetStatus(ReactionRules.Burn);
                if (burn <= 0) continue;
                Enqueue(new DamageAction(null, enemy, burn) { IsReaction = true });
                Queue.ResolveAll(this);
                enemy.AddStatus(ReactionRules.Burn, -1);
            }

            Roster.OnEnemyTurnStart(this);
            foreach (var enemy in Roster.OrderForTurn(this))
            {
                if (IsOver) return;
                if (enemy.IsDead) continue;
                enemy.ClearBlock();
                var intent = IntentOf(enemy);
                if (intent == null) continue;
                if (intent.UsesSteps)
                {
                    Log(new CombatEvent(CombatEventKind.Intent, enemy.Id, Player.Id, 0, intent.Show(this, enemy)));
                    foreach (var step in intent.Steps)
                    {
                        step?.Apply(this, enemy);
                        Queue.ResolveAll(this);
                        if (IsOver || enemy.IsDead) break;
                    }
                    continue;
                }
                Log(new CombatEvent(CombatEventKind.Intent, enemy.Id, Player.Id, intent.Amount, intent.ToString()));
                switch (intent.Kind)
                {
                    case IntentKind.Attack:
                        for (int i = 0; i < Math.Max(1, intent.Times); i++) Enqueue(new EnemyAttackAction(enemy, intent.Amount));
                        break;
                    case IntentKind.Block: Enqueue(new BlockAction(enemy, intent.Amount)); break;
                    case IntentKind.Buff: Enqueue(new StatusAction(enemy, enemy, intent.Status, intent.Amount)); break;
                    case IntentKind.Debuff: Enqueue(new StatusAction(enemy, Player, intent.Status, intent.Amount)); break;
                }
                Queue.ResolveAll(this);
            }
            if (Player.IsDead) return;

            foreach (var enemy in LivingEnemies.ToList())
            {
                foreach (var timed in new[] { ReactionRules.Steamed, ReactionRules.Shattered })
                    if (enemy.GetStatus(timed) > 0) enemy.AddStatus(timed, -1);
                if (Brains.TryGetValue(enemy, out var brain)) brain.ChooseNext(CombatRng);
            }
            Roster.OnEnemyTurnEnd(this);
            foreach (var d in debuffsHeld) Player.AddStatus(d, -1);
            foreach (var check in RoundEndChecks.ToList()) check();
            RoundEndChecks.Clear();
            Queue.ResolveAll(this);
        }

        /// <summary>Plays a card from hand. Returns false if it can't be paid for.</summary>
        public bool PlayCard(CardInstance card, Combatant target)
        {
            int cost = card.CurrentCost(this);
            if (!Deck.Hand.Contains(card) || cost > Energy || StatusCards.IsUnplayable(card)) return false;
            Energy -= cost;
            Deck.Hand.Remove(card);
            CardsPlayedThisTurn++;
            Log(new CombatEvent(CombatEventKind.CardPlayed, Player.Id, target?.Id, cost, card.Id));
            if (Roster.Counters(this, card))
            {
                Deck.Discard.Add(card);                 // countered: paid for, no effects
                return true;
            }

            card.UseDiscount(this);
            Reactions.ThisCard = 0;
            Reactions.AllReactionsThisCard = Reactions.NextCardAllReactions;
            Reactions.NextCardAllReactions = false;
            if (Psycho.Enabled) { Psycho.Add(Psycho.PerCard); Psycho.LastPlaystyle = card.Definition.Playstyle; }
            int passes = NextCardTwice ? 2 : 1;
            NextCardTwice = false;

            // Steps resolve one at a time, so "If the target is Burning" sees the step before it.
            var ctx = new Effects.EffectContext(this, card, Player, target);
            ctx.Steps = card.Effects.ToList();
            ctx.RageAtStart = Rage;
            for (int pass = 0; pass < passes && !IsOver; pass++)
                for (int i = 0; i < ctx.Steps.Count; i++)
                {
                    ctx.StepIndex = i;
                    ctx.Steps[i]?.Apply(ctx);
                    Queue.ResolveAll(this);
                    if (IsOver) break;
                }
            if (!KeepRage) Rage = Math.Max(0, Rage - ctx.RageSpent);
            Reactions.AllReactionsThisCard = false;
            Hooks.RaiseCardPlayed(this, card);
            Queue.ResolveAll(this);

            if (card.Definition.Type == CardType.Power || card.Definition.Type == CardType.Tech) return true;   // stay in play
            if (card.Definition.Type == CardType.Gun && Guns.Holds(card)) return true;                         // on a hardpoint until out of ammo
            if (card.Definition.Exhaust) Deck.Exhaust.Add(card); else Deck.Discard.Add(card);
            return true;
        }
    }
}
