using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Combat;
using TTA.Data;
using TTA.Enemies;
using TTA.Run;

namespace TTA.Game.Alpha
{
    /// <summary>
    /// The Lyra alpha run, without any drawing: the branching Elemental Age map (Game Design's Map tab), gold,
    /// card rewards, shops, events, rests, treasure and a random era boss. The screen (LyraAlpha) drives this;
    /// tests drive it directly. Relics aren't built yet: relic rewards are noted and skipped.
    /// </summary>
    public sealed class AlphaRun
    {
        /// <summary>The alpha's Lyra cards (Juno's pick, 2026-12-18): starters plus 4 per playstyle and 2 bridges.</summary>
        public static readonly string[] CardPool =
        {
            "lyra.ember_bolt", "lyra.tide_ward", "lyra.prism_burst", "lyra.thunderhead",
            "lyra.flame_lash", "lyra.cinder_rain", "lyra.scorch", "lyra.inferno",
            "lyra.tide_touch", "lyra.stone_fist", "lyra.bedrock", "lyra.tidal_wave",
            "lyra.spark", "lyra.crackle", "lyra.thunderclap", "lyra.storm_surge",
            "lyra.steam_cloud", "lyra.starfire_lance",
        };
        public const string Era = "Elemental Age";

        public readonly Dictionary<string, CardDefinition> Cards = new Dictionary<string, CardDefinition>();
        public readonly List<EnemyDefinition> EnemyDefs;
        public readonly List<EventDef> Events;
        public readonly List<CardDefinition> Deck = new List<CardDefinition>();
        public readonly SeededRandom Rng;
        public readonly ulong Seed;
        public readonly RunMap Map;
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Log = new List<string>();     // what just happened (events, shop)

        public int MaxHp = 80, Hp = 80, Gold = 99;   // Balance report 6
        public MapNode Current;
        public bool BossRevealed, BossBeaten, SkipNextReward;
        public int RemovalPrice = 75;
        public int FightCount;
        public List<CardDefinition> Offer = new List<CardDefinition>();
        public CombatState Combat;
        public NodeKind CombatKind;
        public EventDef CurrentEvent;
        public readonly HashSet<string> SeenEvents = new HashSet<string>();
        /// <summary>Cards the player must pick from their deck next: ("remove"|"duplicate", count).</summary>
        public string PendingPick; public int PendingPickCount;
        public Shop CurrentShop;
        EncounterBook.Group lastGroup;

        public bool Finished => Hp <= 0 || BossBeaten;
        public bool Won => BossBeaten && Hp > 0;
        public IEnumerable<MapNode> Choices => Current == null ? Map.Rows[0] : Current.Next;
        public int Floor => Current == null ? 0 : Current.Row + 1;

        public AlphaRun(string cardsCsv, string enemiesCsv, string eventsCsv, ulong seed)
        {
            Seed = seed;
            Rng = new SeededRandom(seed * 7919UL + 17UL);
            foreach (var c in SheetLoader.Cards(cardsCsv, Warnings)) Cards[c.Id] = c;
            EnemyDefs = SheetLoader.Enemies(enemiesCsv, Warnings).Where(d => d.Era == Era).ToList();
            Events = EventDef.Load(eventsCsv ?? "").Where(e => (e.Era == "any" || e.Era == Era) && e.Id != "ev.echoing_duel").ToList();
            foreach (var id in CardPool.Where(id => !Cards.ContainsKey(id))) Warnings.Add($"Alpha card missing from the sheet: {id}");
            foreach (var c in CardPool.Where(Cards.ContainsKey).Select(id => Cards[id]))
                for (int i = 0; i < c.StarterCopies; i++) Deck.Add(c);

            Map = new RunMap(Rng);
            var groups = EncounterBook.FromSheet(EnemyDefs, Warnings);
            var bosses = groups.Where(g => g.Tier == "boss").ToList();
            Map.Boss.Group = bosses.Count > 0 ? bosses[Rng.Range(0, bosses.Count)] : null;
        }

        IEnumerable<CardDefinition> Pool => CardPool.Where(Cards.ContainsKey).Select(id => Cards[id]).Where(c => c.Rarity != CardRarity.Starter);

        // ---------- moving on the map ----------

