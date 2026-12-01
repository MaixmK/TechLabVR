using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Cinemachine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

public static class TechLabBuilder
{
    const string Root = "Assets/TechLab";
    const string ScenePath = Root + "/Scenes/Lab01.unity";

    [MenuItem("TechLab/Build Lab 01 Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("TechLab", "Rebuild Lab01 and overwrite generated scene/prefab?", "Rebuild", "Cancel")) return;
        EnsureFolder("Materials"); EnsureFolder("Prefabs"); EnsureFolder("Scenes");
        ConfigurePipeline();
        EditorSettings.serializationMode = SerializationMode.ForceText;
        foreach (string tag in new[] {"Obstacle", "Collectible", "Hazard", "Finish"}) EnsureTag(tag);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var floor = Mat("Floor", "33465A");
        var wall = Mat("Wall", "62778B");
        var stripe = Mat("WarningYellow", "F2BB45");
        var dark = Mat("Dark", "172737");
        var blue = Mat("RobotBlue", "208BDC");
        var cyan = Mat("Cyan", "70E7ED");
        var green = Mat("ComponentGreen", "29D98F");
        var red = Mat("HazardRed", "DB414B");
        var station = Mat("StationBlue", "428DFF");
        var orange = Mat("GravityOrange", "FF9438");
        var benchMat = Mat("BenchSurface", "8995A1");
        var env = new GameObject("Environment").transform;
        Cube("Floor", new Vector3(0,-.25f,0), new Vector3(20,.5f,24), floor, env);
        // Low walls preserve the overhead view; invisible tall colliders keep the robot inside.
        Boundary("West", new Vector3(-10,0,0), new Vector3(.4f,1,24), wall, env);
        Boundary("East", new Vector3(10,0,0), new Vector3(.4f,1,24), wall, env);
        Boundary("North", new Vector3(0,0,12), new Vector3(20,1,.4f), wall, env);
        Boundary("South", new Vector3(0,0,-12), new Vector3(20,1,.4f), wall, env);
        for (int z=-10; z<=10; z+=2)
            Cube("FloorGuide",new Vector3(0,.012f,z),new Vector3(.08f,.02f,1),stripe,env,false);
        Obstacle("Equipment rack A",new Vector3(-4,0,-3),new Vector3(3,2.1f,2),wall,stripe,env);
        Obstacle("Equipment rack B",new Vector3(4,0,1),new Vector3(3,2.1f,2),wall,stripe,env);
        Obstacle("Equipment rack C",new Vector3(-4,0,5),new Vector3(3,2.1f,2),wall,stripe,env);
        Zone("Danger zone", "Hazard", new Vector3(5,0,-5),new Vector3(3,4,3),red,env);
        Zone("Service station", "Finish",new Vector3(0,0,9),new Vector3(3,4,3),station,env);
        var player = new GameObject("Player_Robot");
        player.tag = "Player";
        player.transform.position = new Vector3(0,.5f,-9);
        var box = player.AddComponent<BoxCollider>(); box.size = new Vector3(1.25f,.65f,1.1f);
        var rb = player.AddComponent<Rigidbody>(); rb.useGravity = false; rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var controller = player.AddComponent<RobotController>();
        controller.gravityDemo = BuildGravityStation(env, benchMat, dark, orange);
        Cube("Chassis", Vector3.zero,new Vector3(1.15f,.38f,1.05f),blue,player.transform,false);
        Cube("Sensor housing",new Vector3(0,.27f,.18f),new Vector3(.7f,.27f,.52f),dark,player.transform,false);
        for (int side=-1; side<=1; side+=2)
        {
            Cube("Track",new Vector3(side*.59f,-.07f,0),new Vector3(.21f,.28f,1.05f),dark,player.transform,false);
            Cube("Sensor",new Vector3(side*.18f,.29f,.45f),new Vector3(.12f,.11f,.04f),cyan,player.transform,false);
        }
        var part = new GameObject("ComponentPickup"); part.tag = "Collectible";
        var trigger = part.AddComponent<BoxCollider>(); trigger.isTrigger = true; trigger.size = new Vector3(1.25f,1.5f,1.25f);
        var visual = new GameObject("AnimatedPart"); visual.transform.SetParent(part.transform,false);
        visual.AddComponent<PartAnimation>();
        Cube("Shell",Vector3.zero,new Vector3(.58f,.58f,.58f),green,visual.transform,false);
        Cube("Core",new Vector3(0,.08f,0),new Vector3(.78f,.22f,.35f),cyan,visual.transform,false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(part,Root+"/Prefabs/ComponentPickup.prefab");
        Object.DestroyImmediate(part);
        var parts = new GameObject("Equipment_Components").transform;
        Vector3[] positions = {new Vector3(-6,.75f,-7),new Vector3(6,.75f,4),new Vector3(-1,2.4f,6)};
        for (int i=0;i<positions.Length;i++)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "Component_0"+(i+1); instance.transform.SetParent(parts); instance.transform.position=positions[i];
        }
        var sun = new GameObject("Directional Light").AddComponent<Light>(); sun.type=LightType.Directional;
        sun.intensity=1.2f; sun.shadows=LightShadows.Soft; sun.transform.rotation=Quaternion.Euler(48,-32,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight=new Color(.58f,.62f,.7f);
        var main = new GameObject("Main Camera"); main.tag="MainCamera";
        var cam = main.AddComponent<Camera>(); cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(.07f,.12f,.19f);
        main.AddComponent<AudioListener>(); main.AddComponent<CinemachineBrain>();
        var offset = new Vector3(0,12,-10);
        main.transform.SetPositionAndRotation(player.transform.position+offset,Quaternion.LookRotation(-offset));
        var cm = new GameObject("CinemachineCamera").AddComponent<CinemachineCamera>();
        cm.transform.SetPositionAndRotation(main.transform.position,main.transform.rotation);
        cm.Follow=player.transform; cm.LookAt=player.transform;
        cm.gameObject.AddComponent<CinemachineFollow>().FollowOffset=offset;
        cm.gameObject.AddComponent<CinemachineHardLookAt>();
        EditorSceneManager.SaveScene(scene,ScenePath);
        var buildScenes=new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        buildScenes.RemoveAll(x=>x.path==ScenePath); buildScenes.Insert(0,new EditorBuildSettingsScene(ScenePath,true));
        EditorBuildSettings.scenes=buildScenes.ToArray();
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Selection.activeGameObject=player;
        Debug.Log("TechLab Lab01 generated. Press Play; use WASD, Space, Shift, G (gravity test), R.");
    }

    // A separate rigid body demonstrates real gravity without changing the hover robot.
    static GravityDemo BuildGravityStation(Transform parent, Material topMaterial, Material legMaterial, Material specimenMaterial)
    {
        var station = new GameObject("Gravity_Test_Station").transform;
        station.SetParent(parent, false);
        station.localPosition = new Vector3(4.2f, 0, -9f);
        var top = Cube("Workbench top", new Vector3(0, 1.05f, 0),
            new Vector3(2.5f, .18f, 1.65f), topMaterial, station);
        top.tag = "Obstacle";
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                var leg = Cube("Workbench leg", new Vector3(x * 1.04f, .48f, z * .63f),
                    new Vector3(.19f, .96f, .19f), legMaterial, station);
                leg.tag = "Obstacle";
            }
        var specimen = Cube("Gravity_Test_Part", new Vector3(0, 3.1f, 0),
            new Vector3(.55f, .55f, .55f), specimenMaterial, station);
        // CreatePrimitive already supplies a non-trigger BoxCollider. Keep the parent unscaled.
        var rb = specimen.AddComponent<Rigidbody>();
        rb.mass = 1f;
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var demo = specimen.AddComponent<GravityDemo>();
        demo.landingSurface = top.GetComponent<Collider>();
        return demo;
    }

    [MenuItem("TechLab/Check Lab 01 Setup")]
    public static void CheckSetup()
    {
        var gravity = Object.FindFirstObjectByType<GravityDemo>();
        var rb = gravity != null ? gravity.GetComponent<Rigidbody>() : null;
        bool urp = GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset;
        bool android = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
        bool prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/ComponentPickup.prefab") != null;
        bool camera = Object.FindFirstObjectByType<CinemachineCamera>() != null;
        Debug.Log("Lab01 setup (configuration only; Play Mode testing still required):\n" +
            "Unity: " + Application.unityVersion + "\nURP: " + urp + "\nAndroid Build Support: " + android +
            "\nPrefab: " + prefab + "\nCinemachine: " + camera +
            "\nDynamic gravity body: " + (rb != null && rb.useGravity && !rb.isKinematic && gravity.landingSurface != null));
        if (!android) Debug.LogWarning("Install Android Build Support, SDK/NDK and OpenJDK using Unity Hub.");
        if (!urp) Debug.LogError("URP is not configured. Resolve the render pipeline before submitting.");
    }

    static void ConfigurePipeline()
    {
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset) return;
        EnsureFolder("Settings");
        try
        {
            string rendererPath = Root + "/Settings/TechLabRenderer.asset";
            string pipelinePath = Root + "/Settings/TechLabURP.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
        }
        catch (System.Exception e)
        {
            throw new System.InvalidOperationException("URP configuration failed. Check package installation.", e);
        }
    }

