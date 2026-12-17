// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;
using Obj = UnityEngine.Object;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    // Only the shooter holds the effect references and the local raycast result.
    sealed class Impact(uint victim, float created, GameObject marker, GameObject particle,
        Vector3 point, Vector3 normal)
    {
        public readonly uint Victim = victim;
        public readonly float Created = created;
        public readonly GameObject Marker = marker, Particle = particle;
        public readonly Vector3 Point = point, Normal = normal;
    }
    static readonly Dictionary<int, Impact> shots = new();
    [ThreadStatic] static int meleeIndex;
    [ThreadStatic] static int nativeShot;

    static void AimMelee(InventoryManager __instance, float __0, int __1)
    {
        Aim(__instance, __0);
        meleeIndex = __1;
    }

    static void RememberImpact(int number, InventoryManager inv, uint victim, RaycastHit hit, bool native)
    {
        // Missing effect assets must never prevent the damage request.
        try { CaptureImpact(number, inv, victim, hit, native); }
        catch (Exception e) { Warn(e); }
    }

    static void CaptureImpact(int number, InventoryManager inv, uint victim, RaycastHit hit, bool native)
    {
        var marker = inv.hitMarker;
        GameObject particle = null;
        if (hit.collider)
        {
            // A normal world hit already spawns an impact through the weapon's
            // shootable mask. Player hits take a separate branch without one.
            int layer = 1 << hit.collider.gameObject.layer;
            bool stockParticle = !native && (inv.shootable.value & layer) != 0 &&
                (!hit.collider.isTrigger || Physics.queriesHitTriggers);
            if (!stockParticle)
            {
                if (meleeIndex < 0) particle = inv.hitParticle;
                else
                {
                    var choices = inv.meleeHitParticles;
                    if (choices != null && meleeIndex < choices.Length) particle = choices[meleeIndex];
                }
            }
        }
        shots[number] = new(victim, Time.unscaledTime, marker, particle, hit.point, hit.normal);
    }

    static void ExpireShots()
    {
        if (shots.Count == 0) return;
        float now = Time.unscaledTime;
        foreach (var pair in shots)
            if (now - pair.Value.Created > 3) shots.Remove(pair.Key);
    }

    static void PlayImpact(int number, uint victim)
    {
        if (!shots.TryGetValue(number, out var hit) || hit.Victim != victim) return;
        shots.Remove(number);
        if (Time.unscaledTime - hit.Created > 3) return;
        if (hit.Marker)
        {
            hit.Marker.SetActive(false);
            hit.Marker.SetActive(true);
        }
        if (hit.Particle && hit.Normal.sqrMagnitude > 0)
            Obj.Instantiate(hit.Particle, hit.Point, Quaternion.LookRotation(hit.Normal));
    }

    static void ConfirmImpact(PlayerManager shooter, int number, uint victim)
    {
        if (!Host || !Live(shooter)) return;
        if (shooter == local) { PlayImpact(number, victim); return; }
        var peer = shooter.Object.InputAuthority;
        if (!peer.IsRealPlayer || !peers.Contains(peer.PlayerId)) return;
        var b = Packet(Confirmed, 32);
        BitConverter.TryWriteBytes(b.AsSpan(20), IdOf(shooter));
        BitConverter.TryWriteBytes(b.AsSpan(24), number);
        BitConverter.TryWriteBytes(b.AsSpan(28), victim);
        Send(b, peer);
    }
}
