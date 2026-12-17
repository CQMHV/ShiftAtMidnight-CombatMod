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
    [ThreadStatic] static InventoryManager firing;
    [ThreadStatic] static bool nativePlayerHit;
    static void Aim(InventoryManager __instance)
    {
        meleeIndex = -1;
        nativeShot = 0;
        firing = __instance;
        nativePlayerHit = false;
    }

    static void NativeHit(PlayerManager __instance, ref string __2)
    {
        if (!firing || firing.playerMan == __instance) return;
        nativePlayerHit = true;
        if (nativeShot != 0 || !Live(local) || firing.playerMan != local || !Live(__instance) ||
            !__instance.downed || __instance.dead || !firing.playerShootPoint) return;
        try
        {
            uint victim = IdOf(__instance);
            if (!Host && !display.ContainsKey(victim)) return;
            uint traced = Trace(local, firing.playerShootPoint.forward, meleeIndex >= 0, out var hit);
            nativeShot = ++serial;
            RememberImpact(nativeShot, firing, victim, traced == victim ? hit : default, true);
            // The native damage RPC carries no shooter. Correlate an existing
            // downed hit without sending a second request to deal damage.
            if (!Host) __2 = $"CM/{IdOf(local)}/{nativeShot}/{__2}";
        }
        catch (Exception e) { Warn(e); }
    }

    static void Fire(InventoryManager __instance, System.Reflection.MethodBase __originalMethod)
    {
        bool native = nativePlayerHit;
        firing = null;
        if (native || !Live(local) || local != __instance.playerMan || local.downed || local.dead || !__instance.playerShootPoint) return;
        try
        {
            var point = __instance.playerShootPoint;
            int mode = __originalMethod.Name switch { "MeleeAttack" => 1, "ShootShotgun" => 2, _ => 0 };
            uint id = Trace(local, point.forward, mode == 1, out var hit);
            if (id == 0) return;
            if (Host)
            {
                int number = ++serial;
                RememberImpact(number, __instance, id, hit, false);
                ValidateHit(local, id, mode, point.forward, number);
            }
            else
            {
                var b = Packet(Strike, 40);
                RememberImpact(serial, __instance, id, hit, false);
                BitConverter.TryWriteBytes(b.AsSpan(20), id);
                BitConverter.TryWriteBytes(b.AsSpan(24), mode);
                BitConverter.TryWriteBytes(b.AsSpan(28), point.forward.x);
                BitConverter.TryWriteBytes(b.AsSpan(32), point.forward.y);
                BitConverter.TryWriteBytes(b.AsSpan(36), point.forward.z);
                Send(b);
            }
        }
        catch (Exception e) { Warn(e); }
    }

    // A downed rescue trigger and a pet's collider may be outside the native weapon mask.
    static uint Trace(PlayerManager shooter, Vector3 direction, bool melee, out RaycastHit impact)
    {
        impact = default;
        var inv = shooter.inventoryMan;
        if (!inv || !inv.playerShootPoint) return 0;
        var origin = inv.playerShootPoint.position;
        float nearest = melee ? 3 : 60;
        uint target = 0;
        foreach (var hit in Physics.RaycastAll(origin, direction, nearest, Physics.AllLayers, QueryTriggerInteraction.Collide))
        {
            if (!hit.collider || hit.distance >= nearest || hit.collider.transform.IsChildOf(shooter.transform)) continue;
            var pet = hit.collider.GetComponentInParent<Pet>();
            var player = hit.collider.GetComponentInParent<PlayerManager>();
            uint id = pet ? IdOf(pet) : player && player.downed ? IdOf(player) : 0;
            if (id == 0 && hit.collider.isTrigger) continue;
            nearest = hit.distance;
            target = id;
            impact = hit;
        }
        return target;
    }

    // Only the server computes damage, from a fresh ray and a bounded attack cadence.
    static void ValidateHit(PlayerManager p, uint id, int mode, Vector3 direction, int number)
    {
        if (p.downed || p.dead || !p.inventoryMan || !p.inventoryMan.playerShootPoint || mode < 0 || mode > 2 ||
            !float.IsFinite(direction.sqrMagnitude) || Mathf.Abs(direction.sqrMagnitude - 1) > .02f ||
            Vector3.Dot(p.inventoryMan.playerShootPoint.forward, direction) < .5f ||
            Time.time < lastShot.GetValueOrDefault(IdOf(p)) || id == 0 || id != Trace(p, direction, mode == 1, out _)) return;
        bool pet = pets.TryGetValue(id, out var hp);
        if (!pet && !downed.TryGetValue(id, out hp)) return;
        lastShot[IdOf(p)] = Time.time + (mode == 1 ? .4f : .1f);
        int damage = Rules.FriendlyDamage(mode);
        bool applied = pet ? hp.TakePetHit(damage, PartySize, Time.time, scale.Value)
            : hp.TakeHit(damage, PartySize, Time.time);
        if (applied) ConfirmImpact(p, number, id);
    }
}