        public void Enter(MapNode node)
        {
            Current = node;
            node.Visited = true;
            Log.Clear();
            switch (node.Kind)
            {
                case NodeKind.Fight: case NodeKind.Elite: case NodeKind.Boss:
                    node.Group = node.Group ?? PickGroup(node);
                    break;
                case NodeKind.Event: CurrentEvent = PickEvent(); break;
                case NodeKind.Shop: CurrentShop = new Shop(this); break;
                case NodeKind.Treasure:
                    // Relics aren't built yet, so the chest gives gold and a card choice for now.
                    GainGold(50);
                    Offer = RollOffer(RewardOdds.Normal);
                    Log.Add("The chest holds 50 gold and a card (relics come in a later build).");
                    break;
            }
            if (node.Row + 1 >= RunMap.Floors) BossRevealed = true;
        }

        EncounterBook.Group PickGroup(MapNode node)
        {
            var groups = EncounterBook.FromSheet(EnemyDefs);
            bool IsEarly(EncounterBook.Group g) => !g.LateOnly && g.Members.All(m => EnemyDefs.First(d => d.Id == m.Enemy).Floors == "early");
            List<EncounterBook.Group> options;
            if (node.Kind == NodeKind.Elite) options = groups.Where(g => g.Tier == "elite").ToList();
            else if (node.Row + 1 <= 7) options = groups.Where(g => g.Tier == "normal" && IsEarly(g)).ToList();
            else options = groups.Where(g => g.Tier == "normal" && !IsEarly(g)).ToList();
            if (options.Count > 1) options.Remove(lastGroup);
            if (options.Count == 0) options = groups.Where(g => g.Tier == "normal").ToList();
            lastGroup = options[Rng.Range(0, options.Count)];
            return lastGroup;
        }

        EventDef PickEvent()
        {
            var options = Events.Where(e => !SeenEvents.Contains(e.Id)).ToList();
            if (options.Count == 0) return null;
            var e = options[Rng.Range(0, options.Count)];
            SeenEvents.Add(e.Id);
            return e;
        }

        // ---------- fights ----------

        public CombatState StartFight() => StartFight(Current.Group, Current.Kind);

        public CombatState StartFight(EncounterBook.Group group, NodeKind kind)
        {
            FightCount++;
            CombatKind = kind;
            int uid = 1;
            var player = new Combatant("Lyra", MaxHp);
            if (Hp < MaxHp) player.LoseHp(MaxHp - Hp);
            Combat = new CombatState(player, new List<Combatant>(), Deck.Select(d => new CardInstance(uid++, d)),
                new RunRandom(Seed + (ulong)FightCount * 1000UL));
            Combat.Roster.Act = 1;
            Combat.Roster.AddToLibrary(EnemyDefs);
            Combat.SetupHero("lyra");
            if (group != null)
                foreach (var m in EncounterBook.Spawn(Combat, group)) Warnings.Add($"Enemy missing: {m}");
            Combat.StartPlayerTurn();
            return Combat;
        }

        /// <summary>Call once the fight is over: HP carries, gold and a card offer for a win.</summary>
        public void EndFight()
        {
            Hp = Combat.Player.Hp;
            Log.Clear();
            if (Hp <= 0) return;
            bool hollowRoad = Current != null && Current.Lane == 2;
            int gold = CombatKind == NodeKind.Boss ? 80 : CombatKind == NodeKind.Elite ? Rng.Range(26, 35) : Rng.Range(13, 18);
            if (hollowRoad) gold = gold * 5 / 4;
            GainGold(gold);
            if (CombatKind == NodeKind.Boss) { BossBeaten = true; Hp = MaxHp; return; }
            if (SkipNextReward) { SkipNextReward = false; Log.Add("You promised to skip this card reward."); return; }
            Offer = RollOffer(CombatKind == NodeKind.Elite ? RewardOdds.Elite : RewardOdds.Normal);
            if (CombatKind == NodeKind.Elite) Log.Add("Elites will also drop a hero relic once relics are built.");
        }

        public void TakeReward(CardDefinition pick)
        {
            if (pick != null) Deck.Add(pick);
            Offer.Clear();
        }

        void GainGold(int n) { Gold += n; Log.Add($"+{n} gold"); }

        // ---------- rewards ----------

        public enum RewardOdds { Normal, Elite, Uncommon, Rare }

        /// <summary>3 different cards. Normal 60/32/8, elite 40/45/15 (common/uncommon/rare); falls back to any rarity if a tier is empty.</summary>
        public List<CardDefinition> RollOffer(RewardOdds odds)
        {
            var pool = Pool.ToList();
            var offer = new List<CardDefinition>();
            for (int i = 0; i < 3 && pool.Count > 0; i++)
            {
                var want = RollRarity(odds);
                var options = pool.Where(c => c.Rarity == want || (want == CardRarity.Rare && c.Rarity == CardRarity.Legendary)).ToList();
                if (options.Count == 0) options = pool;
                var pick = options[Rng.Range(0, options.Count)];
                offer.Add(pick);
                pool.Remove(pick);
            }
            return offer;
        }

