$ErrorActionPreference='Stop'
$hud = Get-Content "$PSScriptRoot/Hud.cs" -Raw
$layout = $hud.Substring($hud.IndexOf('const float PetOffset'), $hud.IndexOf('static void Row(') - $hud.IndexOf('const float PetOffset'))
$identify = $hud.Substring($hud.IndexOf('static void IdentifyPersonalPet'),$hud.IndexOf('static Vector2 HealthPosition')-$hud.IndexOf('static void IdentifyPersonalPet'))
$update = $hud.Substring($hud.IndexOf('static bool ShowRescuePrompt'), $hud.LastIndexOf('}') - $hud.IndexOf('static bool ShowRescuePrompt'))
Add-Type -TypeDefinition (@"
using System;
using System.Linq;
using System.Collections.Generic;
public static class HudChecks
{
    class Body {
        public Body Object=>this;
        public Authority InputAuthority=new(0);
        public InteractManager interactMan=new();
        public uint id;
        public bool paused,downed,dead=false;
        public string playerName,petName;
        public TextMeshProUGUI petNameText=new();
        public Body transform=>this;
        public float position;
    }
    record Authority(int id) { public bool IsRealPlayer=>id>0; }
    static class runner { public static Authority LocalPlayer=new(2); }
    static uint personalPet, namedPet=3;
    static uint OwnPet()=>namedPet;
    $layout
    $identify
    static class Vector3 { public static float Distance(float a,float b)=>Math.Abs(a-b); }
    static class Cursor { public static bool visible=false; }
    class Ref { public static implicit operator bool(Ref r)=>r!=null; }
    class GameObject:Ref {
        public bool activeInHierarchy;
        public GameObject transform=>this;
        public GameObject parent=>this;
        public void SetActive(bool active)=>activeInHierarchy=active;
        public T GetComponent<T>() where T:new()=>new();
    }
    class Image:Ref { public GameObject gameObject=new(); public float fillAmount; }
    class TextMeshProUGUI:Ref { public GameObject gameObject=new(); public string text,font; }
    class InteractManager:Ref {
        public GameObject promptObj=new(),holdText=new(),curInteractable=null;
        public bool checkForInteractables=true;
        public Image completingTaskFillAmount=new();
        public TextMeshProUGUI promptText=new();
        public string ConvertStringToKeyCode(string key)=>key;
    }
    static class Input { public static bool held=true; public static bool GetKey(string k)=>k=="F" && held; }
    static class PlayerPrefs { public static string GetString(string key)=>key=="Keybind7"?"F":""; }
    static class Obj { public static GameObject Instantiate(GameObject a,GameObject b,bool c)=>new(); }
    class JSONAccess:Ref { public static JSONAccess Instance=new(); public string[] languageFonts={"test"}; }
    static class SaveManager { public static int CurrentLanguageInt=0; }
    static GameObject CopyControl(GameObject g)=>new();
    static void Warn(Exception ex)=>throw ex;
    static List<string> traces=new();
    static void Trace(string message)=>traces.Add(message);
    static void ResetRescuePrompt()=>promptOwner=null;
    static InteractManager promptOwner;
    static GameObject prompt,hold;
    static TextMeshProUGUI captionText;
    static Image progressImage;
    static float holdStarted;
    const float RescueSeconds=3;
    static class Mathf { public static float Clamp01(float v)=>Math.Clamp(v,0,1); public static int CeilToInt(float n)=>(int)Math.Ceiling(n); }
    static class Time { public static float unscaledTime; public static float time=>unscaledTime; }
    static Body local;
    static bool Live(Body b)=>b!=null;
    static uint IdOf(Body b)=>b?.id??0;
    static bool CanHelp(Body a,Body b)=>true;
    static readonly Dictionary<uint,Body> players=new(),animals=new();
    static readonly Dictionary<uint,(float Hp,float Max,bool PetDown)> display=new();
    static float nextHud,nextMessage;
    static uint aidTarget;
    static string L(string s)=>s;
    static List<string> output=new();
    static List<int> slots=new();
    static bool restored;
    static void RestoreHealth()=>restored=true;
    static void Row(int i,string caption,float ratio,bool pet,int slot){output.Add(caption);slots.Add(slot);}
    static bool hud=false;
    class Stub {
        public Stub Panel=>this;
        public Stub transform=>this;
        public Stub parent=>this;
        public Stub gameObject=>this;
        public void SetActive(bool b){}
    }
    static List<Stub> rows=new();
    static void Tick(){Time.unscaledTime++; output.Clear(); slots.Clear(); IdentifyPersonalPet(); UpdateHud();}
    static void Check(bool ok){if(!ok)throw new Exception(string.Join("|",output));}
    public static void Run(){
        foreach(float height in new[]{720f,1080f,1440f}){
            float player=HealthTop(90,height);
            Check(player-19==90-height && player+PetOffset-38==player+4);
            Check(HealthTop(height,height)+PetOffset<=-4 && HealthTop(0,height)-38>=4-height);
        }
        players[1]=new(){id=1,playerName="other"};
        local=players[2]=new(){id=2,playerName="me",paused=true,downed=true};
        animals[3]=new(){id=3,petName="far",position=60};
        animals[4]=new(){id=4,petName="near",position=1};
        display[1]=display[2]=(85,100,false);
        display[3]=(50,100,false); display[4]=(22,100,true);
        display[5]=(90,100,false);
        animals[3].InputAuthority=new(1);
        Tick(); Check(personalPet==0 && output.Count==3);
        animals[3].InputAuthority=new(2); namedPet=4;
        Tick(); Check(personalPet==3 && slots[0]==-1 && slots[1]==-1 && slots[2]==0 && !restored);
        animals[3].InputAuthority=new(0); namedPet=3;
        Tick();
        Check(output.Count==4 && output[0]=="me    down  85 / 100" && output[1]=="far    50 / 100" &&
            output[3]=="near    down  22 / 100" && aidTarget==0);
        animals[3].petName=animals[3].petNameText.text="巧克力<猫>";
        Tick(); Check(output[1]=="巧克力<猫>    50 / 100" && traces.Count==1 && traces[0].EndsWith("matchesPlate=True"));
        animals[3].petNameText=new(){text="巧克力<猫>"};
        Tick(); Check(output[1]=="巧克力<猫>    50 / 100" && traces.Count==1);
        animals[3].petName="far";
        Tick(); Check(traces.Count==2 && traces[1].EndsWith("matchesPlate=False") && !traces[1].Contains("far"));
        display.Remove(2); local.downed=false; local.paused=false;
        animals[4].position=8.1f;
        Tick(); Check(output.Count==2 && slots[0]==-1 && slots[1]==0 && aidTarget==0 && restored);
        animals[4].position=8; display[3]=(11,100,true);
        Tick(); Check(output.Count==3 && output[0]=="far    down  11 / 100" && slots[2]==1);
        animals[4].position=1;
        Tick(); Check(aidTarget==4 && output[2].Contains("down") && nextMessage==0);
        Check(prompt.activeInHierarchy && hold.activeInHierarchy && captionText.text.Contains("near"));
        Tick(); Check(progressImage.fillAmount>0 && progressImage.fillAmount<1);
        Input.held=false; Tick(); Check(aidTarget==0 && !progressImage.gameObject.activeInHierarchy);
        Input.held=true; local.interactMan.curInteractable=new(); Tick(); Check(aidTarget==0 && !prompt.activeInHierarchy);
        local.interactMan.curInteractable=null; Tick(); Check(aidTarget==4 && progressImage.fillAmount==0);
        local=null; animals.Clear(); display[4]=(10,100,true);
        Tick(); Check(output.Count==2 && output[0]=="far    down  11 / 100" && aidTarget==0);
        display.Clear(); Tick(); Check(output.Count==0);
    }
    $update
}
"@)
[HudChecks]::Run()
Write-Output 'HUD snapshot, order, visibility, rescue and cleanup passed.'