    static void EnsureFolder(string name) { if(!AssetDatabase.IsValidFolder(Root+"/"+name)) AssetDatabase.CreateFolder(Root,name); }
    static void EnsureTag(string tag)
    {
        var so=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags=so.FindProperty("tags");
        for(int i=0;i<tags.arraySize;i++) if(tags.GetArrayElementAtIndex(i).stringValue==tag) return;
        int n=tags.arraySize; tags.InsertArrayElementAtIndex(n); tags.GetArrayElementAtIndex(n).stringValue=tag; so.ApplyModifiedProperties();
    }
    static Material Mat(string name,string hex)
    {
        string path=Root+"/Materials/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m==null)
        {
            var shader=GraphicsSettings.defaultRenderPipeline != null ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("Required render shader not found.");
            m=new Material(shader); AssetDatabase.CreateAsset(m,path);
        }
        ColorUtility.TryParseHtmlString("#"+hex,out var c); m.color=c; EditorUtility.SetDirty(m); return m;
    }
    static GameObject Cube(string name,Vector3 pos,Vector3 scale,Material m,Transform parent,bool collider=true)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name; go.transform.SetParent(parent,false);
        go.transform.localPosition=pos; go.transform.localScale=scale; go.GetComponent<Renderer>().sharedMaterial=m;
        if(!collider) Object.DestroyImmediate(go.GetComponent<Collider>()); return go;
    }
    static void Boundary(string name,Vector3 p,Vector3 size,Material m,Transform parent)
    {
        var g=Cube(name+" wall",p+Vector3.up*.5f,size,m,parent); g.tag="Obstacle";
        var c=g.GetComponent<BoxCollider>(); c.size=new Vector3(1,4,1); c.center=new Vector3(0,1.5f,0);
    }
    static void Obstacle(string name,Vector3 p,Vector3 size,Material m,Material strip,Transform parent)
    {
        var g=Cube(name,p+Vector3.up*size.y/2,size,m,parent); g.tag="Obstacle";
        Cube(name+" stripe",p+new Vector3(0,size.y*.72f,-size.z/2-.012f),new Vector3(size.x*.9f,.12f,.025f),strip,parent,false);
    }
    static void Zone(string name,string tag,Vector3 p,Vector3 size,Material m,Transform parent)
    {
        var g=new GameObject(name); g.transform.SetParent(parent,false); g.transform.localPosition=p; g.tag=tag;
        var c=g.AddComponent<BoxCollider>(); c.isTrigger=true; c.size=size; c.center=Vector3.up*size.y/2;
        Cube("Zone marker",new Vector3(0,.04f,0),new Vector3(size.x,.08f,size.z),m,g.transform,false);
    }
}
