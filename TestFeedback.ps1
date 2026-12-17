$ErrorActionPreference='Stop'
$fx=Get-Content "$PSScriptRoot/Feedback.cs" -Raw
$fx=$fx.Substring($fx.IndexOf('sealed class Impact'),$fx.LastIndexOf('}')-$fx.IndexOf('sealed class Impact'))
$damage=Get-Content "$PSScriptRoot/Match.cs" -Raw
$damage=$damage.Substring($damage.IndexOf('static bool DamagePlayer('),$damage.LastIndexOf('}')-$damage.IndexOf('static bool DamagePlayer('))
$weapon=Get-Content "$PSScriptRoot/Weapons.cs" -Raw
$aim=$weapon.Substring($weapon.IndexOf('[ThreadStatic]'),$weapon.IndexOf('static void Fire(')-$weapon.IndexOf('[ThreadStatic]'))
$validate=$weapon.Substring($weapon.IndexOf('static void ValidateHit('),$weapon.LastIndexOf('}')-$weapon.IndexOf('static void ValidateHit('))
$rules=(Get-Content "$PSScriptRoot/Rules.cs" -Raw).Replace('using System;', 'using System; using System.Collections.Generic;')
Add-Type -TypeDefinition ($rules + @'
public static class FeedbackChecks
{
    class Ref { public static implicit operator bool(Ref x)=>x!=null; }
    class GameObject:Ref { internal int layer=1, count; internal void SetActive(bool on){if(on)count++;} }
    class Collider:Ref { internal GameObject gameObject=new(); internal bool isTrigger=false; }
    struct Vector3 { internal float sqrMagnitude=>1; internal static float Dot(Vector3 a,Vector3 b)=>1; }
    static class Quaternion { internal static int LookRotation(Vector3 v)=>1; }
    static class Obj { internal static GameObject last; internal static void Instantiate(GameObject g,Vector3 p,int q)=>last=g; }
    static class scale { internal static int Value=100; }
    static class Time { internal static float unscaledTime=1; internal static float time=>unscaledTime; }
    static class Physics { internal static bool queriesHitTriggers=false; }
    class RaycastHit { internal Collider collider=new(); internal Vector3 point=default,normal=default; }
    class Point:Ref { internal Vector3 forward=default; }
    class Mask { internal int value=0; }
    class InventoryManager:Ref {
        internal GameObject hitMarker=new(),hitParticle=new();
        internal GameObject[] meleeHitParticles={new(),new()};
        internal Mask shootable=new();
        internal Point playerShootPoint=new();
        internal PlayerManager playerMan;
    }
    class Peer { internal int PlayerId=7; internal bool IsRealPlayer=true; }
    class Net { internal Peer InputAuthority=new(); }
    class PlayerManager:Ref {
        internal Net Object=new(); internal bool downed=false,dead=false;
        internal uint id; internal InventoryManager inventoryMan=new();
    }
    static PlayerManager local;
    static bool Live(PlayerManager p)=>p;
    static uint IdOf(PlayerManager p)=>p.id;
    static int serial,PartySize=2;
    static bool Host=true;
    const int Confirmed=4;
    static HashSet<int> peers=new(){7};
    static Dictionary<uint,Life> downed=new(),pets=new(),display=new();
    static Dictionary<uint,PlayerManager> players=new();
    static Dictionary<uint,float> lastShot=new();
    static byte[] reply;
    static byte[] Packet(int k,int size)=>new byte[size];
    static void Send(byte[] b,Peer p){if(p.PlayerId!=7)throw new Exception();reply=b;}
    static float BeforeDamage(PlayerManager p)=>0;
    static void Down(PlayerManager p){}
    static uint traceId=2;
    static uint Trace(PlayerManager p,Vector3 d,bool melee,out RaycastHit h){h=new();return traceId;}
    static void Warn(Exception e)=>throw e;
    static class Mathf { internal static float Abs(float v)=>Math.Abs(v); }
'@ + $fx + $damage + $aim + $validate + @'
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
    public static void Run()
    {
        var shooter=players[1]=local=new PlayerManager{id=1};
        var inv=local.inventoryMan; inv.playerMan=local;
        var marker=inv.hitMarker;
        pets[2]=new Life(100);
        Aim(inv);
        RememberImpact(10,inv,2,new(),false);
        ValidateHit(local,2,0,default,10);
        Check(marker.count==1 && Obj.last==inv.hitParticle && pets[2].Hp==70,"gun");
        PlayImpact(10,2);
        RememberImpact(11,inv,2,new(),false);
        ValidateHit(local,2,0,default,11);
        Check(marker.count==1 && pets[2].Hp==70,"duplicate or rejected hit");
        Time.unscaledTime=2;
        AimMelee(inv,1);
        RememberImpact(12,inv,2,new(),false);
        ValidateHit(local,2,1,default,12);
        Check(marker.count==2 && Obj.last==inv.meleeHitParticles[1],"melee index");
        Obj.last=null; inv.shootable.value=2;
        RememberImpact(13,inv,2,new(),false);
        PlayImpact(13,3);
        Check(marker.count==2,"wrong victim");
        PlayImpact(13,2);
        Check(marker.count==3 && Obj.last==null,"native particle not repeated");
        var victim=players[3]=new PlayerManager{id=3,downed=true};
        downed[3]=display[3]=new Life(100); traceId=3;
        Aim(inv);
        string cause="gun";
        NativeHit(victim,ref cause);
        Check(nativePlayerHit && !DamagePlayer(victim,30,ref cause,out _) && marker.count==4 && downed[3].Hp==70,"native downed");
        Host=false; Aim(inv);
        NativeHit(victim,ref cause);
        Host=true; local=new PlayerManager{id=5}; firing=null;
        Check(!DamagePlayer(victim,30,ref cause,out _) && cause=="gun" && downed[3].Hp==40,"native remote damage");
        Check(reply.Length==32 && BitConverter.ToUInt32(reply,20)==1 && marker.count==4,"private receipt");
        PlayImpact(BitConverter.ToInt32(reply,24),BitConverter.ToUInt32(reply,28));
        Check(marker.count==5,"remote feedback");
        Time.unscaledTime=6; ExpireShots();
        Check(shots.Count==0,"expired shots");
        local=shooter; Aim(inv); RememberImpact(14,inv,3,new(),false);
        ValidateHit(local,3,2,default,14);
        Check(marker.count==6 && downed[3].Hp==30,"shotgun rescue collider");
        downed[3].Damage(30);
        Time.unscaledTime=7; RememberImpact(15,inv,3,new(),false);
        ValidateHit(local,3,0,default,15);
        Check(marker.count==6,"exhausted downed health");
        traceId=2;
        pets[2].TakePetHit(100,2,8,100);
        Time.unscaledTime=9; RememberImpact(16,inv,2,new(),false);
        ValidateHit(local,2,0,default,16);
        Check(pets[2].Out && pets[2].Downed.Hp==70 && marker.count==7,"downed pet gun damage and marker");
        Time.unscaledTime=10; RememberImpact(17,inv,2,new(),false);
        ValidateHit(local,2,1,default,17);
        Check(pets[2].Downed.Hp==40 && marker.count==8,"downed pet melee");
        pets[2].Downed.Tick(40,false,1);
        Time.unscaledTime=11; RememberImpact(18,inv,2,new(),false);
        ValidateHit(local,2,0,default,18);
        Check(pets[2].Eliminated && marker.count==8,"no feedback after pet bleed out");
    }
}
'@)
[Midnight.Combat.FeedbackChecks]::Run()
Write-Output 'Hit confirmation, remote routing, native downed hits, cooldown, marker, particles and expiry passed.'
