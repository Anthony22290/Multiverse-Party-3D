using System.IO;
using UnityEngine;

/// <summary>
/// Francotirador online (PartyLink). Fast: the runners each computer moves and, from whoever owns the sniper, the aim.
/// Reliable: shots (the shooter decides the hit and the host checks the round), booms at the tower, the shot tracer
/// for everybody and the host's world (phase, clock, round, every status, points and result).
/// </summary>
public sealed class FrancoNet : MonoBehaviour
{
    public const byte ChPose = 190, ChShot = 191, ChShotFx = 192, ChBoom = 193, ChWorld = 194;
    FrancoDirector d; float nextPose, nextWorld;

    public void Init(FrancoDirector director)
    {
        d = director;
        PartyLink.Listen(ChPose, OnPose); PartyLink.Listen(ChShot, OnShot); PartyLink.Listen(ChShotFx, OnShotFx);
        PartyLink.Listen(ChBoom, OnBoom); PartyLink.Listen(ChWorld, OnWorld);
        PartyLink.Fast(ChPose); PartyLink.MarkReady();
    }
    void OnDestroy() => PartyLink.Reset();

    void Update()
    {
        if (d == null || !PartyLink.Active) return;
        if (Time.unscaledTime >= nextPose)
        {
            nextPose = Time.unscaledTime + 1f / PartyLink.SendRate;
            var w = PartyLink.Begin(ChPose); PartyMover.WritePoses(w, d.Players);
            w.Write(d.MySniper); if (d.MySniper) { w.Write(d.AimYaw); w.Write(d.AimPitch); w.Write(d.Zoom); }
            PartyLink.SendToAll();
        }
        if (PartyLink.IsHost && (d.Dirty || Time.unscaledTime >= nextWorld)) SendWorld();
    }

    void OnPose(int from, BinaryReader r)
    {
        PartyMover.ReadPoses(r, d.Players);
        if (r.ReadBoolean()) { float yaw = r.ReadSingle(), pitch = r.ReadSingle(); bool zoom = r.ReadBoolean(); d.ApplyAim(yaw, pitch, zoom); }
    }

    public void SendShot(int sniperMember, int round, Vector3 end, int targetMember)
    {
        var w = PartyLink.Begin(ChShot); w.Write((sbyte)sniperMember); w.Write((byte)round); w.Write(end); w.Write((sbyte)targetMember); PartyLink.SendToHost();
    }

    void OnShot(int from, BinaryReader r)
    {
        int sniper = r.ReadSByte(); int round = r.ReadByte(); var end = r.ReadVector3(); int target = r.ReadSByte();
        if (!PartyLink.IsHost) return;
        int ss = PartyLink.SlotOfMember(sniper); if (ss != d.SniperSlot || round != d.Round) return;
        d.ShotFx(FrancoDirector.Eye, end); SendShotFx(FrancoDirector.Eye, end);
        int ts = target >= 0 ? PartyLink.SlotOfMember(target) : -1;
        if (ts >= 0) d.HostHit(ss, ts);
    }

    public void SendShotFx(Vector3 from, Vector3 to)
    {
        if (!PartyLink.Active || !PartyLink.IsHost) return;
        var w = PartyLink.Begin(ChShotFx); w.Write(from); w.Write(to); w.Write((sbyte)PartyLink.MemberOfSlot(d.SniperSlot)); PartyLink.SendToAll();
    }

    void OnShotFx(int from, BinaryReader r)
    {
        var a = r.ReadVector3(); var b = r.ReadVector3(); int sniper = r.ReadSByte();
        if (PartyLink.IsHost) return;
        if (d.MySniper) return;   // the shooter already drew its own shot
        d.ShotFx(a, b);
    }

    public void SendBoom(int member, int round) { var w = PartyLink.Begin(ChBoom); w.Write((sbyte)member); w.Write((byte)round); PartyLink.SendToHost(); }
    void OnBoom(int from, BinaryReader r)
    {
        int member = r.ReadSByte(); int round = r.ReadByte();
        if (!PartyLink.IsHost || round != d.Round) return;
        int slot = PartyLink.SlotOfMember(member); if (slot >= 0) d.HostBoom(slot);
    }

    public void SendWorld()
    {
        if (!PartyLink.Active || !PartyLink.IsHost) return;
        d.Dirty = false; nextWorld = Time.unscaledTime + .25f;
        var w = PartyLink.Begin(ChWorld);
        w.Write((byte)d.State); w.Write(d.Countdown); w.Write(d.Elapsed); w.Write((byte)d.Round); w.Write(d.RoundStart);
        w.Write((byte)d.Players.Count);
        foreach (var p in d.Players) { w.Write((sbyte)p.Member); w.Write((byte)d.Status[p.Slot]); w.Write((short)d.Points[p.Slot]); w.Write((byte)d.Kills[p.Slot]); w.Write((byte)d.Booms[p.Slot]); }
        w.Write((sbyte)(d.WinnerSlot >= 0 ? PartyLink.MemberOfSlot(d.WinnerSlot) : -1)); w.Write(d.Result ?? "");
        PartyLink.SendToAll();
    }

    void OnWorld(int from, BinaryReader r)
    {
        if (PartyLink.IsHost) return;
        var phase = (FrancoDirector.Phase)r.ReadByte(); float countdown = r.ReadSingle(); float elapsed = r.ReadSingle(); int round = r.ReadByte(); float rs = r.ReadSingle();
        int c = d.Players.Count;
        var st = (int[])d.Status.Clone(); var pts = (int[])d.Points.Clone(); var k = (int[])d.Kills.Clone(); var b = (int[])d.Booms.Clone();
        int n = r.ReadByte();
        for (int i = 0; i < n; i++)
        {
            int member = r.ReadSByte(); int s0 = r.ReadByte(); int p0 = r.ReadInt16(); int k0 = r.ReadByte(); int b0 = r.ReadByte();
            int slot = PartyLink.SlotOfMember(member); if (slot < 0 || slot >= c) continue;
            st[slot] = s0; pts[slot] = p0; k[slot] = k0; b[slot] = b0;
        }
        int winner = r.ReadSByte(); string result = r.ReadString();
        d.ApplyWorld(phase, countdown, elapsed, round, rs, st, pts, k, b, winner >= 0 ? PartyLink.SlotOfMember(winner) : -1, result);
    }
}
