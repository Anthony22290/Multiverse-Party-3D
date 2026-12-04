using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Muro Loco online (PartyLink). The walls come from the seed and the host's clock; each computer sends the players it
/// moves (and pushes) and reports falls; the host sends the phase, its clock, who is out and the result.
/// </summary>
public sealed class MuroNet : MonoBehaviour
{
    public const byte ChPose = 210, ChOut = 211, ChWorld = 212;
    MuroDirector d; float nextPose, nextWorld;

    public void Init(MuroDirector director)
    {
        d = director;
        PartyLink.Listen(ChPose, (f, r) => PartyMover.ReadPoses(r, d.Players));
        PartyLink.Listen(ChOut, OnOut); PartyLink.Listen(ChWorld, OnWorld);
        PartyLink.Fast(ChPose); PartyLink.MarkReady();
    }
    void OnDestroy() => PartyLink.Reset();

    void Update()
    {
        if (d == null || !PartyLink.Active) return;
        if (Time.unscaledTime >= nextPose) { nextPose = Time.unscaledTime + 1f / PartyLink.SendRate; var w = PartyLink.Begin(ChPose); PartyMover.WritePoses(w, d.Players); PartyLink.SendToAll(); }
        if (PartyLink.IsHost && (d.Dirty || Time.unscaledTime >= nextWorld)) SendWorld();
    }

    public void SendOut(int member) { var w = PartyLink.Begin(ChOut); w.Write((sbyte)member); PartyLink.SendToHost(); }
    void OnOut(int from, BinaryReader r)
    {
        int member = r.ReadSByte(); if (!PartyLink.IsHost) return;
        int slot = PartyLink.SlotOfMember(member); if (slot >= 0 && slot < d.Players.Count) d.HostOut(slot);
    }

    public void SendWorld()
    {
        if (!PartyLink.Active || !PartyLink.IsHost) return;
        d.Dirty = false; nextWorld = Time.unscaledTime + .25f;
        var w = PartyLink.Begin(ChWorld);
        w.Write((byte)d.State); w.Write(d.Countdown); w.Write(d.Elapsed);
        w.Write((byte)d.OutOrder.Count); foreach (var s in d.OutOrder) w.Write((sbyte)PartyLink.MemberOfSlot(s));
        w.Write((sbyte)(d.WinnerSlot >= 0 ? PartyLink.MemberOfSlot(d.WinnerSlot) : -1)); w.Write(d.Result ?? "");
        PartyLink.SendToAll();
    }

    void OnWorld(int from, BinaryReader r)
    {
        if (PartyLink.IsHost) return;
        var phase = (MuroDirector.Phase)r.ReadByte(); float countdown = r.ReadSingle(); float elapsed = r.ReadSingle();
        int n = r.ReadByte(); var outs = new List<int>();
        for (int i = 0; i < n; i++) { int s = PartyLink.SlotOfMember(r.ReadSByte()); if (s >= 0 && s < d.Players.Count) outs.Add(s); }
        int winner = r.ReadSByte(); string result = r.ReadString();
        d.ApplyWorld(phase, countdown, elapsed, outs, winner >= 0 ? PartyLink.SlotOfMember(winner) : -1, result);
    }
}
