param([string] $BepRoot)
$ErrorActionPreference = 'Stop'
$source = Get-Content "$PSScriptRoot/Rules.cs" -Raw
Add-Type -TypeDefinition ($source + @'

public static class CombatChecks
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
    }

    public static void Run()
    {
        Check(Rules.MutantRunSpeed == .4f, "mutant run animation");
        Check(Rules.MutantHealth(1)==380 && Rules.MutantHealth(2)==470 &&
            Rules.MutantHealth(3)==560 && Rules.MutantHealth(4)==650, "Shrieking Doll Lv.1 health scaling");
        Check(Rules.ValidState(36,0) && Rules.ValidState(72,2), "health and rake sections");
        Check(!Rules.ValidState(71,2) && !Rules.ValidState(36,int.MaxValue) && !Rules.ValidState(36,-1), "reject malformed sections");
        foreach (int health in new[] { 100, 150, 200 })
        {
            var hp = new Life(health);
            hp.Tick(.75,false,1);
            hp.Tick(40,true,1);
            hp.Tick(.25,false,1);
            Check(hp.Hp == health-1, "rescue pause preserves partial seconds");
            hp.Tick(health-2,false,1);
            Check(hp.Hp == 1 && !hp.Out, "constant HP per second");
            hp.Tick(1,false,1);
            Check(hp.Out, "expiry");
        }
        var pet = new Life(100);
        pet.Damage(40);
        pet.Eat();
        Check(pet.Hp == 65, "food restores 5% of maximum HP");
        var upgraded = new Life(150);
        upgraded.Damage(10);
        upgraded.Eat();
        Check(upgraded.Hp == 147.5f, "food scales with maximum HP");
        upgraded.Eat();
        Check(upgraded.Hp == 150, "food cannot exceed maximum HP");
        pet.Damage(500);
        pet.Eat();
        Check(pet.Out && pet.Hp == 0, "cannot eat while down");
        pet.Rescue(0);
        Check(pet.Hp == 50, "rescue");
        pet.Tick(20,false,0);
        pet.Damage(float.NaN);
        pet.Damage(-1);
        Check(pet.Hp == 50, "disabled bleed / invalid damage");
        pet.Tick(1,true,1);
        pet.Damage(50);
        Check(pet.Out, "direct damage during rescue");
        var injured = new Life(150);
        Check(injured.TakePetHit(180,2,1,50) && injured.Out && !injured.Eliminated &&
            injured.PetDisplay == (75f,75f,true), "separate downed pool and no overflow");
        Check(!injured.TakePetHit(30,2,1.05,50), "shared cooldown across downing");
        injured.Downed.Tick(1.5,false,2);
        injured.Downed.Tick(5,true,2);
        Check(injured.Downed.Hp==73 && injured.TakePetHit(30,2,2,50) && injured.Downed.Hp==43,
            "rescue pauses bleeding but not damage");
        injured.Downed.Tick(.5,false,2);
        Check(injured.Downed.Hp==41, "bleeding resumes after interrupted rescue");
        injured.Recover(60); injured.Eat(); injured.ShareTreatment(30);
        Check(injured.Out && injured.Downed.Hp==41, "healing cannot recover a downed pet");
        injured.Rescue(61);
        Check(!injured.Out && injured.PetDisplay==(75f,150f,false), "rescue returns half normal health");
        injured.TakePetHit(100,2,62,100);
        Check(injured.Downed.Hp==150, "fresh downed pool on second fall");
        injured.TakePetHit(Rules.BlastDamage(1,4,150,50),2,64,100);
        injured.Rescue(65);
        Check(injured.Eliminated && !injured.TakePetHit(10,2,66,100) && !injured.PetDisplay.PetDown, "blast eliminates, no rescue");
        var solo=new Life(100);
        solo.TakePetHit(200,1,1,100);
        solo.TakePetHit(30,1,2,100);
        Check(solo.Downed.Hp==82,"solo multiplier applied once");
        solo.Downed.Tick(82,false,1);
        Check(solo.Eliminated, "bleed out");
        var disabled=new Life(100);
        disabled.TakePetHit(100,2,1,0);
        Check(disabled.PetDisplay.PetDown && disabled.Downed==null && !disabled.Eliminated,"disabled downed HP");
        disabled.Rescue(2);
        Check(disabled.Hp==50,"rescue with bleeding disabled");
        var owned = new Life(100);
        owned.MatchMaximum(150);
        Check(owned.Hp==150 && owned.Max==150, "maximum health");
        owned.TakeHit(60,2,10);
        Check(!owned.TakeHit(20,2,10.05) && owned.Hp==90, "hit cooldown");
        owned.Recover(14.99);
        owned.ShareTreatment(1);
        Check(owned.Hp==90, "separate passive recovery");
        owned.Recover(15);
        owned.Recover(15.59);
        Check(owned.Hp==91, "five second delay");
        owned.Recover(15.6);
        Check(owned.Hp==92, "passive recovery interval");
        owned.TakeHit(2,2,16);
        owned.Recover(20);
        Check(owned.Hp==90, "damage restarts delay");
        owned.Recover(60);
        Check(owned.Hp==105, "70 percent threshold");
        owned.ShareTreatment(30);
        Check(owned.Hp==135, "owner treatment");
        owned.ShareTreatment(5000);
        Check(owned.Hp==150, "healing capped");
        owned.TakeHit(500,2,70);
        owned.Recover(100);
        owned.ShareTreatment(30);
        owned.MatchMaximum(200);
        Check(owned.Out, "no passive or shared revival");
        Check(Rules.PlayerDamage(Rules.MutantDamage,1)==6 && Rules.PlayerDamage(Rules.MutantDamage,2)==10, "mutant");
        Check(Rules.BlastDamage(2,6,60,20)==60 && Rules.BlastDamage(3,6,60,20)==20 &&
            Rules.BlastDamage(6,6,60,20)==0, "explosion ranges");
        var fresh = new Life(100);
        fresh.StartHitCooldown(1);
        Check(!fresh.TakeResolvedHit(10,1.05) && fresh.TakeResolvedHit(10,1.11) &&
            !fresh.TakeHit(20,2,1.12) && fresh.Hp==90, "downing and both hit paths share cooldown");
        Check(Rules.RemoteBlast(3.49f,7)==100 && Rules.RemoteBlast(3.5f,7)==40 &&
            Rules.RemoteBlast(7,7)==0 && Rules.RemoteBlast(5,8)==40, "remote trap ranges");
        var rule = new FriendlyRule(2,30,50);
        Check(rule.Valid && !new FriendlyRule(3,30,50).Valid && new FriendlyRule(0,60,80).Damage(15)==30 &&
            new FriendlyRule(1,35,80).Damage(15)==35 && new FriendlyRule(2,35,80).Damage(50)==40, "friendly modes");
        Check(Rules.GunRange==100 && Rules.MeleeRange==3 && Rules.StrikeDelay(1,50)==.27f &&
            Rules.StrikeDelay(1,150)==.45f && Rules.StrikeDelay(1,80)==.45f, "stock weapon limits");
        Check(rule.WeaponHit(2,15)==10 && rule.WeaponHit(0,15)==7.5f, "shotgun vs SMG");
        Check(rule.Damage(50)==25 && rule.Damage(80)==40 && rule.Damage(150)==75 &&
            rule.Damage(15)==7.5f && rule.Damage(0)==0, "half weapon damage");
        Check(Rules.ValidStrike(0,15) && Rules.ValidStrike(0,50) && Rules.ValidStrike(1,50) &&
            Rules.ValidStrike(1,80) && Rules.ValidStrike(1,150) && Rules.ValidStrike(2,15) &&
            !Rules.ValidStrike(2,105) && !Rules.ValidStrike(0,float.NaN) && !Rules.ValidStrike(1,-10) &&
            !Rules.ValidStrike(3,50), "remote weapon base damage");
        foreach (var type in Enum.GetValues<Kind>())
        {
            Check(Rules.CanAttack(Kind.Pet,type) == (type == Kind.Mutant || type == Kind.Monster), "pet target");
            Check(Rules.CanAttack(Kind.Monster,type) == (type == Kind.Player), "ordinary enemies ignore pets");
            Check(Rules.CanAttack(Kind.Mutant,type) == (type == Kind.Player || type == Kind.Pet), "mutant target");
        }
        Check(!Rules.CanAttack(Kind.Mutant,Kind.Player,true) && !Rules.CanAttack(Kind.Monster,Kind.Player,true), "no aggro");
        for (int i=0;i<100;i++)
        {
            Check(!Rules.CanMutate(false,100,i), "human");
            Check(Rules.CanMutate(true,100,i) && !Rules.CanMutate(true,0,i), "impostor");
        }
    }
}
'@)
[Midnight.Combat.CombatChecks]::Run()
Write-Output 'Health, rescue, attack rules and conversion probabilities passed.'
$bin = "$PSScriptRoot/bin/Release/net6.0"
$json = Get-Content "$PSScriptRoot/CombatMod.Localization.json" -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
$keys = 'reset','down','out','help','DownedPercent','BleedPerSecond','PetCombat','PetDamage','MutantChance','FriendlyMode','FriendlyFixed','FriendlyPercent'
$keys += $keys[4..11] | ForEach-Object { $_ + 'Help' }
foreach ($lang in 'ENGLISH','FRENCH','RUSSIAN','GERMAN','SPANISH','JAPANESE','SIMPLIFIED CHINESE','TRADITIONAL CHINESE','BR PORTUGESE') {
    foreach ($key in $keys) {
        if ([string]::IsNullOrWhiteSpace($json[$lang][$key])) { throw "Missing $lang/$key" }
    }
}
Write-Output "9 languages validated."
$version = ([xml](Get-Content "$PSScriptRoot/CombatMod.csproj" -Raw)).Project.PropertyGroup.Version
$src = Get-Content "$PSScriptRoot/Plugin.cs" -Raw
foreach ($expected in @('BepInPlugin(Id, "CombatMod", "{0}")','Version = "{0}"','CombatMod {0} ready')) {
    if (!$src.Contains(($expected -f $version))) { throw "Plugin.cs version mismatch for $expected" }
}
if (!$BepRoot) { return }
Add-Type -Path "$BepRoot/core/Mono.Cecil.dll"
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$BepRoot/interop/Assembly-CSharp.dll")
$fusion = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$BepRoot/interop/Fusion.Runtime.dll")
$plugin = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$bin/CombatMod.dll")
$main = $plugin.MainModule.GetType("Midnight.Combat.Plugin")
$hooks = @{}
foreach ($m in [regex]::Matches($src,'Patch\(typeof\((\w+)\),\s*"([^"]+)"')) {
    $class = $m.Groups[1].Value
    $method = $m.Groups[2].Value
    $hooks["$class.$method"] = $class
}
foreach ($method in 'Shoot','ShootShotgun','ShootSMG') { $hooks["InventoryManager.$method"]='InventoryManager' }
foreach ($key in $hooks.Keys) {
    $class = $hooks[$key]
    $method = $key.Split('.')[-1]
    $t = if ($class -eq 'NetworkEvents') { $fusion.MainModule.GetType('Fusion.NetworkEvents') } else { $game.MainModule.GetType($class) }
    if (@($t.Methods | Where-Object Name -eq $method).Count -ne 1) { throw "Invalid target $key" }
}
if ($hooks.Count -lt 27) { throw 'Incomplete hook check' }
foreach ($target in 'InventoryManager.MeleeAttack','PlayerManager.TakeDamage','PlayerManager.Rpc_TakeDamage','PlayerManager.Rpc_CMD_Heal','Pet.EatCurrentFlesh','Pet.FinishEatingFlesh','CustomerKillingEntity.Spawned','CustomerKillingEntity.Render','CustomerKillingEntity.OnDisable','CustomerKillingEntity.FindNearestPlayer','CustomerKillingEntity.BeginRunToExitAndFade','CustomerKillingEntity.DealDamageToPlayer','StoreBrowseBehaviour.DealDamageToPlayer','StoreManager.DealNonLethalDamageToPlayer') {
    if (!$hooks.ContainsKey($target)) { throw "Missing hook $target" }
}
foreach ($type in 'InventoryManager','PlayerManager') {
    $methods=$game.MainModule.GetType($type).Methods
    foreach ($method in $methods | Where-Object Name -in 'MeleeAttack','Shoot','ShootShotgun','ShootSMG','TakeDamage','Rpc_TakeDamage') {
        if ($method.Parameters[0].ParameterType.FullName -ne 'System.Single') { throw "Unexpected damage type $method" }
        if ($method.Name -eq 'MeleeAttack' -and $method.Parameters[1].ParameterType.FullName -ne 'System.Int32') { throw 'Unexpected melee effect index' }
        if ($type -eq 'PlayerManager' -and $method.Parameters[2].ParameterType.FullName -ne 'System.String') { throw 'Unexpected damage source type' }
    }
}
foreach ($observer in 'TraceCustomer','TraceRake','TraceStore','TraceDamage') {
    $fn = $main.Methods | Where-Object Name -eq $observer
    if ($fn.ReturnType.FullName -ne 'System.Void' -or ($fn.Parameters | Where-Object { $_.ParameterType.IsByReference })) { throw "Observer must not alter attacks $observer" }
}
if (!$main -or $plugin.Name.Version.ToString() -ne "$version.0") { throw 'Unexpected plugin artifact' }
Write-Output "$($hooks.Count) game/Fusion patch targets validated against local interop."
