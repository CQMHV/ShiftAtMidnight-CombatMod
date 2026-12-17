// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Midnight.Combat;

internal static class PetTiming
{
    public const float Vanish = .3f;
    public static float Swing(float elapsed, float hit, float duration)
    {
        if (elapsed < 0 || elapsed >= duration || hit <= 0 || duration <= hit) return 0;
        if (elapsed >= hit) return 1 - Ease((elapsed - hit) / (duration - hit));
        float t = elapsed / hit;
        return t < .55f ? -.45f * Ease(t / .55f) : -.45f + 1.45f * Ease((t - .55f) / .45f);
    }

    public static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}

public sealed partial class Plugin
{
    // Optional process-local contract for renderers. No plugin types cross the boundary.
    const string MotionKey = "CQMHV.ShiftAtMidnight.PetMotion";
    static readonly Dictionary<int, (float Strike, float Turn, bool Down, float Shrink)> poses = new();
    static readonly Func<int, (float, float, bool, float)> readMotion = id => poses.GetValueOrDefault(id);
    static void RegisterPetMotion() => AppDomain.CurrentDomain.SetData(MotionKey, readMotion);
    static void UnregisterPetMotion()
    {
        if (ReferenceEquals(AppDomain.CurrentDomain.GetData(MotionKey), readMotion))
            AppDomain.CurrentDomain.SetData(MotionKey, null);
    }

    readonly record struct Swing(int Sequence, float Start, float Hit, float Duration, float Heading);
    static readonly Dictionary<uint, Swing> swings = new();
    static readonly Dictionary<uint, AnimalPose> posing = new();

    static void StartSwing(uint id, Pet pet, Hittable target, CustomerKillingEntity melee)
    {
        try
        {
            var delta = target.transform.position - pet.transform.position;
            float heading = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            var b = Packet(PetStrike, 40);
            var swing = new Swing(serial, runner.SimulationTime, melee.attackDamageDelay, melee.attackDuration, heading);
            swings[id] = swing;
            if (peers.Count == 0) return;
            BitConverter.TryWriteBytes(b.AsSpan(20), id);
            BitConverter.TryWriteBytes(b.AsSpan(24), swing.Start);
            BitConverter.TryWriteBytes(b.AsSpan(28), swing.Hit);
            BitConverter.TryWriteBytes(b.AsSpan(32), swing.Duration);
            BitConverter.TryWriteBytes(b.AsSpan(36), heading);
            Broadcast(b);
        }
        catch (Exception ex) { Warn(ex); }
    }

    static void ReceiveSwing(byte[] b, int seq)
    {
        uint id = BitConverter.ToUInt32(b, 20);
        var swing = new Swing(seq, BitConverter.ToSingle(b, 24), BitConverter.ToSingle(b, 28),
            BitConverter.ToSingle(b, 32), BitConverter.ToSingle(b, 36));
        if (!animals.ContainsKey(id) || swings.GetValueOrDefault(id).Sequence >= seq ||
            !float.IsFinite(swing.Start) || !float.IsFinite(swing.Heading) ||
            !(swing.Hit > 0 && swing.Hit < swing.Duration && swing.Duration < 30)) return;
        swings[id] = swing;
    }

    sealed class AnimalPose(Pet pet)
    {
        public readonly Pet Pet = pet;
        public float Fall, Strike, Turn, Shrink;
        public bool Down;
        Transform bone;
        Vector3 position, scale;
        Quaternion rotation;
        float height, width;
        bool applied;

        public void Restore()
        {
            if (!applied || !bone) return;
            bone.localPosition = position;
            bone.localRotation = rotation;
            bone.localScale = scale;
            applied = false;
        }

        public void Apply()
        {
            if (!Pet || !Pet.anim || (Fall == 0 && Turn == 0 && Strike == 0 && Shrink == 0)) return;
            var root = Pet.anim.transform;
            if (!bone)
            {
                var skin = Pet.anim.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (!skin || !skin.rootBone) return;
                var joint = skin.rootBone;
                while (joint && joint.parent != root) joint = joint.parent;
                if (!joint || joint == Pet.transform) return;
                bone = joint;
                height = Mathf.Max(.01f, skin.bounds.size.y);
                width = Mathf.Min(skin.bounds.size.x, skin.bounds.size.z);
            }
            position = bone.localPosition;
            rotation = bone.localRotation;
            scale = bone.localScale;
            applied = true;
            // Rotate only the skin's skeleton about its centre. Leave navigation,
            // network transforms, labels and the door interaction collider untouched.
            var center = root.position + Vector3.up * (.5f * height);
            float roll = PetTiming.Ease(Fall);
            var facing = Quaternion.AngleAxis(Turn, Vector3.up) * root.rotation;
            var twist = facing * Quaternion.Euler(18 * Strike, 0, 88 * roll) * Quaternion.Inverse(root.rotation);
            var offset = facing * Vector3.forward * (.46f * Strike * height);
            offset.y = .5f * (width - height) * roll + height * (.1f * Mathf.Max(0, Strike)
                + .008f * roll * Mathf.Sin(Time.time * 3));
            float size = Mathf.Max(.001f, 1 - Shrink);
            bone.position = root.position + (center - root.position + offset + twist * (bone.position - center)) * size;
            bone.rotation = twist * bone.rotation;
            bone.localScale = scale * size;
        }
    }

    static void RestorePetTransforms()
    {
        foreach (var motion in posing.Values) motion.Restore();
    }

    static void ClearPetMotion()
    {
        RestorePetTransforms();
        posing.Clear();
        poses.Clear();
        swings.Clear();
    }

    static void UpdatePetMotion()
    {
        poses.Clear();
        foreach (var pair in posing)
            if (!animals.TryGetValue(pair.Key, out var current) || current != pair.Value.Pet || !display.ContainsKey(pair.Key))
            {
                posing.Remove(pair.Key);
                swings.Remove(pair.Key);
            }
        foreach (var pair in animals)
        {
            uint id = pair.Key;
            var pet = pair.Value;
            if (!Live(pet) || !display.TryGetValue(id, out var hp)) continue;
            if (!posing.TryGetValue(id, out var motion)) posing[id] = motion = new(pet);
            bool dead = !hp.PetDown && hp.Hp <= 0;
            if (!dead) motion.Down = hp.PetDown;
            motion.Fall = Mathf.MoveTowards(motion.Fall, motion.Down ? 1 : 0, Time.deltaTime / .38f);
            motion.Shrink = dead && hiddenPets.TryGetValue(id, out var body)
                ? 1 - PetTiming.Ease((body.VanishAt - Time.time) / PetTiming.Vanish) : 0;
            motion.Strike = motion.Turn = 0;
            if (dead || motion.Down) swings.Remove(id);
            else if (swings.TryGetValue(id, out var swing))
            {
                float elapsed = runner.SimulationTime - swing.Start;
                motion.Strike = PetTiming.Swing(elapsed, swing.Hit, swing.Duration);
                float weight = PetTiming.Ease(elapsed / swing.Hit * 2) *
                    PetTiming.Ease((swing.Duration - elapsed) / (swing.Duration - swing.Hit));
                motion.Turn = Mathf.DeltaAngle(pet.transform.eulerAngles.y, swing.Heading) * weight;
            }
            poses[pet.GetInstanceID()] = (motion.Strike, motion.Turn, motion.Down, motion.Shrink);
        }
    }

    internal static void AnimatePets()
    {
        foreach (var pose in posing.Values)
            try { if (pose.Shrink < 1) pose.Apply(); }
            catch (Exception ex) { Warn(ex); }
    }
}
