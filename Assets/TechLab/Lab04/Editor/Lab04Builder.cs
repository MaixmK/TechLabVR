using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.OpenXR;
using Object = UnityEngine.Object;

public static class Lab04Builder
{
    const string Path = "Assets/TechLab/Scenes/Lab04.unity";
    const string Base = "Assets/TechLab/Scenes/Lab02.unity";
    [MenuItem("TechLab/Lab 04/Build or Open Hand Tracking Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnableHands();
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Path)) { EditorSceneManager.OpenScene(Path); return; }
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Base)) throw new InvalidOperationException("Lab02 scene is required.");
        if (!AssetDatabase.CopyAsset(Base, Path)) throw new InvalidOperationException("Cannot copy Lab02.");
        try
        {
            var scene = EditorSceneManager.OpenScene(Path);
            var input = Object.FindFirstObjectByType<TechLabXRInput>();
            var task = Object.FindFirstObjectByType<ServiceTask>();
            if (!input || !input.head || !input.trackingSpace || !input.left || !input.right || !task || !task.socket || !task.servicePart)
                throw new InvalidOperationException("Lab02 rig or socket is missing.");
            var root = new GameObject("Lab04 - Hand Tracking");
            var hands = root.AddComponent<Lab04Hands>();
            hands.head = input.head; hands.trackingSpace = input.trackingSpace; hands.character = input.character;
            hands.leftGrab = input.left; hands.rightGrab = input.right; hands.task = task;
            // Keep XRI direct interactors for grabbing, remove controller graphics in this scene only.
            foreach (var hand in new[] { input.left, input.right })
            {
                foreach (var renderer in hand.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                hand.name = hand == input.left ? "Left hand pinch interactor" : "Right hand pinch interactor";
            }
            if (input.leftRay) input.leftRay.gameObject.SetActive(false);
            if (input.rightRay) input.rightRay.gameObject.SetActive(false);
            if (input.aimLine) input.aimLine.gameObject.SetActive(false);
            if (input.xrStatus) input.xrStatus.gameObject.SetActive(false);
            input.enabled = false;
            task.statusText.text = "Pinch the blue module\nRelease in Socket 02";
            task.enabled = false; // Lab04 independently reports the actual selection state.
            if (!EditorSceneManager.SaveScene(scene, Path)) throw new InvalidOperationException("Cannot save Lab04.");
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != Path).ToList();
            scenes.Add(new EditorBuildSettingsScene(Path,true)); EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets(); Selection.activeGameObject = root;
            Debug.Log("Lab04 ready. Enable XR startup and choose Hand in Meta XR Simulator. Desktop fallback: WASD, mouse, wheel, LMB pinch, RMB poke.");
        }
        catch { EditorSceneManager.OpenScene(Base); AssetDatabase.DeleteAsset(Path); throw; }
    }
    [MenuItem("TechLab/Lab 04/Enable OpenXR Hand Tracking")]
    public static void EnableHands()
    {
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
        var feature = settings ? settings.GetFeature<HandTracking>() : null;
        if (feature == null) { Debug.LogWarning("OpenXR > Standalone > Hand Tracking Subsystem must be enabled manually."); return; }
        if (!feature.enabled) { feature.enabled = true; EditorUtility.SetDirty(feature); EditorUtility.SetDirty(settings); AssetDatabase.SaveAssets(); }
        Debug.Log("Lab04: Hand Tracking Subsystem enabled for Standalone.");
    }
}
