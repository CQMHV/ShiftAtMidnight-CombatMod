$ErrorActionPreference = 'Stop'
$source = Get-Content "$PSScriptRoot/Conversion.cs" -Raw
$body = $source.Substring($source.IndexOf('[ThreadStatic]'), $source.IndexOf('static void Mutate(') - $source.IndexOf('[ThreadStatic]'))
$species = Get-Content "$PSScriptRoot/Mutant.cs" -Raw
$species = $species.Substring($species.IndexOf('static class Mutant'))
$species = $species.Substring(0, $species.LastIndexOf('}'))
$motion = Get-Content "$PSScriptRoot/MutantMotion.cs" -Raw
$motion = $motion.Substring($motion.IndexOf('static readonly Dictionary'))
$motion = $motion.Substring(0, $motion.LastIndexOf('}'))
$test = @'
using System;
using System.Collections.Generic;
using System.Linq;
public static class SpawnChecks
{
    class Ref { public static implicit operator bool(Ref r) => r != null; }
    class Behaviour : Ref { public bool enabled = true; }
    static class Time { public static float unscaledTime=0; }
    class Light : Behaviour {}
    class Canvas : Behaviour {}
    class AudioSource : Ref { public bool mute; }
    class ParticleSystemRenderer : Ref { public bool enabled = true; }
    class Net : Ref { public (uint Raw, int Other) Id; }
    class Hittable : Ref
    {
        public bool ignoreRunAwayEvent, dontDestroyOnDeath=true, dontPunishForKilling, die=false;
        public float maxHealth=100000, health=100000;
    }
    static Dictionary<uint,(float Hp,float Max,bool PetDown)> display=new();
    enum Kind { Monster, Mutant }
    static bool Host = true;
    static uint IdOf(CustomerKillingEntity entity) => entity.Object.Id.Raw;
    class Component : Ref
    {
        public T GetComponent<T>() where T:class => this as T;
    }
    static class Rules { public const float MutantRunSpeed = .4f; }
    static void Warn(Exception ex) => throw ex;
    class Animator : Ref
    {
        public bool isInitialized = true, transition = false, run = true;
        public float speed = 1;
        public Animator GetCurrentAnimatorStateInfo(int layer) => this;
        public bool IsName(string name) => run && name == "Base Layer.RakeRunning";
        public bool IsInTransition(int layer) => transition;
    }
    class CustomerKillingEntity : Component
    {
        public Animator anim = new();
        public int GetInstanceID() => GetHashCode();
        public bool attacking = false, hasReachedNearestNPC = false;
        public Hittable hit = new();
        public new T GetComponent<T>() where T:class => hit as T;
        public Net Object = new();
        public Ref Runner = new();
        public bool HasStateAuthority, IsPositionInitialised, Moving, Native, Proxy;
        public int NetworkedPosition,NetworkedRotation;
        public (int position,int rotation) transform=(9,10);
        public Behaviour[] visuals = {new Canvas(),new Light(),new Light { enabled=false }};
        public ParticleSystemRenderer particles = new();
        public AudioSource sound = new();
        public IEnumerable<T> GetComponentsInChildren<T>(bool all) =>
            visuals.Cast<object>().Append(sound).Append(particles).OfType<T>();
        public void EnableNavigation() => Moving=true;
        public void DisableProxyNavigation() => Proxy=true;
        public void Spawned() { if (RakeSpawn(this)) Native=true; }
        public bool Quiet => !Native && sound.mute && !particles.enabled && !visuals.Any(v=>v.enabled);
    }
    static Dictionary<uint,CustomerKillingEntity> mutants=new();
    static bool Live(CustomerKillingEntity e) => e.Runner;
'@ + $motion + $species + $body + @'
    public static void Run()
    {
        var host = new CustomerKillingEntity { HasStateAuthority=true };
        spawningMutant = true;
        host.Spawned();
        spawningMutant = false;
        if (!host.Quiet || !host.Moving || !host.IsPositionInitialised || host.NetworkedPosition != 9) throw new Exception("authority");
        var original = new CustomerKillingEntity { HasStateAuthority=true };
        original.Object.Id=(1,0);
        original.Spawned();
        if (!original.Native || original.sound.mute) throw new Exception("original");
        if (!AllowExit(original) || AllowExit(host)) throw new Exception("escape isolation");
        Mutant.Register();
        const string key = "CQMHV.ShiftAtMidnight.IsMutant";
        var query = (Func<Component,bool?>)AppDomain.CurrentDomain.GetData(key);
        if (query(host) != true || query(original) != false || query(new CustomerKillingEntity()) != false) throw new Exception("host species");
        UpdateMutantRun(host);
        UpdateMutantRun(host);
        UpdateMutantRun(original);
        if (host.anim.speed != .4f || original.anim.speed != 1) throw new Exception("mutant only, once");
        host.attacking = true;
        UpdateMutantRun(host);
        if (host.anim.speed != 1) throw new Exception("attack speed");
        Host = false;
        var a=new CustomerKillingEntity();
        var b=new CustomerKillingEntity();
        b.Object.Id=(1,0);
        a.Spawned(); b.Spawned();
        if (!a.Quiet || !b.Quiet || !a.Proxy) throw new Exception("pending");
        if (query(a) != null || query(b) != null) throw new Exception("unconfirmed species");
        classifications[0]=true;
        classifications[1]=false;
        display[0]=(123,456,false);
        ResolveSpawns();
        if (!a.hit.ignoreRunAwayEvent || a.hit.dontDestroyOnDeath || a.hit.health!=123 || a.hit.maxHealth!=456 ||
            b.hit.ignoreRunAwayEvent || b.hit.health!=100000) throw new Exception("proxy health and death");
        if (!a.Quiet || !b.Native || !b.particles.enabled || b.sound.mute || !b.visuals[0].enabled || b.visuals[2].enabled) throw new Exception("late state");
        if (query(a) != true || query(b) != false) throw new Exception("guest species");
        UpdateMutantRun(a);
        if (a.anim.speed != .4f) throw new Exception("guest mutant run");
        a.anim.transition = true;
        UpdateMutantRun(a);
        if (a.anim.speed != 1) throw new Exception("transition speed");
        a.anim.transition = false;
        a.anim.run = false;
        UpdateMutantRun(a);
        if (a.anim.speed != 1) throw new Exception("non-run animation");
        a.anim.run = true;
        UpdateMutantRun(a);
        ClearMutantRuns();
        if (a.anim.speed != 1) throw new Exception("restore animation");
        Mutant.Unregister();
        if (AppDomain.CurrentDomain.GetData(key) != null) throw new Exception("unload species");
        var unknown = new CustomerKillingEntity();
        unknown.Object.Id=(5,0);
        unknown.Spawned();
        Time.unscaledTime=3.1f;
        ResolveSpawns();
        if (!unknown.Native || unknown.sound.mute || pending.ContainsKey(5)) throw new Exception("lost classification");
        var early = new CustomerKillingEntity();
        early.Spawned();
        if (!early.Quiet || pending.Count!=0 || early.hit.health != 123) throw new Exception("early state");
    }
}
'@
Add-Type -TypeDefinition $test
[SpawnChecks]::Run()
Write-Output 'Spawn checks passed for authority, native encounters and both network arrival orders.'
