using System.IO;
using UnityEngine;

/// <summary>
/// Tiempo Exacto online (PartyLink). The targets come from the seed; the host sends the phase, its clock, the round,
/// every stop time, the points and the result; each computer sends the time its own player stopped at.
/// </summary>
public sealed class RelojNet : MonoBehaviour
{
    public const byte ChWorld = 170, ChStop = 171;
    RelojDirector d; float nextWorld;

    public void Init(RelojDirector director) { d = director; PartyLink.Listen(ChWorld, OnWorld); PartyLink.Listen(ChStop, OnStop); PartyLink.MarkReady(); }
    void OnDestroy() => PartyLink.Reset();

    void Update()
    {
        if (d == null || !PartyLink.Active || !PartyLink.IsHost) return;
        if (d.Dirty || Time.unscaledTime >= nextWorld) SendWorld();
    }

    public void SendStop(int member, int round, float time)
    {
        var w = PartyLink.Begin(ChStop); w.Write((sbyte)member); w.Write((byte)round); w.Write(time); PartyLink.SendToHost();
    }

    void OnStop(int from, BinaryReader r)
    {
        if (!PartyLink.IsHost) return;
        int member = r.ReadSByte(); int round = r.ReadByte(); float time = r.ReadSingle();
        int slot = PartyLink.SlotOfMember(member); if (slot < 0 || slot >= d.Players.Count || !d.Players[slot].Puppet || round != d.Round) return;
        d.HostStop(slot, time); d.Players[slot].Press();
    }

    public void SendWorld()
    {
        if (!PartyLink.Active || !PartyLink.IsHost) return;
        d.Dirty = false; nextWorld = Time.unscaledTime + .2f;
        var w = PartyLink.Begin(ChWorld);
        w.Write((byte)d.State); w.Write(d.Countdown); w.Write(d.Elapsed); w.Write((byte)d.Round); w.Write(d.ShowStart);
        w.Write((byte)d.Players.Count);
        foreach (var p in d.Players) { w.Write((sbyte)p.Member); w.Write(d.Stopped[p.Slot]); w.Write((short)d.Points[p.Slot]); w.Write((byte)d.RoundPoints[p.Slot]); w.Write(d.TotalError[p.Slot]); }
        w.Write((sbyte)(d.WinnerSlot >= 0 ? PartyLink.MemberOfSlot(d.WinnerSlot) : -1)); w.Write(d.Result ?? "");
        PartyLink.SendToAll();
    }

    void OnWorld(int from, BinaryReader r)
    {
        if (PartyLink.IsHost) return;
        var phase = (RelojDirector.Phase)r.ReadByte(); float countdown = r.ReadSingle(); float elapsed = r.ReadSingle(); int round = r.ReadByte(); float showStart = r.ReadSingle();
        int c = d.Players.Count;
        var stopped = (float[])d.Stopped.Clone(); var points = (int[])d.Points.Clone(); var rp = (int[])d.RoundPoints.Clone(); var te = (float[])d.TotalError.Clone();
        int n = r.ReadByte();
        for (int i = 0; i < n; i++)
        {
            int member = r.ReadSByte(); float st = r.ReadSingle(); int pts = r.ReadInt16(); int rpt = r.ReadByte(); float err = r.ReadSingle();
            int slot = PartyLink.SlotOfMember(member); if (slot < 0 || slot >= c) continue;
            stopped[slot] = st; points[slot] = pts; rp[slot] = rpt; te[slot] = err;
        }
        int winner = r.ReadSByte(); string result = r.ReadString();
        d.ApplyWorld(phase, countdown, elapsed, round, showStart, stopped, points, rp, te, winner >= 0 ? PartyLink.SlotOfMember(winner) : -1, result);
    }
}
