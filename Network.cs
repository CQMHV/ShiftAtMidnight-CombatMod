// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;
using Il2CppInterop.Runtime;
using Obj = UnityEngine.Object;

using Fusion.Sockets;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace Midnight.Combat;

public sealed partial class Plugin
{
    const int Magic = 0x434D4231, Status = 2, Strike = 3, Confirmed = 4, State = 5, PetStrike = 6;
    static NetworkEvents events;
    static bool enabledTransfer;
    static int serial, received;
    static float nextMessage, nextState;
    static readonly Dictionary<uint, float> lastShot = new();
    static readonly HashSet<int> peers = new();
    static void Attach()
    {
        var holder = new GameObject("CombatMod.Network");
        events = holder.AddComponent<NetworkEvents>();
        foreach (var field in typeof(NetworkEvents).GetProperties(System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly))
            if (field.CanWrite && typeof(UnityEngine.Events.UnityEventBase).IsAssignableFrom(field.PropertyType) &&
                field.GetValue(events) == null)
                field.SetValue(events, Activator.CreateInstance(field.PropertyType));
        runner.AddCallbacks(new INetworkRunnerCallbacks[] { events.Cast<INetworkRunnerCallbacks>() });
        if (Host)
        {
            var network = runner.Config.Network;
            const NetworkConfiguration.ReliableDataTransfers flag = NetworkConfiguration.ReliableDataTransfers.ClientToServer;
            enabledTransfer = (network.ReliableDataTransferModes & flag) == 0;
            if (enabledTransfer) network.ReliableDataTransferModes |= flag;
        }
    }

    static void Detach()
    {
        if (runner && events && runner.IsRunning)
        {
            runner.RemoveCallbacks(new INetworkRunnerCallbacks[] { events.Cast<INetworkRunnerCallbacks>() });
            if (enabledTransfer) runner.Config.Network.ReliableDataTransferModes &= ~NetworkConfiguration.ReliableDataTransfers.ClientToServer;
        }
        if (events) Obj.Destroy(events.gameObject);
        events = null;
        enabledTransfer = false;
        received = serial = 0;
        roomRule = default;
        nextState = nextMessage = 0;
        lastShot.Clear(); lastStrike.Clear(); peers.Clear(); shots.Clear();
    }

    static byte[] Packet(int kind, int size)
    {
        var b = new byte[size];
        BitConverter.TryWriteBytes(b.AsSpan(), Magic);
        BitConverter.TryWriteBytes(b.AsSpan(4), IdOf(store));
        BitConverter.TryWriteBytes(b.AsSpan(8), kind);
        BitConverter.TryWriteBytes(b.AsSpan(12), ++serial);
        BitConverter.TryWriteBytes(b.AsSpan(16), shift);
        return b;
    }

    static void Send(byte[] b, PlayerRef player = default)
    {
        var key = ReliableKey.FromInts(Magic, BitConverter.ToInt32(b, 8), serial, Time.frameCount);
        var payload = new Il2CppStructArray<byte>(b);
        if (Host) runner.SendReliableDataToPlayer(player, key, payload);
        else runner.SendReliableDataToServer(key, payload);
    }

    static void Publish()
    {
        display.Clear();
        foreach (var pair in downed) display[pair.Key] = (pair.Value.Hp, pair.Value.Max, false);
        foreach (var pair in pets) display[pair.Key] = pair.Value.PetDisplay;
        if (peers.Count == 0 || Time.time < nextState) return;
        nextState = Time.time + .4f;
        foreach (var pair in mutants)
        {
            if (!Live(pair.Value)) continue;
            var target = pair.Value.GetComponent<Hittable>();
            if (target) display[pair.Key] = (target.health, target.maxHealth, false);
        }
        var rakes = All<CustomerKillingEntity>()
            .Where(r => Live(r)).Select(r => IdOf(r)).Concat(mutants.Keys).Distinct().ToArray();
        var b = Packet(State, Rules.StateHeader + display.Count * Rules.HealthBytes + rakes.Length * 5);
        BitConverter.TryWriteBytes(b.AsSpan(20), display.Count);
        var rule = Friendly;
        BitConverter.TryWriteBytes(b.AsSpan(24), rule.Mode);
        BitConverter.TryWriteBytes(b.AsSpan(28), rule.Fixed);
        BitConverter.TryWriteBytes(b.AsSpan(32), rule.Percent);
        int i = Rules.StateHeader;
        foreach (var pair in display)
        {
            BitConverter.TryWriteBytes(b.AsSpan(i), pair.Key);
            BitConverter.TryWriteBytes(b.AsSpan(i + 4), pair.Value.Hp);
            BitConverter.TryWriteBytes(b.AsSpan(i + 8), pair.Value.Max);
            b[i + 12] = pair.Value.PetDown ? (byte)1 : (byte)0;
            i += Rules.HealthBytes;
        }
        foreach (var id in rakes)
        {
            BitConverter.TryWriteBytes(b.AsSpan(i), id);
            b[i + 4] = mutants.ContainsKey(id) ? (byte)1 : (byte)0;
            i += 5;
        }
        Broadcast(b);
    }

