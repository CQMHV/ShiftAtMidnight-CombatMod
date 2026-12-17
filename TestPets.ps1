$ErrorActionPreference = 'Stop'
$src = Get-Content "$PSScriptRoot/Pets.cs" -Raw
$vision = Get-Content "$PSScriptRoot/Sight.cs" -Raw
$vision = $vision.Substring($vision.IndexOf('const float DetectionThreshold'), $vision.LastIndexOf('}') - $vision.IndexOf('const float DetectionThreshold'))
$gate = Get-Content "$PSScriptRoot/Conversion.cs" -Raw
$gate = $gate.Substring($gate.IndexOf('static bool Target('), $gate.LastIndexOf('}') - $gate.IndexOf('static bool Target('))
$impact = $src.Substring($src.IndexOf("static bool IsPetTarget("),$src.IndexOf("static bool ClearPath(") - $src.IndexOf("static bool IsPetTarget("))
$fight = $src.Substring($src.IndexOf("static void Fight("),$src.IndexOf("static bool CanHelp(") - $src.IndexOf("static void Fight("))
if ($fight -match 'ChaseNonPlayerTarget') { throw 'Do not redirect ordinary enemies to pets' }
if ($fight -match '\.(TakeHit|Damage)\(') { throw 'Pet pursuit must not deal proximity damage' }
$chase = $src.Substring($src.IndexOf("sealed class Chase("),$src.IndexOf("static readonly List<Threat>") - $src.IndexOf("sealed class Chase("))
$move = $src.Substring($src.IndexOf("static void Move("),$src.IndexOf("static void RemovePet(") - $src.IndexOf("static void Move("))
$owner = $src.Substring($src.IndexOf("static PlayerManager Owner("),$src.IndexOf("static void Move(") - $src.IndexOf("static PlayerManager Owner("))
$treat = $src.Substring($src.IndexOf("static void ShareTreatment("),$src.IndexOf("static void Blast(") - $src.IndexOf("static void ShareTreatment("))
$bite = Get-Content "$PSScriptRoot/Bite.cs" -Raw
$bite = $bite.Substring($bite.IndexOf('sealed class Bite'),$bite.IndexOf('static float Horizontal')-$bite.IndexOf('sealed class Bite')) + $bite.Substring($bite.IndexOf('static void StartBite'),$bite.LastIndexOf('}')-$bite.IndexOf('static void StartBite'))
$fed = $src.Substring($src.IndexOf('static bool Fed('),$src.IndexOf('static void ShareTreatment(')-$src.IndexOf('static bool Fed('))
$source = (Get-Content "$PSScriptRoot/Rules.cs" -Raw).Replace('using System;', 'using System; using System.Collections.Generic; using System.Linq;')
Add-Type -TypeDefinition ($source + @'

public static class PartyCheck
{
    class Ref { public static implicit operator bool(Ref x) => x != null; }
    class Transform : Ref { internal int position = 1; }
    class Path : Ref { internal bool isStopped=false; internal float maxSpeed=4; internal int destination=0; }
    class Seeker : Ref { internal Transform target = new(); }
    class Animation : Ref { internal bool isActiveAndEnabled=true; }
    class Pet : Ref
    {
        internal Transform transform=new();
        internal bool isActiveAndEnabled=true, HasStateAuthority=true, currentlyEatingFlesh=false;
        internal Animation anim=new();
        internal Dictionary<string,float> calls=new();
        internal bool IsInvoking(string name)=>calls.ContainsKey(name);
        internal void Invoke(string name,float delay)=>calls.Add(name,delay);
        internal void CancelInvoke(string name)=>calls.Remove(name);
        internal void EatCurrentFlesh(){}
        internal void FinishEatingFlesh(){}
        internal int swings;
        internal void Rpc_EatAnim()=>swings++;
        internal Path pathfinder = new();
        internal Seeker seeker = new();
        internal Transform wanderTarget = new();
        internal void Rpc_CMD_UpdatePetAnim(string name,bool walking) {}
        internal (Slot InputAuthority,int Other) Object = (new Slot(),0);
    }
    class Slot { internal bool IsRealPlayer; }
    class PlayerManager : Pet
    {
        internal bool insideVent=false;
        internal float timeSpentOutside=0;
        internal bool dead=false, downed=false;
        internal float maxHealth=100;
    }
    static bool Host=true;
    static bool Live(Pet p) => p != null;
    static void Warn(Exception error) => throw error;
    static Dictionary<uint,PlayerManager> players = new();
    static Dictionary<uint,Pet> animals = new();
    static Dictionary<uint,Life> pets = new();
    static Dictionary<uint,uint> owners = new();
    static Dictionary<uint,Chase> chasing = new();
    static Dictionary<uint,uint> petAttacks = new();
    static int PartySize=2;
    static bool clear=true;
    static Dictionary<uint,CustomerKillingEntity> turned=new();
    static Pet hidden;
    static bool ClearPath(CustomerKillingEntity r,Pet p) => clear && p!=hidden;
    static class scale { internal static int Value=100; }
    static class Time { public static float time=1; }
    static class Vector3 { public static float Distance(int a,int b)=>Math.Abs(a-b); }
    class Hittable : Ref { internal bool die=false; internal float health=100;
        internal RefObj gameObject=new();
        internal uint id=123;
        internal bool immune=false;
        internal void Hit(int dmg,int pos,bool react,bool stun,string type){if(!immune) health-=dmg;}
    }
    class RefObj { internal bool activeInHierarchy=true; }
    static uint IdOf(Hittable h)=>h.id;
    static uint IdOf(Pet pet)=>3;
    static Dictionary<uint,Bite> bites=new();
    class Settings { internal int Value=15; }
    static Settings bite=new();
    class CustomerKillingEntity : Pet
    {
        internal bool runningToExit=false, targetingPlayer=false, attacking=false, hasReachedNearestNPC=false;
        internal Transform target=null, targetPlayer=null, currentAttackTarget=null;
        internal float playerAttackDistance=2,attackDamageDelay=.37f,attackDuration=.8f;
        internal string attackAnim="attack";
        internal float reachedDistance=1.7f;
        internal int damageToPlayer=10;
        internal void ClearTarget(){target=null;targetingPlayer=false;targetPlayer=null;}
        internal void SetTarget(Transform t,bool p,object o){if(Target(this,t,p)){target=t;targetingPlayer=p;targetPlayer=p?t:null;}}
        internal void ReachNPC(){hasReachedNearestNPC=true;}
        internal T GetComponent<T>() where T:new()=>new T();
    }
    static uint IdOf(CustomerKillingEntity r)=>123;
    static bool AllowNpc(CustomerKillingEntity r)=>!Host || !turned.ContainsKey(IdOf(r));
    static void Trace(string message){}
'@ + $chase + $move + $owner + $treat + $impact + $vision + $gate + $bite + $fed + @'
    public static void Run()
    {
        var a = players[1] = new PlayerManager();
        var b = players[2] = new PlayerManager();
        var dog = animals[3] = new Pet();
        var previous = dog.seeker.target;
        var enemy = new Transform();
        Move(3,dog,enemy,true);
        if (!dog.pathfinder.isStopped) throw new Exception("stop in bite range");
        Move(3,dog,enemy,false);
        if (dog.pathfinder.isStopped || dog.pathfinder.maxSpeed!=7) throw new Exception("resume chase");
        Move(3,dog,new Transform(),false);
        Restore(3);
        if (dog.pathfinder.maxSpeed!=4 || dog.seeker.target!=previous) throw new Exception("restore after chase");
        animals[4] = new Pet();
        var first = pets[3] = new Life(100);
        var second = pets[4] = new Life(100);
        var rake=new CustomerKillingEntity();
        for(int i=0;i<30;i++)
        {
            BeforeRake(rake,out var state);
            if(state.HasValue || rake.target || !NpcImpact(rake) || petAttacks.Count!=0)
                throw new Exception("native forest rake must ignore pets");
        }
        if(first.Hp!=100 || rake.hasReachedNearestNPC) throw new Exception("native pet attack");
        turned[123]=rake;
        dog.transform.position=1;
        animals[4].transform.position=3;
        BeforeRake(rake,out var empty);
        if (empty.HasValue || rake.target) throw new Exception("unprovoked");
        void Attack(Hittable target)
        {
            StartBite(3,dog,target,rake);
            BiteImpact(dog);
            dog.calls.Clear();
            Fed(dog);
        }
        Attack(new Hittable {immune=true});
        if(senses[123].Attackers.Count!=0) throw new Exception("immune target");
        turned[456]=new CustomerKillingEntity();
        Attack(new Hittable {id=456});
        if(senses[123].Attackers.Count!=0 || senses[456].Attackers.Count!=1) throw new Exception("shared aggro");
        Attack(new Hittable());
        dog.swings=0;
        Time.time+=.21f;
        BeforeRake(rake,out var saved);
        if(first.Hp!=100 || rake.hasReachedNearestNPC || rake.reachedDistance!=rake.playerAttackDistance) throw new Exception("native reach");
        rake.ReachNPC();
        AfterRake(rake,saved);
        if(rake.reachedDistance!=1.7f) throw new Exception("NPC reach not restored");
        dog.transform.position=5;
        clear=false;
        rake.target=animals[4].transform;
        NpcImpact(rake);
        Time.time=3;
        NpcImpact(rake);
        if(first.Hp!=90 || second.Hp!=100) throw new Exception("locked hit despite movement and cover");
        clear=true;
        dog.transform.position=1;
        var victim=new Hittable();
        StartBite(3,dog,victim,rake);
        StartBite(3,dog,victim,rake);
        if(dog.swings!=1 || victim.health!=100 || dog.calls["EatCurrentFlesh"]!=rake.attackDamageDelay ||
            dog.calls["FinishEatingFlesh"]!=rake.attackDuration) throw new Exception("melee timing");
        dog.calls.Remove("EatCurrentFlesh");
        if(BiteImpact(dog) || BiteImpact(dog) || victim.health!=85) throw new Exception("single native Hit");
        dog.calls.Clear();
        if(Fed(dog) || first.Hp!=90) throw new Exception("attack must not heal");
        StartBite(3,dog,victim,rake);
        CancelBite(3);
        if(dog.calls.Count!=0 || !BiteImpact(dog)) throw new Exception("cancel bite");
        dog.currentlyEatingFlesh=true;
        StartBite(3,dog,victim,rake);
        if(dog.calls.Count!=0 || !Fed(dog) || first.Hp!=95) throw new Exception("food callbacks");
        dog.currentlyEatingFlesh=false;
        first.Heal(10);
        first.Damage(70); second.Damage(70);
        owners[1]=3; owners[2]=4;
        dog.transform.position=0; a.transform.position=40; b.transform.position=80;
        (bool Ordinary,float Distance) Rank(int position) =>
            RankTarget(dog,Owner(3,dog),new Transform { position=position });
        bool InRange(int position) => float.IsFinite(Rank(position).Distance);
        if(!InRange(12) || InRange(13) || !InRange(28) || !InRange(52) || InRange(53) || InRange(80))
            throw new Exception("pet and owner radii, excluding teammate");
        if(Rank(44).CompareTo(Rank(1))>=0 || Rank(45).CompareTo(Rank(1))<=0 ||
            Rank(36).CompareTo(Rank(44))>=0) throw new Exception("owner protection priority");
        a.downed=true;
        if(!InRange(40) || !Rank(40).Ordinary) throw new Exception("downed owner");
        a.downed=false; a.dead=true;
        if(InRange(40) || !InRange(12)) throw new Exception("dead owner");
        a.dead=false;
        ShareTreatment(b,30);
        if (first.Hp!=30 || second.Hp!=60) throw new Exception("remote owner's pet");
        Host=false; ShareTreatment(b,30); Host=true;
        ShareTreatment(b,1);
        if (second.Hp!=60) throw new Exception("duplicate");
        owners[2]=3;
        if(InRange(40) || InRange(80) || !InRange(12)) throw new Exception("ambiguous owner radii");
        ShareTreatment(a,30);
        if (first.Hp!=30) throw new Exception("ownership conflict");
        dog.Object.InputAuthority=b.Object.InputAuthority;
        dog.Object.InputAuthority.IsRealPlayer=true;
        if(InRange(40) || !InRange(80)) throw new Exception("network owner radius");
        b.maxHealth=150;
        ShareTreatment(a,30);
        ShareTreatment(b,30);
        if (first.Hp!=60 || first.Max!=150 || second.Hp!=60) throw new Exception("network owner");
        senses.Clear();
        var hunter=turned[123]=new CustomerKillingEntity();
        void Scan(){ Time.time+=.21f; GuardRake(hunter); }
        a.transform.position=7; b.transform.position=3;
        hidden=b;
        hunter.SetTarget(b.transform,true,b);
        if(hunter.target) throw new Exception("native lock through cover");
        dog.transform.position=6;
        Attack(new Hittable());
        for(int i=0;i<6;i++) Scan();
        if(hunter.target!=dog.transform) throw new Exception("nearer innocent pet");
        if(hunter.targetingPlayer || !IsPetTarget(hunter,hunter.target)) throw new Exception("detection windup");
        Scan();
        if(hunter.target!=a.transform || petAttacks.ContainsKey(123)) throw new Exception("visible player before closer pet");
        a.insideVent=true; Scan();
        if(!IsPetTarget(hunter,hunter.target)) throw new Exception("vent");
        hidden=null; hunter.hasReachedNearestNPC=true;
        for(int i=0;i<7;i++) Scan();
        if(hunter.targetingPlayer) throw new Exception("swing redirected");
        hunter.hasReachedNearestNPC=false; Scan();
        if(hunter.target!=b.transform) throw new Exception("reacquire player");
        dog.transform.position=25;
        senses[123].Attackers[4]=animals[4];
        Scan();
        if(hunter.target!=b.transform) throw new Exception("player priority lost");
        clear=false;
        for(int i=0;i<30;i++) Scan();
        if(hunter.target!=dog.transform) throw new Exception("pet lock lost behind cover or at distance");
        clear=true; hidden=null; b.downed=true; Scan();
        if(hunter.target!=dog.transform) throw new Exception("closer attacker displaced locked pet");
        first.Damage(1000); Scan();
        if(hunter.target!=animals[4].transform) throw new Exception("other attacker ignored");
        first.Rescue(Time.time); dog.transform.position=1; Scan();
        second.Damage(1000); Scan();
        if(hunter.target) throw new Exception("reacquired after rescue");
        Attack(new Hittable()); Scan();
        if(hunter.target!=dog.transform) throw new Exception("fresh bite after rescue");
        b.downed=false;
        for(int i=0;i<7;i++) Scan();
        if(hunter.target!=b.transform) throw new Exception("player priority after rescue");
        first.Damage(1000); Scan(); first.Rescue(Time.time); hidden=b; Scan();
        if(hunter.target) throw new Exception("downed while distracted");
        b.downed=false; b.transform.position=20; Scan();
        if(hunter.targetingPlayer) throw new Exception("outside range");
    }
}
'@)
[Midnight.Combat.PartyCheck]::Run()
Write-Output 'Player pursuit, windup, invalid targets, native reach, locked impact, bite timing, meal isolation, movement, healing, owner radii and priority checks passed.'
