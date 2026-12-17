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
    class NetworkObject:Ref { public (uint Raw,int Other) Id=(5,0); }
    class Limb(string n):Ref {
        public string name=n;
        public NetworkObject prefab=new();
        public T GetComponent<T>() where T:class => prefab as T;
    }
    class Player:Ref { public Limb[] limbs={new("FleshLimb"), new("FleshHead"), new("FleshTorso")}; }
    class FusionNetworkManager:Ref {
        public static FusionNetworkManager Instance=new();
        public int count;
        public NetworkObject SpawnItem(NetworkObject prefab,int pos,int rot,object action){
            if(prefab!=players[1].limbs[2].prefab || pos!=41 || rot!=12)throw new Exception("wrong prefab or location");
            count++;return new NetworkObject();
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
        for(int i=0;i<50;i++)UpdateBodies();
        if(pet.mesh.enabled || pet.collider.enabled || pet.label.enabled || FusionNetworkManager.Instance.count!=1)throw new Exception("host elimination");
        RestoreBodies();
        if(!pet.mesh.enabled || !pet.collider.enabled || !pet.label.enabled || pet.disabled.enabled)throw new Exception("restore");
        Host=false;pet.HasStateAuthority=false;UpdateBodies();
        if(pet.mesh.enabled || FusionNetworkManager.Instance.count!=1)throw new Exception("client duplicate");
        display[7]=(100,false);UpdateBodies();
        if(!pet.mesh.enabled || !pet.collider.enabled || !pet.label.enabled)throw new Exception("new shift");
    }
"@ + $body)
[RemainsCheck]::Run()
Write-Output 'Torso prefab, death position, host-only single drop, rescue and restoration passed.'
