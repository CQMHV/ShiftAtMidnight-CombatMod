// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Midnight.Combat;

internal sealed class Life
{
    public float Max { get; private set; }
    public float Hp { get; private set; }
    public bool Out => Hp <= 0;
    private double elapsed;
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

    public bool TakeHit(float damage, int players, double now)
    {
        if (Out || now < nextHit || damage <= 0 || !float.IsFinite(damage)) return false;
        Damage(Rules.PlayerDamage(damage, players));
        nextHit = now + .1;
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
        if (!Out) return;
        Hp = Max / 2;
        nextRecovery = now;
    }
}

internal enum Kind { Player, Pet, Human, Impostor, Turned, Monster }
internal static class Rules
{
    public const int TurnedDamage = 10;
    public const float PetChaseSpeed = 7f;
    public static float PlayerDamage(float damage, int players) => players == 1 ? damage * .6f : damage;
    public static float BlastDamage(float distance, float radius, float close, float far) =>
        distance >= radius ? 0 : distance < radius * .5f ? close : far;
    public static int FriendlyDamage(int weapon) => weapon == 2 ? 10 : 30;

    // Shrieking Doll Lv.1 adds 90 HP for each player, including the first.
    public static int TurnedHealth(int players) => 290 + 90 * players;

    public static bool ValidState(int length, int count) => length >= 24 && length <= 4096 &&
        count >= 0 && count <= (length - 24) / 12 && (length - 24 - count * 12) % 5 == 0;
    public static bool CanAttack(Kind from, Kind to, bool down = false) => from switch
    {
        Kind.Player => true,
        Kind.Pet => to is Kind.Monster or Kind.Turned,
        Kind.Monster => !down && to == Kind.Player,
        Kind.Turned => !down && (to is Kind.Player or Kind.Pet),
        _ => false
    };

    public static bool CanTurn(bool impostor, int chance, int roll) => impostor && roll < chance;
}
