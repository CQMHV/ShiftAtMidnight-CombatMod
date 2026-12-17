// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;
using Il2CppInterop.Runtime;
using Behaviour = UnityEngine.Behaviour;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    [ThreadStatic] static bool converting;

    // Fusion invokes Spawned during SpawnItem, before it returns the new ID.
    // The stock callback switches the whole shop to the Forest Rake lighting.
    static bool RakeSpawn(CustomerKillingEntity __instance)
    {
        var r = __instance;
        if (!r.Object || !r.Runner) return true;
        uint id = r.Object.Id.Raw;
        if (r.HasStateAuthority)
        {
            if (!converting && !turned.ContainsKey(id)) return true;
            turned[id] = r;
            r.NetworkedPosition = r.transform.position;
            r.NetworkedRotation = r.transform.rotation;
            r.IsPositionInitialised = true;
            r.EnableNavigation();
            new Effects(r).Silence();
            return false;
        }
        if (classifications.TryGetValue(id, out bool converted) && !converted) return true;
        r.DisableProxyNavigation();
        var effects = new Effects(r);
        effects.Silence();
        if (converted) ConfigureProxy(r, id);
        else pending[id] = effects;
        return false;
    }

    static void ConfigureCombat(Hittable target, float hp, float max)
    {
        // This prefab has a persistent hit listener that sends it to the exit.
        // Keep the original Hittable damage, death and flesh spawn routines.
        target.ignoreRunAwayEvent = true;
        target.dontDestroyOnDeath = false;
        target.dontPunishForKilling = true;
        target.maxHealth = max;
        target.health = hp;
    }

    static void ConfigureProxy(CustomerKillingEntity entity, uint id)
    {
        var target = entity.GetComponent<Hittable>();
        if (target && !target.die && display.TryGetValue(id, out var life))
            ConfigureCombat(target, life.Hp, life.Max);
    }

    // A proxy may have sent an exit request before its first state packet arrived.
    static bool AllowExit(CustomerKillingEntity __instance) =>
        !__instance.HasStateAuthority || !turned.ContainsKey(__instance.Object.Id.Raw);

    // Mute before the first rendered frame. Only restore components that
    // were active if the host identifies the object as a native encounter.
    sealed class Effects(CustomerKillingEntity entity)
    {
        public readonly CustomerKillingEntity Entity = entity;
        public readonly float Started = Time.unscaledTime;
        readonly List<Behaviour> visuals = new();
        readonly List<ParticleSystemRenderer> particles = new();
        readonly List<AudioSource> sounds = new();
        void Hide(Behaviour c)
        {
            if (!c || !c.enabled) return;
            visuals.Add(c);
            c.enabled = false;
        }
        public void Silence()
        {
            foreach (var sound in Entity.GetComponentsInChildren<AudioSource>(true))
                if (sound && !sound.mute) { sounds.Add(sound); sound.mute = true; }
            foreach (var canvas in Entity.GetComponentsInChildren<Canvas>(true)) Hide(canvas);
            foreach (var light in Entity.GetComponentsInChildren<Light>(true)) Hide(light);
            foreach (var fx in Entity.GetComponentsInChildren<ParticleSystemRenderer>(true))
                if (fx && fx.enabled) { particles.Add(fx); fx.enabled = false; }
        }
        public void Restore()
        {
            foreach (var visual in visuals) if (visual) visual.enabled = true;
            foreach (var fx in particles) if (fx) fx.enabled = true;
            foreach (var sound in sounds) if (sound) sound.mute = false;
        }
    }

    static readonly Dictionary<uint, Effects> pending = new();
    static readonly Dictionary<uint, bool> classifications = new();

    static void ResolveSpawns()
    {
        foreach (var id in pending.Keys.ToArray())
        {
            var view = pending[id];
            if (!Live(view.Entity)) { pending.Remove(id); continue; }
            if (!classifications.TryGetValue(id, out bool converted))
            {
                // A missing host update must not suppress a native encounter forever.
                if (Time.unscaledTime - view.Started < 3f) continue;
                classifications[id] = false;
            }
            pending.Remove(id);
            if (converted) { ConfigureProxy(view.Entity, id); continue; }
            view.Restore();
            view.Entity.Spawned();
        }
    }

    static void Turn(Hittable __instance)
    {
        try
        {
            if (!Host || !Live(__instance) || !__instance.HasStateAuthority) return;
            uint id = IdOf(__instance);
            if (turned.TryGetValue(id, out var dying) && dying)
            {
                dying.CancelInvoke();
                dying.enabled = false;
                Trace($"Converted enemy {id} killed, native flesh drop");
                return;
            }
            TraceDeath(__instance);
            if (chance.Value == 0 || replaced.Contains(id)) return;
            var npc = __instance.GetComponent<StoreBrowseBehaviour>();
            if (!npc || !Rules.CanTurn(npc.isDoppelganger, chance.Value, UnityEngine.Random.Range(0, 100))) return;
            var prefab = store.rakePrefab ? store.rakePrefab.GetComponent<NetworkObject>() : null;
            if (!prefab || !prefab.GetComponent<CustomerKillingEntity>())
            {
                logger.LogWarning("Missing ForestRake prefab, customer " + id);
                return;
            }
            var team = store.playerMans;
            int count = 0;
            float speed = 0;
            for (int i = 0; i < team.Count; i++)
            {
                var player = team[i];
                if (!player) continue;
                count++;
                if (speed == 0 && player.fpsScript)
                    speed = player.fpsScript.walkSpeed;
            }
            if (!float.IsFinite(speed) || speed <= 0)
            {
                logger.LogWarning("Missing player walk speed, customer " + id);
                return;
            }
            var at = npc.transform;
            NetworkObject created;
            converting = true;
            try { created = FusionNetworkManager.Instance.SpawnItem(prefab, at.position, at.rotation, null); }
            finally { converting = false; }
            if (!created)
            {
                logger.LogWarning($"Combat trace f={Time.frameCount} customer={id} spawn failed");
                return;
            }
            var rake = created.GetComponent<CustomerKillingEntity>();
            var target = created.GetComponent<Hittable>();
            if (!rake || !target)
            {
                FusionNetworkManager.Instance.DestroyItem(created.gameObject);
                return;
            }
            turned[created.Id.Raw] = rake;
            float hp = Rules.TurnedHealth(count);
            ConfigureCombat(target, hp, hp);
            replaced.Add(id);
            rake.moveSpeed = speed;
            rake.damageToPlayer = Rules.TurnedDamage;
            rake.attackMoveSpeed = Mathf.Min(speed, rake.attackMoveSpeed);
            if (rake.pathfinder) rake.pathfinder.maxSpeed = speed;
            rake.ClearTarget();
            rake.nextRetargetTime = 0;
            Trace($"Impostor {id} became ForestRake {created.Id.Raw}, speed={speed}, HP={hp}");
        }
        catch (Exception ex) { Warn(ex); }
    }

    static bool Flesh(Hittable __instance) => !Host || !replaced.Contains(IdOf(__instance));
    static bool AllowNpc(CustomerKillingEntity __instance) => !Host || !turned.ContainsKey(IdOf(__instance));
    static bool FindNpc(CustomerKillingEntity __instance, ref bool __result)
    {
        if (AllowNpc(__instance)) return true;
        __result = false;
        return false;
    }
    static bool Target(CustomerKillingEntity __instance, Transform __0, bool __1) =>
        AllowNpc(__instance) || (__1
            ? senses.TryGetValue(IdOf(__instance), out var sense) && sense.Player && sense.Player.transform == __0
            : IsPetTarget(__instance, __0));
}
