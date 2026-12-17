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

        public void Hide()
        {
            foreach (var part in Pet.GetComponentsInChildren<Renderer>(true))
                if (part && part.enabled) { models.Add(part); part.enabled = false; }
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

    static void RestoreBodies()
    {
        foreach (var body in hiddenPets.Values) body.Restore();
        hiddenPets.Clear();
    }

    static void UpdateBodies()
    {
        foreach (var id in hiddenPets.Keys)
        {
            if (animals.TryGetValue(id, out var pet) && hiddenPets[id].Pet == pet &&
                display.TryGetValue(id, out var hp) && hp.Hp <= 0 && !hp.PetDown) continue;
            hiddenPets[id].Restore();
            hiddenPets.Remove(id);
        }
        foreach (var pair in animals)
        {
            uint id = pair.Key;
            var pet = pair.Value;
            if (!Live(pet) || !display.TryGetValue(id, out var hp) || hp.Hp > 0 || hp.PetDown ||
                hiddenPets.ContainsKey(id)) continue;
            var body = new HiddenPet(pet);
            hiddenPets.Add(id, body);
            body.Hide();
            if (Host && pet.HasStateAuthority) DropFlesh(pet);
        }
    }

    static void DropFlesh(Pet pet)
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
                var item = manager.SpawnItem(prefab, pet.transform.position, pet.transform.rotation, null);
                if (item) Trace($"pet={IdOf(pet)} dropped FleshTorso={item.Id.Raw}");
                else logger.LogWarning($"Failed to spawn FleshTorso for pet {IdOf(pet)}");
                return;
            }
        }
        logger.LogWarning($"No networked FleshTorso prefab available for pet {IdOf(pet)}");
    }
}
