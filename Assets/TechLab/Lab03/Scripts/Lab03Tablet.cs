using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.UI;
using XRUsages = UnityEngine.XR.CommonUsages;

// Lab03 only. The original workshop/locomotion bridge provides tracked head and aim poses.
// This component owns the world-space form, UI-only XRI ray/poke and persistent wizard state.
public sealed class Lab03Tablet : MonoBehaviour
{
    public TechLabXRInput input;
    public ServiceTask task;
    public XRInteractionManager manager;
    public Canvas canvas;
    public XRRayInteractor uiRay;
    public XRPokeInteractor poke;
    public LineRenderer beam;
    public Transform tipVisual;
    public Canvas card;
    public bool IsOpen => canvas && canvas.gameObject.activeSelf;
    public bool PokeMode { get; private set; }
    public bool IsLab03 => true;
    const string DraftKey = "TechLab.Lab03.Draft.v1";
    const string ReportKey = "TechLab.Lab03.Report.v1";
    static readonly Color Navy = new Color32(16, 29, 45, 255);
    static readonly Color Panel = new Color32(29, 46, 65, 255);
    static readonly Color Blue = new Color32(33, 104, 155, 255);
    static readonly Color Green = new Color32(48, 168, 125, 255);
    static readonly Color Ink = new Color32(233, 243, 251, 255);
    static readonly Color Muted = new Color32(167, 190, 209, 255);
    static readonly Color Warn = new Color32(255, 193, 95, 255);
    [Serializable] public class Draft { public string operatorId=""; public bool inspection; public bool powerOff; public float load=40; }
    [Serializable] public class Report { public string id, operatorId, finishedUtc; public bool inspection, powerOff, installed, passed; public float load, seconds; public int errors; }
    public Report LastReport { get; private set; }
    public event Action<Report> ReportCompleted;
    Draft draft = new Draft();
    int step, errors;
    float started;
    bool previousMenu, uiPressed, previousPokeKey, tracking, pointerReady, suppressUntilRelease;
    int pointerFrame=-1;
    Font font;
    RectTransform root, body;
    Text stepText, status, modeText, cardText, hint;
    InputField operatorField;
    Toggle inspectToggle, powerToggle;
    Slider loadSlider;
    XRGrabInteractable hovered;
    readonly List<XRGrabInteractable> parts = new List<XRGrabInteractable>();
    InputAction menuAction;

