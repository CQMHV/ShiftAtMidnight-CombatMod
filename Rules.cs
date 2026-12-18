// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Midnight.Combat;

internal sealed class Life
{
    public float Max { get; private set; }
    public float Hp { get; private set; }
    public bool Out => Hp <= 0;
    public Life Downed { get; private set; }
    public bool Eliminated => Downed != null && Downed.Out;
    public (float Hp, float Max, bool PetDown) PetDisplay =>
        (Downed?.Hp ?? Hp, Downed?.Max ?? Max, Out && !Eliminated);
    private double elapsed;
    private float heat, fireTimer;
    public bool Stunned { get; private set; }

    // PlayerManager.FixedUpdate accumulates heat in fire, then burns off the
    // stored exposure after leaving. The hit cooldown also applies to ticks.
    public void Exposure(int flames, bool stunned, float dt, int players, double now, int downedPercent)
    {
        Stunned = stunned;
        if (flames == 0 && heat <= 0)
        {
            fireTimer = Math.Min(.7f, fireTimer + dt);
            return;
        }
        heat = Math.Clamp(heat + (flames > 0 ? dt : -dt), 0, 2.5f);
        fireTimer -= dt;
        if (fireTimer >= 0) return;
        fireTimer = .7f;
        TakePetHit(flames >= 6 ? 20 : flames >= 3 ? 12 : 4, players, now, downedPercent);
    }
    private double nextRecovery, nextHit;

    public Life(float max) => Hp = Max = Math.Max(1, max);
    public void Damage(float amount)
    {
        if (float.IsFinite(amount) && amount > 0) Hp = Math.Max(0, Hp - amount);
    }

    public void Tick(double seconds, bool rescuing, int rate)
    {
        if (Out || rescuing || seconds <= 0) return;
        elapsed += seconds;
        var whole = Math.Floor(elapsed);
        elapsed -= whole;
        Damage((float)whole * rate);
    }

    public void MatchMaximum(float maximum)
    {
        if (!float.IsFinite(maximum) || maximum <= 0 || Max == maximum) return;
        if (!Out) Hp = Hp == Max ? maximum : Math.Min(Hp, maximum);
        Max = maximum;
    }

    public void Heal(float amount)
    {
        if (!Out && amount > 0 && float.IsFinite(amount)) Hp = Math.Min(Max, Hp + amount);
    }

    public void Eat() => Heal(Max * 0.05f);

    public void ShareTreatment(float amount)
    {
        // The native passive tick is exactly 1 HP. Pets run that timer themselves.
        if (amount > 1) Heal(amount);
    }

    public bool TakePetHit(float damage, int players, double now, int downedPercent)
    {
        if (Downed != null) return ApplyHit(Downed, damage, players, now);
        if (!TakeHit(damage, players, now)) return false;
        if (Out && downedPercent > 0) Downed = new Life(Max * downedPercent / 100f);
        return true;
    }

    public bool TakeHit(float damage, int players, double now) => ApplyHit(this, damage, players, now);

    // The standing and downed pools share one damage cooldown.
    private bool ApplyHit(Life pool, float damage, int players, double now) =>
        ApplyResolved(pool, Rules.PlayerDamage(damage, players), now);

    public void StartHitCooldown(double now) => nextHit = now + .1;

    public bool TakeResolvedHit(float damage, double now) => ApplyResolved(this, damage, now);

    private bool ApplyResolved(Life pool, float damage, double now)
    {
        if (pool.Out || now < nextHit || damage <= 0 || !float.IsFinite(damage)) return false;
        pool.Damage(damage);
        StartHitCooldown(now);
        nextRecovery = now + 5;
        return true;
    }

    // PlayerManager.FixedUpdate requests a single point below 70% of maximum HP.
    public void Recover(double now)
    {
        if (Out || Hp >= Max * .7f || now < nextRecovery) return;
        int points = 1 + (int)Math.Floor((now - nextRecovery) / .6 + 1e-6);
        Heal(Math.Min(points, MathF.Ceiling(Max * .7f - Hp)));
        nextRecovery += points * .6;
    }

    public void Rescue(double now)
    {
        if (!Out || Eliminated) return;
        Downed = null;
        Hp = Max / 2;
        nextRecovery = now;
    }
}

internal enum Kind { Player, Pet, Human, Impostor, Mutant, Monster }
internal readonly record struct FriendlyRule(int Mode, int Fixed, int Percent)
{
    public bool Valid => Mode is >= 0 and <= 2 && Fixed is >= 0 and <= 1000 && Percent is >= 0 and <= 500;
    public float Damage(float power) => Mode switch
    {
        1 => Fixed,
        2 => power * Percent / 100f,
        _ => Rules.FixedFriendlyHit
    };
    public float WeaponHit(int mode, float power) => mode == 2 ? 10 : Damage(power);
}

internal static class Rules
{
    // Standard player walking speed / native Forest Rake running speed.
    public const float MutantRunSpeed = 4f / 10f;
    public const int MutantDamage = 10;
    public const float PetChaseSpeed = 7f;
    public const int DefaultPetDamage = 50;
    public static float PlayerDamage(float damage, int players) => players == 1 ? damage * .6f : damage;
    public static float BlastDamage(float distance, float radius, float close, float far) =>
        distance >= radius ? 0 : distance < radius * .5f ? close : far;
    public static float RemoteBlast(float distance, float radius) =>
        distance >= radius ? 0 : distance < radius - 3.5f ? 100 : 40;
    public const float FixedFriendlyHit = 30;
    public const float GunRange = 100, MeleeRange = 3;
    public static float StrikeDelay(int mode, float power) => mode == 1 ? (power == 50 ? .27f : .45f) : .1f;
    public const int StateHeader = 36;

    // Only accept the base hits used by InventoryManager.Update for each weapon class.
    public static bool ValidStrike(int mode, float baseDamage) => mode switch
    {
        0 => baseDamage is 50 or 15, // pistol, revolver, SMG
        1 => baseDamage is 50 or 80 or 150, // brick, bat, sledgehammer
        2 => baseDamage == 15, // one pellet
        _ => false
    };

    // Shrieking Doll Lv.1 adds 90 HP for each player, including the first.
    public static int MutantHealth(int players) => 290 + 90 * players;

    public const int HealthBytes = 13;
    public static bool ValidState(int length, int count) => length >= StateHeader && length <= 4096 &&
        count >= 0 && count <= (length - StateHeader) / HealthBytes && (length - StateHeader - count * HealthBytes) % 5 == 0;
    public static bool CanAttack(Kind from, Kind to, bool down = false) => from switch
    {
        Kind.Player => true,
        Kind.Pet => to is Kind.Monster or Kind.Mutant,
        Kind.Monster => !down && to == Kind.Player,
        Kind.Mutant => !down && (to is Kind.Player or Kind.Pet),
        _ => false
    };

    public static bool CanMutate(bool impostor, int chance, int roll) => impostor && roll < chance;
}
