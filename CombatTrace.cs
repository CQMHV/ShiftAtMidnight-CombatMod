// SPDX-License-Identifier: AGPL-3.0-only
using System;
using UnityEngine;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    // Observer callbacks only. A source callback can run without damage being applied.
    [System.Diagnostics.Conditional("DEBUG")]
    static void Trace(string message) =>
        logger.LogInfo($"Combat trace f={Time.frameCount} t={Time.time:F3} {message}");

    static void TraceDeath(Hittable hit)
    {
        try
        {
            var npc = hit.GetComponent<StoreBrowseBehaviour>();
            if (!npc && !hit.browseNPCScript && !hit.nuisanceNPCScript) return;
            var kind = npc ? (npc.isDoppelganger ? "impostor" : "human") : "other customer";
            Trace($"death id={IdOf(hit)} object={hit.gameObject.name} kind={kind} mutantChance={mutantChance.Value} position={hit.transform.position}");
        }
        catch (Exception ex) { Warn(ex); }
    }

    static void TraceRake(CustomerKillingEntity __instance)
    {
        try
        {
            var entity = __instance;
            if (!Host || !Live(entity) || !entity.HasStateAuthority) return;
            var target = entity.currentAttackTarget;
            float distance = target ? Vector3.Distance(target.transform.position, entity.transform.position) : -1;
            var body = entity.GetComponentInChildren<SkinnedMeshRenderer>(true);
            bool active = body && body.enabled && body.gameObject.activeInHierarchy && body.sharedMesh;
            uint id = IdOf(entity);
            Trace($"attack source=rake id={id} mutant={mutants.ContainsKey(id)} target={IdOf(target)} base={entity.damageToPlayer} distance={distance:F2} bodyActive={active} position={entity.transform.position}");
        }
        catch (Exception ex) { Warn(ex); }
    }

    static void TraceCustomer(StoreBrowseBehaviour __instance)
    {
        try
        {
            if (Live(__instance))
                Trace($"attack source=customer id={IdOf(__instance)} target={IdOf(__instance.targPlayerMan)} base={__instance.damageToPlayer} dead={(__instance.hittable && __instance.hittable.die)}");
        }
        catch (Exception ex) { Warn(ex); }
    }

    static void TraceStore()
    {
        try { Trace("attack source=StoreManager.DealNonLethalDamageToPlayer"); }
        catch (Exception ex) { Warn(ex); }
    }

    static float BeforeDamage(PlayerManager player)
    {
        try
        {
            if (Host && Live(player) && player.HasStateAuthority && !player.downed)
                return player.health;
        }
        catch (Exception ex) { Warn(ex); }
        return float.NaN;
    }

    static void TraceDamage(PlayerManager __instance, float __0, string __2, float __state)
    {
        try
        {
            if (!Live(__instance)) return;
            string hp = float.IsFinite(__state)
                ? $"HP={__state:F2}->{__instance.health:F2}"
                : $"downed={__instance.downed}";
            Trace($"damage player={IdOf(__instance)} type={__2} requested={__0:F2} {hp}");
        }
        catch (Exception ex) { Warn(ex); }
    }
}
