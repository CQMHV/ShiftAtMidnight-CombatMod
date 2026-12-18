// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;
using Il2CppInterop.Runtime;
using Obj = UnityEngine.Object;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    static StoreManager store;
    static NetworkRunner runner;
    static bool Host => runner && runner.IsRunning && runner.IsServer;
    static bool Live(NetworkBehaviour obj) => obj && obj.Object && obj.Object.IsValid && obj.Runner == runner;
    static uint IdOf(NetworkBehaviour obj) => Live(obj) ? obj.Object.Id.Raw : 0;
    static readonly Dictionary<uint, Life> downed = new(), pets = new();
    static readonly Dictionary<uint, (float Hp, float Max, bool PetDown)> display = new();
    static readonly Dictionary<uint, PlayerManager> players = new();
    static readonly Dictionary<uint, Pet> animals = new();
    static readonly Dictionary<uint, CustomerKillingEntity> mutants = new();
    static readonly HashSet<uint> replaced = new();
    static readonly Dictionary<uint, (GameObject collider, bool active, FPSController fps, float speed)> locked = new();
    static int shift;
    static bool initialized;
    static float nextScan, lastTick, nextWarning;
    static PlayerManager local;
    static IEnumerable<T> All<T>() where T : Component
    {
        foreach (var obj in Obj.FindObjectsByType(Il2CppType.Of<T>(), FindObjectsSortMode.None))
            yield return obj.Cast<T>();
    }

    static void Clear()
    {
        ResetHud();
        ReleasePets();
        foreach (var id in locked.Keys.ToArray()) Unlock(id);
        Detach();
        downed.Clear(); since.Clear(); pets.Clear(); display.Clear(); players.Clear(); animals.Clear();
        replaced.Clear(); mutants.Clear(); senses.Clear(); ClearMutantRuns();
        classifications.Clear();
        foreach (var id in pending.Keys.ToArray())
            if (!pending[id].Entity || !pending[id].Entity.Object || !pending[id].Entity.Object.IsValid)
                pending.Remove(id);
        initialized = false;
        runner = null; store = null; local = null;
        nextScan = lastTick = 0;
    }

    static void Warn(Exception ex)
    {
        if (Time.realtimeSinceStartup < nextWarning) return;
        nextWarning = Time.realtimeSinceStartup + 5;
        logger.LogError(ex);
    }

    internal static void UpdateCombat()
    {
        try
        {
            RestorePetTransforms();
            var s = StoreManager.Instance;
            if (!s || !s.Object || !s.Object.IsValid || !s.Runner || !s.Runner.IsRunning)
            {
                if (runner != null || initialized) Clear();
                return;
            }
            if (!store || s != store || s.Runner != runner || !events)
            {
                Clear();
                store = s;
                runner = s.Runner;
                Attach();
                logger.LogInfo("Combat session, authority=" + Host);
            }
            var day = CurrentDayManager.Instance;
            if (day && day.alreadySetUpDay && !day._waitingOnNetworkSpawn)
            {
                if (initialized && shift != day.curDay) NewShift();
                shift = day.curDay;
                initialized = true;
            }
            float now = Time.time;
            if (now >= nextScan)
            {
                nextScan = now + .35f;
                Scan();
            }
            if (Host && now - lastTick >= .1f)
            {
                lastTick = now;
                foreach (var pair in players)
                {
                    var p = pair.Value;
                    if (!Live(p)) continue;
                    if (p.downed && !p.dead && (scale.Value > 0 || Out(pair.Key)))
                    {
                        Down(p);
                        uint id = pair.Key;
                        if (downed.TryGetValue(id, out var life))
                        {
                            life.Tick(now - since[id], p.pauseDownedTimer, bleed.Value);
                            since[id] = now;
                        }
                    }
                    else RemoveDown(pair.Key);
                }
                RestoreFieldSpeeds();
                Fight(now);
                ApplyFieldSpeeds();
                Publish();
            }
            foreach (var pair in players)
            {
                if (!Live(pair.Value)) continue;
                if (pair.Value.downed && Out(pair.Key)) Lock(pair.Key, pair.Value);
                else Unlock(pair.Key);
            }
            UpdateBodies();
            UpdatePetMotion();
            UpdateHud();
            NetworkTick();
            if (!Host && pending.Count > 0) ResolveSpawns();
        }
        catch (Exception e) { Warn(e); }
    }

    static readonly Dictionary<uint, float> since = new();
    static void Scan()
    {
        players.Clear(); animals.Clear(); local = null;
        foreach (var p in All<PlayerManager>())
        {
            if (!Live(p)) continue;
            players[IdOf(p)] = p;
            if (p.HasInputAuthority) local = p;
        }
        foreach (var p in All<Pet>())
        {
            if (!Live(p) || !p.isActiveAndEnabled) continue;
            uint id = IdOf(p);
            animals[id] = p;
            if (Host && petCombat.Value != 0)
            {
                var owner = Owner(id, p);
                float max = Live(owner) ? owner.maxHealth : SaveManager.Instance ? SaveManager.Instance.maxHealth : 0;
                if (max <= 0 || !float.IsFinite(max)) continue;
                if (pets.TryGetValue(id, out var life)) life.MatchMaximum(max);
                else pets[id] = new Life(max);
            }
        }
        IdentifyPersonalPet();
        if (!Host) return;
        foreach (var id in downed.Keys.Where(i => !players.ContainsKey(i)).ToArray()) RemoveDown(id);
        foreach (var id in pets.Keys.Where(i => !animals.ContainsKey(i) || petCombat.Value == 0).ToArray()) RemovePet(id);
        foreach (var id in mutants.Keys.Where(i => !Live(mutants[i])).ToArray())
        {
            mutants.Remove(id);
            senses.Remove(id);
            petAttacks.Remove(id);
        }
        ScanEnemies();
    }

    static void NewShift()
    {
        shots.Clear();
        var revive = players.Where(x => Out(x.Key)).Select(x => x.Value).ToArray();
        foreach (var id in locked.Keys.ToArray()) Unlock(id);
        display.Clear(); downed.Clear(); since.Clear(); replaced.Clear();
        personalPet = 0;
        labels.Clear();
        ReleasePets(); pets.Clear();
        if (Host)
        {
            foreach (var p in revive)
                if (Live(p) && p.downed && !p.dead) p.Revive();
            foreach (var monster in mutants.Values)
                if (Live(monster)) FusionNetworkManager.Instance.DestroyItem(monster.gameObject);
        }
        mutants.Clear(); senses.Clear(); ClearMutantRuns();
        nextScan = 0;
    }

    static void Down(PlayerManager __instance)
    {
        if (!Host || !Live(__instance) || !__instance.HasStateAuthority || scale.Value == 0 || __instance.dead) return;
        uint id = IdOf(__instance);
        if (downed.ContainsKey(id)) return;
        downed[id] = new Life(__instance.maxHealth * scale.Value / 100f);
        downed[id].StartHitCooldown(Time.time);
        since[id] = Time.time;
        logger.LogInfo($"Downed {id}, HP {downed[id].Hp}");
    }

    static bool Out(uint id) => Host ? downed.TryGetValue(id, out var life) && life.Out :
        display.TryGetValue(id, out var value) && value.Hp <= 0;

    // Keep the network downed flag for spectating, AI and team-wipe checks.
    // Native Rpc_Die also schedules the end of the game.
    static void Lock(uint id, PlayerManager p)
    {
        if (locked.ContainsKey(id)) return;
        var obj = p.downCollider;
        var fps = p.fpsScript;
        locked[id] = (obj, obj && obj.activeSelf, fps, fps ? fps.downedSpeed : 0);
        if (fps) fps.downedSpeed = 0;
        if (obj && obj != p.gameObject) obj.SetActive(false);
        logger.LogInfo($"Player {id} out until next shift");
    }

    static void Unlock(uint id)
    {
        if (!locked.Remove(id, out var item)) return;
        if (item.fps) item.fps.downedSpeed = item.speed;
        if (item.collider && players.TryGetValue(id, out var player)
            && Live(player) && player.downed) item.collider.SetActive(item.active);
    }

    static void RemoveDown(uint id)
    {
        downed.Remove(id); since.Remove(id); display.Remove(id); Unlock(id);
    }
    static void Revived(PlayerManager __instance) => RemoveDown(IdOf(__instance));
    static bool AllowRevive(PlayerManager __instance) => !Host || !Out(IdOf(__instance));

    static bool DamagePlayer(PlayerManager __instance, float __0, ref string __2, out float __state)
    {
        __state = BeforeDamage(__instance);
        PlayerManager shooter = null;
        int number = 0;
        if (Host && __2 != null && __2.StartsWith("CM/", StringComparison.Ordinal))
        {
            var fields = __2.Split('/', 4);
            if (fields.Length == 4 && uint.TryParse(fields[1], out uint source) && int.TryParse(fields[2], out number))
            {
                __2 = fields[3];
                players.TryGetValue(source, out shooter);
            }
        }
        else if (Host && firing && nativeShot != 0)
        {
            shooter = local;
            number = nativeShot;
        }
        if (!Host || !Live(__instance) || !__instance.downed || __instance.dead) return true;
        Down(__instance);
        if (!downed.TryGetValue(IdOf(__instance), out var life)) return true;
        float before = life.Hp;
        life.TakeResolvedHit(__0, Time.time);
        if (life.Hp < before && shooter)
        {
            try { ConfirmImpact(shooter, number, IdOf(__instance)); }
            catch (Exception e) { Warn(e); }
        }
        return false;
    }
}
