// SPDX-License-Identifier: AGPL-3.0-only
using System;
using UnityEngine;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    // Forest Rakes and mutants share a Fusion prefab. Only the
    // authority's classification determines the species on either peer.
    static class Mutant
    {
        const string Key = "CQMHV.ShiftAtMidnight.IsMutant";
        static readonly Func<Component, bool?> query = component =>
        {
            if (!component) return null;
            var entity = component.GetComponent<CustomerKillingEntity>();
            if (!Live(entity)) return null;
            if (!Host && !classifications.ContainsKey(IdOf(entity))) return null;
            return Classify(entity) == Kind.Mutant;
        };

        public static Kind Classify(CustomerKillingEntity entity)
        {
            if (!Live(entity)) return Kind.Monster;
            uint id = IdOf(entity);
            bool mutant = Host
                ? mutants.TryGetValue(id, out var instance) && instance == entity
                : classifications.TryGetValue(id, out bool confirmed) && confirmed;
            return mutant ? Kind.Mutant : Kind.Monster;
        }

        public static void Register() => AppDomain.CurrentDomain.SetData(Key, query);
        public static void Unregister()
        {
            if (ReferenceEquals(AppDomain.CurrentDomain.GetData(Key), query))
                AppDomain.CurrentDomain.SetData(Key, null);
        }
    }
}
