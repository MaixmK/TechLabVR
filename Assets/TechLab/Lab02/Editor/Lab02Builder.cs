using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Object = UnityEngine.Object;

public static class Lab02Builder
{
    const string Root = "Assets/TechLab/Lab02";
    const string ScenePath = "Assets/TechLab/Scenes/Lab02.unity";
    const string Lab01 = "Assets/TechLab/Scenes/Lab01.unity";
    // No sample import, no global asset search, no recurring Editor callback.
    public static bool Exists => System.IO.File.Exists(ScenePath);
    public static void BuildInitial() { Build(false); }

    [MenuItem("TechLab/Lab 02/Build VR Scene")]
    public static void BuildMenu() { Build(true); }
    static void Build(bool confirm)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning("Wait until Unity finishes importing and compiling."); return; }
        if (confirm && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) && (!confirm || !EditorUtility.DisplayDialog("TechLab", "Rebuild only Lab02?", "Rebuild", "Cancel"))) return;
        EnsureFolder(Root, "Materials"); EnsureFolder(Root, "Prefabs"); EnsureFolder("Assets/TechLab", "Scenes");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorSettings.serializationMode=SerializationMode.ForceText;
        var floor=Mat("Floor","34485C"); var wall=Mat("Wall","73879B"); var dark=Mat("Steel","233549");
        var blue=Mat("ModuleBlue","268DE0"); var green=Mat("SocketGreen","32BD83"); var yellow=Mat("Warning","F5B942");
        var pale=Mat("Bench","B4C5D1"); var teal=Mat("GripTeal","39BFB9"); var light=Mat("Light","E9F4FF");
        var room=new GameObject("TechLab Workshop").transform;
        var ground=Cube("Floor - Teleportation Area",new Vector3(0,-.10f,0),new Vector3(8,.2f,8),floor,room);
        Cube("North wall",new Vector3(0,1.5f,4),new Vector3(8,3,.18f),wall,room);
        Cube("South wall",new Vector3(0,1.5f,-4),new Vector3(8,3,.18f),wall,room);
        Cube("West wall",new Vector3(-4,1.5f,0),new Vector3(.18f,3,8),wall,room);
        Cube("East wall",new Vector3(4,1.5f,0),new Vector3(.18f,3,8),wall,room);
        for(int i=-3;i<=3;i++) Cube("Floor aisle stripe",new Vector3(0,.012f,i),new Vector3(.045f,.018f,.58f),yellow,room,false);
        for(int i=0;i<3;i++) Cube("Equipment cabinet "+(i+1),new Vector3(-3.45f,.9f,-1.8f+i*1.8f),new Vector3(.7f,1.8f,1.35f),dark,room);
        var bench=new GameObject("Service workbench").transform; bench.SetParent(room,false); bench.localPosition=new Vector3(0,0,1.7f);
        Cube("Table top",new Vector3(0,.92f,0),new Vector3(3,.12f,1.1f),pale,bench);
        foreach(int x in new[]{-1,1}) foreach(int z in new[]{-1,1}) Cube("Leg",new Vector3(x*1.33f,.43f,z*.43f),new Vector3(.12f,.86f,.12f),dark,bench);
        Cube("Service panel",new Vector3(0,1.52f,.48f),new Vector3(2.85f,.92f,.10f),dark,bench);
        Label("Title","TECHLAB / SERVICE STATION",new Vector3(0,1.84f,.414f),.021f,Color.white,bench);
        Label("Part label","01 / MODULE",new Vector3(-.85f,1.22f,.405f),.016f,Color.white,bench);
        Label("Socket label","02 / SOCKET",new Vector3(.85f,1.22f,.405f),.016f,Color.white,bench);
        var status=Label("Service status","Pick up the blue module",new Vector3(0,1.53f,.41f),.018f,Color.white,bench);
        var indicator=Cube("Status indicator",new Vector3(0,1.09f,.39f),new Vector3(.34f,.045f,.08f),yellow,bench,false).GetComponent<Renderer>();
        var manager=new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
        var rig = new GameObject("XR Origin (XR Rig)");
        rig.SetActive(false);
        rig.transform.position = new Vector3(0,0,-.65f);
        var offset = new GameObject("Camera Offset"); offset.transform.SetParent(rig.transform,false);
        var cameraObject = new GameObject("Main Camera"); cameraObject.tag="MainCamera";
        cameraObject.transform.SetParent(offset.transform,false);
        cameraObject.transform.localPosition = new Vector3(0,1.65f,0);
        cameraObject.transform.localRotation = Quaternion.Euler(12,0,0);
        var cam = cameraObject.AddComponent<Camera>(); cam.nearClipPlane=.04f; cam.farClipPlane=50; cam.fieldOfView=75;
        cameraObject.AddComponent<AudioListener>();
        var origin = rig.AddComponent<XROrigin>(); origin.Origin=rig; origin.CameraFloorOffsetObject=offset; origin.Camera=cam;
        origin.CameraYOffset=0; // Floor-relative poses are provided by the desktop or XR runtime bridge.
        var cc=rig.AddComponent<CharacterController>(); cc.height=1.7f; cc.radius=.22f; cc.center=new Vector3(0,.85f,0);
        var transformer=rig.AddComponent<XRBodyTransformer>(); transformer.xrOrigin=origin;
        var mediator=rig.AddComponent<LocomotionMediator>();
        var provider=rig.AddComponent<TeleportationProvider>(); provider.mediator=mediator;
        var area=ground.AddComponent<TeleportationArea>(); area.interactionManager=manager; area.teleportationProvider=provider;
        area.interactionLayers=4;
        var left=CreateHand("Left Controller",offset.transform,manager,teal);
        var right=CreateHand("Right Controller",offset.transform,manager,blue);
        var aim = new GameObject("Teleport and aim ray"); aim.transform.SetParent(rig.transform,false);
        var line=aim.AddComponent<LineRenderer>(); line.useWorldSpace=true; line.positionCount=2; line.startWidth=.007f; line.endWidth=.007f;
        var rayMat=Mat("AimRay","7BDDF6"); var rayShader=Shader.Find("Universal Render Pipeline/Unlit"); if(rayShader) { rayMat.shader=rayShader; EditorUtility.SetDirty(rayMat); } line.sharedMaterial=rayMat;
        var input=rig.AddComponent<TechLabXRInput>(); input.head=cam; input.trackingSpace=offset.transform; input.left=left; input.right=right;
        input.teleportation=provider; input.floor=area; input.character=cc; input.aimLine=line;
        input.xrActions=AssetDatabase.LoadAssetAtPath<InputActionAsset>(Root+"/TechLabOpenXR.inputactions");
        if(!input.xrActions) throw new InvalidOperationException("TechLabOpenXR.inputactions did not import. Reimport it before building Lab02.");
        input.leftRay=CreateRay("Left Aim Ray",offset.transform,manager,out var leftBeam,rayMat);
        input.rightRay=CreateRay("Right Aim Ray",offset.transform,manager,out var rightBeam,rayMat);
        input.leftBeam=leftBeam; input.rightBeam=rightBeam;
        input.xrStatus=Label("OpenXR input status","Waiting for XR",new Vector3(-.34f,.26f,1.0f),.0045f,Color.white,cam.transform);
        input.xrStatus.anchor=TextAnchor.UpperLeft; input.xrStatus.alignment=TextAlignment.Left;
        input.xrStatus.gameObject.SetActive(false);
        rig.SetActive(true);
        // A dedicated bit lets only the service module enter the socket; bit 0 is default hand/ray interaction.
        const int socketBit=2;
        var module=CreateModule(blue,light,manager,1|socketBit);
        var partPrefab=PrefabUtility.SaveAsPrefabAsset(module,Root+"/Prefabs/ServiceModule.prefab");
        Object.DestroyImmediate(module);
        var part=(GameObject)PrefabUtility.InstantiatePrefab(partPrefab,scene); part.transform.position=new Vector3(-.85f,1.12f,1.7f);
        var grab=part.GetComponent<XRGrabInteractable>(); grab.interactionManager=manager;
        var tool=Cube("Practice tool - grab and throw",new Vector3(0,1.08f,1.65f),new Vector3(.32f,.13f,.14f),teal,null);
        SetupGrab(tool,manager,1);
        var dock=new GameObject("Service module - XR Socket Interactor"); dock.transform.SetParent(bench,false); dock.transform.localPosition=new Vector3(.85f,1.12f,0);
        var trigger=dock.AddComponent<SphereCollider>(); trigger.isTrigger=true; trigger.radius=.23f;
        var socket=dock.AddComponent<XRSocketInteractor>(); socket.interactionManager=manager; socket.interactionLayers=socketBit;
        var attach=new GameObject("Exact attach pose").transform; attach.SetParent(dock.transform,false); socket.attachTransform=attach;
        Cube("Socket outline left",new Vector3(-.17f,-.11f,0),new Vector3(.035f,.035f,.36f),green,dock.transform,false);
        Cube("Socket outline right",new Vector3(.17f,-.11f,0),new Vector3(.035f,.035f,.36f),green,dock.transform,false);
        Cube("Socket outline front",new Vector3(0,-.11f,-.17f),new Vector3(.36f,.035f,.035f),green,dock.transform,false);
        Cube("Socket outline back",new Vector3(0,-.11f,.17f),new Vector3(.36f,.035f,.035f),green,dock.transform,false);
        var task=new GameObject("Service task status").AddComponent<ServiceTask>(); task.servicePart=grab; task.socket=socket; task.statusText=status; task.indicator=indicator; task.waitingMaterial=yellow; task.successMaterial=green;
        var sun=new GameObject("Directional Light").AddComponent<Light>(); sun.type=LightType.Directional; sun.intensity=1.2f; sun.shadows=LightShadows.Soft; sun.transform.rotation=Quaternion.Euler(55,-28,0);
        var lamp=new GameObject("Bench fill light").AddComponent<Light>(); lamp.type=LightType.Point; lamp.transform.position=new Vector3(0,2.7f,.8f); lamp.range=5; lamp.intensity=2.3f;
        RenderSettings.ambientMode=AmbientMode.Flat; RenderSettings.ambientLight=new Color(.65f,.68f,.75f);
        EditorSceneManager.SaveScene(scene,ScenePath);
        var scenes=EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath).ToList(); scenes.Add(new EditorBuildSettingsScene(ScenePath,true)); EditorBuildSettings.scenes=scenes.ToArray();
        AssetDatabase.SaveAssets(); Selection.activeGameObject=rig;
        Debug.Log("TechLab Lab02 created. Press Play and click Game. Desktop controller simulation is built in; see README for Meta OpenXR mode.");
    }

    static void EnsureFolder(string parent,string name)
    {
        if(!AssetDatabase.IsValidFolder(parent+"/"+name)) AssetDatabase.CreateFolder(parent,name);
    }
    static XRDirectInteractor CreateHand(string name,Transform parent,XRInteractionManager manager,Material material)
    {
        var hand=new GameObject(name); hand.transform.SetParent(parent,false);
        hand.transform.localPosition=new Vector3(name.StartsWith("Left")?-.27f:.27f,1.24f,.45f);
        var trigger=hand.AddComponent<SphereCollider>(); trigger.isTrigger=true; trigger.radius=.14f;
        var rb=hand.AddComponent<Rigidbody>(); rb.isKinematic=true; rb.useGravity=false;
        var direct=hand.AddComponent<XRDirectInteractor>(); direct.interactionManager=manager; direct.interactionLayers=1;
        direct.attachTransform=hand.transform;
        direct.selectInput=new XRInputButtonReader(inputSourceMode: XRInputButtonReader.InputSourceMode.ManualValue);
        direct.selectActionTrigger=XRBaseInputInteractor.InputTriggerType.State;
        Cube("Controller body",Vector3.zero,new Vector3(.065f,.09f,.115f),material,hand.transform,false);
        return direct;
    }
    static XRRayInteractor CreateRay(string name,Transform parent,XRInteractionManager manager,out LineRenderer beam,Material material)
    {
        var obj=new GameObject(name); obj.SetActive(false); obj.transform.SetParent(parent,false);
        var origin=new GameObject("Aim pose origin").transform; origin.SetParent(obj.transform,false);
        var attach=new GameObject("Remote grab point").transform; attach.SetParent(obj.transform,false); attach.localPosition=Vector3.forward;
        var ray=obj.AddComponent<XRRayInteractor>(); ray.interactionManager=manager; ray.interactionLayers=1;
        ray.rayOriginTransform=origin; ray.attachTransform=attach; ray.lineType=XRRayInteractor.LineType.StraightLine;
        ray.maxRaycastDistance=8; ray.raycastTriggerInteraction=QueryTriggerInteraction.Ignore;
        ray.hitClosestOnly=true; ray.enableUIInteraction=false; ray.useForceGrab=true; ray.manipulateAttachTransform=false;
        ray.selectInput=new XRInputButtonReader(inputSourceMode: XRInputButtonReader.InputSourceMode.ManualValue);
        ray.selectActionTrigger=XRBaseInputInteractor.InputTriggerType.State;
        beam=obj.AddComponent<LineRenderer>(); beam.useWorldSpace=true; beam.positionCount=2;
        beam.startWidth=.008f; beam.endWidth=.005f; beam.sharedMaterial=material; beam.enabled=false;
        ray.enabled=false; obj.SetActive(true); return ray;
    }
    static GameObject CreateModule(Material blue,Material white,XRInteractionManager manager,int mask)
    {
        var root=new GameObject("ServiceModule"); var box=root.AddComponent<BoxCollider>(); box.size=new Vector3(.30f,.24f,.30f);
        Cube("Housing",Vector3.zero,new Vector3(.30f,.24f,.30f),blue,root.transform,false);
        Cube("Connector",new Vector3(0,.01f,-.155f),new Vector3(.16f,.09f,.025f),white,root.transform,false);
        // A prefab asset must not reference a scene object. Manager is assigned to the instance.
        SetupGrab(root,null,mask); return root;
    }
    static void SetupGrab(GameObject go,XRInteractionManager manager,int mask)
    {
        var rb=go.AddComponent<Rigidbody>(); rb.mass=.35f; rb.useGravity=true; rb.interpolation=RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        var grab=go.AddComponent<XRGrabInteractable>(); grab.interactionManager=manager; grab.interactionLayers=mask; grab.throwOnDetach=true; grab.useDynamicAttach=false;
    }
    static Material Mat(string name,string hex)
    {
        string path=Root+"/Materials/"+name+".mat"; var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat,path);}
        ColorUtility.TryParseHtmlString("#"+hex,out var color); mat.color=color; EditorUtility.SetDirty(mat); return mat;
    }
    static GameObject Cube(string name,Vector3 pos,Vector3 size,Material mat,Transform parent,bool collider=true)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name=name; obj.transform.SetParent(parent,false); obj.transform.localPosition=pos; obj.transform.localScale=size; obj.GetComponent<Renderer>().sharedMaterial=mat;
        if(!collider) Object.DestroyImmediate(obj.GetComponent<Collider>()); return obj;
    }
    static TextMesh Label(string name,string value,Vector3 pos,float size,Color color,Transform parent)
    {
        var obj=new GameObject(name); obj.transform.SetParent(parent,false); obj.transform.localPosition=pos; var label=obj.AddComponent<TextMesh>(); label.text=value; label.fontSize=64; label.characterSize=size; label.anchor=TextAnchor.MiddleCenter; label.alignment=TextAlignment.Center; label.color=color; var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if(font) { label.font=font; obj.GetComponent<MeshRenderer>().sharedMaterial=font.material; } return label;
    }
    [MenuItem("TechLab/Lab 02/Check VR Setup")]
    public static void CheckSetup()
    {
        var task=Object.FindFirstObjectByType<ServiceTask>();
        var area=Object.FindFirstObjectByType<TeleportationArea>();
        var provider=Object.FindFirstObjectByType<TeleportationProvider>();
        var manager=Object.FindFirstObjectByType<XRInteractionManager>();
        Debug.Log("Lab02 configuration (not a Play Mode test):\n"+
            "XR Interaction Manager: "+(manager!=null)+"\n"+
            "Teleportation Area: "+(area!=null)+"\n"+
            "Teleportation Provider: "+(provider!=null)+"\n"+
            "Grab and socket: "+(task!=null && task.servicePart!=null && task.socket!=null)+"\n"+
            "Desktop/XR input bridge: "+(Object.FindFirstObjectByType<TechLabXRInput>()!=null));
    }
    [MenuItem("TechLab/Lab 02/Open VR Scene")]
    public static void OpenScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
    }
}
