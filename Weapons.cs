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
                var b = Packet(Strike, StrikeBytes);
                RememberImpact(serial, __instance, id, hit, false);
                BitConverter.TryWriteBytes(b.AsSpan(20), id);
                BitConverter.TryWriteBytes(b.AsSpan(24), mode);
                WriteVector(b, 28, point.position);
                WriteVector(b, 40, hit.point);
                var pet = hit.collider.GetComponentInParent<Pet>();
                WriteVector(b, 52, pet ? pet.transform.position : default);
                Send(b);
                Trace($"strike sent seq={serial} target={id} mode={mode}");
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
        return TraceFrom(shooter, inv.playerShootPoint.position, direction, melee, out impact);
    }

    static uint TraceFrom(PlayerManager shooter, Vector3 origin, Vector3 direction, bool melee, out RaycastHit impact)
    {
        impact = default;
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

    // The guest's first-person gun transform is not authoritative on the host.
    const int StrikeBytes = 64;
    static readonly Dictionary<uint, int> lastStrike = new();

    static void WriteVector(byte[] b, int offset, Vector3 v)
    {
        BitConverter.TryWriteBytes(b.AsSpan(offset), v.x);
        BitConverter.TryWriteBytes(b.AsSpan(offset + 4), v.y);
        BitConverter.TryWriteBytes(b.AsSpan(offset + 8), v.z);
    }

    static Vector3 ReadVector(byte[] b, int offset) => new(BitConverter.ToSingle(b, offset),
        BitConverter.ToSingle(b, offset + 4), BitConverter.ToSingle(b, offset + 8));

    static string RemoteStrike(PlayerManager p, byte[] b, int number)
    {
        uint shooter = IdOf(p), id = BitConverter.ToUInt32(b, 20);
        int mode = BitConverter.ToInt32(b, 24);
        if (number <= lastStrike.GetValueOrDefault(shooter)) return "duplicate";
        lastStrike[shooter] = number;
        if (p.downed || p.dead || mode < 0 || mode > 2 || id == 0 ||
            Time.time < lastShot.GetValueOrDefault(shooter)) return "unavailable";
        bool pet = pets.ContainsKey(id);
        if (!pet && !downed.ContainsKey(id)) return "unknown target";
        var origin = ReadVector(b, 28);
        var end = ReadVector(b, 40);
        var anchor = p.transform.position + Vector3.up;
        var offset = origin - anchor;
        if (!(offset.sqrMagnitude <= 1.5f * 1.5f)) return "origin";
        var ray = end - origin;
        float range = mode == 1 ? 3 : 60;
        if (!(ray.sqrMagnitude > 0 && ray.sqrMagnitude <= range * range)) return "range";
        foreach (var hit in Physics.RaycastAll(anchor, offset.normalized, offset.magnitude,
            Physics.AllLayers, QueryTriggerInteraction.Ignore))
            if (hit.collider && !hit.collider.transform.IsChildOf(p.transform)) return "blocked origin";

        uint first = TraceFrom(p, origin, ray.normalized, mode == 1, out var contact);
        if (first != id)
        {
            // Allow up to 150 ms of pet movement at chase speed. Never bend a shot
            // around cover or through another target. Recheck the corrected ray.
            if (!pet || !animals.TryGetValue(id, out var animal) || !Live(animal) ||
                (contact.collider && contact.distance < ray.magnitude)) return "blocked or missed";
            var motion = animal.transform.position - ReadVector(b, 52);
            if (!(motion.sqrMagnitude <= 1.05f * 1.05f)) return "pet displacement";
            if (TraceFrom(p, origin, (ray + motion).normalized, mode == 1, out _) != id) return "miss";
        }
        return ApplyStrike(p, id, mode, number) ? "accepted" : "no damage";
    }

    static void ValidateHit(PlayerManager p, uint id, int mode, Vector3 direction, int number)
    {
        if (p.downed || p.dead || !p.inventoryMan || !p.inventoryMan.playerShootPoint || mode < 0 || mode > 2 ||
            !float.IsFinite(direction.sqrMagnitude) || Mathf.Abs(direction.sqrMagnitude - 1) > .02f ||
            Vector3.Dot(p.inventoryMan.playerShootPoint.forward, direction) < .5f ||
            Time.time < lastShot.GetValueOrDefault(IdOf(p)) || id == 0 || id != Trace(p, direction, mode == 1, out _)) return;
        ApplyStrike(p, id, mode, number);
    }

    static bool ApplyStrike(PlayerManager p, uint id, int mode, int number)
    {
        bool pet = pets.TryGetValue(id, out var hp);
        if (!pet && !downed.TryGetValue(id, out hp)) return false;
        lastShot[IdOf(p)] = Time.time + (mode == 1 ? .4f : .1f);
        int damage = Rules.FriendlyDamage(mode);
        bool applied = pet ? hp.TakePetHit(damage, PartySize, Time.time, scale.Value)
            : hp.TakeHit(damage, PartySize, Time.time);
        if (applied) ConfirmImpact(p, number, id);
        return applied;
    }
}
