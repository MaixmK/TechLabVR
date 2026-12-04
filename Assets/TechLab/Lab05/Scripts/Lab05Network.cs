using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

// Added only to Lab05, retaining the Lab03 wizard and Lab04 hand input.
public sealed class Lab05Network : MonoBehaviour
{
    public Lab03Tablet tablet;
    public string baseUrl = "http://127.0.0.1:8765";
    const string PendingKey = "TechLab.Lab05.PendingReport.v1";
    static readonly Color Navy = new Color32(16,29,45,255);
    static readonly Color Panel = new Color32(29,46,65,255);
    static readonly Color Ink = new Color32(233,243,251,255);
    static readonly Color Muted = new Color32(167,190,209,255);
    static readonly Color Green = new Color32(65,210,156,255);
    static readonly Color Warn = new Color32(255,193,95,255);
    static readonly Color Red = new Color32(255,130,130,255);
    static readonly Color Blue = new Color32(33,104,155,255);
    enum State { Idle, Loading, Success, Error }
    State getState, postState;
    string getMessage = "Waiting for GET", postMessage = "Complete the wizard to send a report";
    Lab05Api.Sensors sensors;
    Lab03Tablet.Report pending;
    string lastSentId;
    bool getBusy, postBusy;
    Font font;
    Text getLabel, postLabel, values, sampleLabel, receiptLabel, getButtonLabel, tabletPostLabel;
    Button retryButton, refreshButton;
    Transform wizardBody;
    GameObject finalControls;

