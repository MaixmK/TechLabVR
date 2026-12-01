using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Generate editable assets once Unity has finished importing the project.
[InitializeOnLoad]
internal static class FirstOpen
{
    private const string ScenePath = "Assets/TechLab/Scenes/Lab01.unity";
    static FirstOpen() { EditorApplication.update += OpenWhenReady; }
    private static void OpenWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= OpenWhenReady;
        if (SessionState.GetBool("TechLab.FirstOpenAttempt", false)) return;
        SessionState.SetBool("TechLab.FirstOpenAttempt", true);
        try
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                TechLabBuilder.Build();
            else if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path) && !SceneManager.GetActiveScene().isDirty)
                EditorSceneManager.OpenScene(ScenePath);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            Debug.LogError("TechLab initialization failed. After resolving errors, use TechLab > Build Lab 01 Scene.");
        }
    }
}
