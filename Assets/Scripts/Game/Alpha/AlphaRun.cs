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
    /// The Lyra alpha run, without any drawing: a fixed six-stop Elemental Age path, HP carried between fights,
    /// pick-1-of-3 card rewards from a small Lyra card pool, a rest stop, and the Drowned Titan at the end.
    /// The screen (LyraAlpha) drives this; tests drive it directly.
    /// </summary>
    public sealed class AlphaRun
    {
        public const int MaxHp = 70;

        /// <summary>The alpha's Lyra cards (Juno's pick, 2026-12-18): starters plus 4 per playstyle and 2 bridges.</summary>
        public static readonly string[] CardPool =
        {
            "lyra.ember_bolt", "lyra.tide_ward", "lyra.prism_burst", "lyra.thunderhead",
            "lyra.flame_lash", "lyra.cinder_rain", "lyra.scorch", "lyra.inferno",
            "lyra.tide_touch", "lyra.stone_fist", "lyra.bedrock", "lyra.tidal_wave",
            "lyra.spark", "lyra.crackle", "lyra.thunderclap", "lyra.storm_surge",
            "lyra.steam_cloud", "lyra.starfire_lance",
        };

        public enum StopKind { Fight, Elite, Rest, Boss }

        public sealed class Stop
        {
            public StopKind Kind; public string Name; public string Background;
            public List<(string Enemy, int Min, int Max)> Enemies = new List<(string, int, int)>();
        }

        public static List<Stop> Path() => new List<Stop>
        {
            Fight(StopKind.Fight, "Witch Coven", "bg_elemental_battle", ("ea.hedge_witch", 2, 3)),
            Fight(StopKind.Fight, "Stormhound Pack", "bg_elemental_battle", ("ea.stormhound", 3, 3)),
            Fight(StopKind.Fight, "Wreckers' Shore", "bg_elemental_battle", ("ea.saltmere_wrecker", 1, 1), ("ea.stormhound", 1, 1)),
            Fight(StopKind.Elite, "Rune-warden", "bg_elemental_battle", ("ea.rune_warden", 1, 1)),
            new Stop { Kind = StopKind.Rest, Name = "Campfire", Background = "bg_elemental_battle" },
            Fight(StopKind.Boss, "The Drowned Titan", "bg_highspire_boss", ("ea.drowned_titan", 1, 1)),
        };

        static Stop Fight(StopKind kind, string name, string bg, params (string, int, int)[] enemies) =>
            new Stop { Kind = kind, Name = name, Background = bg, Enemies = enemies.ToList() };

        public readonly List<Stop> Stops = Path();
        public readonly Dictionary<string, CardDefinition> Cards = new Dictionary<string, CardDefinition>();
        public readonly List<EnemyDefinition> EnemyDefs;
        public readonly List<CardDefinition> Deck = new List<CardDefinition>();
        public readonly SeededRandom Rng;
        public readonly ulong Seed;
        public int Hp = MaxHp;
        public int StopIndex;
        public int FightCount;
        public List<CardDefinition> Offer = new List<CardDefinition>();
        public CombatState Combat;
        public readonly List<string> Warnings = new List<string>();

        public Stop Current => StopIndex < Stops.Count ? Stops[StopIndex] : null;
        public bool Finished => StopIndex >= Stops.Count || Hp <= 0;
        public bool Won => StopIndex >= Stops.Count && Hp > 0;

        public AlphaRun(string cardsCsv, string enemiesCsv, ulong seed)
        {
            Seed = seed;
            Rng = new SeededRandom(seed * 7919UL + 17UL);
            foreach (var c in SheetLoader.Cards(cardsCsv, Warnings)) Cards[c.Id] = c;
            EnemyDefs = SheetLoader.Enemies(enemiesCsv, Warnings);
            foreach (var id in CardPool.Where(id => !Cards.ContainsKey(id))) Warnings.Add($"Alpha card missing from the sheet: {id}");
            foreach (var c in CardPool.Where(Cards.ContainsKey).Select(id => Cards[id]))
                for (int i = 0; i < c.StarterCopies; i++) Deck.Add(c);
        }

        /// <summary>Starts the fight at the current stop.</summary>
        public CombatState StartFight()
        {
            var stop = Current;
            FightCount++;
            int uid = 1;
            var player = new Combatant("Lyra", MaxHp);
            if (Hp < MaxHp) player.LoseHp(MaxHp - Hp);
            Combat = new CombatState(player, new List<Combatant>(), Deck.Select(d => new CardInstance(uid++, d)),
                new RunRandom(Seed + (ulong)FightCount * 1000UL));
            Combat.Roster.Act = 1;
            Combat.Roster.AddToLibrary(EnemyDefs);
            Combat.SetupHero("lyra");
            foreach (var (enemy, min, max) in stop.Enemies)
            {
                if (!Combat.Roster.Library.TryGetValue(enemy, out var def)) { Warnings.Add($"Enemy missing: {enemy}"); continue; }
                int n = max > min ? Rng.Range(min, max + 1) : min;
                for (int i = 0; i < n; i++) Combat.Roster.Spawn(Combat, def);
            }
            Combat.StartPlayerTurn();
            return Combat;
        }

        /// <summary>Call once the fight is over. Wins roll a card offer (none after the boss).</summary>
        public void EndFight()
        {
            Hp = Combat.Player.Hp;
            if (Hp <= 0) return;
            var kind = Current.Kind;
            Offer = kind == StopKind.Boss ? new List<CardDefinition>() : RollOffer(kind == StopKind.Elite);
            if (Offer.Count == 0) StopIndex++;
        }

        public void TakeReward(CardDefinition pick)
        {
            if (pick != null) Deck.Add(pick);
            Offer.Clear();
            StopIndex++;
        }

        public const float RestHeal = 0.3f;
        public int RestAmount => (int)(MaxHp * RestHeal);

        public void Rest()
        {
            Hp = System.Math.Min(MaxHp, Hp + RestAmount);
            StopIndex++;
        }

        /// <summary>3 different non-starter cards: common 60%, uncommon 30%, rare 10% (elites: uncommon or better).</summary>
        public List<CardDefinition> RollOffer(bool elite)
        {
            var pool = CardPool.Where(Cards.ContainsKey).Select(id => Cards[id]).Where(c => c.Rarity != CardRarity.Starter).ToList();
            var offer = new List<CardDefinition>();
            for (int i = 0; i < 3 && pool.Count > 0; i++)
            {
                int roll = Rng.Range(0, 100);
                var want = roll < 10 ? CardRarity.Rare : roll < 40 || elite ? CardRarity.Uncommon : CardRarity.Common;
                var options = pool.Where(c => c.Rarity >= want).ToList();
                if (want == CardRarity.Common) options = pool.Where(c => c.Rarity == CardRarity.Common).ToList();
                if (options.Count == 0) options = pool;
                var pick = options[Rng.Range(0, options.Count)];
                offer.Add(pick);
                pool.Remove(pick);
            }
            return offer;
        }

        /// <summary>The card's element for art/sound: the first of fire/water/earth/lightning in its tags, "prism" for bridges.</summary>
        public static string ElementOf(CardDefinition c)
        {
            foreach (var t in c.Tags)
                switch (t)
                {
                    case "fire": case "water": case "earth": case "lightning": return t;
                    case "prism": return "prism";
                }
            return c.Playstyle == "bridge" ? "prism" : "prism";
        }
    }
}
