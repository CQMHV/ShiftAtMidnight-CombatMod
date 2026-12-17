// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    const float DetectionThreshold = 1.9f;

    static bool Available(PlayerManager p) =>
        Live(p) && p.isActiveAndEnabled && !p.dead && !p.downed && !p.insideVent;

    // Converted rakes have no slot in PlayerManager.enemiesList. Keep the doll's
    // detection cadence and increments per observer, without changing the HUD.
    sealed class Sight
    {
        public float Next;
        public Transform Patrol;
        public float PatrolUntil;
        public PlayerManager Player;
        public Pet LockedPet;
        public readonly Dictionary<uint, Pet> Attackers = new();
        public readonly Dictionary<uint, float> Meter = new();
    }

    static readonly Dictionary<uint, Sight> senses = new();
    const float VisionRange = 15f;
    static Sight SightFor(uint id)
    {
        if (!senses.TryGetValue(id, out var sight)) senses[id] = sight = new();
        return sight;
    }

    static void GuardRake(CustomerKillingEntity __instance)
    {
        var r = __instance;
        if (!Host || !Live(r) || !r.HasStateAuthority || r.runningToExit) return;
        uint id = IdOf(r);
        if (!turned.ContainsKey(id)) return;
        var sight = SightFor(id);
        if (Time.time < sight.Next) return;
        sight.Next = Time.time + .2f;
        float best = VisionRange;
        PlayerManager selected = null;
        foreach (var pair in players)
        {
            var p = pair.Value;
            if (!Available(p))
            {
                sight.Meter.Remove(pair.Key);
                continue;
            }
            float distance = Vector3.Distance(r.transform.position, p.transform.position);
            bool seen = distance < VisionRange && ClearPath(r, p);
            float meter = Math.Clamp(sight.Meter.GetValueOrDefault(pair.Key) + (seen ? .3f : -.2f), 0, DetectionThreshold);
            sight.Meter[pair.Key] = meter;
            if (!seen || distance >= best || (meter < DetectionThreshold && p.timeSpentOutside < DetectionThreshold)) continue;
            best = distance;
            selected = p;
        }
        // A player interrupts pursuit without erasing the pet lock. Keep
        // pruning downed attackers even during a player chase or a swing.
        uint chosen = 0;
        Pet pet = null;
        float nearest = float.PositiveInfinity;
        foreach (var (petId, candidate) in sight.Attackers)
        {
            if (!pets.TryGetValue(petId, out var life) || life.Out || !Live(candidate) ||
                !animals.TryGetValue(petId, out var current) || current != candidate)
            {
                sight.Attackers.Remove(petId);
                continue;
            }
            if (pet && pet == sight.LockedPet) continue;
            float distance = Vector3.Distance(r.transform.position, candidate.transform.position);
            if (candidate != sight.LockedPet && distance >= nearest) continue;
            nearest = distance;
            chosen = petId;
            pet = candidate;
        }
        sight.LockedPet = pet;
        // Never redirect a swing after its windup has started.
        if (r.attacking || r.hasReachedNearestNPC) return;
        if (selected || pet) sight.Patrol = null;
        sight.Player = selected;
        if (selected)
        {
            petAttacks.Remove(id);
            if (!r.targetingPlayer || r.target != selected.transform)
                r.SetTarget(selected.transform, true, selected);
            return;
        }

        if (pet)
        {
            petAttacks[id] = chosen;
            if (r.targetingPlayer || r.target != pet.transform)
                r.SetTarget(pet.transform, false, null);
            return;
        }
        petAttacks.Remove(id);
        if (r.target || r.targetingPlayer) r.ClearTarget();
        Patrol(r, sight);
    }
}
