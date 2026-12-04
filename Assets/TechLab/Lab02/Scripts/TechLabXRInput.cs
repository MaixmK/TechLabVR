using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.SceneManagement;
using XRDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

// Input bridge for the real XRI interactors. Desktop poses are synthesized from mouse/keyboard;
// when an OpenXR runtime is active, tracked head/hand poses and grip buttons are used instead.
// No Starter Assets, sample packages, editor asset scans or runtime package imports.
[DefaultExecutionOrder(-300)]
public class TechLabXRInput : MonoBehaviour
{
    public Lab03Tablet tablet; // Optional, assigned only in Lab03.
    public Camera head;
    public Transform trackingSpace;
    public XRDirectInteractor left, right;
    public XRRayInteractor leftRay, rightRay;
    public LineRenderer leftBeam, rightBeam;
    public InputActionAsset xrActions;
    public TextMesh xrStatus;
    // For OpenXR, grip and aim are separate poses. Keep their transforms independent.
    sealed class HandState
    {
        public InputAction position, rotation, tracked, aimPosition, aimRotation, grip, trigger;
        public bool directPressed, rayPressed, previousInput;
        public bool tracking;
        public int selectedMode; // 0 none, 1 direct, 2 ray
        public float distance=1.1f;
        public string status="waiting for controller";
    }
    HandState leftState, rightState;
    bool lastTracked;
    float nextDiagnostic;
    bool backgroundOverride;
    bool oldRunInBackground;
    InputSettings.BackgroundBehavior oldBackgroundBehavior;
#if UNITY_EDITOR
    InputSettings.EditorInputBehaviorInPlayMode oldEditorBehavior;
#endif
    void SetXRBackground(bool enabled)
    {
        if(enabled && !backgroundOverride)
        {
            oldRunInBackground=Application.runInBackground;
            oldBackgroundBehavior=InputSystem.settings.backgroundBehavior;
            Application.runInBackground=true;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            oldEditorBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            backgroundOverride=true;
        }
        else if(!enabled && backgroundOverride)
        {
            Application.runInBackground=oldRunInBackground;
            InputSystem.settings.backgroundBehavior=oldBackgroundBehavior;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode=oldEditorBehavior;
#endif
            backgroundOverride=false;
        }
    }
    public TeleportationProvider teleportation;
    public TeleportationArea floor;
    public CharacterController character;
    public LineRenderer aimLine;
    public float moveSpeed=2f;
    public float reach=1.0f;
    float yaw, pitch=12f;
    bool useLeft, tracked, leftGrip, rightGrip;
    
    bool lockMouse;
    string hint="Click Game to control. Aim at a blue module, hold LMB to grab.";
    float aimLength=3.2f;

