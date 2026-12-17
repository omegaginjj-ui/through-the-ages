using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TTA.EditorTools
{
    /// <summary>
    /// Builds (or rebuilds) Assets/Scenes/CombatSandbox_&lt;Hero&gt;.unity with a camera and the greybox combat screen,
    /// its deck filled from the imported cards' starter counts, then opens it. Press Play to fight.
    /// </summary>
    public static class SandboxMenu
    {
        [MenuItem("Tools/Through the Ages/Open Lyra Combat Sandbox")] public static void Lyra() => Build("Lyra");
        [MenuItem("Tools/Through the Ages/Open Glitch Combat Sandbox")] public static void Glitch() => Build("Glitch");
        [MenuItem("Tools/Through the Ages/Open Rook Combat Sandbox")] public static void Rook() => Build("Rook");
        [MenuItem("Tools/Through the Ages/Open Theo Combat Sandbox")] public static void Theo() => Build("Theo");

        public static void Build(string hero)
        {
            var cards = AssetDatabase.FindAssets("t:CardDefinition", new[] { $"Assets/Content/Heroes/{hero}/Cards" })
                .Select(g => AssetDatabase.LoadAssetAtPath<CardDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(c => c != null).ToList();
            if (cards.Count == 0)
            {
                EditorUtility.DisplayDialog("No cards yet", $"Import the {hero} tab first: Tools > Through the Ages > Import Card CSV...", "OK");
                return;
            }

            var deck = new List<CardDefinition>();
            foreach (var c in cards.Where(c => c.IsStarter).OrderBy(c => c.Id))
                for (int i = 0; i < c.StarterCopies; i++) deck.Add(c);
            if (deck.Count == 0) deck.AddRange(cards.Take(10));   // no starter column filled yet

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var go = new GameObject("Combat Sandbox");
            var sandbox = go.AddComponent<LyraCombatSandbox>();
            sandbox.Hero = hero.ToLowerInvariant();
            sandbox.Deck = deck;
            sandbox.Ultimates = cards.Where(c => c.Rarity == CardRarity.Ultimate).ToList();
            sandbox.EnemyLibrary = EnemyCsvImporter.LoadAll();

            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            EditorSceneManager.SaveScene(scene, $"Assets/Scenes/CombatSandbox_{hero}.unity");
            Debug.Log($"Combat sandbox for {hero}: {deck.Count} starter cards, {sandbox.EnemyLibrary.Count} sheet enemies" +
                      (sandbox.EnemyLibrary.Count == 0 ? " (import the Enemies tab to fight them; using placeholders)" : "") + ". Press Play.");
        }
    }
}
