using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Effects;
using TTA.Enemies;
using UnityEngine;

namespace TTA.Data
{
    /// <summary>
    /// Turns the card sheet's CSV tabs into definitions. Used by the editor importers (which save them as assets)
    /// and by the alpha build at runtime (which reads the bundled CSV straight from Resources, no import step).
    /// Columns are found by header name, so adding sheet columns is safe.
    /// </summary>
    public static class SheetLoader
    {
        public sealed class Row
        {
            readonly List<string> header, cells;
            public Row(List<string> header, List<string> cells) { this.header = header; this.cells = cells; }
            public string this[string name] { get { int i = header.IndexOf(name); return i >= 0 && i < cells.Count ? cells[i].Trim() : ""; } }
        }

        public static List<Row> Rows(string csvText, out List<string> header)
        {
            var rows = Csv.Parse(csvText ?? "");
            header = rows.Count > 0 ? rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList() : new List<string>();
            var h = header;
            return rows.Skip(1).Select(r => new Row(h, r)).Where(r => r["id"].Length > 0).ToList();
        }

        public static bool LooksLikeEnemies(List<string> header) => header.Contains("intents") && header.Contains("passives");

        // ---------- cards ----------

        public static List<CardDefinition> Cards(string csvText, List<string> warnings = null)
        {
            var list = new List<CardDefinition>();
            foreach (var r in Rows(csvText, out _))
            {
                var c = ScriptableObject.CreateInstance<CardDefinition>();
                FillCard(c, r, HeroFromId(r["id"], null), warnings);
                list.Add(c);
            }
            return list;
        }

        public static void FillCard(CardDefinition card, Row r, string hero, List<string> warnings)
        {
            var id = r["id"];
            card.Id = id;
            card.name = id;
            card.Hero = hero;
            card.DisplayName = r["name"];
            card.Playstyle = r["playstyle"];
            card.Rarity = ParseRarity(r["rarity"], id, warnings);
            card.Cost = int.TryParse(r["cost"], out var cost) ? cost : 0;
            card.Type = ParseEnum(r["type"], CardType.Skill, id, warnings);
            card.Target = ParseEnum(r["target"], CardTarget.One, id, warnings);
            card.Keywords = SplitList(r["keywords"]);
            card.Text = r["text"];
            card.EffectsSource = r["effects"];
            card.Tags = SplitList(r["tags"]).Select(t => t.ToLowerInvariant()).ToList();
            card.StarterCopies = ParseStarter(r["starter"], id, warnings);
            card.SoundVerb = r["sound_verb"];
            card.Status = r["status"];
            card.Notes = r["notes"];
            var parsed = EffectParser.Parse(card.EffectsSource);
            card.Effects = parsed.Steps;
            warnings?.AddRange(parsed.Warnings.Select(w => $"{id}: {w}"));
        }

        /// <summary>"lyra.ember_bolt" -> "Lyra".</summary>
        public static string HeroFromId(string id, string fallback)
        {
            int dot = id.IndexOf('.');
            var raw = dot > 0 ? id.Substring(0, dot) : fallback;
            return string.IsNullOrEmpty(raw) ? "Unsorted" : char.ToUpperInvariant(raw[0]) + raw.Substring(1);
        }

        static CardRarity ParseRarity(string s, string id, List<string> warnings)
        {
            switch (s.ToLowerInvariant().Replace("-", " ").Trim())
            {
                case "starter": return CardRarity.Starter;
                case "common": return CardRarity.Common;
                case "uncommon": return CardRarity.Uncommon;
                case "rare": return CardRarity.Rare;
                case "legendary": return CardRarity.Legendary;
                case "full art rare": return CardRarity.Legendary;   // old name
                case "ultimate": return CardRarity.Ultimate;
                default: warnings?.Add($"{id}: unknown rarity '{s}', using Common"); return CardRarity.Common;
            }
        }

        /// <summary>Blank or "no" = 0, "yes" = 1, a number = that many copies.</summary>
        static int ParseStarter(string s, string id, List<string> warnings)
        {
            if (s.Length == 0 || s.Equals("no", StringComparison.OrdinalIgnoreCase)) return 0;
            if (s.Equals("yes", StringComparison.OrdinalIgnoreCase)) return 1;
            if (int.TryParse(s, out var n) && n >= 0) return n;
            warnings?.Add($"{id}: starter '{s}' should be blank, yes or a number");
            return 0;
        }

        static T ParseEnum<T>(string s, T fallback, string id, List<string> warnings) where T : struct
        {
            if (Enum.TryParse(s, true, out T value)) return value;
            warnings?.Add($"{id}: unknown {typeof(T).Name} '{s}', using {fallback}");
            return fallback;
        }

        static List<string> SplitList(string s) => s.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        // ---------- enemies ----------

        public static List<EnemyDefinition> Enemies(string csvText, List<string> warnings = null)
        {
            var list = new List<EnemyDefinition>();
            foreach (var r in Rows(csvText, out _))
            {
                var d = ScriptableObject.CreateInstance<EnemyDefinition>();
                FillEnemy(d, r, warnings);
                list.Add(d);
            }
            return list;
        }

        public static void FillEnemy(EnemyDefinition def, Row r, List<string> warnings)
        {
            var id = r["id"];
            def.Id = id; def.name = id;
            def.DisplayName = r["name"];
            def.Era = r["era"];
            def.Region = r["region"];
            def.Tier = r["tier"].ToLowerInvariant();
            def.Layer = r["layer"].ToLowerInvariant();
            def.Floors = r["floors"].ToLowerInvariant();
            def.HpText = r["hp"];
            def.PatternText = r["pattern"];
            def.IntentsText = r["intents"];
            def.Passives = r["passives"];
            def.Encounter = r["encounter"];
            def.EncounterIds = r["encounter_ids"];
            def.Status = r["status"];
            def.Notes = r["notes"];
            warnings?.AddRange(def.ParseFromText().Select(w => $"{id}: {w}"));
            if (def.HpMin <= 0) warnings?.Add($"{id}: couldn't read hp '{def.HpText}'");
        }
    }
}
