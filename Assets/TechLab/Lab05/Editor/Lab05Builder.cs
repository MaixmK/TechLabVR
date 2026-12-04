using System;
using System.IO;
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
using Object = UnityEngine.Object;

public static class Lab05Builder
{
    const string Source="Assets/TechLab/Scenes/Lab04.unity";
    const string Destination="Assets/TechLab/Scenes/Lab05.unity";
    [MenuItem("TechLab/Lab 05/Build or Open REST API Scene")]
    public static void BuildOrOpen()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        AllowLocalHttp();
        Lab04Builder.EnableHands();
        bool existing=AssetDatabase.LoadAssetAtPath<SceneAsset>(Destination)!=null;
        if(existing)
        {
            EditorSceneManager.OpenScene(Destination);
            if(Object.FindFirstObjectByType<Lab05Hands>())return;
            if(!EditorUtility.DisplayDialog("TechLab Lab05", "The old Lab05 uses controllers. Replace only Lab05 with the cumulative Hand Tracking version? A backup will be saved in Library/TechLabBackups.", "Replace Lab05", "Cancel"))return;
        }
        if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(Source))throw new InvalidOperationException("Working Lab04 scene is required.");
        string backup=null;
        if(existing)
        {
            Directory.CreateDirectory("Library/TechLabBackups");
            backup="Library/TechLabBackups/Lab05_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".unity";
            File.Copy(Destination,backup);File.Copy(Destination+".meta",backup+".meta");
            EditorSceneManager.OpenScene(Source);
            if(!AssetDatabase.DeleteAsset(Destination))throw new InvalidOperationException("Could not replace old Lab05.");
        }
        try
        {
            if(!AssetDatabase.CopyAsset(Source,Destination))throw new InvalidOperationException("Cannot copy Lab04 scene.");
            var scene=EditorSceneManager.OpenScene(Destination);
            var oldHands=Object.FindFirstObjectByType<Lab04Hands>();
            var input=Object.FindFirstObjectByType<TechLabXRInput>();
            var manager=Object.FindFirstObjectByType<XRInteractionManager>();
            if(!oldHands||!oldHands.head||!oldHands.trackingSpace||!oldHands.leftGrab||!oldHands.rightGrab||!oldHands.task||!input||!manager)
                throw new InvalidOperationException("Lab04 hand rig / original XR bridge references missing.");
            var hands=oldHands.gameObject.AddComponent<Lab05Hands>();
            hands.head=oldHands.head;hands.trackingSpace=oldHands.trackingSpace;hands.character=oldHands.character;
            hands.leftGrab=oldHands.leftGrab;hands.rightGrab=oldHands.rightGrab;hands.task=oldHands.task;
            Object.DestroyImmediate(oldHands); // Only the copy: Lab04 itself is unchanged.
            input.enabled=false;
            if(input.leftRay)input.leftRay.gameObject.SetActive(false);
            if(input.rightRay)input.rightRay.gameObject.SetActive(false);
            var tablet=CreateTablet(input,hands.task,manager);hands.tablet=tablet;input.tablet=tablet;
            var network=new GameObject("Lab05 - REST API and telemetry").AddComponent<Lab05Network>();network.tablet=tablet;
            if(!EditorSceneManager.SaveScene(scene,Destination))throw new InvalidOperationException("Cannot save Lab05.");
            var scenes=EditorBuildSettings.scenes.Where(s=>s.path!=Destination).ToList();scenes.Add(new EditorBuildSettingsScene(Destination,true));EditorBuildSettings.scenes=scenes.ToArray();
            AssetDatabase.SaveAssets();Selection.activeGameObject=network.gameObject;
            Debug.Log("Lab05 cumulative: Lab04 hands + Lab03 service tablet + REST API. Start local server. Open tablet with Tab or touch OPEN SERVICE TABLET on right panel. Network monitor on left.");
        }
        catch
        {
            EditorSceneManager.OpenScene(Source);
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(Destination))AssetDatabase.DeleteAsset(Destination);
            if(backup!=null){File.Copy(backup,Destination,true);File.Copy(backup+".meta",Destination+".meta",true);AssetDatabase.Refresh();}
            throw;
        }
    }
    static Lab03Tablet CreateTablet(TechLabXRInput input,ServiceTask task,XRInteractionManager manager)
    {
        var root=new GameObject("Lab05 - Hand operated service tablet");
        var tablet=root.AddComponent<Lab03Tablet>();tablet.input=input;tablet.task=task;tablet.manager=manager;
        var events=Object.FindFirstObjectByType<EventSystem>();
        if(!events)events=new GameObject("EventSystem - XR UI",typeof(EventSystem)).GetComponent<EventSystem>();
        foreach(var module in events.GetComponents<BaseInputModule>())if(!(module is XRUIInputModule))Object.DestroyImmediate(module);
        var ui=events.GetComponent<XRUIInputModule>();if(!ui)ui=events.gameObject.AddComponent<XRUIInputModule>();
        ui.enableXRInput=true;ui.enableMouseInput=false;ui.enableTouchInput=false;
        tablet.canvas=MakeCanvas("Service tablet - World Space Canvas",root.transform,input.head,800,560,.00125f,true);
        tablet.card=MakeCanvas("Equipment info - World Space Canvas",root.transform,input.head,520,145,.0011f,false);
        var rayRoot=new GameObject("UI Ray Interactor - hand pointer");rayRoot.SetActive(false);rayRoot.transform.SetParent(root.transform,false);
        var ray=rayRoot.AddComponent<XRRayInteractor>();ray.interactionManager=manager;ray.interactionLayers=0;
        ray.lineType=XRRayInteractor.LineType.StraightLine;ray.maxRaycastDistance=8f;ray.raycastMask=~0;ray.enableUIInteraction=true;ray.rayOriginTransform=rayRoot.transform;
        ray.uiPressInput=new XRInputButtonReader(inputSourceMode:XRInputButtonReader.InputSourceMode.ManualValue);tablet.uiRay=ray;
        var line=rayRoot.AddComponent<LineRenderer>();line.positionCount=2;line.useWorldSpace=true;line.startWidth=.004f;line.endWidth=.003f;
        var mat=input.rightBeam?input.rightBeam.sharedMaterial:(input.aimLine?input.aimLine.sharedMaterial:null);if(mat)line.sharedMaterial=mat;tablet.beam=line;
        var pokeRoot=new GameObject("Direct Poke Interactor - index fingertip");pokeRoot.SetActive(false);pokeRoot.transform.SetParent(root.transform,false);
        var poke=pokeRoot.AddComponent<XRPokeInteractor>();poke.interactionManager=manager;poke.interactionLayers=0;poke.physicsLayerMask=~0;poke.enableUIInteraction=true;
        poke.pokeDepth=.12f;poke.pokeHoverRadius=.045f;poke.pokeSelectWidth=.04f;poke.pokeInteractionOffset=.005f;tablet.poke=poke;
        var tip=GameObject.CreatePrimitive(PrimitiveType.Sphere);tip.name="Desktop poke tip";tip.transform.SetParent(pokeRoot.transform,false);tip.transform.localScale=Vector3.one*.026f;
        Object.DestroyImmediate(tip.GetComponent<Collider>());if(mat)tip.GetComponent<Renderer>().sharedMaterial=mat;tablet.tipVisual=tip.transform;
        tablet.canvas.gameObject.SetActive(false);tablet.card.gameObject.SetActive(false);
        return tablet;
    }
    static Canvas MakeCanvas(string name,Transform parent,Camera camera,int w,int h,float scale,bool interactive)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Canvas));var rect=(RectTransform)go.transform;rect.SetParent(parent,false);rect.sizeDelta=new Vector2(w,h);rect.localScale=Vector3.one*scale;
        var c=go.GetComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;c.worldCamera=camera;
        var scaler=go.AddComponent<CanvasScaler>();scaler.dynamicPixelsPerUnit=2;if(interactive)go.AddComponent<TrackedDeviceGraphicRaycaster>();return c;
    }
    [MenuItem("TechLab/Lab 05/Allow local HTTP in development")]
    public static void AllowLocalHttp()
    {
        if(PlayerSettings.insecureHttpOption==InsecureHttpOption.NotAllowed)PlayerSettings.insecureHttpOption=InsecureHttpOption.DevelopmentOnly;
        Debug.Log("Lab05 HTTP setting: "+PlayerSettings.insecureHttpOption+". Local mock API uses 127.0.0.1 only.");
    }
}
