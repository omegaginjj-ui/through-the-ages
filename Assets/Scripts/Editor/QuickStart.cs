using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TTA.EditorTools
{
    /// <summary>
    /// One click from a fresh clone to a playable fight: imports every CSV in Assets/SheetData
    /// (a snapshot of the card sheet, enemies first), then builds and opens the Lyra combat sandbox.
    /// For newer sheet data, download the tab as CSV and use Import Card CSV... (or replace the file here).
    /// </summary>
    public static class QuickStart
    {
        public const string DataFolder = "Assets/Resources/Alpha/Data";

        [MenuItem("Tools/Through the Ages/Quick Start (Lyra)", priority = 0)]
        public static void Run()
        {
            if (!Directory.Exists(DataFolder))
            {
                EditorUtility.DisplayDialog("No sheet data", $"{DataFolder} is missing. Pull the latest from GitHub.", "OK");
                return;
            }
            var files = Directory.GetFiles(DataFolder, "*.csv").OrderBy(f => Path.GetFileName(f) == "Enemies.csv" ? 0 : 1).ToList();
            foreach (var f in files)
                Debug.Log(CardCsvImporter.Import(File.ReadAllText(f), Path.GetFileNameWithoutExtension(f)));
            AssetDatabase.Refresh();
            SandboxMenu.Build("Lyra");
        }
    }
}
