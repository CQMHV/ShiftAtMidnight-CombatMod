// SPDX-License-Identifier: AGPL-3.0-only
using System;
using UnityEngine;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    static readonly System.Random route = new();

    // Only set the navigation destination. An NPC target would make the
    // native melee controller attack the patrol point on arrival.
    static void Patrol(CustomerKillingEntity rake, Sight sight)
    {
        if (!rake.seeker || !rake.pathfinder || !store) return;
        var points = store.aimlessPatrolPoints;
        if (points == null || points.Length == 0) return;
        var path = rake.pathfinder;
        if (!sight.Patrol || Time.time >= sight.PatrolUntil ||
            Horizontal(rake.transform, sight.Patrol) <= rake.reachedDistance)
        {
            int start = route.Next(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                var point = points[(start + i) % points.Length];
                if (!point || point == sight.Patrol || !point.gameObject.activeInHierarchy) continue;
                float distance = Horizontal(rake.transform, point);
                if (distance <= rake.reachedDistance) continue;
                sight.Patrol = point;
                sight.PatrolUntil = Time.time + Mathf.Max(5, 3 * distance / rake.moveSpeed);
                break;
            }
        }
        if (!sight.Patrol) return;
        if (rake.seeker.target != sight.Patrol)
        {
            rake.seeker.target = sight.Patrol;
            path.destination = sight.Patrol.position;
        }
        path.maxSpeed = rake.moveSpeed;
        path.isStopped = false;
    }
}
