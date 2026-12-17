using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TTA.Cards;
using TTA.Effects;
using UnityEditor;
using UnityEngine;

namespace TTA.EditorTools
{
    /// <summary>
    /// Imports one hero tab of the shared card sheet (File > Download > CSV in Google Sheets).
    /// Columns are found by header name, so adding or removing sheet columns is safe.
    /// Writes Assets/Content/Heroes/&lt;Hero&gt;/Cards/&lt;id&gt;.asset, updating existing assets in place
    /// so references survive re-imports. Cards no longer in the sheet are listed, not deleted.
    /// </summary>
    public static class CardCsvImporter
    {
        private const string Root = "Assets/Content/Heroes";

        [MenuItem("Tools/Through the Ages/Import Card CSV...")]   // hero tabs and the Enemies tab
        public static void ImportFromMenu()
        {
            var path = EditorUtility.OpenFilePanel("Card sheet tab (CSV)", "", "csv");
            if (string.IsNullOrEmpty(path)) return;
            var report = Import(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
            Debug.Log(report);
        }

        public static string Import(string csvText, string fallbackHero)
        {
            var rows = Csv.Parse(csvText);
            if (rows.Count < 2) return "Card import: no rows.";

            var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
            if (EnemyCsvImporter.LooksLikeEnemies(header)) return EnemyCsvImporter.Import(csvText);
            int Col(string name) => header.IndexOf(name);
            string Get(List<string> r, string name) { int i = Col(name); return i >= 0 && i < r.Count ? r[i].Trim() : ""; }

            if (Col("id") < 0) return "Card import: no 'id' column in the header row.";

            int created = 0, updated = 0;
            var warnings = new List<string>();
            var seen = new HashSet<string>();
            string hero = null;

            foreach (var r in rows.Skip(1))
            {
                var id = Get(r, "id");
                if (string.IsNullOrEmpty(id)) continue;
                if (!seen.Add(id)) { warnings.Add($"{id}: duplicate id, skipped"); continue; }

                hero = HeroFromId(id, fallbackHero);
                var dir = $"{Root}/{hero}/Cards";
                EnsureFolder(dir);
                var assetPath = $"{dir}/{id}.asset";

                var card = AssetDatabase.LoadAssetAtPath<CardDefinition>(assetPath);
                bool isNew = card == null;
                if (isNew) card = ScriptableObject.CreateInstance<CardDefinition>();

                card.Id = id;
                card.name = id;
                card.Hero = hero;
                card.DisplayName = Get(r, "name");
                card.Playstyle = Get(r, "playstyle");
                card.Rarity = ParseRarity(Get(r, "rarity"), id, warnings);
                card.Cost = int.TryParse(Get(r, "cost"), out var cost) ? cost : 0;
                card.Type = ParseEnum(Get(r, "type"), CardType.Skill, id, warnings);
                card.Target = ParseEnum(Get(r, "target"), CardTarget.One, id, warnings);
                card.Keywords = SplitList(Get(r, "keywords"));
                card.Text = Get(r, "text");
                card.EffectsSource = Get(r, "effects");
                card.Tags = SplitList(Get(r, "tags")).Select(t => t.ToLowerInvariant()).ToList();
                card.StarterCopies = ParseStarter(Get(r, "starter"), id, warnings);
                card.SoundVerb = Get(r, "sound_verb");
                card.Status = Get(r, "status");
                card.Notes = Get(r, "notes");

                var parsed = EffectParser.Parse(card.EffectsSource);
                card.Effects = parsed.Steps;
                warnings.AddRange(parsed.Warnings.Select(w => $"{id}: {w}"));

                if (isNew) { AssetDatabase.CreateAsset(card, assetPath); created++; }
                else { EditorUtility.SetDirty(card); updated++; }
            }

            AssetDatabase.SaveAssets();

            var stale = new List<string>();
            if (hero != null)
                foreach (var guid in AssetDatabase.FindAssets("t:CardDefinition", new[] { $"{Root}/{hero}/Cards" }))
                {
                    var existing = AssetDatabase.LoadAssetAtPath<CardDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    if (existing != null && !seen.Contains(existing.Id)) stale.Add(existing.Id);
                }

            var msg = $"Card import ({hero}): {created} new, {updated} updated, {warnings.Count} warnings.";
            if (stale.Count > 0) msg += $"\nNot in the sheet any more (delete by hand if renamed): {string.Join(", ", stale)}";
            if (warnings.Count > 0) msg += "\n" + string.Join("\n", warnings);
            return msg;
        }

        /// <summary>"lyra.ember_bolt" -> "Lyra".</summary>
        private static string HeroFromId(string id, string fallback)
        {
            int dot = id.IndexOf('.');
            var raw = dot > 0 ? id.Substring(0, dot) : fallback;
            return string.IsNullOrEmpty(raw) ? "Unsorted" : char.ToUpperInvariant(raw[0]) + raw.Substring(1);
        }

        private static CardRarity ParseRarity(string s, string id, List<string> warnings)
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
                default: warnings.Add($"{id}: unknown rarity '{s}', using Common"); return CardRarity.Common;
            }
        }

        /// <summary>Blank or "no" = 0, "yes" = 1, a number = that many copies.</summary>
        private static int ParseStarter(string s, string id, List<string> warnings)
        {
            if (s.Length == 0 || s.Equals("no", StringComparison.OrdinalIgnoreCase)) return 0;
            if (s.Equals("yes", StringComparison.OrdinalIgnoreCase)) return 1;
            if (int.TryParse(s, out var n) && n >= 0) return n;
            warnings.Add($"{id}: starter '{s}' should be blank, yes or a number");
            return 0;
        }

        private static T ParseEnum<T>(string s, T fallback, string id, List<string> warnings) where T : struct
        {
            if (Enum.TryParse(s, true, out T value)) return value;
            warnings.Add($"{id}: unknown {typeof(T).Name} '{s}', using {fallback}");
            return fallback;
        }

        private static List<string> SplitList(string s) =>
            s.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        private static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            var current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