    static void Broadcast(byte[] b)
    {
        var clients = runner.ActivePlayers.GetEnumerator();
        var it = clients.Cast<Il2CppSystem.Collections.IEnumerator>();
        while (it.MoveNext())
        {
            var peer = clients.Current;
            if (peer.IsRealPlayer && peer != runner.LocalPlayer && peers.Contains(peer.PlayerId)) Send(b, peer);
        }
    }

    static uint OwnPet()
    {
        string name = PlayerPrefs.GetString("PetName", "");
        if (string.IsNullOrWhiteSpace(name)) return 0;
        name = name.Trim();
        uint found = 0;
        foreach (var pair in animals)
        {
            var pet = pair.Value;
            if (!Live(pet) || (pet.petName?.Trim() != name && (!pet.petNameText || pet.petNameText.text?.Trim() != name))) continue;
            if (found != 0) return 0;
            found = pair.Key;
        }
        return found;
    }

    static void NetworkTick()
    {
        ExpireShots();
        if (!Live(local) || Time.time < nextMessage) return;
        nextMessage = Time.time + (aidTarget == 0 ? .7f : .15f);
        uint own = OwnPet();
        if (Host) Record(IdOf(local), own, aidTarget);
        else
        {
            var b = Packet(Status, 28);
            BitConverter.TryWriteBytes(b.AsSpan(20), own);
            BitConverter.TryWriteBytes(b.AsSpan(24), aidTarget);
            Send(b);
        }
    }

    static void Record(uint id, uint own, uint aid)
    {
        if (pets.ContainsKey(own)) owners[id] = own;
        else owners.Remove(id);
        if (pets.ContainsKey(aid)) helping[id] = (aid, Time.time + .35f);
        else helping.Remove(id);
    }

    static bool Receive(NetworkEvents __instance, NetworkRunner __0, PlayerRef __1, Il2CppSystem.ArraySegment<byte> __3)
    {
        if (!events || events.Pointer != __instance.Pointer) return true;
        try
        {
            if (runner != __0 || !Live(store) || __3 == null || __3.Count < 20 || __3.Count > 4096) return false;
            var b = new byte[__3.Count];
            var buffer = __3.Array;
            int offset = __3.Offset;
            for (int i = 0; i < b.Length; i++) b[i] = buffer[offset + i];
            if (BitConverter.ToInt32(b, 0) != Magic || BitConverter.ToUInt32(b, 4) != IdOf(store) || BitConverter.ToInt32(b, 16) != shift) return false;
            int kind = BitConverter.ToInt32(b, 8), seq = BitConverter.ToInt32(b, 12);
            if (Host && __1.IsRealPlayer && __1 != runner.LocalPlayer)
            {
                var sender = __1;
                var p = players.Values.FirstOrDefault(x => Live(x) && x.Object.InputAuthority == sender);
                if (!p) return false;
                if (kind == Status && b.Length == 28)
                {
                    if (peers.Add(sender.PlayerId)) Trace($"peer joined player={IdOf(p)}");
                    Record(IdOf(p), BitConverter.ToUInt32(b, 20), BitConverter.ToUInt32(b, 24));
                }
                else if (kind == Strike && b.Length == StrikeBytes)
                {
                    peers.Add(sender.PlayerId);
                    string result = RemoteStrike(p, b, seq);
                    Trace($"strike player={IdOf(p)} seq={seq} target={BitConverter.ToUInt32(b, 20)} result={result}");
                }
            }
            else if (!Host && kind == PetStrike && b.Length == 40)
                ReceiveSwing(b, seq);
            else if (!Host && kind == Confirmed && b.Length == 32 && Live(local) &&
                BitConverter.ToUInt32(b, 20) == IdOf(local))
            {
                Trace($"strike confirmed seq={BitConverter.ToInt32(b, 24)} target={BitConverter.ToUInt32(b, 28)}");
                PlayImpact(BitConverter.ToInt32(b, 24), BitConverter.ToUInt32(b, 28));
            }
            else if (!Host && kind == State && seq > received && b.Length >= Rules.StateHeader)
            {
                int count = BitConverter.ToInt32(b, 20);
                if (!Rules.ValidState(b.Length, count)) return false;
                var rule = new FriendlyRule(BitConverter.ToInt32(b, 24), BitConverter.ToInt32(b, 28), BitConverter.ToInt32(b, 32));
                if (!rule.Valid) return false;
                roomRule = rule;
                received = seq;
                display.Clear();
                int end = Rules.StateHeader + count * Rules.HealthBytes;
                for (int i = Rules.StateHeader; i < end; i += Rules.HealthBytes)
                    display[BitConverter.ToUInt32(b, i)] = (BitConverter.ToSingle(b, i + 4), BitConverter.ToSingle(b, i + 8), b[i + 12] != 0);
                classifications.Clear();
                for (int i = end; i < b.Length; i += 5)
                    classifications[BitConverter.ToUInt32(b, i)] = b[i + 4] != 0;
            }
        }
        catch (Exception e) { Warn(e); }
        return false;
    }
}
