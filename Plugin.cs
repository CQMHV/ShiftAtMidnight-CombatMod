// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;
using Il2CppInterop.Runtime;
using Obj = UnityEngine.Object;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Configuration;
using HarmonyLib;
using ModSettingsMenu.Api;
using ShiftAtMidnightLocalizationAPI.Api;

namespace Midnight.Combat;

[BepInPlugin(Id, "CombatMod", "1.2.0")]
[BepInProcess("ShiftAtMidnight.exe")]
[BepInDependency(ShiftAtMidnightLocalizationAPI.PluginInfo.PLUGIN_GUID)]
[BepInDependency("IceBoxStudio.ShiftAtMidnight.ModSettingsMenu")]
public sealed partial class Plugin : BasePlugin
{
    const string Id = "CQMHV.ShiftAtMidnight.CombatMod";
    static ModLocalizer text;
    static string L(string key) => text.GetLocalizedText(key);
    static ConfigEntry<int> bleed, petCombat, bite, mutantChance, scale, friendlyMode, friendlyFixed, friendlyPercent;
    static FriendlyRule roomRule;
    static FriendlyRule Friendly => Host ? new(friendlyMode.Value, friendlyFixed.Value, friendlyPercent.Value) : roomRule;
    static readonly Dictionary<ConfigEntryBase, string> entries = new();
    static BepInEx.Logging.ManualLogSource logger;
    static readonly Harmony hooks = new(Id);
    Driver driver;

    sealed class Number : AcceptableValueBase
    {
        readonly int max;
        public Number(int max) : base(typeof(int)) => this.max = max;
        public override object Clamp(object value) => Math.Clamp((int)value, 0, max);
        public override bool IsValid(object value) => value is int n && n >= 0 && n <= max;
        public override string ToDescriptionString() => $"# 0 - {max}";
    }

    ConfigEntry<int> Setting(string key, int value, int max)
    {
        var entry = Config.Bind("Host", key, value, new ConfigDescription(L(key + "Help"), new Number(max)));
        entries.Add(entry, key);
        text.RegisterConfigDescription(entry, key + "Help");
        return entry;
    }

    static void Title(GameObject __0, ConfigEntryBase __1)
    {
        if (!entries.TryGetValue(__1, out string key)) return;
        var ui = typeof(ModSettingsRegistry).Assembly.GetType("ModSettingsMenu.Runtime.NativeUi", true);
        AccessTools.Method(ui, "SetRowTitle").Invoke(null, new object[] { __0, L(key) });
    }

    static void Reset(GameObject __0, ConfigEntryBase __1)
    {
        if (!entries.ContainsKey(__1)) return;
        ResetButton.Add(__0, L("reset"), () =>
        {
            __1.BoxedValue = __1.DefaultValue;
            __0.GetComponentInChildren<TMPro.TMP_InputField>(true).SetTextWithoutNotify(__1.BoxedValue.ToString());
        });
    }

    static void Patch(Type type, string method, string pre = null, string post = null)
    {
        var original = AccessTools.Method(type, method) ?? throw new MissingMethodException(type.Name, method);
        hooks.Patch(original, pre == null ? null : new HarmonyMethod(typeof(Plugin), pre),
            post == null ? null : new HarmonyMethod(typeof(Plugin), post));
    }

