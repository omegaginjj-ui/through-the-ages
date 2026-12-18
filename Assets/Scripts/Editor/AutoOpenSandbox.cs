using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace TTA.EditorTools
{
    /// <summary>
    /// On opening the project with an empty, unsaved scene, jump straight to the Lyra combat sandbox
    /// (running Quick Start first if it was never built), so a fresh clone doesn't look like "nothing loaded".
    /// Runs once per editor session and never replaces a scene you have open.
    /// </summary>
    [InitializeOnLoad]
    public static class AutoOpenSandbox
    {
        const string Scene = "Assets/Scenes/CombatSandbox_Lyra.unity";
        const string Flag = "TTA.AutoOpenSandbox.Done";

        static AutoOpenSandbox()
        {
            if (SessionState.GetBool(Flag, false)) return;
            EditorApplication.delayCall += Open;
        }

        static void Open()
        {
            SessionState.SetBool(Flag, true);
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var current = EditorSceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(current.path) || current.isDirty) return;   // the user has a scene open
            if (File.Exists(Scene)) EditorSceneManager.OpenScene(Scene);
            else QuickStart.Run();
        }
    }
}
