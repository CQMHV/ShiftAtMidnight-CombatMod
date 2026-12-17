// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;
using Obj = UnityEngine.Object;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    sealed class Threat(Component body, Hittable hit, Kind kind)
    {
        public readonly Component Body = body;
        public readonly Hittable Hit = hit;
        public readonly Kind Kind = kind;
    }
    sealed class Chase(Pet pet, Transform previous, float speed, bool stopped) { public readonly Pet Pet = pet; public readonly Transform Previous = previous; public readonly float Speed = speed; public readonly bool Stopped = stopped; }
    static readonly List<Threat> enemies = new();
    static readonly Dictionary<uint, Chase> chasing = new();
    static readonly Dictionary<uint, Bite> bites = new();
    static readonly Dictionary<uint, uint> petAttacks = new();
    static readonly Dictionary<uint, uint> owners = new();
    static readonly Dictionary<uint, float> healProgress = new();
    static readonly Dictionary<uint, (uint Pet, float Until)> helping = new();
    static int PartySize => store && store.playerMans != null ? store.playerMans.Count : players.Count;

    static void ScanEnemies()
    {
        enemies.Clear();
        foreach (var id in petAttacks.Keys.ToArray())
            if (!animals.ContainsKey(petAttacks[id])) petAttacks.Remove(id);
        foreach (var e in All<Enemy>())
            if (Live(e) && e.isActiveAndEnabled && !e.leaving && e.hittable)
                enemies.Add(new(e, e.hittable, Kind.Monster));
        foreach (var r in All<CustomerKillingEntity>())
            if (Live(r) && !r.runningToExit && r.isActiveAndEnabled)
            {
                if (turned.ContainsKey(IdOf(r)) && !r.hasReachedNearestNPC && !IsPetTarget(r, r.target)) petAttacks.Remove(IdOf(r));
                enemies.Add(new(r, r.GetComponentInChildren<Hittable>(), turned.ContainsKey(IdOf(r)) ? Kind.Turned : Kind.Monster));
            }
        foreach (var e in All<ChaseNearestPlayer>())
            if (Live(e) && e.chasing && !e.ended)
                enemies.Add(new(e, e.GetComponentInChildren<Hittable>(), Kind.Monster));
    }

    static bool StillThreat(Hittable victim) =>
        enemies.Any(e => e.Hit == victim && Eligible(e.Body, e.Hit));

    static bool Eligible(Component body, Hittable hit)
    {
        if (!body || !body.gameObject.activeInHierarchy || !hit || !hit.isActiveAndEnabled ||
            hit.die || hit.health <= 0 || hit.invincibleToHits) return false;
        if (body is Enemy e && (!Live(e) || !e.isActiveAndEnabled || e.leaving)) return false;
        if (body is ChaseNearestPlayer c && (!Live(c) || !c.isActiveAndEnabled || c.ended || !c.chasing)) return false;
        if (body is CustomerKillingEntity r)
        {
            if (!Live(r) || !r.isActiveAndEnabled || r.runningToExit || r.startedFadingAway) return false;
            if (turned.ContainsKey(IdOf(r))) return true;
        }
        if (store.forestRakes != null)
            foreach (var holder in store.forestRakes)
                if (holder && hit.transform.IsChildOf(holder.transform)) return false;
        if (body is not CustomerKillingEntity rake) return true;
        // Spawn transforms face out of the play area. Wait until the rake is
        // one melee reach inside the nearest spawn plane.
        Transform nearest = null;
        float distance = float.PositiveInfinity;
        if (store.forestRakeSpawnPoints != null)
            foreach (var point in store.forestRakeSpawnPoints)
            {
                if (!point) continue;
                float d = (rake.transform.position - point.position).sqrMagnitude;
                if (d < distance) { nearest = point; distance = d; }
            }
        return nearest && Vector3.Dot(nearest.position - rake.transform.position, nearest.forward) >= rake.reachedDistance;
    }

    static bool IsPetTarget(CustomerKillingEntity r, Transform target) =>
        target && petAttacks.TryGetValue(IdOf(r), out uint id) && animals.TryGetValue(id, out var pet)
        && Live(pet) && pet.transform == target;

    // Let FixedUpdateNetwork perform its own horizontal distance check. Only
    // substitute the player reach for the duration of a pet-targeting update.
    static void BeforeRake(CustomerKillingEntity __instance, out float? __state)
    {
        __state = null;
        if (AllowNpc(__instance)) return;
        GuardRake(__instance);
        var r = __instance;
        if (!Host || !Live(r) || !r.HasStateAuthority || r.targetingPlayer || !IsPetTarget(r, r.target)) return;
        __state = r.reachedDistance;
        r.reachedDistance = r.playerAttackDistance;
    }

    static void AfterRake(CustomerKillingEntity __instance, float? __state)
    {
        if (!__state.HasValue || !__instance) return;
        __instance.reachedDistance = __state.Value;
        if (!IsPetTarget(__instance, __instance.target)) petAttacks.Remove(IdOf(__instance));
    }

    // The original attack locks the victim at windup. Its delayed callback
    // checks life state, without a second range or visibility test.
    static bool NpcImpact(CustomerKillingEntity __instance)
    {
        var r = __instance;
        if (!Live(r) || !r.HasStateAuthority || AllowNpc(r)) return true;
        if (!r.hasReachedNearestNPC || !petAttacks.Remove(IdOf(r), out uint id)) return false;
        if (!animals.TryGetValue(id, out var pet) || !Live(pet) || !pets.TryGetValue(id, out var hp) || hp.Out)
            return false;
        if (hp.TakePetHit(r.damageToPlayer, PartySize, Time.time, scale.Value))
            Trace($"pet impact source={IdOf(r)} pet={id} HP={hp.Hp:F2}");
        return false;
    }

    static bool ClearPath(Component a, Component b)
    {
        Vector3 from = a.transform.position + Vector3.up * .45f;
        Vector3 to = b.transform.position + Vector3.up * .45f;
        Vector3 delta = to - from;
        foreach (var hit in Physics.RaycastAll(from, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (hit.collider && !hit.collider.transform.IsChildOf(a.transform) && !hit.collider.transform.IsChildOf(b.transform))
                return false;
        return true;
    }

    const float RescueSeconds = 3f;
    static void Fight(float now)
    {
        foreach (var pair in pets)
        {
            uint id = pair.Key;
            if (!animals.TryGetValue(id, out var pet) || !Live(pet) || !pet.HasStateAuthority) continue;
            var life = pair.Value;
            if (life.Out)
            {
                CancelBite(id);
                Move(id, pet, null, true);
                bool aid = helping.Any(x => x.Value.Pet == id && x.Value.Until >= now &&
                    players.TryGetValue(x.Key, out var p) && CanHelp(p, pet));
                float elapsed = now - lastAid.GetValueOrDefault(id, now);
                life.Downed?.Tick(elapsed, aid, bleed.Value);
                if (life.Eliminated)
                {
                    healProgress.Remove(id);
                    lastAid.Remove(id);
                    continue;
                }
                float progress = aid ? healProgress.GetValueOrDefault(id) + Mathf.Min(.25f, elapsed) : 0;
                lastAid[id] = now;
                healProgress[id] = progress;
                if (progress >= RescueSeconds)
                {
                    life.Rescue(now);
                    lastAid.Remove(id);
                    healProgress.Remove(id);
                    Restore(id);
                }
                continue;
            }

            Threat closest = null;
            var best = (true, float.PositiveInfinity);
            PlayerManager owner = Owner(id, pet);
            foreach (var enemy in enemies)
            {
                if (!Rules.CanAttack(Kind.Pet, enemy.Kind) || !Eligible(enemy.Body, enemy.Hit)) continue;
                var rank = RankTarget(pet, owner, enemy.Body.transform);
                if (rank.CompareTo(best) < 0) { best = rank; closest = enemy; }
            }
            life.Recover(now);
            if (bites.TryGetValue(id, out var swing))
            {
                if (!swing.Victim || StillThreat(swing.Victim)) continue;
                CancelBite(id);
            }
            if (closest == null || bite.Value == 0 || pet.currentlyEatingFlesh)
            {
                Restore(id);
                continue;
            }
            var target = closest.Body.transform;
            var melee = store.rakePrefab ? store.rakePrefab.GetComponent<CustomerKillingEntity>() : null;
            bool close = melee && Horizontal(pet.transform, target) <= melee.reachedDistance;
            Move(id, pet, target, close);
            if (close) StartBite(id, pet, closest.Hit, melee);
        }
    }

    static readonly Dictionary<uint, float> lastAid = new();
    static bool CanHelp(PlayerManager p, Pet pet) => Live(p) && !p.dead && !p.downed && Live(pet) &&
        Vector3.Distance(p.transform.position, pet.transform.position) < 2.5f && ClearPath(p, pet);

    static PlayerManager Owner(uint id, Pet pet)
    {
        if (pet.Object.InputAuthority.IsRealPlayer)
            return players.Values.FirstOrDefault(p => Live(p) && p.Object.InputAuthority == pet.Object.InputAuthority);
        uint found = 0;
        foreach (var x in owners)
            if (x.Value == id && players.ContainsKey(x.Key))
            {
                if (found != 0) return null;
                found = x.Key;
            }
        return players.GetValueOrDefault(found);
    }

    // Sort by protection priority first, then distance from the pet.
    static (bool Ordinary, float Distance) RankTarget(Pet pet, PlayerManager owner, Transform target)
    {
        const float radius = 12f;
        float distance = Vector3.Distance(pet.transform.position, target.position);
        float fromOwner = Live(owner) && !owner.dead
            ? Vector3.Distance(owner.transform.position, target.position) : float.PositiveInfinity;
        if (distance > radius && fromOwner > radius) return (true, float.PositiveInfinity);
        return (!(fromOwner <= 4f && !owner.downed), distance);
    }

    static void Move(uint id, Pet pet, Transform target, bool stop)
    {
        if (!pet.pathfinder || !pet.seeker) return;
        bool starting = !chasing.ContainsKey(id);
        if (starting)
            chasing[id] = new(pet, pet.seeker.target, pet.pathfinder.maxSpeed, pet.pathfinder.isStopped);
        if (starting || stop != pet.pathfinder.isStopped)
            pet.Rpc_CMD_UpdatePetAnim("Walking", !stop);
        pet.pathfinder.isStopped = stop;
        if (target && !stop && pet.pathfinder.maxSpeed != Rules.PetChaseSpeed)
            pet.pathfinder.maxSpeed = Rules.PetChaseSpeed;
        if (target && pet.seeker.target != target)
        {
            pet.seeker.target = target;
            pet.pathfinder.destination = target.position;
        }
    }
    static void Restore(uint id)
    {
        if (!chasing.Remove(id, out var c) || !c.Pet || !c.Pet.seeker || !c.Pet.pathfinder) return;
        c.Pet.pathfinder.isStopped = c.Stopped;
        c.Pet.pathfinder.maxSpeed = c.Speed;
        c.Pet.seeker.target = c.Previous ? c.Previous : c.Pet.wanderTarget;
        if (c.Pet.seeker.target) c.Pet.pathfinder.destination = c.Pet.seeker.target.position;
    }
    static void RemovePet(uint id)
    {
        RestoreFieldSpeed(id);
        Restore(id);
        CancelBite(id); pets.Remove(id); healProgress.Remove(id); lastAid.Remove(id);
    }
    static void ReleasePets()
    {
        RestoreFieldSpeeds();
        ClearPetMotion();
        RestoreBodies();
        foreach (var id in bites.Keys.ToArray()) CancelBite(id);
        foreach (var id in chasing.Keys.ToArray()) Restore(id);
        enemies.Clear(); petAttacks.Clear(); owners.Clear();
        healProgress.Clear(); helping.Clear(); lastAid.Clear();
    }
    static bool Wander(Pet __instance) => !Host || !chasing.ContainsKey(IdOf(__instance));
    static bool Fed(Pet __instance)
    {
        if (bites.Remove(IdOf(__instance))) return false;
        if (Host && __instance.currentlyEatingFlesh && pets.TryGetValue(IdOf(__instance), out var hp)) hp.Eat();
        return true;
    }

    static void ShareTreatment(PlayerManager __instance, float __0)
    {
        if (!Host || !Live(__instance) || !__instance.HasStateAuthority || __instance.downed || __instance.dead) return;
        try
        {
            foreach (var pair in pets)
            {
                if (!animals.TryGetValue(pair.Key, out var pet) || !Live(pet) ||
                    Owner(pair.Key, pet) != __instance) continue;
                pair.Value.MatchMaximum(__instance.maxHealth);
                pair.Value.ShareTreatment(__0);
            }
        }
        catch (Exception ex) { Warn(ex); }
    }

    static void Blast(Explosion __instance)
    {
        if (!Host || !Live(__instance) || !__instance.HasStateAuthority) return;
        DamageInRadius(__instance.transform.position, __instance.explosionRadius, __instance);
    }

    static void RemoteBlast(RemoteTrap __instance, float __0)
    {
        if (!Host || !Live(__instance) || !__instance.HasStateAuthority) return;
        DamageInRadius(__instance.transform.position, __0, null);
    }

    static void DamageInRadius(Vector3 center, float radius, Explosion blast)
    {
        foreach (var pair in animals)
        {
            if (!Live(pair.Value) || !pair.Value.HasStateAuthority || !pets.TryGetValue(pair.Key, out var hp)) continue;
            float d = Vector3.Distance(center, pair.Value.transform.position);
            float damage = blast ? Rules.BlastDamage(d, radius, blast.playerCloseDamage, blast.playerFarDamage)
                : Rules.RemoteBlast(d, radius);
            hp.TakePetHit(damage, PartySize, Time.time, scale.Value);
        }
    }
}
