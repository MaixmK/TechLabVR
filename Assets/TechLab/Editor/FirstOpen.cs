using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// A single deferred setup after compilation. No periodic polling or sample imports.
[InitializeOnLoad]
internal static class FirstOpen
{
    static int readinessChecks;
    static FirstOpen() { EditorApplication.delayCall += RunOnce; }
    static void RunOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            if (++readinessChecks <= 30) EditorApplication.delayCall += RunOnce;
            return;
        }
        if (SessionState.GetBool("TechLab.CleanStartupOnce",false)) return;
        SessionState.SetBool("TechLab.CleanStartupOnce",true);
        try
        {
            const string lab1="Assets/TechLab/Scenes/Lab01.unity";
            if (!System.IO.File.Exists(lab1)) TechLabBuilder.Build();
            if (!Lab02Builder.Exists && System.IO.File.Exists(lab1)) Lab02Builder.BuildInitial();
            else if (Lab02Builder.Exists && string.IsNullOrEmpty(SceneManager.GetActiveScene().path) && !SceneManager.GetActiveScene().isDirty)
                Lab02Builder.OpenScene();
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            Debug.LogError("TechLab one-time setup stopped. Use TechLab > Build Lab 01 Scene if missing, then TechLab > Lab 02 > Build VR Scene.");
        }
    }
}
