$ErrorActionPreference='Stop'
$source = Get-Content "$PSScriptRoot/PetRemains.cs" -Raw
$body = $source.Substring($source.IndexOf('sealed class HiddenPet'))
Add-Type -TypeDefinition (@"
using System;
using System.Collections.Generic;
public static class RemainsCheck
{
    class Ref { public static implicit operator bool(Ref r)=>r!=null; }
    class Part:Ref { public bool enabled=true; }
    class Renderer:Part {}
    class Collider:Part {}
    class Canvas:Part {}
    static class Time { public static float time=1; }
    static class PetTiming { public const float Vanish=.3f; }
    class Pet:Ref {
        internal bool HasStateAuthority=true;
        internal (int position,int rotation) transform=(41,12);
        internal Renderer mesh=new(), disabled=new(){enabled=false};
        internal Collider collider=new();
        internal Canvas label=new();
        internal T[] GetComponentsInChildren<T>(bool all) => (T[])(object)(
            typeof(T)==typeof(Renderer)?(object)new[]{mesh,disabled}:
            typeof(T)==typeof(Canvas)?(object)new[]{label}:new[]{collider});
    }
    class Transform:Ref {
        public int position=3,rotation=1,forward=1;
        public int InverseTransformPoint(int p)=>p-position;
    }
    static class Quaternion { public const int identity=1; public static int Inverse(int r)=>1/r; }
    class Rigidbody:Ref { public Transform transform=new(); public float linearVelocity; }
    class Hittable:Ref {
        public Ref deathObj=new();
        public Transform transform=new();
        public Transform[] fleshSpawnPoints={new(){position=4}};
        public bool shootFleshInRandomDir;
        public float fleshVelAmount=6;
    }
    class EventManager:Ref {
        public static EventManager Instance=new();
        public EventManager rat=>this;
        public Hittable source=new();
        public T GetComponent<T>() where T:class=>source as T;
    }
    static class UnityEngine {
        public static class Object {
            public static int effects;
            public static void Instantiate(Ref obj,int pos,int rot){
                if(obj!=EventManager.Instance.source.deathObj || pos!=41 || rot!=1)throw new Exception("wrong effect");
                effects++;
            }
        }
        public static class Random {
            public static int onUnitSphere=>2;
            public static float Range(float min,float max){
                if(max!=EventManager.Instance.source.fleshVelAmount || max-min!=6)throw new Exception("velocity range");
                return (min+max)/2;
            }
        }
    }
    class NetworkObject:Ref {
        public (uint Raw,int Other) Id=(5,0);
        public Rigidbody body=new();
        public T GetComponent<T>() where T:class=>body as T;
    }
    class Limb(string n):Ref {
        public string name=n;
        public NetworkObject prefab=new();
        public T GetComponent<T>() where T:class => prefab as T;
    }
    class Player:Ref { public Limb[] limbs={new("FleshLimb"), new("FleshHead"), new("FleshTorso")}; }
    class FusionNetworkManager:Ref {
        public static FusionNetworkManager Instance=new();
        public NetworkObject last;
        public int count;
        public NetworkObject SpawnItem(NetworkObject prefab,int pos,int rot,object action){
            if(prefab!=players[1].limbs[2].prefab || pos!=53 || rot!=12)throw new Exception("wrong prefab or location");
            count++;return last=new NetworkObject();
        }
    }
    static bool Host=true;
    static bool Live(Ref x)=>x;
    static uint IdOf(Pet x)=>7;
    static void Trace(string s){}
    class Log { public void LogWarning(string s)=>throw new Exception(s); }
    static Log logger=new();
    static Dictionary<uint,Pet> animals=new();
    static Dictionary<uint,Player> players=new();
    static Dictionary<uint,(float Hp,bool PetDown)> display=new();
    public static void Run(){
        players[1]=new Player();
        var pet=animals[7]=new Pet();
        display[7]=(30,true);UpdateBodies();
        display[7]=(0,true);UpdateBodies();
        if(!pet.mesh.enabled || FusionNetworkManager.Instance.count!=0)throw new Exception("rescuable pet disappeared");
        display[7]=(0,false);
        UpdateBodies();
        if(!pet.mesh.enabled || pet.collider.enabled || pet.label.enabled)throw new Exception("death transition");
        Time.time+=.31f;
        for(int i=0;i<50;i++)UpdateBodies();
        if(pet.mesh.enabled || pet.collider.enabled || pet.label.enabled || FusionNetworkManager.Instance.count!=1)throw new Exception("host elimination");
        if(UnityEngine.Object.effects!=1 || FusionNetworkManager.Instance.last.body.linearVelocity!=-3)throw new Exception("rat burst");
        animals.Clear();UpdateBodies();animals[7]=pet;UpdateBodies();
        if(UnityEngine.Object.effects!=1 || FusionNetworkManager.Instance.count!=1)throw new Exception("repeated death");
        RestoreBodies();
        if(!pet.mesh.enabled || !pet.collider.enabled || !pet.label.enabled || pet.disabled.enabled)throw new Exception("restore");
        Host=false;pet.HasStateAuthority=false;UpdateBodies();
        if(pet.mesh.enabled || FusionNetworkManager.Instance.count!=1 || UnityEngine.Object.effects!=1)throw new Exception("late join");
        display[7]=(100,false);UpdateBodies();
        if(!pet.mesh.enabled || !pet.collider.enabled || !pet.label.enabled)throw new Exception("new shift");
        display[7]=(0,false);UpdateBodies();UpdateBodies();
        if(UnityEngine.Object.effects!=2 || FusionNetworkManager.Instance.count!=1)throw new Exception("client burst");
        RestoreBodies();Host=true;pet.HasStateAuthority=true;
        EventManager.Instance.source.shootFleshInRandomDir=true;
        EventManager.Instance.source.fleshVelAmount=9;
        UpdateBodies();
        if(FusionNetworkManager.Instance.last.body.linearVelocity!=12 || UnityEngine.Object.effects!=3)throw new Exception("prefab parameters");
    }
"@ + $body)
[RemainsCheck]::Run()
Write-Output 'Rat effect, launch velocity, torso spawn, late join, deduplication, rescue and restoration passed.'
