using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TTA.Cards;
using TTA.Data;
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
            var rows = SheetLoader.Rows(csvText, out var header);
            if (SheetLoader.LooksLikeEnemies(header)) return EnemyCsvImporter.Import(csvText);
            if (rows.Count == 0) return "Card import: no rows.";
            if (!header.Contains("id")) return "Card import: no 'id' column in the header row.";

            int created = 0, updated = 0;
            var warnings = new List<string>();
            var seen = new HashSet<string>();
            string hero = null;

            foreach (var r in rows)
            {
                var id = r["id"];
                if (!seen.Add(id)) { warnings.Add($"{id}: duplicate id, skipped"); continue; }

                hero = SheetLoader.HeroFromId(id, fallbackHero);
                var dir = $"{Root}/{hero}/Cards";
                EnsureFolder(dir);
                var assetPath = $"{dir}/{id}.asset";

                var card = AssetDatabase.LoadAssetAtPath<CardDefinition>(assetPath);
                bool isNew = card == null;
                if (isNew) card = ScriptableObject.CreateInstance<CardDefinition>();
                SheetLoader.FillCard(card, r, hero, warnings);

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
