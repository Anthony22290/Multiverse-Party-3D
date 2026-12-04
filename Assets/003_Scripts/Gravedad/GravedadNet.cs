using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Gravedad Loca online (PartyLink). The course comes from the seed and the camera from the host's clock. Each computer
/// sends the runners it moves (x, y, gravity) on a fast channel and reports falls and finishes; the host sends the
/// phase, its clock, who is out, who finished and the result.
/// </summary>
public sealed class GravedadNet : MonoBehaviour
{
    public const byte ChPose = 180, ChEvent = 181, ChWorld = 182;
    GravedadDirector d; float nextPose, nextWorld;

    public void Init(GravedadDirector director)
    {
        d = director;
        PartyLink.Listen(ChPose, OnPose); PartyLink.Listen(ChEvent, OnEvent); PartyLink.Listen(ChWorld, OnWorld);
        PartyLink.Fast(ChPose); PartyLink.MarkReady();
    }
    void OnDestroy() => PartyLink.Reset();

    void Update()
    {
        if (d == null || !PartyLink.Active) return;
        if (Time.unscaledTime >= nextPose)
        {
            nextPose = Time.unscaledTime + 1f / PartyLink.SendRate;
            var w = PartyLink.Begin(ChPose);
            int n = 0; foreach (var p in d.Players) if (!p.Puppet) n++;
            w.Write((byte)n);
            foreach (var p in d.Players) { if (p.Puppet) continue; w.Write((sbyte)p.Member); w.Write(p.X); w.Write(p.Y); w.Write(p.Up); }
            PartyLink.SendToAll();
        }
        if (PartyLink.IsHost && (d.Dirty || Time.unscaledTime >= nextWorld)) SendWorld();
    }

    void OnPose(int from, BinaryReader r)
    {
        int n = r.ReadByte();
        for (int i = 0; i < n; i++)
        {
            int member = r.ReadSByte(); float x = r.ReadSingle(), y = r.ReadSingle(); bool up = r.ReadBoolean();
            int slot = PartyLink.SlotOfMember(member); if (slot < 0 || slot >= d.Players.Count) continue;
            var p = d.Players[slot]; if (!p.Puppet) continue;
            p.Net.Add(new Vector3(x, y, p.Z), Quaternion.identity); p.Up = up;
        }
    }

    public void SendEvent(int member, bool finished, string why)
    {
        var w = PartyLink.Begin(ChEvent); w.Write((sbyte)member); w.Write(finished); w.Write(why ?? ""); PartyLink.SendToHost();
    }

    void OnEvent(int from, BinaryReader r)
    {
        int member = r.ReadSByte(); bool finished = r.ReadBoolean(); string why = r.ReadString();
        if (!PartyLink.IsHost) return;
        int slot = PartyLink.SlotOfMember(member); if (slot < 0 || slot >= d.Players.Count) return;
        if (finished) d.HostFinish(slot); else d.HostOut(slot, why);
    }

    public void SendWorld()
    {
        if (!PartyLink.Active || !PartyLink.IsHost) return;
        d.Dirty = false; nextWorld = Time.unscaledTime + .25f;
        var w = PartyLink.Begin(ChWorld);
        w.Write((byte)d.State); w.Write(d.Countdown); w.Write(d.Elapsed);
        w.Write((byte)d.OutOrder.Count); foreach (var s in d.OutOrder) w.Write((sbyte)PartyLink.MemberOfSlot(s));
        w.Write((byte)d.FinishOrder.Count); foreach (var s in d.FinishOrder) w.Write((sbyte)PartyLink.MemberOfSlot(s));
        w.Write((sbyte)(d.WinnerSlot >= 0 ? PartyLink.MemberOfSlot(d.WinnerSlot) : -1)); w.Write(d.Result ?? "");
        PartyLink.SendToAll();
    }

    void OnWorld(int from, BinaryReader r)
    {
        if (PartyLink.IsHost) return;
        var phase = (GravedadDirector.Phase)r.ReadByte(); float countdown = r.ReadSingle(); float elapsed = r.ReadSingle();
        var outs = new List<int>(); int n = r.ReadByte();
        for (int i = 0; i < n; i++) { int s = PartyLink.SlotOfMember(r.ReadSByte()); if (s >= 0 && s < d.Players.Count) outs.Add(s); }
        var fin = new List<int>(); n = r.ReadByte();
        for (int i = 0; i < n; i++) { int s = PartyLink.SlotOfMember(r.ReadSByte()); if (s >= 0 && s < d.Players.Count) fin.Add(s); }
        int winner = r.ReadSByte(); string result = r.ReadString();
        d.ApplyWorld(phase, countdown, elapsed, outs, fin, winner >= 0 ? PartyLink.SlotOfMember(winner) : -1, result);
    }
}
