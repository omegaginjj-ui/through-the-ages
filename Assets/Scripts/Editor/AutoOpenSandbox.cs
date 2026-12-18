using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace TTA.EditorTools
{
    /// <summary>
    /// Opens the Lyra alpha when the project opens, so a fresh clone isn't an empty scene.
    /// The first time (no alpha scene yet) it builds and opens it; after that it only opens it over an
    /// empty, unsaved scene. Runs once per editor session and never discards unsaved work.
    /// </summary>
    [InitializeOnLoad]
    public static class AutoOpenSandbox
    {
        const string Flag = "TTA.AutoOpenAlpha.Done";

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
            if (current.isDirty) return;
            if (!File.Exists(AlphaMenu.ScenePath)) { AlphaMenu.Build(); return; }
            if (string.IsNullOrEmpty(current.path)) EditorSceneManager.OpenScene(AlphaMenu.ScenePath);
        }
    }
}
