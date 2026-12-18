using TTA.Game.Alpha;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TTA.EditorTools
{
    /// <summary>Builds (or rebuilds) Assets/Scenes/LyraAlpha.unity: a camera and the alpha screen. Press Play.</summary>
    public static class AlphaMenu
    {
        public const string ScenePath = "Assets/Scenes/LyraAlpha.unity";

        [MenuItem("Tools/Through the Ages/Open Lyra Alpha", priority = -10)]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var go = new GameObject("Lyra Alpha");
            go.AddComponent<LyraAlpha>();
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Lyra alpha scene ready. Press Play.");
        }
    }
}