    public override void Load()
    {
        logger = Log;
        text = LocalizationApi.For(Id);
        text.RegisterJson(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "CombatMod.Localization.json"));
        scale = Setting("DownedPercent", 100, 500);
        bleed = Setting("BleedPerSecond", 1, 100);
        petCombat = Setting("PetCombat", 1, 1);
        bite = Setting("PetDamage", Rules.DefaultPetDamage, 1000);
        mutantChance = Setting("MutantChance", 66, 100);
        friendlyMode = Setting("FriendlyMode", 2, 2);
        friendlyFixed = Setting("FriendlyFixed", 30, 1000);
        friendlyPercent = Setting("FriendlyPercent", 50, 500);
        ModSettingsRegistry.Register(Id, new ModSettingsModOptions
        {
            Name = "CombatMod",
            Version = "1.2.0",
            Description = "Host rules for downed players, fighting pets and Mutants."
        });
        try
        {
            Patch(typeof(ModSettingsRegistry).Assembly.GetType("ModSettingsMenu.Runtime.DescriptionLayout", true), "Apply", nameof(Title), nameof(Reset));
            Patch(typeof(NetworkEvents), "Fusion_INetworkRunnerCallbacks_OnReliableDataReceived", nameof(Receive));
            Patch(typeof(PlayerManager), "TakeDamage", nameof(NativeHit));
            Patch(typeof(PlayerManager), "Rpc_TakeDamage", nameof(DamagePlayer), nameof(TraceDamage));
            Patch(typeof(CustomerKillingEntity), "DealDamageToPlayer", nameof(TraceRake));
            Patch(typeof(StoreBrowseBehaviour), "DealDamageToPlayer", nameof(TraceCustomer));
            Patch(typeof(StoreManager), "DealNonLethalDamageToPlayer", nameof(TraceStore));
            Patch(typeof(PlayerManager), "Rpc_CMD_Heal", post: nameof(ShareTreatment));
            Patch(typeof(PlayerManager), "Rpc_CMD_Revive", nameof(AllowRevive));
            Patch(typeof(PlayerManager), "Rpc_Downed", post: nameof(Down));
            Patch(typeof(PlayerManager), "Rpc_Revive", post: nameof(Revived));
            Patch(typeof(Hittable), "Rpc_Die", nameof(Mutate));
            Patch(typeof(Hittable), "SpawnFlesh", nameof(Flesh));
            Patch(typeof(CustomerKillingEntity), "Spawned", nameof(RakeSpawn));
            Patch(typeof(CustomerKillingEntity), "Render", post: nameof(UpdateMutantRun));
            Patch(typeof(CustomerKillingEntity), "OnDisable", nameof(ResetMutantRun));
            Patch(typeof(CustomerKillingEntity), "BeginRunToExitAndFade", nameof(AllowExit));
            Patch(typeof(CustomerKillingEntity), "FindNearestNPC", nameof(FindNpc));
            Patch(typeof(CustomerKillingEntity), "FindNearestPlayer", nameof(AllowNpc));
            Patch(typeof(CustomerKillingEntity), "DealDamageToNPC", nameof(NpcImpact));
            Patch(typeof(CustomerKillingEntity), "FixedUpdateNetwork", nameof(BeforeRake), nameof(AfterRake));
            Patch(typeof(CustomerKillingEntity), "SetTarget", nameof(Target));
            Patch(typeof(Pet), "FixedUpdate", nameof(Wander));
            Patch(typeof(Pet), "EatCurrentFlesh", nameof(BiteImpact));
            Patch(typeof(Pet), "FinishEatingFlesh", nameof(Fed));
            Patch(typeof(Explosion), "PlayExplosion", post: nameof(Blast));
            Patch(typeof(RemoteTrap), "Explosion", post: nameof(RemoteBlast));
            Patch(typeof(ThrownObject), "OnCollisionEnter", nameof(ThrownImpact));
            Patch(typeof(InventoryManager), "MeleeAttack", nameof(AimMelee), nameof(Fire));
            Patch(typeof(InventoryManager), "ShootShotgun", nameof(AimShotgun), nameof(Fire));
            foreach (var method in new[] { "Shoot", "ShootSMG" })
                Patch(typeof(InventoryManager), method, nameof(Aim), nameof(Fire));
            driver = AddComponent<Driver>();
            RegisterPetMotion();
            Mutant.Register();
            Log.LogInfo("CombatMod 1.2.0 ready");
        }
        catch { Unload(); throw; }
    }

    public override bool Unload()
    {
        Mutant.Unregister();
        UnregisterPetMotion();
        if (driver) Obj.Destroy(driver);
        Clear();
        entries.Clear();
        hooks.UnpatchSelf();
        ModSettingsRegistry.Unregister(Id);
        return true;
    }
}

public sealed class Driver(IntPtr ptr) : MonoBehaviour(ptr)
{
    void FixedUpdate() => Plugin.SamplePetFields();
    void Update() => Plugin.UpdateCombat();
    void LateUpdate() => Plugin.AnimatePets();
}
