$ErrorActionPreference = 'Stop'
$rules = (Get-Content "$PSScriptRoot/Rules.cs" -Raw).Replace('using System;', 'using System; using System.Collections.Generic;')
$fields = Get-Content "$PSScriptRoot/PetHazards.cs" -Raw
$fields = $fields.Substring($fields.IndexOf('static void ThrownImpact'), $fields.LastIndexOf('}') - $fields.IndexOf('static void ThrownImpact'))
$blast = Get-Content "$PSScriptRoot/Pets.cs" -Raw
$blast = $blast.Substring($blast.IndexOf('static void Blast('), $blast.LastIndexOf('}') - $blast.IndexOf('static void Blast('))
Add-Type -TypeDefinition ($rules + @'
public static class HazardChecks
{
    class Ref { public static implicit operator bool(Ref x)=>x!=null; }
    struct Vector3(float x) {
        readonly float value=x;
        public static float Distance(Vector3 a,Vector3 b)=>Math.Abs(a.value-b.value);
    }
    class Body:Ref {
        public Body transform=>this;
        public bool HasStateAuthority=true;
        public Vector3 position=new(0);
    }
    class Pet:Body {
        public Pet pathfinder=>this;
        public float maxSpeed=7;
        public Pet statusEffectMask=>this;
        public int value=1;
    }
    class Explosion:Body { public float explosionRadius=6,playerCloseDamage=99,playerFarDamage=40; }
    class RemoteTrap:Body {}
    class ThrownObject:Body {
        public float damage=50,damageWhenHitPlayer=30;
        public bool makesPlayerStuck=false,alreadyHitSomething=false,onlyDamageOnce=false,dealDamageToPlayer=true;
    }
    class Collision {
        public Collision gameObject=>this;
        public T GetComponent<T>() where T:class => local as T;
    }
    class Area(string tag):Ref { public bool CompareTag(string t)=>t==tag; }
    enum QueryTriggerInteraction { UseGlobal }
    static class Physics {
        public static Area[] fields={};
        public static Area[] OverlapSphere(Vector3 p,float r,int mask,QueryTriggerInteraction q)=>fields;
    }
    static class Time { public static float time=1,fixedDeltaTime=.02f; }
    static class scale { public static int Value=100; }
    static bool Host=true;
    static int PartySize=2;
    static Pet local=new();
    static bool Live(Body b)=>b;
    static uint IdOf(Pet p)=>1;
    static Dictionary<uint,Life> pets=new();
    static Dictionary<uint,Pet> animals=new(){{1,local}};
    static void Warn(Exception ex)=>throw ex;
    static void Check(bool ok,string test){if(!ok)throw new Exception(test);}
    static void Step(int n){while(n-->0){Time.time+=.02f;SamplePetFields();}}
    public static void Run(){
        var hp=pets[1]=new Life(100);
        var item=new ThrownObject();
        var trap=new RemoteTrap();
        Host=false; RemoteBlast(trap,7); ThrownImpact(item,new());
        Check(hp.Hp==100,"guest must not deal damage");
        Host=true; ThrownImpact(item,new());
        Check(hp.Hp==70,"dedicated thrown damage");
        item.alreadyHitSomething=true; item.onlyDamageOnce=true;
        Time.time++; ThrownImpact(item,new()); Check(hp.Hp==70,"spent item");
        item.onlyDamageOnce=false; ThrownImpact(item,new()); Check(hp.Hp==50,"bounce");
        Time.time++; RemoteBlast(trap,7);
        Check(hp.Out && hp.Downed.Hp==100,"remote down");
        Time.time++; local.position=new(4); RemoteBlast(trap,7);
        Check(hp.Downed.Hp==60,"remote outer ring");
        Time.time++; PartySize=1; Blast(new());
        Check(hp.Downed.Hp==36,"solo blast");
        PartySize=2;
        foreach(int count in new[]{1,2,3,5,6}){
            hp=pets[1]=new Life(100);
            Physics.fields=new Area[count];
            Array.Fill(Physics.fields,new Area("Fire"));
            Step(1); float initial=hp.Hp;
            Check(initial==(count<3?96:count<6?88:80),"fire tiers");
            Step(30); Check(hp.Hp==initial,"tick spacing");
            Step(10); Check(hp.Hp==initial*2-100,"next tick");
            Physics.fields=Array.Empty<Area>(); Step(60);
            Check(hp.Hp==initial*2-104,"residual fire");
        }
        hp=pets[1]=new Life(100);
        Physics.fields=new[]{new Area("Landmine"),new Area("Bear Trap"),new Area("StunMine")};
        Step(50); Check(!hp.Stunned && hp.Hp==100,"untriggered traps");
        Physics.fields=new[]{new Area("Stun")};
        Step(60); ApplyFieldSpeeds();
        Check(hp.Stunned && hp.Hp==100 && local.maxSpeed==.7f,"stun only slows");
        RestoreFieldSpeeds(); ApplyFieldSpeeds(); Check(local.maxSpeed==.7f,"no stacking");
        Physics.fields=Array.Empty<Area>(); Step(1); RestoreFieldSpeeds(); ApplyFieldSpeeds();
        Check(!hp.Stunned && local.maxSpeed==7,"speed restored");
    }
'@ + $fields + $blast + '}')
[Midnight.Combat.HazardChecks]::Run()
Write-Output 'Pet hazard checks passed.'
