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
        firing = __instance;
        nativePlayerHit = false;
    }

    static void NativeHit(PlayerManager __instance)
    {
        if (firing && firing.playerMan != __instance) nativePlayerHit = true;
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
            uint id = Trace(local, point.forward, mode == 1);
            if (id == 0) return;
            if (Host) ValidateHit(local, id, mode, point.forward);
            else
            {
                var b = Packet(Strike, 40);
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
    static uint Trace(PlayerManager shooter, Vector3 direction, bool melee)
    {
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
        }
        return target;
    }

    // Only the server computes damage, from a fresh ray and a bounded attack cadence.
    static void ValidateHit(PlayerManager p, uint id, int mode, Vector3 direction)
    {
        if (p.downed || p.dead || !p.inventoryMan || !p.inventoryMan.playerShootPoint || mode < 0 || mode > 2 ||
            !float.IsFinite(direction.sqrMagnitude) || Mathf.Abs(direction.sqrMagnitude - 1) > .02f ||
            Vector3.Dot(p.inventoryMan.playerShootPoint.forward, direction) < .5f ||
            Time.time < lastShot.GetValueOrDefault(IdOf(p)) || id == 0 || id != Trace(p, direction, mode == 1)) return;
        if (!pets.TryGetValue(id, out var hp) && !downed.TryGetValue(id, out hp)) return;
        lastShot[IdOf(p)] = Time.time + (mode == 1 ? .4f : .1f);
        hp.TakeHit(Rules.FriendlyDamage(mode), PartySize, Time.time);
    }
}