    void Start()
    {
        if (!tablet || !tablet.canvas || !tablet.input || !tablet.input.head)
        { Debug.LogError("Lab05: missing Lab03 tablet references"); enabled=false; return; }
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tablet.ReportCompleted += OnReport;
        try
        {
            if (PlayerPrefs.HasKey(PendingKey)) pending=JsonUtility.FromJson<Lab03Tablet.Report>(PlayerPrefs.GetString(PendingKey));
        }
        catch (Exception) { pending=null; }
        if (pending!=null && !string.IsNullOrEmpty(pending.id)) postMessage="Pending report: "+pending.id+" (retry available)";
        else pending=null;
        BuildDashboard();
        AddTabletControls();
        RefreshSensors();
    }
    void OnDestroy() { if(tablet) tablet.ReportCompleted -= OnReport; }
    void Update()
    {
        var k=Keyboard.current;
        if(k!=null)
        {
            if(k.f6Key.wasPressedThisFrame) RefreshSensors();
            if(k.f7Key.wasPressedThisFrame) RetryPost();
        }
    }
    void LateUpdate()
    {
        // Lab03 redraws only its wizard body. Append network controls when its final page exists.
        if(wizardBody)
        {
            var storage=wizardBody.Find("Storage");
            if(storage && storage.gameObject.activeSelf && (!finalControls || !finalControls.activeSelf))
            {
                storage.gameObject.SetActive(false);
                var summary=wizardBody.Find("Summary") as RectTransform;
                if(summary) summary.sizeDelta=new Vector2(720,132);
                var area=Rect("Lab05 report upload",wizardBody,0,205,720,122);
                finalControls=area.gameObject;
                tabletPostLabel=Label("POST result",area,0,0,720,76,"",20,Muted);
                retryButton=ButtonAt("Retry report",area,0,80,250,40,"RETRY POST",RetryPost,Blue);
            }
        }
        UpdateDisplay();
    }
    public void RefreshSensors()
    {
        if(getBusy)return;
        getBusy=true;getState=State.Loading;getMessage="GET /api/sensors ...";
        UpdateDisplay();
        StartCoroutine(Lab05Api.GetSensors(baseUrl, response=>
        {
            getBusy=false;
            if(response.Ok)
            {
                sensors=response.data;getState=State.Success;getMessage="GET HTTP "+response.code+" / SUCCESS";
                Debug.Log("Lab05 GET HTTP "+response.code+": "+JsonUtility.ToJson(sensors));
            }
            else
            {
                getState=State.Error;getMessage="GET ERROR"+(response.code>0?" HTTP "+response.code:"")+": "+Short(response.error,82);
                Debug.LogWarning("Lab05 "+getMessage);
            }
            UpdateDisplay();
        }));
    }
    void OnReport(Lab03Tablet.Report report)
    {
        // Event is emitted only after the wizard validates the actual socket selection.
        pending=report;
        PlayerPrefs.SetString(PendingKey,JsonUtility.ToJson(report));PlayerPrefs.Save();
        if(!postBusy) RetryPost();
        else postMessage="New report queued: "+report.id;
    }
    public void RetryPost()
    {
        if(postBusy)return;
        if(pending==null)
        {
            if(postState!=State.Success)postMessage="No pending Lab05 report. Finish the wizard first.";
            UpdateDisplay();return;
        }
        var report=pending;
        postBusy=true;postState=State.Loading;postMessage="POST /api/reports ... "+report.id;
        UpdateDisplay();
        StartCoroutine(Lab05Api.PostReport(baseUrl,report,response=>
        {
            postBusy=false;
            bool newer=pending!=null&&pending.id!=report.id;
            if(response.Ok)
            {
                lastSentId=response.data.reportId;
                postState=State.Success;postMessage="POST HTTP "+response.code+" / ACCEPTED\nReport ID: "+lastSentId;
                if(!newer){pending=null;PlayerPrefs.DeleteKey(PendingKey);PlayerPrefs.Save();}
                Debug.Log("Lab05 POST HTTP "+response.code+": "+JsonUtility.ToJson(response.data));
            }
            else
            {
                postState=State.Error;postMessage="POST ERROR"+(response.code>0?" HTTP "+response.code:"")+": "+Short(response.error,82)+"\nReport retained locally; retry available.";
                Debug.LogWarning("Lab05 "+postMessage);
            }
            UpdateDisplay();
            if(newer) RetryPost();
        }));
    }
    static string Short(string s,int n) => string.IsNullOrEmpty(s)?"Connection failed":s.Length>n?s.Substring(0,n-3)+"...":s;
    static Color Tint(State s) => s==State.Success?Green:s==State.Error?Red:s==State.Loading?Warn:Muted;
    void UpdateDisplay()
    {
        if(getLabel){getLabel.text=getMessage;getLabel.color=Tint(getState);}
        if(postLabel){postLabel.text=postMessage;postLabel.color=Tint(postState);}
        if(values)
        {
            values.text=sensors==null?"Temperature  --\nVoltage           --\nVibration         --":
                $"Temperature  {sensors.temperatureC:0.0} C\nVoltage           {sensors.voltageV:0.0} V\nVibration         {sensors.vibrationMmS:0.0} mm/s";
            values.color=getState==State.Success?Ink:Muted;
        }
        if(sampleLabel)sampleLabel.text=sensors==null?"Awaiting server data":sensors.deviceId+"  |  Sample #"+sensors.sample+"  |  "+sensors.condition+(getState==State.Success?"":"  |  CACHED");
        if(receiptLabel)receiptLabel.text=lastSentId==null?"No server receipt yet":"Last server receipt: "+lastSentId;
        if(getButtonLabel){getButtonLabel.text=getState==State.Loading?"GET...":getState==State.Success?"GET OK":getState==State.Error?"GET ERR":"GET";getButtonLabel.color=Tint(getState);}
        if(tabletPostLabel){tabletPostLabel.text=postMessage;tabletPostLabel.color=Tint(postState);}
        if(retryButton)retryButton.interactable=!postBusy&&pending!=null;
        if(refreshButton)refreshButton.interactable=!getBusy;
    }
    void BuildDashboard()
    {
        var go=new GameObject("Lab05 - Network dashboard (World Space)",typeof(RectTransform),typeof(Canvas));
        var r=(RectTransform)go.transform;r.SetParent(transform,false);r.sizeDelta=new Vector2(760,520);r.localScale=Vector3.one*.00165f;
        // Left of bench: the proven Hand Service panel occupies the right side.
        r.SetPositionAndRotation(new Vector3(-2.30f,1.55f,1.48f),Quaternion.Euler(0,-35,0));
        var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=tablet.input.head;
        var scaler=go.AddComponent<CanvasScaler>();scaler.dynamicPixelsPerUnit=2;
        Box("Background",r,0,0,760,520,Navy);Box("Accent",r,0,0,760,6,Green);
        Label("Title",r,28,18,704,50,"TECHLAB / NETWORK MONITOR",32,Ink);
        Label("Endpoint",r,28,68,704,32,"REST API  |  127.0.0.1:8765",22,Muted);
        Box("Sensors card",r,24,110,712,218,Panel);
        getLabel=Label("GET status",r,42,122,676,55,"",23,Muted);
        values=Label("Sensor values",r,42,180,676,106,"",26,Ink);
        sampleLabel=Label("Sample",r,42,288,676,32,"",19,Muted);
        Box("Report card",r,24,341,712,117,Panel);
        postLabel=Label("POST status",r,42,350,676,70,"",21,Muted);
        receiptLabel=Label("Receipt",r,42,420,676,30,"",18,Muted);
        Label("Controls",r,28,469,704,35,"Tablet GET / RETRY POST  |  PC: F6 / F7",20,Muted);
    }
    void AddTabletControls()
    {
        Transform root=tablet.canvas.transform;
        wizardBody=root.Find("Wizard body");
        var title=root.Find("Title") as RectTransform;
        if(title){title.sizeDelta=new Vector2(405,44);var t=title.GetComponent<Text>();if(t)t.fontSize=23;}
        refreshButton=ButtonAt("Lab05 refresh sensors",root,435,14,122,38,"GET",RefreshSensors,Blue);
        getButtonLabel=refreshButton.GetComponentInChildren<Text>();
    }
    RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
    {
        var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
    }
    Image Box(string name,Transform parent,float x,float y,float w,float h,Color color,bool ray=false)
    {var i=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Image>();i.color=color;i.raycastTarget=ray;return i;}
    Text Label(string name,Transform parent,float x,float y,float w,float h,string text,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
    {
        var t=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();t.font=font;t.fontSize=size;t.text=text;t.color=color;t.alignment=align;t.raycastTarget=false;
        t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
    }
    Button ButtonAt(string name,Transform parent,float x,float y,float w,float h,string text,Action click,Color color)
    {
        var image=Box(name,parent,x,y,w,h,color,true);var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
        Label("Label",image.transform,2,0,w-4,h,text,18,Ink,TextAnchor.MiddleCenter);button.onClick.AddListener(()=>click());return button;
    }
}