        CardRarity RollRarity(RewardOdds odds)
        {
            if (odds == RewardOdds.Uncommon) return CardRarity.Uncommon;
            if (odds == RewardOdds.Rare) return CardRarity.Rare;
            int roll = Rng.Range(0, 100);
            int c = odds == RewardOdds.Elite ? 40 : 60, u = odds == RewardOdds.Elite ? 45 : 32;
            return roll < c ? CardRarity.Common : roll < c + u ? CardRarity.Uncommon : CardRarity.Rare;
        }

        CardDefinition RandomCard(CardRarity rarity)
        {
            var options = Pool.Where(c => c.Rarity == rarity).ToList();
            if (options.Count == 0) options = Pool.ToList();
            return options[Rng.Range(0, options.Count)];
        }

        // ---------- rest, purge, deck picks ----------

        public int RestAmount => MaxHp * 3 / 10;
        public void Rest() { Heal(RestAmount); }
        public void Heal(int n) { int before = Hp; Hp = System.Math.Min(MaxHp, Hp + System.Math.Max(0, n)); if (Hp > before) Log.Add($"Healed {Hp - before}"); }

        public void StartPick(string what, int count) { PendingPick = what; PendingPickCount = count; }

        /// <summary>Resolves one card picked from the deck for the pending Remove / Duplicate.</summary>
        public void Pick(CardDefinition card)
        {
            if (PendingPick == null) return;
            if (card != null)
            {
                if (PendingPick == "remove") { Deck.Remove(card); Log.Add($"Removed {card.DisplayName}"); }
                else if (PendingPick == "duplicate") { Deck.Add(card); Log.Add($"Copied {card.DisplayName}"); }
            }
            if (--PendingPickCount <= 0) PendingPick = null;
        }

        // ---------- events ----------

        /// <summary>Applies an option's steps. Steps needing a choice set Offer / PendingPick / a pending fight for the screen.</summary>
        public EncounterBook.Group ChooseOption(EventOption option)
        {
            EncounterBook.Group fight = null;
            foreach (var step in option.Steps) fight = ApplyStep(step) ?? fight;
            CurrentEvent = null;
            return fight;
        }