    void Awake()
    {
        font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        LoadDraft();
        try { if(PlayerPrefs.HasKey(ReportKey)) LastReport=JsonUtility.FromJson<Report>(PlayerPrefs.GetString(ReportKey)); } catch(Exception) { LastReport=null; }
        if (!input || !canvas || !uiRay || !poke || !card) { Debug.LogError("Lab03 tablet references missing. Rebuild Lab03."); enabled=false; return; }
        menuAction=new InputAction("Tablet menu",InputActionType.Button);
        menuAction.AddBinding("<XRController>{RightHand}/primaryButton");
        menuAction.AddBinding("<XRController>{LeftHand}/menuButton");
        menuAction.Enable();
        foreach(var part in FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None))
        {
            parts.Add(part);
            part.hoverEntered.AddListener(OnObjectHover);
            part.selectEntered.AddListener(OnObjectSelect);
        }
        BuildTablet(); BuildCard();
        canvas.gameObject.SetActive(false); card.gameObject.SetActive(false);
        uiRay.gameObject.SetActive(false); poke.gameObject.SetActive(false);
        started=Time.unscaledTime;
    }
    void OnDestroy()
    {
        if(menuAction!=null){menuAction.Disable();menuAction.Dispose();}
        foreach(var p in parts) if(p){p.hoverEntered.RemoveListener(OnObjectHover);p.selectEntered.RemoveListener(OnObjectSelect);}
    }
    void LoadDraft()
    {
        try { if(PlayerPrefs.HasKey(DraftKey)) draft=JsonUtility.FromJson<Draft>(PlayerPrefs.GetString(DraftKey)) ?? new Draft(); }
        catch(Exception){draft=new Draft();}
        draft.load=Mathf.Clamp(draft.load,0,100);
    }
    public void PollToggle(bool xr)
    {
        tracking=xr;
        var k=Keyboard.current;
        bool editing=operatorField && operatorField.isFocused;
        bool menu=false;
        if(xr)
        {
            var r=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            var l=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            menu=(menuAction!=null && menuAction.IsPressed()) ||
                (r.TryGetFeatureValue(XRUsages.primaryButton,out bool a)&&a) ||
                (l.TryGetFeatureValue(XRUsages.menuButton,out bool b)&&b);
        }
        if((menu && !previousMenu) || (!editing && k!=null && k.tabKey.wasPressedThisFrame)) ToggleTablet();
        previousMenu=menu;
        if(IsOpen && !editing && k!=null && k.pKey.wasPressedThisFrame) SwitchMode();
        if(IsOpen && !editing && k!=null && k.escapeKey.wasPressedThisFrame && !xr) CloseTablet();
        if(IsOpen && xr && pointerFrame<Time.frameCount-1) { SetUIPress(false); if(beam)beam.enabled=false; if(poke)poke.gameObject.SetActive(false); }
    }
    public void ToggleTablet() { if(IsOpen) CloseTablet(); else OpenTablet(); }
    public void OpenTablet()
    {
        if(!canvas)return;
        if(input.left.hasSelection || input.right.hasSelection || (input.leftRay && input.leftRay.hasSelection) || (input.rightRay && input.rightRay.hasSelection)) return;
        Transform h=input.head.transform;
        // Fixed world pose (not parented to the head), sized to be legible and reachable.
        Vector3 f=Vector3.ProjectOnPlane(h.forward,Vector3.up).normalized;
        if(f.sqrMagnitude<.01f)f=Vector3.forward;
        canvas.transform.SetPositionAndRotation(h.position+f*.68f-Vector3.up*.12f,Quaternion.LookRotation(f,Vector3.up));
        canvas.gameObject.SetActive(true); card.gameObject.SetActive(false);
        if(step==2) DrawStep();
        PokeMode=false; suppressUntilRelease=true; UpdateMode();
        Cursor.lockState=CursorLockMode.None; Cursor.visible=!tracking;
    }
    public void CloseTablet()
    {
        SetUIPress(false); if(canvas)canvas.gameObject.SetActive(false);
        if(uiRay)uiRay.gameObject.SetActive(false); if(poke)poke.gameObject.SetActive(false);
        if(operatorField)operatorField.DeactivateInputField();
        if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
    }
    public void SwitchMode()
    {
        SetUIPress(false); PokeMode=!PokeMode; suppressUntilRelease=true; UpdateMode();
    }
    void UpdateMode()
    {
        if(!IsOpen)return;
        uiRay.gameObject.SetActive(!PokeMode); poke.gameObject.SetActive(PokeMode);
        if(modeText)modeText.text=PokeMode?"POKE / P: Ray":"RAY / P: Poke";
        if(hint)hint.text=PokeMode?"Touch: move controller to panel; simulator click extends tip. P = ray.":"Aim and press Trigger / Grip. Tab or A opens/closes.";
    }
    void SetUIPress(bool value)
    {
        if(!uiRay || value==uiPressed)return;
        uiRay.uiPressInput.QueueManualState(value,value?1f:0f); uiPressed=value;
    }
    public void DesktopFrame()
    {
        if(!IsOpen)return;
        var m=Mouse.current; if(m==null)return;
        Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
        Ray ray=input.head.ScreenPointToRay(m.position.ReadValue());
        ProcessPointer(ray, input.head.transform.position, m.leftButton.isPressed, true);
    }
    public void XRFrame(XRNode node, Transform aim, Transform hand, bool pressed)
    {
        if(!IsOpen || node!=XRNode.RightHand)return;
        ProcessPointer(new Ray(aim.position,aim.forward), hand.position, pressed, false);
    }
    public void TrackingLost(XRNode node)
    {
        if(node!=XRNode.RightHand)return;
        SetUIPress(false); if(beam)beam.enabled=false; if(poke)poke.gameObject.SetActive(false);
    }
    void ProcessPointer(Ray ray,Vector3 handPosition,bool pressed,bool desktop)
    {
        pointerFrame=Time.frameCount;
        if(suppressUntilRelease){if(!pressed)suppressUntilRelease=false; pressed=false;}
        var plane=new Plane(canvas.transform.forward,canvas.transform.position);
        bool intersects=plane.Raycast(ray,out float distance) && distance<8f;
        Vector3 target=intersects?ray.GetPoint(distance):ray.GetPoint(2f);
        Vector3 local=canvas.transform.InverseTransformPoint(target);
        bool inside=intersects && Mathf.Abs(local.x)<=400 && Mathf.Abs(local.y)<=280;
        if(!PokeMode)
        {
            uiRay.gameObject.SetActive(true); poke.gameObject.SetActive(false);
            uiRay.transform.SetPositionAndRotation(ray.origin,Quaternion.LookRotation(ray.direction,input.head.transform.up));
            SetUIPress(pressed);
            if(beam){beam.enabled=true;beam.SetPosition(0,ray.origin+ray.direction*.06f);beam.SetPosition(1,target);beam.startColor=beam.endColor=inside?Color.green:Color.cyan;}
        }
        else
        {
            SetUIPress(false); uiRay.gameObject.SetActive(false); poke.gameObject.SetActive(true);
            // Physical controller tip in VR; point-and-click simulator can extend the tip to a reachable panel.
            // No button event is synthesized: XRPokeInteractor receives the moving 3D tip.
            Vector3 tip=handPosition+ray.direction*.10f;
            if(inside && (desktop || (Vector3.Distance(handPosition,target)<1.05f && Mathf.Abs(plane.GetDistanceToPoint(tip))>.12f)))
                tip=target+canvas.transform.forward*(pressed?.025f:-.075f);
            poke.transform.SetPositionAndRotation(tip,canvas.transform.rotation);
        }
    }
    void OnObjectHover(HoverEnterEventArgs args) { if(!IsOpen) ShowCard(args.interactableObject.transform.GetComponentInParent<XRGrabInteractable>()); }
    void OnObjectSelect(SelectEnterEventArgs args) { if(!IsOpen && !(args.interactorObject is XRSocketInteractor)) ShowCard(args.interactableObject.transform.GetComponentInParent<XRGrabInteractable>()); }
    void ShowCard(XRGrabInteractable part)
    {
        if(!part || !card || IsOpen)return;
        hovered=part; card.gameObject.SetActive(true);
        bool module=task && part==task.servicePart;
        cardText.text=module?"TL-M01 / SERVICE MODULE\nMass: 0.35 kg | Mount: Socket 02\nInstall in the green docking slot.":"TL-T02 / PRACTICE TOOL\nMass: 0.35 kg | Training instrument\nGrab, move and release to test physics.";
        cardUntil=Time.unscaledTime+2.2f;
    }
    float cardUntil;
    public void InspectTarget(XRGrabInteractable part) { if(part)ShowCard(part); }
    void LateUpdate()
    {
        if(!card || !card.gameObject.activeSelf)return;
        if(!hovered || IsOpen || Time.unscaledTime>cardUntil){card.gameObject.SetActive(false);return;}
        Vector3 p=hovered.transform.position+Vector3.up*.38f;
        Vector3 f=p-input.head.transform.position;
        if(f.sqrMagnitude>.001f)card.transform.SetPositionAndRotation(p,Quaternion.LookRotation(f.normalized,input.head.transform.up));
    }
    // UI geometry uses local canvas pixels; the builder provides the physical scale.
    RectTransform Rect(string name, Transform parent,float x,float y,float w,float h)
    {
        var go=new GameObject(name,typeof(RectTransform)); var r=(RectTransform)go.transform;
        r.SetParent(parent,false); r.anchorMin=r.anchorMax=new Vector2(0,1); r.pivot=new Vector2(0,1); r.anchoredPosition=new Vector2(x,-y); r.sizeDelta=new Vector2(w,h); return r;
    }
    Image ImageBox(string name,Transform parent,float x,float y,float w,float h,Color c,bool ray=false)
    {var r=Rect(name,parent,x,y,w,h);var i=r.gameObject.AddComponent<Image>();i.color=c;i.raycastTarget=ray;return i;}
    Text Label(string name,Transform parent,float x,float y,float w,float h,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
    {var r=Rect(name,parent,x,y,w,h);var t=r.gameObject.AddComponent<Text>();t.font=font;t.fontSize=size;t.color=color;t.text=value;t.alignment=align;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;}
    Button Button(string name,Transform parent,float x,float y,float w,float h,string text,Action callback,Color color)
    {
        var img=ImageBox(name,parent,x,y,w,h,color,true); var b=img.gameObject.AddComponent<Button>(); b.targetGraphic=img;
        var c=b.colors;c.highlightedColor=new Color(1.15f,1.15f,1.15f,1);c.pressedColor=new Color(.7f,.85f,.9f,1);b.colors=c;
        Label("Label",img.transform,8,0,w-16,h,text,19,Ink,TextAnchor.MiddleCenter); b.onClick.AddListener(()=>callback());return b;
    }
    Toggle Toggle(string name,Transform parent,float x,float y,string text,bool value,Action<bool> changed)
    {
        var box=ImageBox(name,parent,x,y,704,45,Panel,true);var toggle=box.gameObject.AddComponent<Toggle>();toggle.targetGraphic=box;
        ImageBox("Check background",box.transform,12,8,28,28,Navy);
        var mark=ImageBox("Checkmark",box.transform,17,13,18,18,Green);
        toggle.graphic=mark;toggle.isOn=value;toggle.onValueChanged.AddListener(v=>changed(v));
        Label("Label",box.transform,54,0,640,45,text,21,Ink);return toggle;
    }
    InputField Field(Transform parent,float x,float y,string value)
    {
        var bg=ImageBox("Operator ID input",parent,x,y,704,52,Panel,true);var f=bg.gameObject.AddComponent<InputField>();f.targetGraphic=bg;f.characterLimit=32;
        var t=Label("Text",bg.transform,12,0,680,52,value,24,Ink); var placeholder=Label("Placeholder",bg.transform,12,0,680,52,"Enter operator ID",24,Muted);
        f.textComponent=t;f.placeholder=placeholder;f.text=value;f.onValueChanged.AddListener(v=>draft.operatorId=v);return f;
    }
    Slider Slider(Transform parent,float x,float y)
    {
        var bg=ImageBox("Load slider",parent,x,y,704,48,Panel,true); var s=bg.gameObject.AddComponent<Slider>();s.minValue=0;s.maxValue=100;s.wholeNumbers=true;
        var track=ImageBox("Track",bg.transform,20,19,664,10,Navy); var fillArea=Rect("Fill Area",track.transform,0,0,664,10);var fill=ImageBox("Fill",fillArea,0,0,664,10,Green);
        fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;fill.rectTransform.pivot=new Vector2(.5f,.5f);fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
        var handleArea=Rect("Handle Slide Area",bg.transform,20,0,664,48);var handle=ImageBox("Handle",handleArea,0,5,24,38,Ink,true);handle.rectTransform.pivot=new Vector2(.5f,.5f);handle.rectTransform.anchorMin=handle.rectTransform.anchorMax=new Vector2(0,.5f);handle.rectTransform.anchoredPosition=Vector2.zero;
        s.fillRect=fill.rectTransform;s.handleRect=handle.rectTransform;s.targetGraphic=handle;s.value=draft.load;return s;
    }
    void BuildTablet()
    {
        root=(RectTransform)canvas.transform;
        ImageBox("Tablet shell",root,0,0,800,560,Navy,true);
        ImageBox("Top accent",root,0,0,800,5,Green);
        Label("Title",root,24,12,550,44,"TECHLAB / SERVICE TABLET",27,Ink);
        var mode=Button("Input mode",root,567,14,150,38,"",SwitchMode,Panel);modeText=mode.GetComponentInChildren<Text>();
        Button("Close",root,727,14,49,38,"X",CloseTablet,Panel);
        stepText=Label("Step",root,24,66,750,37,"",23,Muted);
        body=Rect("Wizard body",root,24,110,752,327);
        status=Label("Validation feedback",root,24,440,752,37,"",19,Warn);
        Button("Back",root,24,484,142,44,"BACK",Back,Panel);
        Button("Reset",root,178,484,142,44,"RESET",ResetDraft,Panel);
        Button("Save",root,332,484,174,44,"SAVE DRAFT",SaveDraft,Blue);
        Button("Next",root,518,484,258,44,"NEXT / FINISH",Next,Green);
        hint=Label("Controls",root,24,532,752,25,"",15,Muted);
        DrawStep();
    }
    void BuildCard()
    {
        ImageBox("Card background",card.transform,0,0,520,145,Navy);ImageBox("Accent",card.transform,0,0,5,145,Green);
        cardText=Label("Equipment information",card.transform,18,10,484,125,"",23,Ink);
    }
    void DrawStep()
    {
        for(int i=body.childCount-1;i>=0;i--){var child=body.GetChild(i).gameObject;child.SetActive(false);Destroy(child);}
        operatorField=null;inspectToggle=null;powerToggle=null;loadSlider=null;
        string[] names={"01 / 03   OPERATOR & SAFETY","02 / 03   TEST PARAMETERS","03 / 03   INSTALLATION CHECK","COMPLETE   /   SERVICE REPORT"};
        stepText.text=names[step]; status.text=""; status.color=Warn;
        if(step==0)
        {
            Label("Prompt",body,0,0,720,40,"Enter operator ID and complete safety checks.",23,Ink);
            operatorField=Field(body,0,53,draft.operatorId);
            inspectToggle=Toggle("Inspection toggle",body,0,121,"Visual inspection completed",draft.inspection,v=>draft.inspection=v);
            powerToggle=Toggle("Power toggle",body,0,178,"Equipment power isolated",draft.powerOff,v=>draft.powerOff=v);
            Label("Instruction",body,0,230,720,35,"Required: ID and both confirmations. Virtual keypad:",19,Muted);
            Button("ID prefix",body,0,272,95,42,"TECH-",()=>operatorField.text="TECH-",Blue);
            for(int i=0;i<10;i++)
            {
                string digit=i.ToString();
                Button("ID key "+digit,body,103+i*51,272,46,42,digit,()=>{if(operatorField.text.Length<32)operatorField.text+=digit;},Panel);
            }
            Button("Clear ID",body,622,272,82,42,"CLEAR",()=>operatorField.text="",Panel);
        }
        else if(step==1)
        {
            Label("Prompt",body,0,0,720,54,"Set the diagnostic test load between 20% and 80%.",23,Ink);
            var number=Label("Load value",body,0,69,704,65,draft.load.ToString("0")+"%",45,Ink,TextAnchor.MiddleCenter);
            loadSlider=Slider(body,0,145);loadSlider.onValueChanged.AddListener(v=>{draft.load=v;number.text=v.ToString("0")+"%";});
            Button("Minus",body,0,206,140,44,"- 10%",()=>loadSlider.value-=10,Panel);
            Button("Plus",body,564,206,140,44,"+ 10%",()=>loadSlider.value+=10,Panel);
            Label("Hint",body,0,262,720,56,"Allowed range is checked before the next step.",20,Muted);
        }
        else if(step==2)
        {
            Label("Prompt",body,0,0,720,63,"Install the blue module in Socket 02, then reopen the tablet to finish.",23,Ink);
            Label("Dock status",body,0,80,704,67,IsInstalled()?"MODULE INSTALLED":"MODULE NOT INSTALLED",27,IsInstalled()?Green:Warn);
            Button("Inspect equipment",body,0,166,350,48,"CLOSE / INSTALL MODULE",CloseTablet,Blue);
            Label("Hint",body,0,226,720,85,"The wizard checks the actual XR Socket selection, not a button or a simulated flag.",20,Muted);
        }
        else
        {
            var r=LastReport;
            Label("Result",body,0,0,720,58,"PASS / SERVICE COMPLETED",33,Green);
            Label("Summary",body,0,65,720,190,r==null?"No report":$"Operator: {r.operatorId}\nLoad: {r.load:0}% | Module installed: YES\nDuration: {r.seconds:0.0} s | Validation errors: {r.errors}\nReport ID: {r.id}",22,Ink);
            Label("Storage",body,0,256,720,65,"Report saved locally as JSON. Ready for Lab05 telemetry.",20,Muted);
        }
    }
    bool IsInstalled()
    {
        if(!task || !task.socket || !task.servicePart)return false;
        foreach(var item in task.socket.interactablesSelected) if(ReferenceEquals(item,task.servicePart))return true;
        return false;
    }
    void Fail(string text){errors++;status.color=Warn;status.text=text;Debug.LogWarning("Lab03 validation: "+text);}
    void Next()
    {
        if(step==0 && (string.IsNullOrWhiteSpace(draft.operatorId)||!draft.inspection||!draft.powerOff)){Fail("Enter operator ID and confirm both safety checks.");return;}
        if(step==1 && (draft.load<20||draft.load>80)){Fail("Load must be within 20-80%.");return;}
        if(step==2)
        {
            if(!IsInstalled()){Fail("Module must be installed in Socket 02.");return;}
            LastReport=new Report {id=Guid.NewGuid().ToString("N").Substring(0,12),operatorId=draft.operatorId.Trim(),finishedUtc=DateTime.UtcNow.ToString("o"),inspection=draft.inspection,powerOff=draft.powerOff,load=draft.load,installed=true,passed=true,seconds=Time.unscaledTime-started,errors=errors};
            PlayerPrefs.SetString(ReportKey,JsonUtility.ToJson(LastReport)); PlayerPrefs.Save();
            Debug.Log("TechLab Lab03 report: "+JsonUtility.ToJson(LastReport));ReportCompleted?.Invoke(LastReport);
        }
        if(step<3){step++;DrawStep();}
    }
    void Back(){if(step>0){step--;DrawStep();}}
    void SaveDraft(){PlayerPrefs.SetString(DraftKey,JsonUtility.ToJson(draft));PlayerPrefs.Save();status.color=Green;status.text="Draft saved locally.";}
    void ResetDraft(){draft=new Draft();step=0;errors=0;started=Time.unscaledTime;PlayerPrefs.DeleteKey(DraftKey);PlayerPrefs.Save();DrawStep();status.color=Green;status.text="Form reset. Previous completed report retained.";}
}
