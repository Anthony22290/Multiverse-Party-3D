using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Cartas Locas online (PartyLink). The host owns the table: it deals from the seed, checks every play and sends the
/// piles (count and top card), the deck sizes, every hand and the last play. Clients only send "play this card on
/// that pile"; if it no longer fits the host says no.
/// </summary>
public sealed class CartasNet : MonoBehaviour
{
    public const byte ChWorld = 200, ChPlay = 201, ChReject = 202;
    CartasDirector d; float nextWorld;

    public void Init(CartasDirector director)
    {
        d = director;
        PartyLink.Listen(ChWorld, OnWorld); PartyLink.Listen(ChPlay, OnPlay); PartyLink.Listen(ChReject, OnReject);
        PartyLink.MarkReady();
    }
    void OnDestroy() => PartyLink.Reset();

    void Update()
    {
        if (d == null || !PartyLink.Active || !PartyLink.IsHost) return;
        if (d.Dirty || Time.unscaledTime >= nextWorld) SendWorld();
    }

    public void SendPlay(int member, int card, int pile)
    {
        var w = PartyLink.Begin(ChPlay); w.Write((sbyte)member); w.Write((byte)card); w.Write((byte)pile); PartyLink.SendToHost();
    }

    void OnPlay(int from, BinaryReader r)
    {
        int member = r.ReadSByte(); int card = r.ReadByte(); int pile = r.ReadByte();
        if (!PartyLink.IsHost) return;
        int slot = PartyLink.SlotOfMember(member); if (slot < 0 || slot >= d.Players.Count || !d.Players[slot].Puppet) return;
        if (!d.HostPlay(slot, card, pile)) { var w = PartyLink.Begin(ChReject); w.Write((sbyte)member); PartyLink.SendToMember(member); }
    }

    void OnReject(int from, BinaryReader r) { int member = r.ReadSByte(); if (!PartyLink.IsHost && d.Human != null && member == d.Human.Member) d.Rejected(); }

    public void SendWorld()
    {
        if (!PartyLink.Active || !PartyLink.IsHost) return;
        d.Dirty = false; nextWorld = Time.unscaledTime + .3f;
        var w = PartyLink.Begin(ChWorld);
        w.Write((byte)d.State); w.Write(d.Countdown); w.Write(d.Elapsed);
        for (int p = 0; p < CartasDirector.Piles; p++) { w.Write((short)d.PileCards[p].Count); w.Write((short)d.Top(p)); }
        w.Write((byte)d.Blue.Count); w.Write((byte)d.Red.Count);
        w.Write((byte)d.Players.Count);
        foreach (var pl in d.Players) { w.Write((sbyte)pl.Member); var h = d.Hands[pl.Slot]; w.Write((byte)h.Count); foreach (var c in h) w.Write((byte)c); }
        var lp = d.LastPlay;
        w.Write(d.PlaySeq); w.Write((sbyte)(lp.slot >= 0 ? PartyLink.MemberOfSlot(lp.slot) : -1)); w.Write((sbyte)lp.pile); w.Write((short)lp.card);
        w.Write((short)d.RefillCount);
        w.Write((byte)d.FinishOrder.Count); foreach (var f in d.FinishOrder) w.Write((sbyte)PartyLink.MemberOfSlot(f));
        w.Write((sbyte)(d.WinnerSlot >= 0 ? PartyLink.MemberOfSlot(d.WinnerSlot) : -1)); w.Write(d.Result ?? "");
        PartyLink.SendToAll();
    }

    void OnWorld(int from, BinaryReader r)
    {
        if (PartyLink.IsHost) return;
        var phase = (CartasDirector.Phase)r.ReadByte(); float countdown = r.ReadSingle(); float elapsed = r.ReadSingle();
        var piles = new List<int>[CartasDirector.Piles];
        for (int p = 0; p < CartasDirector.Piles; p++)
        {
            int n = r.ReadInt16(); int top = r.ReadInt16(); piles[p] = new List<int>();
            for (int i = 0; i < n - 1; i++) piles[p].Add(0);
            if (n > 0) piles[p].Add(top);
        }
        int blue = r.ReadByte(), red = r.ReadByte();
        var hands = new List<int>[d.Players.Count];
        int count = r.ReadByte();
        for (int i = 0; i < count; i++)
        {
            int member = r.ReadSByte(); int n = r.ReadByte(); var h = new List<int>(n);
            for (int k = 0; k < n; k++) h.Add(r.ReadByte());
            int slot = PartyLink.SlotOfMember(member); if (slot >= 0 && slot < hands.Length) hands[slot] = h;
        }
        int seq = r.ReadInt32(); int lm = r.ReadSByte(); int lpile = r.ReadSByte(); int lcard = r.ReadInt16();
        int refills = r.ReadInt16();
        var fin = new List<int>(); int nf = r.ReadByte(); for (int i = 0; i < nf; i++) { int s = PartyLink.SlotOfMember(r.ReadSByte()); if (s >= 0) fin.Add(s); }
        int winner = r.ReadSByte(); string result = r.ReadString();
        d.ApplyWorld(phase, countdown, elapsed, piles, blue, red, hands, seq, (lm >= 0 ? PartyLink.SlotOfMember(lm) : -1, lpile, lcard), refills, fin, winner >= 0 ? PartyLink.SlotOfMember(winner) : -1, result);
    }
}