        EncounterBook.Group ApplyStep(string step)
        {
            var p = step.Split(' ');
            string a(int i) => i < p.Length ? p[i] : "";
            int n(int i) => int.TryParse(a(i).TrimStart('+'), out var v) ? v : 0;
            switch (p[0])
            {
                case "Gold": Gold = System.Math.Max(0, Gold + n(1)); Log.Add(n(1) >= 0 ? $"+{n(1)} gold" : $"{n(1)} gold"); break;
                case "Hp":
                    if (n(1) < 0) { Hp = System.Math.Max(1, Hp + n(1)); Log.Add($"Lost {-n(1)} HP"); } else Heal(n(1));
                    break;
                case "MaxHp":
                    MaxHp = System.Math.Max(1, MaxHp + n(1)); Hp = System.Math.Min(Hp, MaxHp);
                    if (n(1) > 0) Hp += n(1);
                    Log.Add($"{(n(1) >= 0 ? "+" : "")}{n(1)} max HP");
                    break;
                case "Heal": Heal(n(1)); break;
                case "HealPct": Heal(MaxHp * n(1) / 100); break;
                case "Card":
                {
                    var r = a(1) == "rare" ? CardRarity.Rare : a(1) == "uncommon" ? CardRarity.Uncommon : CardRarity.Common;
                    var c = RandomCard(r); Deck.Add(c); Log.Add($"Added {c.DisplayName}");
                    break;
                }
                case "ChooseCard":
                    Offer = RollOffer(a(1) == "elite" ? RewardOdds.Elite : a(1) == "uncommon" ? RewardOdds.Uncommon : a(1) == "rare" ? RewardOdds.Rare : RewardOdds.Normal);
                    break;
                case "CardOtherHero":
                {
                    var c = RandomCard(CardRarity.Common); Deck.Add(c);
                    Log.Add($"Added {c.DisplayName} (other heroes' cards arrive with their builds)");
                    break;
                }
                case "Remove": StartPick("remove", System.Math.Max(1, n(1))); break;
                case "Duplicate": StartPick("duplicate", System.Math.Max(1, n(1))); break;
                case "AddCard":
                {
                    var c = StatusCards.Get(a(1)); Deck.Add(c); Log.Add($"Cursed: {a(1)} added to your deck");
                    break;
                }
                case "Fight":
                {
                    var ids = step.Substring(6).Trim();
                    var g = new EncounterBook.Group { Name = "Ambush", Era = Era, Tier = "elite" };
                    foreach (var m in ids.Split(new[] { "; " }, System.StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = m.Trim().Split(' ');
                        int min = 1, max = 1;
                        if (parts.Length > 1 && parts[1].StartsWith("x"))
                        {
                            var nums = parts[1].Substring(1).Split('-');
                            int.TryParse(nums[0], out min); max = nums.Length > 1 && int.TryParse(nums[1], out var hi) ? hi : min;
                        }
                        g.Members.Add((parts[0], min, max));
                    }
                    return g;
                }
                case "Relic": case "RelicAtNextRest": Log.Add("A relic! (Relics come in a later build.)"); break;
                case "RevealBoss": BossRevealed = true; Log.Add($"The boss of this act: {Map.Boss.Group?.Name}"); break;
                case "SkipNextCardReward": SkipNextReward = true; break;
                case "Chance":
                {
                    // "Chance 50 HealPct 25 else Fight ef.scav_raider x2-3"
                    var body = step.Substring(7 + a(1).Length).Trim();
                    var halves = body.Split(new[] { " else " }, System.StringSplitOptions.None);
                    bool hit = Rng.Range(0, 100) < n(1);
                    var pickStep = hit ? halves[0] : halves.Length > 1 ? halves[1] : "";
                    if (pickStep.Length > 0) return ApplyStep(pickStep);
                    break;
                }
                default: Warnings.Add($"Event step not built yet: {step}"); break;
            }
            return null;
        }

        /// <summary>The card's element for art/sound: the first of fire/water/earth/lightning in its tags, "prism" otherwise.</summary>
        public static string ElementOf(CardDefinition c)
        {
            foreach (var t in c.Tags)
                switch (t)
                {
                    case "fire": case "water": case "earth": case "lightning": return t;
                }
            return "prism";
        }
    }

    /// <summary>Shop (Map tab): 2 common, 2 uncommon, 1 rare, one random card 50% off; card removal 75 (+25 each use). Prices +/-10%.</summary>
    public sealed class Shop
    {
        public sealed class Slot { public CardDefinition Card; public int Price; public bool Sold; public bool Sale; }
        public readonly List<Slot> Slots = new List<Slot>();
        public bool RemovalUsed;
        readonly AlphaRun run;

        public Shop(AlphaRun run)
        {
            this.run = run;
            var pool = AlphaRun.CardPool.Where(run.Cards.ContainsKey).Select(id => run.Cards[id]).Where(c => c.Rarity != CardRarity.Starter).ToList();
            foreach (var r in new[] { CardRarity.Common, CardRarity.Common, CardRarity.Uncommon, CardRarity.Uncommon, CardRarity.Rare })
            {
                var options = pool.Where(c => c.Rarity == r || (r == CardRarity.Rare && c.Rarity == CardRarity.Legendary)).ToList();
                if (options.Count == 0) options = pool;
                if (options.Count == 0) break;
                var card = options[run.Rng.Range(0, options.Count)];
                pool.Remove(card);
                int basePrice = card.Rarity == CardRarity.Common ? 50 : card.Rarity == CardRarity.Uncommon ? 75 : card.Rarity == CardRarity.Legendary ? 250 : 150;
                Slots.Add(new Slot { Card = card, Price = basePrice * run.Rng.Range(90, 111) / 100 });
            }
            if (Slots.Count > 0) { var s = Slots[run.Rng.Range(0, Slots.Count)]; s.Sale = true; s.Price /= 2; }
        }

        public bool Buy(Slot s)
        {
            if (s.Sold || run.Gold < s.Price) return false;
            run.Gold -= s.Price; s.Sold = true; run.Deck.Add(s.Card);
            run.Log.Add($"Bought {s.Card.DisplayName}");
            return true;
        }

        public bool BuyRemoval()
        {
            if (RemovalUsed || run.Gold < run.RemovalPrice) return false;
            run.Gold -= run.RemovalPrice; run.RemovalPrice += 25; RemovalUsed = true;
            run.StartPick("remove", 1);
            return true;
        }
    }
}
