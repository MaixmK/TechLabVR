using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using XRDevice = UnityEngine.XR.InputDevice;

// Lab05: retain Lab04 hand interactions and bridge the Lab03 wizard to real hand joints.
[DefaultExecutionOrder(-250)]
public class Lab05Hands : MonoBehaviour
{
    public Camera head;
    public Transform trackingSpace;
    public CharacterController character;
    public XRDirectInteractor leftGrab, rightGrab;
    public ServiceTask task;
    public Lab03Tablet tablet;
    Transform tabletAim, tabletHand;
    bool wasTabletOpen;
    TechLabXRInput controllerInput;
    bool controllerMode;
    int inputOverride; // 0 auto, 1 hands, 2 controllers
    bool candidateController;
    float candidateSince;
    readonly List<XRDevice> controllerDevices = new();
    Transform openTabletButton;
    const float Close = .032f, Open = .050f;
    readonly List<XRHandSubsystem> subsystems = new();
    XRHandSubsystem subsystem;
    readonly List<XRDisplaySubsystem> displays = new();
    string runtimeStatus = "Checking XR Hands...", lastTrackingLog = "";
    static readonly XRHandJointID[][] Chains = {
        new[]{XRHandJointID.Wrist,XRHandJointID.Palm},
        new[]{XRHandJointID.Wrist,XRHandJointID.ThumbMetacarpal,XRHandJointID.ThumbProximal,XRHandJointID.ThumbDistal,XRHandJointID.ThumbTip},
        new[]{XRHandJointID.Palm,XRHandJointID.IndexMetacarpal,XRHandJointID.IndexProximal,XRHandJointID.IndexIntermediate,XRHandJointID.IndexDistal,XRHandJointID.IndexTip},
        new[]{XRHandJointID.Palm,XRHandJointID.MiddleMetacarpal,XRHandJointID.MiddleProximal,XRHandJointID.MiddleIntermediate,XRHandJointID.MiddleDistal,XRHandJointID.MiddleTip},
        new[]{XRHandJointID.Palm,XRHandJointID.RingMetacarpal,XRHandJointID.RingProximal,XRHandJointID.RingIntermediate,XRHandJointID.RingDistal,XRHandJointID.RingTip},
        new[]{XRHandJointID.Palm,XRHandJointID.LittleMetacarpal,XRHandJointID.LittleProximal,XRHandJointID.LittleIntermediate,XRHandJointID.LittleDistal,XRHandJointID.LittleTip}
    };
    sealed class Hand
    {
        public XRDirectInteractor grab;
        public GameObject visual;
        public Dictionary<XRHandJointID,Transform> joints=new();
        public List<LineRenderer> bones=new();
        public Dictionary<XRHandJointID,Vector3> points=new();
        public bool pinching, manual, tracked, usable, extended;
        public Vector3 aimDirection;
        public float gap;
        public Vector3 tip, previousTip, previousCenter;
        public bool hadTip;
        public readonly bool[] contacts=new bool[4];
        public XRGrabInteractable held;
        public Vector3 holdOffset;
    }
    Hand left,right;
    Material handMat,leftMat,baseMat,accentMat,warningMat,neutralMat,trackMat;
    Transform panel, button, toggle, sliderTrack, sliderKnob;
    TextMesh panelStatus, diagnostics, toggleText, sliderText, assemblyStatus, trackingStatus;
    bool power, docked, everDocked, desktop, mouseLocked;
    int presses, cycles;
    float load=40, yaw,pitch=5, reach=1.3f;
    float nextSearch;
    bool oldBackground, initialized;
    InputSettings.BackgroundBehavior oldBehavior;
#if UNITY_EDITOR
    InputSettings.EditorInputBehaviorInPlayMode oldEditorBehavior;
#endif
    void Start()
    {
        initialized=true; oldBackground=Application.runInBackground; Application.runInBackground=true;
        oldBehavior=InputSystem.settings.backgroundBehavior; InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        oldEditorBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        handMat=Mat(new Color(.22f,.82f,.96f)); leftMat=Mat(new Color(.55f,.83f,.95f));
        baseMat=Mat(new Color(.035f,.075f,.12f)); accentMat=Mat(new Color(.10f,.58f,.43f)); warningMat=Mat(new Color(.82f,.53f,.15f));
        neutralMat=Mat(new Color(.13f,.28f,.42f)); trackMat=Mat(new Color(.13f,.20f,.29f));
        left=CreateHand(leftGrab,leftMat,"Left tracked hand"); right=CreateHand(rightGrab,handMat,"Right tracked hand");
        BuildPanel();
        controllerInput=tablet ? tablet.input : null;
        if(!controllerInput) controllerInput=FindFirstObjectByType<TechLabXRInput>();
        candidateSince=Time.unscaledTime;
        if(!controllerInput) Debug.LogWarning("Lab05: controller bridge missing; hands remain available.");
        tabletAim=new GameObject("Hand tablet aim pose").transform; tabletAim.SetParent(transform,false);
        tabletHand=new GameObject("Hand tablet fingertip").transform; tabletHand.SetParent(transform,false);
        if(tablet && tablet.tipVisual) tablet.tipVisual.gameObject.SetActive(false);
    }
    Material Mat(Color c)
    {
        var shader=Shader.Find("Universal Render Pipeline/Unlit"); if(!shader)shader=Shader.Find("Unlit/Color");
        if(!shader)shader=Shader.Find("Standard"); var m=new Material(shader); m.color=c; return m;
    }
    Transform Shape(string n,PrimitiveType type,Transform parent,Vector3 pos,Vector3 scale,Material mat)
    {
        var go=GameObject.CreatePrimitive(type); go.name=n; go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=scale;
        var collider=go.GetComponent<Collider>();if(collider){collider.enabled=false;Destroy(collider);} go.GetComponent<Renderer>().sharedMaterial=mat;return go.transform;
    }
    TextMesh Label(string n,Transform parent,Vector3 pos,string text,float size)
    {
        var go=new GameObject(n);go.transform.SetParent(parent,false);go.transform.localPosition=pos;
        var t=go.AddComponent<TextMesh>();t.text=text;t.fontSize=64;t.characterSize=size;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.color=Color.white;
        var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if(font){t.font=font;go.GetComponent<MeshRenderer>().sharedMaterial=font.material;}
        return t;
    }
    Hand CreateHand(XRDirectInteractor interactor,Material material,string name)
    {
        var h=new Hand{grab=interactor,visual=new GameObject(name)};
        h.visual.transform.SetParent(transform,false);
        foreach(var chain in Chains)
        {
            foreach(var joint in chain) if(!h.joints.ContainsKey(joint))h.joints[joint]=Shape(joint.ToString(),PrimitiveType.Sphere,h.visual.transform,Vector3.zero,Vector3.one*(joint==XRHandJointID.Palm?.050f:(joint==XRHandJointID.IndexTip||joint==XRHandJointID.ThumbTip)?.025f:.019f),material);
            var go=new GameObject("Finger bones");go.transform.SetParent(h.visual.transform,false);
            var line=go.AddComponent<LineRenderer>();line.useWorldSpace=true;line.positionCount=chain.Length;line.startWidth=.014f;line.endWidth=.010f;line.sharedMaterial=material;h.bones.Add(line);
        }
        h.visual.SetActive(false);return h;
    }
    void BuildPanel()
    {
        panel=new GameObject("Lab04 | Hand service panel").transform;
        panel.SetParent(transform,false);
        // Keep the original workbench and service board unobstructed.
        // The panel is a separate station to the right, turned toward the aisle.
        var bench=task.statusText ? task.statusText.transform.parent : null;
        panel.position=bench ? bench.TransformPoint(new Vector3(2.30f,1.57f,-.22f)) : new Vector3(2.30f,1.57f,1.48f);
        panel.rotation=(bench ? bench.rotation : Quaternion.identity)*Quaternion.Euler(0f,35f,0f);
        Shape("Panel background",PrimitiveType.Cube,panel,Vector3.zero,new Vector3(1.48f,1.02f,.045f),baseMat);
        Shape("Header accent",PrimitiveType.Cube,panel,new Vector3(0,.499f,-.027f),new Vector3(1.48f,.018f,.018f),accentMat);
        Label("Title",panel,new Vector3(0,.415f,-.035f),"TECHLAB / HAND SERVICE",.016f);
        Label("Instruction",panel,new Vector3(0,.335f,-.035f),"PINCH: GRAB  |  POKE: TOUCH",.010f).color=new Color(.72f,.85f,.94f);
        button=Shape("3D test button",PrimitiveType.Cube,panel,new Vector3(-.35f,.185f,-.065f),new Vector3(.53f,.14f,.07f),neutralMat);
        Label("Test label",panel,new Vector3(-.35f,.185f,-.107f),"TEST",.014f);
        toggle=Shape("Power toggle",PrimitiveType.Cube,panel,new Vector3(.35f,.185f,-.065f),new Vector3(.53f,.14f,.07f),neutralMat);
        toggleText=Label("Toggle label",panel,new Vector3(.35f,.185f,-.107f),"POWER OFF",.012f);
        sliderText=Label("Load",panel,new Vector3(0,.055f,-.035f),"",.012f);
        sliderTrack=Shape("Finger slider track",PrimitiveType.Cube,panel,new Vector3(0,-.035f,-.065f),new Vector3(1.12f,.075f,.07f),trackMat);
        sliderKnob=Shape("Slider handle",PrimitiveType.Cube,panel,new Vector3(0,-.035f,-.115f),new Vector3(.06f,.10f,.035f),accentMat);
        Shape("Separator",PrimitiveType.Cube,panel,new Vector3(0,-.128f,-.027f),new Vector3(1.30f,.004f,.008f),trackMat);
        assemblyStatus=Label("Assembly state",panel,new Vector3(0,-.190f,-.035f),"",.012f);
        panelStatus=Label("Counters",panel,new Vector3(0,-.265f,-.035f),"",.010f);
        trackingStatus=Label("Runtime state",panel,new Vector3(0,-.345f,-.035f),"",.0095f);
        diagnostics=Label("Hand tracking status",panel,new Vector3(0,-.425f,-.035f),"",.009f);
        // Independent button below the existing Hand Service panel, within finger reach.
        openTabletButton=Shape("Open service tablet",PrimitiveType.Cube,panel,new Vector3(0,-.64f,-.065f),new Vector3(1.12f,.16f,.07f),neutralMat);
        Label("Tablet button label",panel,new Vector3(0,-.64f,-.107f),"OPEN SERVICE TABLET",.012f);
        Label("Tablet hint",panel,new Vector3(0,-.765f,-.107f),"A / TAB: TABLET | F9: INPUT MODE",.009f).color=new Color(.72f,.85f,.94f);
        RefreshPanel();
    }
    bool XRActive()
    {
        if(XRSettings.isDeviceActive)return true;
        displays.Clear(); SubsystemManager.GetSubsystems(displays);
        return displays.Exists(d=>d.running);
    }
    void FindHandSubsystem()
    {
        if(subsystem!=null && subsystem.running)return;
        if(Time.unscaledTime<nextSearch)return;
        nextSearch=Time.unscaledTime+.35f;
        subsystems.Clear(); SubsystemManager.GetSubsystems(subsystems);
        subsystem=subsystems.Find(s=>s.running);
    }
    bool HasTrackedController()
    {
        controllerDevices.Clear();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller,controllerDevices);
        foreach(var device in controllerDevices)
        {
            if(!device.isValid) continue;
            if(device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked,out bool tracked) && !tracked) continue;
            if(device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation,out Quaternion q) && q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w>.5f) return true;
        }
        return false;
    }
    void ResetSelection(XRBaseInputInteractor interactor)
    {
        if(!interactor) return;
        interactor.selectInput.QueueManualState(false,0f);
        // Release selections explicitly before transferring ownership of the rig.
        var manager=interactor.interactionManager;
        if(manager)
        {
            var selected=new List<IXRSelectInteractable>(interactor.interactablesSelected);
            foreach(var item in selected) manager.SelectExit((IXRSelectInteractor)interactor,item);
        }
    }
    void SetControllerMode(bool useControllers)
    {
        if(!controllerInput || controllerMode==useControllers) return;
        if(useControllers)
        {
            Lost(left);Lost(right);
        }
        else
        {
            controllerInput.enabled=false;
            ResetSelection(controllerInput.left);ResetSelection(controllerInput.right);
            ResetSelection(controllerInput.leftRay);ResetSelection(controllerInput.rightRay);
        }
        if(tablet) tablet.TrackingLost(XRNode.RightHand);
        foreach(var hand in new[]{controllerInput.left,controllerInput.right})
            if(hand) foreach(var renderer in hand.GetComponentsInChildren<Renderer>(true)) renderer.enabled=useControllers;
        foreach(var ray in new[]{controllerInput.leftRay,controllerInput.rightRay})
            if(ray){ray.gameObject.SetActive(useControllers);ray.enabled=useControllers;}
        if(controllerInput.aimLine) controllerInput.aimLine.gameObject.SetActive(false);
        if(controllerInput.xrStatus) controllerInput.xrStatus.gameObject.SetActive(false);
        controllerMode=useControllers;
        if(useControllers) controllerInput.enabled=true;
        if(tablet && tablet.IsOpen && tablet.PokeMode==useControllers) tablet.SwitchMode();
        Debug.Log("Lab05 input mode: "+(useControllers?"CONTROLLER":"HAND TRACKING"));
    }
    void UpdateInputMode()
    {
        if(!controllerInput) return;
        if(desktop){SetControllerMode(false);return;}
        FindHandSubsystem();
        var k=Keyboard.current;
        if(k!=null && k.f9Key.wasPressedThisFrame) inputOverride=controllerMode?1:2;
        if(k!=null && k.f10Key.wasPressedThisFrame) inputOverride=0;
        bool hasHands=subsystem!=null && subsystem.running && (subsystem.leftHand.isTracked || subsystem.rightHand.isTracked);
        bool desired=inputOverride==2 || (inputOverride==0 && !hasHands && HasTrackedController());
        if(desired!=candidateController){candidateController=desired;candidateSince=Time.unscaledTime;}
        if(inputOverride!=0 || Time.unscaledTime-candidateSince>=.35f) SetControllerMode(desired);
    }
    void Update()
    {
        if(left==null||right==null)return;
        desktop=!XRActive();
        UpdateInputMode();
        if(tablet && !controllerMode) tablet.PollToggle(!desktop);
        if(controllerMode)
        {
            // TechLabXRInput (Lab03) owns poses, grip, teleport and tablet UI in this mode.
            runtimeStatus="OPENXR | CONTROLLER MODE";
            if(controllerInput.xrStatus) controllerInput.xrStatus.gameObject.SetActive(false);
        }
        else if(desktop)
        {
            runtimeStatus="DESKTOP PREVIEW | LMB pinch / RMB poke";
            Desktop();
        }
        else
        {
            var h=InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if(h.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition,out Vector3 p)||h.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition,out p))head.transform.localPosition=p;
            if((h.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation,out Quaternion q)||h.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation,out q))&&q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w>.5f)head.transform.localRotation=q;
            FindHandSubsystem();
            if(subsystem!=null && subsystem.running)
            {
                Track(left,subsystem.leftHand);Track(right,subsystem.rightHand);
                runtimeStatus=(left.usable||right.usable)?"OPENXR HAND TRACKING | ACTIVE":(left.tracked||right.tracked)?"OPENXR | PARTIAL JOINT DATA":"OPENXR | WAITING FOR HAND POSES";
            }
            else
            {
                Lost(left);Lost(right);
                bool extension=OpenXRRuntime.IsExtensionEnabled("XR_EXT_hand_tracking");
                runtimeStatus=!extension?"OPENXR | HAND EXTENSION OFF":subsystems.Count==0?"OPENXR | NO HAND SUBSYSTEM":"OPENXR | HAND SUBSYSTEM STOPPED";
            }
        }
        if(tablet)
        {
            if(tablet.IsOpen && !wasTabletOpen && !desktop)
            {
                // Lab03Tablet.OpenTablet already positions the canvas in front of the player.
                if(!controllerMode && !tablet.PokeMode) tablet.SwitchMode();
            }
            if(tablet.IsOpen)
            {
                if(desktop) tablet.DesktopFrame();
                else if(!controllerMode) DriveTablet();
            }
            if(tablet.IsOpen)
            {
                var hint=tablet.canvas.transform.Find("Controls");
                if(hint)
                {
                    var label=hint.GetComponent<UnityEngine.UI.Text>();
                    if(label)label.text=desktop?"Mouse click | Tab opens/closes | P switches input mode":controllerMode?"Trigger / Grip: select | A / Tab: close | P: Ray/Poke":tablet.PokeMode?"Touch with index fingertip | X closes | switch to Ray above":"Aim with finger, pinch to select | X closes";
                }
                if(tablet.tipVisual)tablet.tipVisual.gameObject.SetActive((desktop || controllerMode) && tablet.PokeMode);
            }
            wasTabletOpen=tablet.IsOpen;
        }
        bool now=false;
        foreach(var selected in task.socket.interactablesSelected) if(ReferenceEquals(selected,task.servicePart))now=true;
        if(now&&!docked){cycles++;everDocked=true;Debug.Log("Lab05: actual XR Socket selection, assembly complete.");}
        if(!now&&docked)Debug.Log("Lab05: module removed, disassembly complete.");
        docked=now;
        // Keep the original Lab02 service board readable and functional.
        if(task.statusText)
        {
            task.statusText.text=docked ? "MODULE INSTALLED\nService complete" : everDocked ? "MODULE REMOVED\nReinstall in Socket 02" : (controllerMode ? "Grip the blue module\nRelease in Socket 02" : "Pinch the blue module\nRelease in Socket 02");
        }
        if(task.indicator)task.indicator.sharedMaterial=docked?task.successMaterial:task.waitingMaterial;
        RefreshPanel();
        trackingStatus.text=runtimeStatus;
        trackingStatus.color=desktop||controllerMode||left.usable||right.usable?new Color(.55f,.92f,.79f):new Color(1f,.73f,.32f);
        diagnostics.text=controllerMode?"A: TABLET | TRIGGER: SELECT | F9: HANDS":"L: "+State(left)+"   |   R: "+State(right);
        string log=runtimeStatus+" / L="+left.tracked+" / R="+right.tracked+" / usable="+(left.usable||right.usable);
        if(log!=lastTrackingLog){lastTrackingLog=log;Debug.Log("Lab05: "+log);}
    }
    // Drive the existing XRI UI interactors with tracked fingers, not controller input.
    void DriveTablet()
    {
        Hand h = null;
        if(tablet.PokeMode)
        {
            if(left.usable && right.usable)
                h=Vector3.Distance(left.tip,tablet.canvas.transform.position)<Vector3.Distance(right.tip,tablet.canvas.transform.position)?left:right;
            else h=right.usable?right:left.usable?left:null;
        }
        else h=right.usable?right:left.usable?left:null;
        if(h==null)
        {
            tablet.TrackingLost(XRNode.RightHand);
            if(tablet.poke) tablet.poke.transform.position=new Vector3(0,-10,0);
            return;
        }
        Vector3 direction=h.aimDirection.sqrMagnitude>.01f?h.aimDirection:head.transform.forward;
        tabletAim.SetPositionAndRotation(h.tip,Quaternion.LookRotation(direction,head.transform.up));
        tabletHand.position=h.tip-direction*.10f;
        // XRFrame accepts the right UI route; either physical hand can feed that single UI pointer.
        tablet.XRFrame(XRNode.RightHand,tabletAim,tabletHand, !tablet.PokeMode && h.pinching);
        // In Poke mode override the controller-style offset with the REAL index fingertip.
        // No click synthesized here: the existing XRPokeInteractor evaluates the touch.
        if(tablet.PokeMode && tablet.poke)
            tablet.poke.transform.SetPositionAndRotation(h.extended&&!h.pinching?h.tip:new Vector3(0,-10,0),tablet.canvas.transform.rotation);
    }
    string State(Hand h)=>!h.tracked?"not tracked":!h.usable?"joints "+h.points.Count+"/26":(h.pinching?"PINCH":"OPEN")+(h.manual&&h.grab.hasSelection?" HOLD":"")+" "+Mathf.RoundToInt(h.gap*1000)+"mm";
    void RenderHand(Hand h)
    {
        h.visual.SetActive(h.points.Count>0);
        foreach(var kv in h.joints){bool valid=h.points.TryGetValue(kv.Key,out Vector3 p);kv.Value.gameObject.SetActive(valid);if(valid)kv.Value.position=p;}
        for(int i=0;i<Chains.Length;i++){var chain=Chains[i];bool valid=true;for(int j=0;j<chain.Length;j++){if(h.points.TryGetValue(chain[j],out Vector3 p))h.bones[i].SetPosition(j,p);else valid=false;}h.bones[i].enabled=valid;}
    }
    void Track(Hand h,XRHand data)
    {
        if(!data.isTracked){Lost(h);return;}
        h.points.Clear();
        foreach(var id in h.joints.Keys)if(data.GetJoint(id).TryGetPose(out Pose pose))h.points[id]=trackingSpace.TransformPoint(pose.position);
        // Render real, valid joints even if a required pinch joint is temporarily unavailable.
        if(h.points.Count==0){Lost(h);return;}
        h.tracked=true;
        if(!h.points.TryGetValue(XRHandJointID.ThumbTip,out Vector3 thumb)||!h.points.TryGetValue(XRHandJointID.IndexTip,out Vector3 index))
        {
            Release(h); h.usable=false;h.pinching=false;h.hadTip=false;Array.Clear(h.contacts,0,h.contacts.Length);
            h.grab.transform.position=new Vector3(0,-10,0);RenderHand(h);return;
        }
        Vector3 palm;
        if(!h.points.TryGetValue(XRHandJointID.Palm,out palm)&&!h.points.TryGetValue(XRHandJointID.Wrist,out palm))palm=(thumb+index)*.5f;
        Quaternion rotation=head.transform.rotation;
        if(data.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palmPose))rotation=trackingSpace.rotation*palmPose.rotation;
        h.gap=Vector3.Distance(thumb,index);bool pinch=h.pinching?h.gap<Open:h.gap<Close;
        bool extended=h.points.TryGetValue(XRHandJointID.IndexProximal,out Vector3 prox)&&Vector3.Distance(index,prox)>.042f&&Vector3.Distance(index,palm)>.075f;
        ApplyHand(h,(thumb+index)*.5f,index,rotation,pinch,extended);
    }
    void ApplyHand(Hand h,Vector3 center,Vector3 tip,Quaternion rot,bool pinch,bool extended)
    {
        h.tracked=true;h.usable=true;h.tip=tip;h.extended=extended;RenderHand(h);
        if(!pinch && h.points.TryGetValue(XRHandJointID.IndexProximal,out Vector3 proximal))
        {
            Vector3 forward=tip-proximal;
            if(forward.sqrMagnitude>.0001f) h.aimDirection=forward.normalized;
        }
        h.grab.transform.SetPositionAndRotation(center+(h.manual?h.holdOffset:Vector3.zero),rot);
        if(pinch&&!h.manual&&(!tablet||!tablet.IsOpen)) TryGrab(h,center);
        if(!pinch&&h.pinching) Release(h);
        h.pinching=pinch;
        if(extended&&!pinch&&!h.manual&&(!tablet||!tablet.IsOpen))Poke(h,tip);else{Array.Clear(h.contacts,0,h.contacts.Length);h.hadTip=false;}
        h.previousCenter=center;
    }
    void TryGrab(Hand h,Vector3 center)
    {
        var candidates=Physics.OverlapSphere(center,.19f,~0,QueryTriggerInteraction.Ignore);
        XRGrabInteractable best=null;float dist=.19f;
        foreach(var col in candidates){var item=col.GetComponentInParent<XRGrabInteractable>();if(!item)continue;
            if(item.isSelected&&!ReferenceEquals(task.socket.firstInteractableSelected,item))continue;
            float d=Vector3.Distance(center,col.ClosestPoint(center));if(d<dist){dist=d;best=item;}}
        if(!best)return;
        if(ReferenceEquals(task.socket.firstInteractableSelected,best)) task.socket.interactionManager.SelectExit((IXRSelectInteractor)task.socket,(IXRSelectInteractable)best);
        h.holdOffset=Vector3.zero;h.grab.transform.position=center;
        h.grab.StartManualInteraction((IXRSelectInteractable)best);h.manual=h.grab.hasSelection;h.held=h.manual?best:null;
        if(h.manual){Debug.Log("Lab05: pinch selected "+best.name);if(tablet)tablet.InspectTarget(best);}
    }
    void Release(Hand h){if(h.manual){h.grab.EndManualInteraction();h.manual=false;h.held=null;Debug.Log("Lab05: pinch released");}h.holdOffset=Vector3.zero;}
    void Lost(Hand h){Release(h);h.tracked=false;h.usable=false;h.points.Clear();h.pinching=false;h.hadTip=false;Array.Clear(h.contacts,0,h.contacts.Length);h.visual.SetActive(false);h.grab.transform.position=new Vector3(0,-10,0);}
    bool Touch(Hand h,Transform control,Vector3 tip,int index)
    {
        var p=panel.InverseTransformPoint(tip); var c=control.localPosition;var s=control.localScale*.5f;
        bool inside=Mathf.Abs(p.x-c.x)<=s.x+.025f&&Mathf.Abs(p.y-c.y)<=s.y+.025f&&p.z>=c.z-s.z-.025f&&p.z<=c.z+s.z+.025f;
        // Catch a fast fingertip crossing the front surface between frames.
        bool hit=inside;
        if(h.hadTip){var prev=panel.InverseTransformPoint(h.previousTip);float z=c.z-s.z;float dz=p.z-prev.z;
            if(dz>.0001f&&prev.z<z&&p.z>=z){var q=Vector3.Lerp(prev,p,(z-prev.z)/dz);hit|=Mathf.Abs(q.x-c.x)<=s.x+.02f&&Mathf.Abs(q.y-c.y)<=s.y+.02f;}}
        bool enter=hit&&!h.contacts[index];h.contacts[index]=inside;return enter;
    }
    void Poke(Hand h,Vector3 tip)
    {
        if(Touch(h,button,tip,0)){presses++;Debug.Log("Lab05: index poke TEST "+presses);}
        if(Touch(h,toggle,tip,1)){power=!power;Debug.Log("Lab05: index poke power "+power);}
        bool entered=Touch(h,sliderTrack,tip,2);
        if(entered||h.contacts[2]){load=Mathf.Round(Mathf.InverseLerp(-sliderTrack.localScale.x*.5f,sliderTrack.localScale.x*.5f,panel.InverseTransformPoint(tip).x)*100);}
        if(openTabletButton && Touch(h,openTabletButton,tip,3) && tablet) tablet.OpenTablet();
        h.previousTip=tip;h.hadTip=true;
    }
    void RefreshPanel()
    {
        toggle.GetComponent<Renderer>().sharedMaterial=power?accentMat:neutralMat;
        toggleText.text=power?"POWER ON":"POWER OFF";
        button.GetComponent<Renderer>().sharedMaterial=presses>0?accentMat:neutralMat;
        float half=sliderTrack.localScale.x*.5f-sliderKnob.localScale.x*.5f;
        sliderKnob.localPosition=new Vector3(Mathf.Lerp(-half,half,load/100),sliderTrack.localPosition.y,-.115f);
        sliderText.text="LOAD: "+load.ToString("0")+"%";
        assemblyStatus.text=docked?"MODULE INSTALLED":everDocked?"MODULE REMOVED":"INSTALL BLUE MODULE IN SOCKET";
        assemblyStatus.color=docked?new Color(.40f,.93f,.69f):new Color(1f,.75f,.36f);
        panelStatus.text="TEST: "+presses+"    SNAP: "+(docked?"YES":"NO")+"    CYCLES: "+cycles;
    }
    void Desktop()
    {
        Lost(left);var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null){Lost(right);return;}
        if(tablet && tablet.IsOpen)
        {
            mouseLocked=false; Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
            Lost(right); return;
        }
        if(k.escapeKey.wasPressedThisFrame){mouseLocked=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        if(m.leftButton.wasPressedThisFrame||m.rightButton.wasPressedThisFrame){mouseLocked=true;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
        if(k.f8Key.wasPressedThisFrame){SceneManager.LoadScene(SceneManager.GetActiveScene().name);return;}
        if(mouseLocked){var d=m.delta.ReadValue();yaw+=d.x*.13f;pitch=Mathf.Clamp(pitch-d.y*.13f,-75,75);}
        head.transform.localPosition=new Vector3(0,1.65f,0);head.transform.localRotation=Quaternion.Euler(pitch,yaw,0);
        Vector3 forward=Vector3.ProjectOnPlane(head.transform.forward,Vector3.up).normalized;
        if(mouseLocked&&character){float x=(k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0);float z=(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0);character.Move(Vector3.ClampMagnitude(forward*z+Vector3.Cross(Vector3.up,forward)*x,1)*2*Time.deltaTime);}
        reach=Mathf.Clamp(reach+m.scroll.ReadValue().y*.0016f,.25f,3.3f);
        var ray=new Ray(head.transform.position,head.transform.forward);bool pinch=mouseLocked&&m.leftButton.isPressed;bool poke=mouseLocked&&m.rightButton.isPressed;
        Vector3 tip=ray.GetPoint(reach);
        var hits=Physics.RaycastAll(ray,3.3f,~0,QueryTriggerInteraction.Ignore);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
        foreach(var hit in hits)
        {
            var part=hit.collider.GetComponentInParent<XRGrabInteractable>();
            if(right.manual && part==right.held)continue;
            if(!right.manual && part){tip=hit.point;reach=hit.distance;if(tablet)tablet.InspectTarget(part);}
            else if(right.manual && hit.normal.y>.7f){tip=hit.point+Vector3.up*.13f;reach=hit.distance;}
            break;
        }
        if(poke&&new Plane(-panel.forward,panel.TransformPoint(new Vector3(0,0,-.065f))).Raycast(ray,out float distance)&&distance>0f&&distance<3.3f)tip=ray.GetPoint(distance);
        right.points.Clear();var rot=head.transform.rotation;
        Vector3 palm=tip-rot*Vector3.forward*.11f;right.points[XRHandJointID.Palm]=palm;right.points[XRHandJointID.Wrist]=palm-rot*Vector3.forward*.06f;
        for(int c=1;c<Chains.Length;c++){var chain=Chains[c];for(int j=1;j<chain.Length;j++){float t=(float)j/(chain.Length-1);Vector3 end=tip+rot*new Vector3((c-2)*.028f,0,c==2?0:-.025f);if(c==1)end=tip+rot*new Vector3(pinch?.012f:.07f,0,0);right.points[chain[j]]=Vector3.Lerp(palm,end,t);}}
        right.gap=pinch?.012f:.07f;ApplyHand(right,tip,tip,rot,pinch,poke);
    }
    void OnDestroy(){if(!initialized)return;if(controllerInput && controllerMode)controllerInput.enabled=false;if(left!=null)Release(left);if(right!=null)Release(right);Application.runInBackground=oldBackground;InputSystem.settings.backgroundBehavior=oldBehavior;
#if UNITY_EDITOR
        InputSystem.settings.editorInputBehaviorInPlayMode=oldEditorBehavior;
#endif
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
}
