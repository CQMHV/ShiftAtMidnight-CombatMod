// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    // Only observe existing impacts. Never give a pet a trap activator or a player tag.
    static void ThrownImpact(ThrownObject __instance, Collision __0)
    {
        if (!Host || !Live(__instance) || !__instance.HasStateAuthority || !__instance.dealDamageToPlayer ||
            __instance.makesPlayerStuck || (__instance.alreadyHitSomething && __instance.onlyDamageOnce)) return;
        var pet = __0.gameObject.GetComponent<Pet>();
        if (!Live(pet) || !pet.HasStateAuthority || !pets.TryGetValue(IdOf(pet), out var hp)) return;
        // OnCollisionEnter subtracts ten from both values before a repeat impact.
        float damage = __instance.damageWhenHitPlayer;
        if (__instance.alreadyHitSomething && __instance.damage > 0) damage -= 10;
        hp.TakePetHit(damage, PartySize, Time.time, scale.Value);
    }

    internal static void SamplePetFields()
    {
        if (!Host || pets.Count == 0 || !Live(local)) return;
        try
        {
            foreach (var (id, hp) in pets)
            {
                if (hp.Eliminated || !animals.TryGetValue(id, out var pet) || !Live(pet) || !pet.HasStateAuthority) continue;
                int flames = 0;
                bool stunned = false;
                foreach (var area in Physics.OverlapSphere(pet.transform.position, .1f, local.statusEffectMask.value,
                    QueryTriggerInteraction.UseGlobal))
                {
                    if (!area) continue;
                    if (area.CompareTag("Fire")) flames++;
                    if (area.CompareTag("Stun")) stunned = true;
                }
                hp.Exposure(flames, stunned, Time.fixedDeltaTime, PartySize, Time.time, scale.Value);
            }
        }
        catch (Exception ex) { Warn(ex); }
    }

    // Undo only our own multiplier before the next chase or wander decision.
    static readonly Dictionary<uint, (Pet Pet, float Speed)> slowed = new();

    static void RestoreFieldSpeed(uint id)
    {
        if (!slowed.Remove(id, out var entry) || !entry.Pet || !entry.Pet.pathfinder) return;
        var path = entry.Pet.pathfinder;
        if (path.maxSpeed == entry.Speed * .1f) path.maxSpeed = entry.Speed;
    }

    static void RestoreFieldSpeeds()
    {
        foreach (var id in slowed.Keys) RestoreFieldSpeed(id);
    }

    static void ApplyFieldSpeeds()
    {
        foreach (var (id, hp) in pets)
        {
            if (!hp.Stunned || hp.Out || !animals.TryGetValue(id, out var pet) || !Live(pet) ||
                !pet.HasStateAuthority || !pet.pathfinder) continue;
            slowed[id] = (pet, pet.pathfinder.maxSpeed);
            pet.pathfinder.maxSpeed *= .1f;
        }
    }
}
