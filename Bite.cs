// SPDX-License-Identifier: AGPL-3.0-only
using UnityEngine;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    sealed class Bite(Pet pet, Hittable victim)
    {
        public readonly Pet Attacker = pet;
        public Hittable Victim = victim;
    }

    static float Horizontal(Transform a, Transform b)
    {
        var delta = a.position - b.position;
        delta.y = 0;
        return delta.magnitude;
    }

    // Use the pet's replicated jaw animation and Unity callbacks, with the
    // Forest Rake prefab's NPC melee timings. Never interrupt a real meal.
    static void StartBite(uint id, Pet pet, Hittable victim, CustomerKillingEntity melee)
    {
        if (!pet.anim || pet.currentlyEatingFlesh || pet.IsInvoking(nameof(Pet.EatCurrentFlesh)) ||
            pet.IsInvoking(nameof(Pet.FinishEatingFlesh)) || bites.ContainsKey(id)) return;
        pet.Rpc_EatAnim();
        bites.Add(id, new(pet, victim));
        pet.Invoke(nameof(Pet.EatCurrentFlesh), melee.attackDamageDelay);
        pet.Invoke(nameof(Pet.FinishEatingFlesh), melee.attackDuration);
        StartSwing(id, pet, victim, melee);
    }

    static bool BiteImpact(Pet __instance)
    {
        var pet = __instance;
        uint id = IdOf(pet);
        if (!bites.TryGetValue(id, out var swing) || swing.Attacker != pet) return true;
        var target = swing.Victim;
        swing.Victim = null;
        if (Host && pet.HasStateAuthority && pets.TryGetValue(id, out var hp) && !hp.Out &&
            target && !target.die && target.health > 0 && target.gameObject.activeInHierarchy && StillThreat(target) && bite.Value > 0)
        {
            uint victim = IdOf(target);
            float before = target.health;
            target.Hit(bite.Value, pet.transform.position, true, false, "Normal");
            if (target && !target.die && target.health > 0 && target.health < before && mutants.ContainsKey(victim))
                SightFor(victim).Attackers[id] = pet;
        }
        return false;
    }

    static void CancelBite(uint id)
    {
        if (!bites.Remove(id, out var swing) || !swing.Attacker) return;
        swing.Attacker.CancelInvoke(nameof(Pet.EatCurrentFlesh));
        swing.Attacker.CancelInvoke(nameof(Pet.FinishEatingFlesh));
    }
}
