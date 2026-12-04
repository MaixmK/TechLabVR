using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object=UnityEngine.Object;

public static class Lab03Builder
{
    public const string ScenePath="Assets/TechLab/Scenes/Lab03.unity";
    const string Previous="Assets/TechLab/Scenes/Lab02.unity";
    [MenuItem("TechLab/Lab 03/Build or Open Spatial UI Scene")]
    public static void BuildOrOpen()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) {EditorSceneManager.OpenScene(ScenePath);return;}
        Build();
    }
    static void Build()
    {
        if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(Previous))Lab02Builder.BuildInitial();
        if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(Previous))throw new InvalidOperationException("Lab02 scene is missing. Build Lab02 first.");
        // Copy the user's actual saved VR scene, not a re-generated Lab02. All XR settings stay intact.
        if(!AssetDatabase.CopyAsset(Previous,ScenePath))throw new InvalidOperationException("Cannot copy Lab02 to Lab03.");
        try
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var input=Object.FindFirstObjectByType<TechLabXRInput>();
            var task=Object.FindFirstObjectByType<ServiceTask>();
            var manager=Object.FindFirstObjectByType<XRInteractionManager>();
            if(!input||!task||!manager||!input.head||!input.rightRay)throw new InvalidOperationException("Lab02 missing working MetaXR rig or service task.");
            var root=new GameObject("Lab03 - Spatial UI");
            var tablet=root.AddComponent<Lab03Tablet>();tablet.input=input;tablet.task=task;tablet.manager=manager;
            input.tablet=tablet;
            // Respect the user's final single-visible-controller setup in this scene only.
            if(input.left)
                foreach(var r in input.left.GetComponentsInChildren<MeshRenderer>(true))r.enabled=false;
            if(input.leftBeam){Object.DestroyImmediate(input.leftBeam);input.leftBeam=null;}
            var events=Object.FindFirstObjectByType<EventSystem>();
            if(!events)events=new GameObject("EventSystem - XR UI",typeof(EventSystem)).GetComponent<EventSystem>();
            foreach(var module in events.GetComponents<BaseInputModule>()) if(!(module is XRUIInputModule))Object.DestroyImmediate(module);
            var ui=events.GetComponent<XRUIInputModule>();if(!ui)ui=events.gameObject.AddComponent<XRUIInputModule>();
            ui.enableXRInput=true;ui.enableMouseInput=false;ui.enableTouchInput=false;
            tablet.canvas=MakeCanvas("Service tablet - World Space Canvas",root.transform,input.head,800,560,.00085f,true);
            tablet.card=MakeCanvas("Equipment info - World Space Canvas",root.transform,input.head,520,145,.0011f,false);
            tablet.canvas.transform.SetPositionAndRotation(new Vector3(0,1.5f,.1f),Quaternion.identity);
            tablet.card.transform.position=new Vector3(-.85f,1.55f,1.7f);
            var rayRoot=new GameObject("UI Ray Interactor - right pointer");rayRoot.SetActive(false);rayRoot.transform.SetParent(root.transform,false);
            var ray=rayRoot.AddComponent<XRRayInteractor>();ray.interactionManager=manager;
            ray.interactionLayers=0;ray.lineType=XRRayInteractor.LineType.StraightLine;ray.maxRaycastDistance=8f;
            ray.raycastMask=~0;ray.enableUIInteraction=true;ray.rayOriginTransform=rayRoot.transform;
            ray.uiPressInput=new XRInputButtonReader(inputSourceMode:XRInputButtonReader.InputSourceMode.ManualValue);
            tablet.uiRay=ray;
            var line=rayRoot.AddComponent<LineRenderer>();line.positionCount=2;line.useWorldSpace=true;line.startWidth=.004f;line.endWidth=.003f;
            var beamMat=input.rightBeam?input.rightBeam.sharedMaterial:(input.aimLine?input.aimLine.sharedMaterial:null);
            if(beamMat)line.sharedMaterial=beamMat;tablet.beam=line;
            var pokeRoot=new GameObject("Direct Poke Interactor - controller tip");pokeRoot.SetActive(false);pokeRoot.transform.SetParent(root.transform,false);
            var poke=pokeRoot.AddComponent<XRPokeInteractor>();poke.interactionManager=manager;poke.interactionLayers=0;poke.physicsLayerMask=~0;
            poke.enableUIInteraction=true;poke.pokeDepth=.12f;poke.pokeHoverRadius=.045f;poke.pokeSelectWidth=.04f;poke.pokeInteractionOffset=.005f;
            tablet.poke=poke;
            var tip=GameObject.CreatePrimitive(PrimitiveType.Sphere);tip.name="Poke tip visual";tip.transform.SetParent(pokeRoot.transform,false);tip.transform.localScale=Vector3.one*.026f;
            Object.DestroyImmediate(tip.GetComponent<Collider>());if(beamMat)tip.GetComponent<Renderer>().sharedMaterial=beamMat;tablet.tipVisual=tip.transform;
            tablet.canvas.gameObject.SetActive(false);tablet.card.gameObject.SetActive(false);
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new InvalidOperationException("Could not save Lab03.");
            var build=EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath).ToList();build.Add(new EditorBuildSettingsScene(ScenePath,true));EditorBuildSettings.scenes=build.ToArray();
            AssetDatabase.SaveAssets();Selection.activeGameObject=root;
            Debug.Log("Lab03 ready. Play -> Tab or right A to open tablet. P switches Ray/Poke. No sample imports needed.");
        }
        catch
        {
            // Do not leave a half-built scene that looks complete.
            EditorSceneManager.OpenScene(Previous);AssetDatabase.DeleteAsset(ScenePath);throw;
        }
    }
    static Canvas MakeCanvas(string name,Transform parent,Camera camera,int w,int h,float scale,bool interactive)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Canvas));var rect=(RectTransform)go.transform;rect.SetParent(parent,false);
        rect.sizeDelta=new Vector2(w,h);rect.localScale=Vector3.one*scale;
        var c=go.GetComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;c.worldCamera=camera;
        var scaler=go.AddComponent<CanvasScaler>();scaler.dynamicPixelsPerUnit=2;
        if(interactive)go.AddComponent<TrackedDeviceGraphicRaycaster>();
        return c;
    }
    [MenuItem("TechLab/Lab 03/Check Spatial UI Setup")]
    public static void Check()
    {
        var t=Object.FindFirstObjectByType<Lab03Tablet>();
        Debug.Log("Lab03 structure (not a runtime test):\nWorld-space Canvas: "+(t&&t.canvas&&t.canvas.renderMode==RenderMode.WorldSpace)+
          "\nXR Ray Interactor: "+(t&&t.uiRay)+"\nDirect Poke Interactor: "+(t&&t.poke)+"\nXR UI Input Module: "+(Object.FindFirstObjectByType<XRUIInputModule>()!=null)+"\nService task: "+(t&&t.task));
    }
}