    void OnEnable()
    {
        if (xrActions != null)
        {
            leftState = CreateState("Left"); rightState = CreateState("Right");
            xrActions.Enable();
        }
        else { leftState = new HandState(); rightState = new HandState(); }
    }
    HandState CreateState(string hand)
    {
        return new HandState {
            position=xrActions.FindAction(hand+"/Position"), rotation=xrActions.FindAction(hand+"/Rotation"),
            tracked=xrActions.FindAction(hand+"/Tracked"), aimPosition=xrActions.FindAction(hand+"/AimPosition"),
            aimRotation=xrActions.FindAction(hand+"/AimRotation"), grip=xrActions.FindAction(hand+"/Grip"),
            trigger=xrActions.FindAction(hand+"/Trigger")
        };
    }
    static bool Read<T>(InputAction action, out T value) where T:struct
    {
        if (action != null && action.enabled && action.controls.Count > 0)
        { value=action.ReadValue<T>(); return true; }
        value=default; return false;
    }
    static bool ValidRotation(Quaternion q) => q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w>.5f;
    void Start()
    {
        // Ensure the camera starts in a usable first-person desktop pose.
        head.transform.localPosition=new Vector3(0,1.65f,0);
        head.transform.localRotation=Quaternion.Euler(pitch,yaw,0);
        if(XRSettings.isDeviceActive) SetXRBackground(true);
    }
    void Update()
    {
        if (!head || !left || !right || !teleportation || !floor) return;
        var h=InputDevices.GetDeviceAtXRNode(XRNode.Head);
        tracked=XRSettings.isDeviceActive;
        if (tracked != lastTracked)
        {
            SetGrip(left,false,ref leftGrip); SetGrip(right,false,ref rightGrip);
            ResetHand(left,leftRay,leftState); ResetHand(right,rightRay,rightState);
            SetXRBackground(tracked);
            lastTracked=tracked;
        }
        if(tablet) tablet.PollToggle(tracked);
        if (leftRay) leftRay.enabled=tracked;
        if (rightRay) rightRay.enabled=tracked;
        if (leftBeam) leftBeam.enabled=tracked;
        if (rightBeam) rightBeam.enabled=tracked;
        if (aimLine) aimLine.enabled=!tracked && !(tablet && tablet.IsOpen);
        if (xrStatus) xrStatus.gameObject.SetActive(tracked && !(tablet && tablet.IsOpen));
        if (tracked) UpdateTracked(h); else UpdateDesktop();
    }
    void UpdateDesktop()
    {
        var k=Keyboard.current; var m=Mouse.current;
        if(k==null || m==null) return;
        if(tablet && tablet.IsOpen)
        {
            lockMouse=false;
            SetGrip(left,false,ref leftGrip); SetGrip(right,false,ref rightGrip);
            tablet.DesktopFrame(); return;
        }
        if(k.escapeKey.wasPressedThisFrame) { lockMouse=false; Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
        if(m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)
        { lockMouse=true; Cursor.lockState=CursorLockMode.Locked; Cursor.visible=false; }
        if(!Application.isFocused){lockMouse=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        if(k.f8Key.wasPressedThisFrame) { SceneManager.LoadScene(SceneManager.GetActiveScene().name); return; }
        if(k.digit1Key.wasPressedThisFrame && !right.hasSelection) useLeft=true;
        if(k.digit2Key.wasPressedThisFrame && !left.hasSelection) useLeft=false;
        if(lockMouse)
        {
            Vector2 delta=m.delta.ReadValue();
            yaw+=delta.x*.13f; pitch=Mathf.Clamp(pitch-delta.y*.13f,-80,80);
        }
        head.transform.localPosition=new Vector3(0,1.65f,0);
        head.transform.localRotation=Quaternion.Euler(pitch,yaw,0);
        var forward=Vector3.ProjectOnPlane(head.transform.forward,Vector3.up).normalized;
        var side=Vector3.Cross(Vector3.up,forward);
        float x=(k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0);
        float z=(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0);
        if(character && lockMouse) character.Move(Vector3.ClampMagnitude(forward*z+side*x,1)*moveSpeed*Time.deltaTime-Vector3.up*.2f*Time.deltaTime);
        XRDirectInteractor active=useLeft?left:right;
        XRDirectInteractor inactive=useLeft?right:left;
        bool grip=lockMouse && m.leftButton.isPressed;
        Ray ray=new Ray(head.transform.position,head.transform.forward);
        bool hit=Hit(ray,aimLength,active,out RaycastHit target);
        var pickup=hit?target.collider.GetComponentInParent<XRGrabInteractable>():null;
        if(tablet && pickup)tablet.InspectTarget(pickup);
        bool holding=active.hasSelection;
        if(!holding && pickup!=null) reach=Mathf.Clamp(Vector3.Distance(ray.origin,pickup.transform.position),.3f,aimLength);
        // Scroll wheel is the simulated controller's forward/back motion.
        if(holding || pickup==null) reach=Mathf.Clamp(reach+m.scroll.ReadValue().y*.0016f,.3f,aimLength);
        Vector3 pos=ray.GetPoint(reach);
        if(!holding && pickup!=null) pos=pickup.transform.position;
        // Keep the selected hand close to the physical work surface when aimed at it.
        if(holding && hit && target.normal.y>.7f && target.distance<aimLength)
        { pos=target.point+Vector3.up*.13f; reach=Mathf.Clamp(target.distance,.3f,aimLength); }
        active.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(forward,Vector3.up));
        inactive.transform.SetPositionAndRotation(head.transform.position+head.transform.forward*.42f+head.transform.right*(useLeft?.24f:-.24f)-Vector3.up*.37f,head.transform.rotation);
        SetGrip(left,useLeft&&grip,ref leftGrip); SetGrip(right,!useLeft&&grip,ref rightGrip);
        bool floorHit=hit && target.collider.gameObject==floor.gameObject;
        DrawRay(ray,hit?target.point:ray.GetPoint(aimLength),floorHit);
        if(lockMouse && (m.rightButton.wasPressedThisFrame || k.tKey.wasPressedThisFrame) && floorHit && !holding)
            Teleport(target.point);
        hint=holding?"Holding object: move mouse / wheel, release LMB to drop or throw.":pickup?"Object in reach: hold LMB to grip.":floorHit?"RMB or T: teleport to the floor.":"Aim at the blue module or practice tool.";
    }
    void UpdateTracked(XRDevice h)
    {
        if(lockMouse){lockMouse=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        if(h.isValid) ApplyPose(h,head.transform);
        TrackHand(XRNode.LeftHand,left,leftRay,leftBeam,leftState);
        TrackHand(XRNode.RightHand,right,rightRay,rightBeam,rightState);
        if(Time.unscaledTime >= nextDiagnostic)
        {
            nextDiagnostic=Time.unscaledTime+.2f;
            if(xrStatus) xrStatus.text=(tablet?"LAB 03 | A / Tab: tablet\n":"OPENXR | Grip / click: grab; release: drop\n")+"L: "+leftState.status+"\nR: "+rightState.status;
        }
    }
    void ResetHand(XRDirectInteractor direct, XRRayInteractor ray, HandState state)
    {
        if(state==null) return;
        SetGrip(direct,false,ref state.directPressed);
        if(ray) SetGrip(ray,false,ref state.rayPressed);
        state.selectedMode=0; state.previousInput=false; 
    }
    void TrackHand(XRNode node,XRDirectInteractor hand,XRRayInteractor far,LineRenderer beam,HandState state)
    {
        if(state==null) return;
        if(!far){state.status="REBUILD LAB02 SCENE";return;}
        var device=InputDevices.GetDeviceAtXRNode(node);
        bool actionTracking=Read(state.tracked,out float tr) && tr>.5f;
        bool nativeTracking=device.isValid && (!device.TryGetFeatureValue(CommonUsages.isTracked,out bool nt)||nt);
        Vector3 p=default; Quaternion q=default;
        bool actionPose=actionTracking && Read(state.position,out p) && Read(state.rotation,out q) && ValidRotation(q);
        bool nativePose=false;
        if(!actionPose && nativeTracking)
            nativePose=device.TryGetFeatureValue(CommonUsages.devicePosition,out p) && device.TryGetFeatureValue(CommonUsages.deviceRotation,out q) && ValidRotation(q);
        state.tracking=actionPose||nativePose;
        if(!state.tracking)
        {
            ResetHand(hand,far,state);
            if(beam) beam.enabled=false;
            if(tablet)tablet.TrackingLost(node);
            state.status="NO POSE (check Touch profile)";
            return;
        }
        hand.transform.SetLocalPositionAndRotation(p,q);
        // Meta Point & click can rotate the aim pose while the grip pose stays still.
        Vector3 ap=p; Quaternion aq=q;
        Vector3 pa=default; Quaternion qa=default;
        bool aim=Read(state.aimPosition,out pa) && Read(state.aimRotation,out qa) && ValidRotation(qa);
        if(aim){ap=pa;aq=qa;}
        else if(device.isValid && device.TryGetFeatureValue(new InputFeatureUsage<Vector3>("PointerPosition"),out pa)
            && device.TryGetFeatureValue(new InputFeatureUsage<Quaternion>("PointerRotation"),out qa) && ValidRotation(qa))
        { ap=pa;aq=qa;aim=true; }
        far.transform.SetLocalPositionAndRotation(ap,aq);
        bool grip=Read(state.grip,out float ga)&&ga>.55f;
        bool trigger=Read(state.trigger,out float ta)&&ta>.55f;
        if(device.isValid)
        {
            if(device.TryGetFeatureValue(CommonUsages.gripButton,out bool gb)) grip|=gb;
            if(device.TryGetFeatureValue(CommonUsages.grip,out float gv)) grip|=gv>.55f;
            if(device.TryGetFeatureValue(CommonUsages.triggerButton,out bool tb)) trigger|=tb;
            if(device.TryGetFeatureValue(CommonUsages.trigger,out float tv)) trigger|=tv>.55f;
        }
        Ray ray=new Ray(far.transform.position,far.transform.forward);
        bool hit=Hit(ray,8,far,out RaycastHit info);
        var pickup=hit?info.collider.GetComponentInParent<XRGrabInteractable>():null;
        bool floorHit=hit && info.collider.gameObject==floor.gameObject;
        bool input=grip||trigger;
        if(tablet && node==XRNode.RightHand && pickup && !tablet.IsOpen) tablet.InspectTarget(pickup);
        if(tablet && tablet.IsOpen)
        {
            SetGrip(hand,false,ref state.directPressed); SetGrip(far,false,ref state.rayPressed);
            state.selectedMode=0; state.previousInput=input;
            if(beam)beam.enabled=false;
            tablet.XRFrame(node,far.transform,hand.transform,input);
            state.status="UI mode"; return;
        }
        // The trigger also supports Meta's mouse click. A trigger on the floor is teleport only.
        if(input && !state.previousInput)
        {
            if(pickup!=null) state.selectedMode=2;
            else if(hand.hasHover) state.selectedMode=1;
            else if(trigger && floorHit && !left.hasSelection && !right.hasSelection && (!leftRay || !leftRay.hasSelection) && (!rightRay || !rightRay.hasSelection))
                Teleport(info.point);
        }
        if(!input) state.selectedMode=0;
        // Ray origin is independent of the attach point, which follows the target surface.
        // This makes moving a grabbed module into the socket possible without walking into it.
        if(!far.hasSelection && pickup!=null)
        {
            state.distance=Mathf.Clamp(Vector3.Distance(ray.origin,pickup.transform.position),.25f,8f);
            far.attachTransform.position=pickup.transform.position;
        }
        else if(far.hasSelection && hit && info.normal.y>.7f)
        {
            far.attachTransform.position=info.point+Vector3.up*.13f;
            state.distance=Mathf.Clamp(info.distance,.25f,8f);
        }
        else far.attachTransform.position=ray.GetPoint(state.distance);
        far.attachTransform.rotation=Quaternion.Euler(0,head.transform.eulerAngles.y,0);
        SetGrip(hand,input&&state.selectedMode==1,ref state.directPressed);
        SetGrip(far,input&&state.selectedMode==2,ref state.rayPressed);
        state.previousInput=input;
        if(beam)
        {
            beam.enabled=true;
            beam.SetPosition(0,ray.origin); beam.SetPosition(1,hit?info.point:ray.GetPoint(5));
            beam.startColor=beam.endColor=pickup||floorHit?Color.green:Color.cyan;
        }
        state.status=(actionPose?"IS":"XR")+(aim?" aim":" grip-pose")+" | "+(grip?"G:1":"G:0")+" "+(trigger?"T:1":"T:0")+(far.hasSelection||hand.hasSelection?" HOLD":pickup?" TARGET":"");
    }
    static void ApplyPose(XRDevice d,Transform t)
    {
        if(d.TryGetFeatureValue(CommonUsages.devicePosition,out Vector3 p))t.localPosition=p;
        if(d.TryGetFeatureValue(CommonUsages.deviceRotation,out Quaternion q)&&ValidRotation(q))t.localRotation=q;
    }
    static void SetGrip(XRBaseInputInteractor hand,bool value,ref bool previous)
    {
        if(!hand || value==previous) return;
        hand.selectInput.QueueManualState(value,value?1f:0f); previous=value;
    }
    static bool Hit(Ray ray,float distance,XRBaseInputInteractor hand,out RaycastHit hit)
    {
        // Ignore trigger zones and the object already held in this controller.
        var hits=Physics.RaycastAll(ray,distance,~0,QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
        foreach(var h in hits)
        {
            var part=h.collider.GetComponentInParent<XRGrabInteractable>();
            if(part && hand.hasSelection && object.ReferenceEquals(hand.firstInteractableSelected,part))continue;
            hit=h;return true;
        }
        hit=default;return false;
    }
    void Teleport(Vector3 point)
    {
        // Stay clear of walls and furniture; teleportation itself is performed by XRI.
        point.x=Mathf.Clamp(point.x,-3.55f,3.55f); point.z=Mathf.Clamp(point.z,-3.55f,3.55f);
        if(Mathf.Abs(point.x)<1.68f && point.z>1.0f && point.z<2.4f) return;
        if(point.x<-2.95f && point.z>-2.65f && point.z<2.7f)return;
        teleportation.QueueTeleportRequest(new TeleportRequest{destinationPosition=point,destinationRotation=Quaternion.identity,matchOrientation=MatchOrientation.None,requestTime=Time.time});
    }
    void DrawRay(Ray ray,Vector3 end,bool valid)
    {
        if(!aimLine)return; aimLine.SetPosition(0,ray.origin+ray.direction*.18f); aimLine.SetPosition(1,end);
        aimLine.startColor=aimLine.endColor=valid?Color.green:Color.cyan;
    }
    void OnDisable(){SetXRBackground(false);if(xrActions)xrActions.Disable();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    void OnGUI()
    {
        if(tracked || (tablet && tablet.IsOpen))return;
        float scale=Mathf.Clamp(Screen.width/1280f,.65f,1.7f); var old=GUI.matrix;
        GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(scale,scale,1));
        GUI.Box(new Rect(14,14,475,128),tablet?"TECHLAB VR | LAB 03 / TAB: TABLET":"TECHLAB VR | LAB 02 / DESKTOP XR");
        GUI.Label(new Rect(26,39,450,22),"WASD: move | Mouse: look | LMB: grip / release");
        GUI.Label(new Rect(26,61,450,22),"Wheel: reach | RMB / T: teleport | 1/2: left/right hand");
        GUI.Label(new Rect(26,83,450,22),"F8: reset | Esc: unlock mouse | Hand: "+(useLeft?"LEFT":"RIGHT"));
        GUI.Label(new Rect(26,105,450,22),hint);
        GUI.matrix=old;
        GUI.Label(new Rect(Screen.width*.5f-4,Screen.height*.5f-10,15,20),"+");
    }
}
