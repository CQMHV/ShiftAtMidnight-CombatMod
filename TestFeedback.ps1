$ErrorActionPreference='Stop'
$fx=Get-Content "$PSScriptRoot/Feedback.cs" -Raw
$fx=$fx.Substring($fx.IndexOf('sealed class Impact'),$fx.LastIndexOf('}')-$fx.IndexOf('sealed class Impact'))
$damage=Get-Content "$PSScriptRoot/Match.cs" -Raw
$damage=$damage.Substring($damage.IndexOf('static bool DamagePlayer('),$damage.LastIndexOf('}')-$damage.IndexOf('static bool DamagePlayer('))
$weapon=Get-Content "$PSScriptRoot/Weapons.cs" -Raw
$aim=$weapon.Substring($weapon.IndexOf('[ThreadStatic]'),$weapon.IndexOf('static void Fire(')-$weapon.IndexOf('[ThreadStatic]'))
$aim=$aim.Replace('UnityEngine.Random','SimRandom')
$validate=$weapon.Substring($weapon.IndexOf('const int StrikeBytes'),$weapon.LastIndexOf('}')-$weapon.IndexOf('const int StrikeBytes'))
$rules=(Get-Content "$PSScriptRoot/Rules.cs" -Raw).Replace('using System;', 'using System; using System.Collections.Generic;')
Add-Type -TypeDefinition ($rules + @'
public static class FeedbackChecks
{
    class Ref { public static implicit operator bool(Ref x)=>x!=null; }
    class GameObject:Ref { internal int layer=1, count; internal void SetActive(bool on){if(on)count++;} }
    class Collider:Ref { internal GameObject gameObject=new(); internal bool isTrigger=false; internal Point transform=new(); }
    struct Vector3(float X,float Y,float Z) {
        internal float x=X,y=Y,z=Z;
        internal float sqrMagnitude=>x*x+y*y+z*z;
        internal float magnitude=>MathF.Sqrt(sqrMagnitude);
        internal static Vector3 up=>new(0,1,0);
        internal Vector3 normalized=>magnitude>0?new(x/magnitude,y/magnitude,z/magnitude):default;
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
        internal static float Dot(Vector3 a,Vector3 b)=>1;
    }
    static class SimRandom {
        public static int state=8;
        public static Vector3 onUnitSphere=>Vector3.up;
        public static float Range(float min,float max) {
            if(min!=0 || max!=15)throw new Exception("shotgun spread");
            return ++state;
        }
    }
    struct Quaternion(float angle) {
        public static int LookRotation(Vector3 v)=>1;
        public static Quaternion AngleAxis(float a,Vector3 axis)=>new(a);
        readonly float x=angle;
        public static Vector3 operator *(Quaternion q,Vector3 v)=>new(q.x,v.y,v.z);
    }
    static class Obj { internal static GameObject last; internal static void Instantiate(GameObject g,Vector3 p,int q)=>last=g; }
    static class scale { internal static int Value=100; }
    static class Time { internal static float unscaledTime=1; internal static float time=>unscaledTime; }
    enum QueryTriggerInteraction { Ignore }
    static class Physics {
        internal const int AllLayers=-1;
        internal static bool queriesHitTriggers=false,wall=false;
        internal static RaycastHit[] RaycastAll(Vector3 a,Vector3 b,float c,int d,QueryTriggerInteraction e)
            =>wall?new RaycastHit[]{new()}:Array.Empty<RaycastHit>();
    }
    class RaycastHit { internal Collider collider=new(); internal Vector3 point=default,normal=Vector3.up; internal float distance=1; }
    class Point:Ref { internal Vector3 forward=Vector3.up,position=default; internal bool IsChildOf(Point p)=>false; }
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
        internal Point transform=new();
        internal Net Object=new(); internal bool downed=false,dead=false;
        internal uint id; internal InventoryManager inventoryMan=new();
    }
    static PlayerManager local;
    static bool Live(PlayerManager p)=>p;
    static uint IdOf(PlayerManager p)=>p.id;
    static int serial,PartySize=2;
    static FriendlyRule Friendly=new(2,30,50);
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
    static Dictionary<uint,PlayerManager> animals=new();
    static bool blocked;
    static uint TraceFrom(PlayerManager p,Vector3 origin,Vector3 dir,bool melee,out RaycastHit hit){
        hit=new();
        if(blocked)return 0;
        hit.collider=null;
        return dir.z>0 && Math.Abs(dir.x/dir.z*2-animals[4].transform.position.x)<.01f?4u:0u;
    }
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
        AimShotgun(inv,15);
        Check(pellets.Length==7 && pellets[0].x==9 && pellets[6].x==15 && SimRandom.state==8,"shotgun random sequence restored");
        pets[2]=new Life(100);
        Aim(inv,50);
        RememberImpact(10,inv,2,new(),false);
        ValidateHit(local,2,0,Vector3.up,10,50);
        Check(marker.count==1 && Obj.last==inv.hitParticle && pets[2].Hp==75,"gun");
        PlayImpact(10,2);
        RememberImpact(11,inv,2,new(),false);
        ValidateHit(local,2,0,Vector3.up,11,50);
        Check(marker.count==1 && pets[2].Hp==75,"duplicate or rejected hit");
        Time.unscaledTime=2;
        AimMelee(inv,80,1);
        RememberImpact(12,inv,2,new(),false);
        ValidateHit(local,2,1,Vector3.up,12,80);
        Check(marker.count==2 && Obj.last==inv.meleeHitParticles[1] && pets[2].Hp==35,"melee index");
        Obj.last=null; inv.shootable.value=2;
        RememberImpact(13,inv,2,new(),false);
        PlayImpact(13,3);
        Check(marker.count==2,"wrong victim");
        PlayImpact(13,2);
        Check(marker.count==3 && Obj.last==null,"native particle not repeated");
        var victim=players[3]=new PlayerManager{id=3,downed=true};
        downed[3]=display[3]=new Life(100); traceId=3;
        string cause="PLAYER";
        firing=null;
        float impact=30;
        NativeHit(victim,ref impact,ref cause);
        Check(impact==30,"thrown bat keeps dedicated 30");
        Aim(inv,15);
        impact=10;
        NativeHit(victim,ref impact,ref cause);
        Check(impact==10,"shotgun keeps dedicated 10");
        Aim(inv,15);
        float damage=30;
        cause="EXPLOSION";
        NativeHit(victim,ref damage,ref cause);
        Check(damage==30 && !nativePlayerHit,"explosion excluded");
        cause="PLAYER";
        NativeHit(shooter,ref damage,ref cause);
        Check(damage==30 && !nativePlayerHit,"self damage unchanged");
        victim.downed=false;
        NativeHit(victim,ref damage,ref cause);
        Check(damage==7.5f && DamagePlayer(victim,damage,ref cause,out _),"standing SMG hit");
        victim.downed=true;
        Aim(inv,50); damage=30;
        NativeHit(victim,ref damage,ref cause);
        Check(nativePlayerHit && !DamagePlayer(victim,damage,ref cause,out _) && marker.count==4 && downed[3].Hp==75,"native downed");
        Check(!DamagePlayer(victim,damage,ref cause,out _) && downed[3].Hp==75,"native duplicate inside cooldown");
        Time.unscaledTime+=.11f;
        Host=false; Aim(inv,50); damage=30;
        NativeHit(victim,ref damage,ref cause);
        Host=true; local=new PlayerManager{id=5}; firing=null;
        Check(!DamagePlayer(victim,damage,ref cause,out _) && cause=="PLAYER" && downed[3].Hp==50,"native remote damage");
        Check(reply.Length==32 && BitConverter.ToUInt32(reply,20)==1 && marker.count==4,"private receipt");
        PlayImpact(BitConverter.ToInt32(reply,24),BitConverter.ToUInt32(reply,28));
        Check(marker.count==5,"remote feedback");
        Time.unscaledTime=6; ExpireShots();
        Check(shots.Count==0,"expired shots");
        local=shooter; Aim(inv,15); RememberImpact(14,inv,3,new(),false);
        ValidateHit(local,3,2,Vector3.up,14,15);
        Check(marker.count==6 && downed[3].Hp==40,"shotgun rescue collider");
        downed[3].Damage(40);
        Time.unscaledTime=7; RememberImpact(15,inv,3,new(),false);
        ValidateHit(local,3,0,Vector3.up,15,50);
        Check(marker.count==6,"exhausted downed health");
        traceId=2;
        pets[2].TakePetHit(100,2,8,100);
        Time.unscaledTime=9; RememberImpact(16,inv,2,new(),false);
        ValidateHit(local,2,0,Vector3.up,16,50);
        Check(pets[2].Out && pets[2].Downed.Hp==75 && marker.count==7,"downed pet gun damage and marker");
        Time.unscaledTime=10; RememberImpact(17,inv,2,new(),false);
        ValidateHit(local,2,1,Vector3.up,17,80);
        Check(pets[2].Downed.Hp==35 && marker.count==8,"downed pet melee");
        pets[2].Downed.Tick(40,false,1);
        Time.unscaledTime=11; RememberImpact(18,inv,2,new(),false);
        ValidateHit(local,2,0,Vector3.up,18,50);
        Check(pets[2].Eliminated && marker.count==8,"no feedback after pet bleed out");
        local=new PlayerManager{id=5}; shooter.inventoryMan.playerShootPoint=null;
        animals[4]=new PlayerManager{id=4}; pets[4]=new Life(100);
        var b=new byte[StrikeBytes];
        BitConverter.TryWriteBytes(b.AsSpan(20),4u);
        WriteVector(b,28,new(0,1.5f,0)); WriteVector(b,40,new(0,1.5f,2));
        WriteVector(b,52,default);
        Time.unscaledTime=12; inv.shootable.value=0;
        RememberImpact(19,inv,4,new(),false);
        BitConverter.TryWriteBytes(b.AsSpan(64),150f);
        Check(RemoteStrike(shooter,b,19)=="invalid weapon","reject hammer damage for gun");
        BitConverter.TryWriteBytes(b.AsSpan(64),15f);
        Check(RemoteStrike(shooter,b,19)=="accepted" && pets[4].Hp==92.5f,"guest without host gun");
        Check(BitConverter.ToInt32(reply,24)==19 && BitConverter.ToUInt32(reply,28)==4,"guest receipt");
        PlayImpact(19,4); Check(marker.count==9,"guest marker");
        Time.unscaledTime=13;
        Check(RemoteStrike(shooter,b,19)=="duplicate","duplicate");
        animals[4].transform.position=new(.7f,0,0);
        blocked=true; Check(RemoteStrike(shooter,b,20)=="blocked or missed","wall"); blocked=false;
        Physics.wall=true; Check(RemoteStrike(shooter,b,21)=="blocked origin","origin wall"); Physics.wall=false;
        WriteVector(b,28,new(float.NaN,0,0)); Check(RemoteStrike(shooter,b,22)=="origin","invalid");
        WriteVector(b,28,new(0,1.5f,0)); BitConverter.TryWriteBytes(b.AsSpan(24),1);
        BitConverter.TryWriteBytes(b.AsSpan(64),150f);
        WriteVector(b,40,new(0,1.5f,4)); Check(RemoteStrike(shooter,b,23)=="range","melee range");
        WriteVector(b,40,new(0,1.5f,2));
        Check(RemoteStrike(shooter,b,24)=="accepted" && pets[4].Hp==17.5f,"moving pet melee");
        local=shooter; PartySize=1; Time.unscaledTime=14;
        pets[2]=new Life(100);
        Check(ApplyStrike(local,2,0,25,50) && pets[2].Hp==85,"solo pistol multipliers");
        Time.unscaledTime=15;
        Check(ApplyStrike(local,2,0,26,15) && pets[2].Hp==80.5f,"solo SMG multipliers");
    }
}
'@)
[Midnight.Combat.FeedbackChecks]::Run()
Write-Output 'Hit confirmation, remote routing, native downed hits, cooldown, marker, particles and expiry passed.'
