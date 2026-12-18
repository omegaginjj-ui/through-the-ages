using System.Collections.Generic;
using System.Linq;
using TTA.Data;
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

        public static string Import(string csvText)
        {
            var rows = SheetLoader.Rows(csvText, out var header);
            if (rows.Count == 0) return "Enemy import: no rows.";
            int created = 0, updated = 0;
            var warnings = new List<string>();
            var seen = new HashSet<string>();
            foreach (var r in rows)
            {
                var id = r["id"];
                if (!seen.Add(id)) { warnings.Add($"{id}: duplicate id, skipped"); continue; }
                var era = r["era"];
                var dir = $"{Root}/{(string.IsNullOrEmpty(era) ? "Unsorted" : era.Replace(" ", ""))}";
                EnsureFolder(dir);
                var path = $"{dir}/{id}.asset";
                var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
                bool isNew = def == null;
                if (isNew) def = ScriptableObject.CreateInstance<EnemyDefinition>();
                SheetLoader.FillEnemy(def, r, warnings);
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
