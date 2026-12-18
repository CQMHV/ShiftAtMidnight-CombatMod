// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    static readonly Dictionary<int, (Animator Animator, float Speed)> mutantRuns = new();

    // "Standard Run" is the trigger. The controller state itself is RakeRunning.
    static void UpdateMutantRun(CustomerKillingEntity __instance)
    {
        try
        {
            var entity = __instance;
            if (!entity) return;
            var anim = entity.anim;
            if (Mutant.Classify(entity) != Kind.Mutant || !anim || !anim.isInitialized ||
                entity.attacking || entity.hasReachedNearestNPC || anim.IsInTransition(0) ||
                !anim.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.RakeRunning"))
            {
                ResetMutantRun(entity);
                return;
            }
            int id = entity.GetInstanceID();
            if (mutantRuns.TryGetValue(id, out var active) && active.Animator == anim) return;
            ResetMutantRun(entity);
            mutantRuns[id] = (anim, anim.speed);
            anim.speed *= Rules.MutantRunSpeed;
        }
        catch (Exception ex) { Warn(ex); }
    }

    static void ResetMutantRun(CustomerKillingEntity __instance)
    {
        if (__instance && mutantRuns.Remove(__instance.GetInstanceID(), out var active) && active.Animator)
            active.Animator.speed = active.Speed;
    }

    static void ClearMutantRuns()
    {
        foreach (var active in mutantRuns.Values)
            if (active.Animator) active.Animator.speed = active.Speed;
        mutantRuns.Clear();
    }
}
