// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    // Retain the Fusion identity and ownership. Disabling the network object
    // would also remove it from the next scan and reset its health.
    sealed class HiddenPet(Pet pet)
    {
        public readonly Pet Pet = pet;
        readonly List<Renderer> models = new();
        readonly List<Collider> colliders = new();
        readonly List<Canvas> labels = new();

        public float VanishAt;
        public void HideModels()
        {
            foreach (var part in Pet.GetComponentsInChildren<Renderer>(true))
                if (part && part.enabled) { models.Add(part); part.enabled = false; }
            VanishAt = 0;
        }

        public void Hide()
        {
            foreach (var part in Pet.GetComponentsInChildren<Collider>(true))
                if (part && part.enabled) { colliders.Add(part); part.enabled = false; }
            foreach (var part in Pet.GetComponentsInChildren<Canvas>(true))
                if (part && part.enabled) { labels.Add(part); part.enabled = false; }
        }

        public void Restore()
        {
            foreach (var part in models) if (part) part.enabled = true;
            foreach (var part in colliders) if (part) part.enabled = true;
            foreach (var part in labels) if (part) part.enabled = true;
        }
    }

    static readonly Dictionary<uint, HiddenPet> hiddenPets = new();
    static readonly HashSet<uint> seenAlive = new();
    static readonly HashSet<uint> eliminatedPets = new();

    static void RestoreBodies()
    {
        foreach (var body in hiddenPets.Values) body.Restore();
        hiddenPets.Clear();
        seenAlive.Clear();
        eliminatedPets.Clear();
    }

    static void UpdateBodies()
    {
        foreach (var id in hiddenPets.Keys)
        {
            if (animals.TryGetValue(id, out var pet) && hiddenPets[id].Pet == pet &&
                display.TryGetValue(id, out var hp) && hp.Hp <= 0 && !hp.PetDown)
            {
                var body = hiddenPets[id];
                if (body.VanishAt > 0 && Time.time >= body.VanishAt) body.HideModels();
                continue;
            }
            hiddenPets[id].Restore();
            hiddenPets.Remove(id);
        }
        foreach (var pair in animals)
        {
            uint id = pair.Key;
            var pet = pair.Value;
            if (!Live(pet) || !display.TryGetValue(id, out var hp)) continue;
            if (hp.Hp > 0 || hp.PetDown)
            {
                seenAlive.Add(id);
                eliminatedPets.Remove(id);
                continue;
            }
            if (hiddenPets.ContainsKey(id)) continue;
            var body = new HiddenPet(pet);
            hiddenPets.Add(id, body);
            body.Hide();
            if (!eliminatedPets.Add(id)) { body.HideModels(); continue; }
            bool authority = Host && pet.HasStateAuthority;
            // A late joiner must hide the body without replaying a past death.
            if (!seenAlive.Remove(id) && !authority) { body.HideModels(); continue; }
            body.VanishAt = Time.time + PetTiming.Vanish;
            var events = EventManager.Instance;
            var rat = events && events.rat ? events.rat.GetComponent<Hittable>() : null;
            if (authority) DropFlesh(pet, rat);
            if (rat && rat.deathObj)
                UnityEngine.Object.Instantiate(rat.deathObj, pet.transform.position, Quaternion.identity);
            else logger.LogWarning($"Missing rat death effect for pet {id}");
        }
    }

    static void DropFlesh(Pet pet, Hittable rat)
    {
        // Use the same registered network prefab as PlayerManager.SpawnFlesh.
        var manager = FusionNetworkManager.Instance;
        foreach (var player in players.Values)
        {
            if (!manager || !Live(player) || player.limbs == null) continue;
            foreach (var limb in player.limbs)
            {
                if (!limb || limb.name != "FleshTorso") continue;
                var prefab = limb.GetComponent<NetworkObject>();
                if (!prefab) continue;
                var position = pet.transform.position;
                var rotation = pet.transform.rotation;
                if (rat && rat.fleshSpawnPoints != null && rat.fleshSpawnPoints.Length > 0 && rat.fleshSpawnPoints[0])
                {
                    var point = rat.fleshSpawnPoints[0];
                    position += rotation * rat.transform.InverseTransformPoint(point.position);
                    rotation *= Quaternion.Inverse(rat.transform.rotation) * point.rotation;
                }
                var item = manager.SpawnItem(prefab, position, rotation, null);
                if (!item)
                {
                    logger.LogWarning($"Failed to spawn FleshTorso for pet {IdOf(pet)}");
                    return;
                }
                // Match Hittable.SpawnFlesh without running the rat's death event
                // or changing the shared prefab. Only the host rolls the velocity.
                var body = item.GetComponent<Rigidbody>();
                if (rat && body)
                {
                    var direction = rat.shootFleshInRandomDir ? UnityEngine.Random.onUnitSphere : -body.transform.forward;
                    float speed = UnityEngine.Random.Range(rat.fleshVelAmount - 6f, rat.fleshVelAmount);
                    body.linearVelocity = direction * speed;
                    Trace($"pet={IdOf(pet)} dropped FleshTorso={item.Id.Raw} speed={speed:F2}");
                }
                else logger.LogWarning($"Missing rat or torso rigidbody for pet {IdOf(pet)}");
                return;
            }
        }
        logger.LogWarning($"No networked FleshTorso prefab available for pet {IdOf(pet)}");
    }
}
