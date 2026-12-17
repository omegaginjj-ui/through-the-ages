using System.Collections.Generic;
using System.Linq;
using TTA.Enemies;
using UnityEditor;
using UnityEngine;

namespace TTA.EditorTools
{
    /// <summary>
    /// Imports the card sheet's Enemies tab (File > Download > CSV). The card importer hands the file over
    /// when it sees an "intents" column, so one menu item covers every tab.
    /// Writes Assets/Content/Enemies/&lt;Era&gt;/&lt;id&gt;.asset, updating existing assets in place.
    /// </summary>
    public static class EnemyCsvImporter
    {
        public const string Root = "Assets/Content/Enemies";

        public static bool LooksLikeEnemies(List<string> header) => header.Contains("intents") && header.Contains("passives");

        public static string Import(string csvText)
        {
            var rows = Csv.Parse(csvText);
            if (rows.Count < 2) return "Enemy import: no rows.";
            var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
            string Get(List<string> r, string name) { int i = header.IndexOf(name); return i >= 0 && i < r.Count ? r[i].Trim() : ""; }
            if (!header.Contains("id")) return "Enemy import: no 'id' column.";

            int created = 0, updated = 0;
            var warnings = new List<string>();
            var seen = new HashSet<string>();
            foreach (var r in rows.Skip(1))
            {
                var id = Get(r, "id");
                if (string.IsNullOrEmpty(id)) continue;
                if (!seen.Add(id)) { warnings.Add($"{id}: duplicate id, skipped"); continue; }
                var era = Get(r, "era");
                var dir = $"{Root}/{(string.IsNullOrEmpty(era) ? "Unsorted" : era.Replace(" ", ""))}";
                EnsureFolder(dir);
                var path = $"{dir}/{id}.asset";
                var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
                bool isNew = def == null;
                if (isNew) def = ScriptableObject.CreateInstance<EnemyDefinition>();

                def.Id = id; def.name = id;
                def.DisplayName = Get(r, "name");
                def.Era = era;
                def.Region = Get(r, "region");
                def.Tier = Get(r, "tier").ToLowerInvariant();
                def.Layer = Get(r, "layer").ToLowerInvariant();
                def.Floors = Get(r, "floors").ToLowerInvariant();
                def.HpText = Get(r, "hp");
                def.PatternText = Get(r, "pattern");
                def.IntentsText = Get(r, "intents");
                def.Passives = Get(r, "passives");
                def.Encounter = Get(r, "encounter");
                def.EncounterIds = Get(r, "encounter_ids");
                def.Status = Get(r, "status");
                def.Notes = Get(r, "notes");
                warnings.AddRange(def.ParseFromText().Select(w => $"{id}: {w}"));
                if (def.HpMin <= 0) warnings.Add($"{id}: couldn't read hp '{def.HpText}'");

                if (isNew) { AssetDatabase.CreateAsset(def, path); created++; }
                else { EditorUtility.SetDirty(def); updated++; }
            }
            AssetDatabase.SaveAssets();
            var msg = $"Enemy import: {created} new, {updated} updated, {warnings.Count} warnings.";
            if (warnings.Count > 0) msg += "\n" + string.Join("\n", warnings);
            return msg;
        }

        public static List<EnemyDefinition> LoadAll() =>
            AssetDatabase.FindAssets("t:EnemyDefinition", new[] { Root })
                .Select(g => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(d => d != null).ToList();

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
