using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// LADRONES DE ORO (equipos, 2026-11-27) · En el centro hay una cámara acorazada que va soltando lingotes. Coge uno
/// (solo puedes llevar uno, y cargado vas más lento y sin acelerón) y llévalo a tu base. También puedes colarte en la base
/// rival y robarle un lingote de su montón (quédate 0,6 s). Si te placan con el acelerón, sueltas el lingote. Primero a 15.
/// </summary>
public sealed class LadronesDeOro : TeamGame
{
    protected override int MusicTrack => 1;
    public override string Title => "LADRONES DE ORO";
    public override string Rules => "Coge lingotes de la cámara del centro y llévalos a tu base. Cargado vas más lento y sin acelerón.\nCuélate en la base rival y quédate un momento para ROBARLES un lingote de su montón.\nPlaca con el acelerón a quien lleve oro para que lo suelte. Gana el primero a 15 (o el que más tenga en 3 min).";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón (placaje) · coger/dejar es automático";
    public override Color Accent => new Color(1f, .82f, .25f);
    protected override float CameraDistance => 30f;
    public const float HalfX = 17f, HalfZ = 10f, BaseR = 2.6f, VaultR = 1.7f, StealTime = .6f, Goal = 15f;
    public static Vector3 BaseOf(int t) => new Vector3(t == 0 ? -14f : 14f, 0, 0);

    public sealed class Loose { public Transform T; public Vector3 Pos; public float Since; }
    public readonly List<Loose> Dropped = new();
    public int Vault { get; private set; } = 3;
    public readonly bool[] Carrying = new bool[8];
    readonly float[] pickAfter = new float[8], steal = new float[8];
    float nextBar; Transform[] carried = new Transform[8]; readonly List<GameObject>[] piles = { new(), new() }; readonly List<GameObject> vaultBars = new();
    Material gold;

    protected override void SetupMover(PartyMover p) { p.Speed = 6.6f; p.DashSpeed = 15f; p.DashCooldown = 1.7f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => BaseOf(team) + new Vector3(team == 0 ? 2.5f : -2.5f, .3f, (i - (size - 1) * .5f) * 2f);
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<LadronBot>().Init(this, p);

    protected override void BuildWorld()
    {
        var root = new GameObject("Ciudad del oro").transform;
        gold = EscapeKit.Glow(new Color(1f, .78f, .2f), .9f);
        EscapeKit.Block(root, "Suelo", new Vector3(0, -.5f, 0), new Vector3(HalfX * 2f + 2f, 1f, HalfZ * 2f + 2f), Mat(new Color(.45f, .45f, .5f), .2f), .05f, true);
        for (int x = -4; x <= 4; x++) EscapeKit.Block(root, "Adoquín", new Vector3(x * 4f, .005f, 0), new Vector3(3.9f, .01f, HalfZ * 2f), Mat(x % 2 == 0 ? new Color(.5f, .5f, .55f) : new Color(.46f, .46f, .52f), .2f), .005f, false);
        var wall = Mat(new Color(.62f, .5f, .4f), .2f);
        EscapeKit.Block(root, "Muro", new Vector3(0, 1f, HalfZ + .5f), new Vector3(HalfX * 2f + 2f, 2f, 1f), wall, .1f, true);
        EscapeKit.Block(root, "Muro", new Vector3(0, 1f, -HalfZ - .5f), new Vector3(HalfX * 2f + 2f, 2f, 1f), wall, .1f, true);
        EscapeKit.Block(root, "Muro", new Vector3(HalfX + .5f, 1f, 0), new Vector3(1f, 2f, HalfZ * 2f), wall, .1f, true);
        EscapeKit.Block(root, "Muro", new Vector3(-HalfX - .5f, 1f, 0), new Vector3(1f, 2f, HalfZ * 2f), wall, .1f, true);
        // Vault: an open ring of pillars with a gold floor.
        PartyDecor.Disc(root, "Cámara", new Vector3(0, .02f, 0), VaultR * 2f + .6f, .04f, Mat(new Color(.95f, .8f, .4f), .6f)).GetComponent<Collider>().enabled = false;
        for (int k = 0; k < 6; k++) { var at = Quaternion.Euler(0, k * 60f + 30f, 0) * Vector3.forward * (VaultR + .9f); EscapeKit.Shape(PrimitiveType.Cylinder, root, "Columna", at + Vector3.up * 1.2f, new Vector3(.5f, 1.2f, .5f), Mat(new Color(.85f, .82f, .75f), .3f), true); }
        EscapeKit.Text(root, "BANCO", new Vector3(0, 3.4f, 0), Vector3.zero, .15f, new Color(1f, .85f, .3f)).gameObject.AddComponent<HubBillboard>();
        for (int k = 0; k < 6; k++) { var b = EscapeKit.Block(root, "Lingote", new Vector3((k % 3 - 1) * .55f, .15f + (k / 3) * .25f, 0), new Vector3(.5f, .22f, .3f), gold, .03f, false); vaultBars.Add(b); }
        for (int t = 0; t < 2; t++)
        {
            var bp = BaseOf(t);
            PartyDecor.Disc(root, "Base " + TeamNames[t], bp + Vector3.up * .02f, BaseR * 2f, .04f, EscapeKit.Glow(TeamColors[t], .6f)).GetComponent<Collider>().enabled = false;
            EscapeKit.Block(root, "Caja fuerte", bp + new Vector3(t == 0 ? -2.4f : 2.4f, .8f, 0), new Vector3(.8f, 1.6f, 1.8f), Mat(Color.Lerp(TeamColors[t], new Color(.3f, .3f, .35f), .5f), .4f), .08f, true);
            for (int k = 0; k < 20; k++) { var b = EscapeKit.Block(root, "Oro", bp + new Vector3((k % 4 - 1.5f) * .55f, .15f + (k / 4) * .25f, (k % 2 == 0 ? .2f : -.2f)), new Vector3(.5f, .22f, .3f), gold, .03f, false); b.SetActive(false); piles[t].Add(b); }
        }
        var cover = Mat(new Color(.7f, .45f, .35f), .2f);
        foreach (var p in new[] { new Vector3(-7f, 0, 5f), new Vector3(7f, 0, -5f), new Vector3(-7f, 0, -5f), new Vector3(7f, 0, 5f), new Vector3(0, 0, 7.5f), new Vector3(0, 0, -7.5f) })
            EscapeKit.Block(root, "Puesto", p + Vector3.up * .7f, new Vector3(2.4f, 1.4f, 1.2f), cover, .08f, true);
        EscapeKit.PointLight(root, new Vector3(0, 6f, 0), new Color(1f, .85f, .5f), 18f, 1.4f);
        Sun(.95f); Camera.main.backgroundColor = new Color(.25f, .25f, .35f);
    }

    protected override void OnBegin()
    {
        foreach (var p in Players) { var b = EscapeKit.Block(p.transform, "Lingote cargado", Vector3.up * 2.05f, new Vector3(.6f, .26f, .36f), gold, .03f, false); b.SetActive(false); carried[p.Slot] = b.transform; }
        nextBar = 3f;
    }

    public bool InBase(PartyMover p, int team) => TeamBot.Flat(p.transform.position, BaseOf(team)) < BaseR;

    void SetCarry(PartyMover p, bool on)
    {
        Carrying[p.Slot] = on; p.Speed = on ? 5.3f : 6.6f; p.CanDash = !on;
        carried[p.Slot].gameObject.SetActive(on);
    }

    protected override void Tick(float dt)
    {
        if (Elapsed >= nextBar) { nextBar = Elapsed + 3.4f; if (Vault < 6) Vault++; }
        foreach (var (by, hit) in DashHits(1.35f, 10f, .9f))
        {
            if (!Carrying[hit.Slot]) continue;
            SetCarry(hit, false); pickAfter[hit.Slot] = Time.time + 1f; Credit(by, .5f); Play("hit", by.IsHuman || hit.IsHuman ? .9f : .45f);
            var go = EscapeKit.Block(null, "Lingote suelto", hit.transform.position + Vector3.up * .2f, new Vector3(.5f, .22f, .3f), gold, .03f, false);
            Dropped.Add(new Loose { T = go.transform, Pos = hit.transform.position + PartyDecor.XZ(Random.insideUnitCircle * .8f) });
            FeedLine(Tag(by) + " le quita el oro a " + Tag(hit)); if (hit.IsHuman) Big("¡TE LO HAN QUITADO!", new Color(1f, .6f, .4f), 1.2f);
        }
        foreach (var p in Players)
        {
            int t = TeamOf(p);
            if (p.transform.position.y < -4f) p.Teleport(SpawnPoint(t, 0, 1));
            if (Carrying[p.Slot])
            {
                if (!InBase(p, t)) continue;
                SetCarry(p, false); Score[t]++; Credit(p, 1f); Play("coin", t == Team[0] ? .8f : .4f);
                MultiverseFX.Burst(BaseOf(t) + Vector3.up, new Color(1f, .85f, .3f), 18, 6); FeedLine(Tag(p) + " guarda un lingote (" + Score[t] + ")");
                if (Score[t] >= Goal) { Finish(t); return; }
                continue;
            }
            if (Time.time < pickAfter[p.Slot] || p.Stunned) continue;
            if (Vault > 0 && TeamBot.Flat(p.transform.position, Vector3.zero) < VaultR) { Vault--; SetCarry(p, true); PlayFor(p, "coin", .6f); if (p.IsHuman) Big("¡A TU BASE!", TeamColors[t], 1f); continue; }
            var loose = Dropped.FirstOrDefault(l => TeamBot.Flat(l.Pos, p.transform.position) < 1f);
            if (loose != null) { Dropped.Remove(loose); Destroy(loose.T.gameObject); SetCarry(p, true); continue; }
            if (InBase(p, 1 - t) && Score[1 - t] > 0)
            {
                steal[p.Slot] += dt;
                if (steal[p.Slot] >= StealTime) { steal[p.Slot] = 0; Score[1 - t]--; SetCarry(p, true); Credit(p, 1f); Play("steal", .8f); FeedLine(Tag(p) + " ROBA un lingote al " + TeamNames[1 - t]); if (p.IsHuman) Big("¡ROBADO! ¡CORRE!", TeamColors[t], 1.2f); }
            }
            else steal[p.Slot] = 0f;
        }
        for (int i = Dropped.Count - 1; i >= 0; i--)
        {
            var l = Dropped[i]; l.Since += dt;
            if (l.Since > 12f) { Destroy(l.T.gameObject); Dropped.RemoveAt(i); Vault = Mathf.Min(6, Vault + 1); }
        }
    }

    public float Stealing(PartyMover p) => steal[p.Slot] / StealTime;

    protected override void Present()
    {
        for (int k = 0; k < vaultBars.Count; k++) if (vaultBars[k].activeSelf != k < Vault) vaultBars[k].SetActive(k < Vault);
        for (int t = 0; t < 2; t++) for (int k = 0; k < piles[t].Count; k++) { bool on = k < Score[t]; if (piles[t][k].activeSelf != on) piles[t][k].SetActive(on); }
        foreach (var l in Dropped) { l.T.position = Vector3.Lerp(l.T.position, l.Pos + Vector3.up * (.2f + Mathf.Sin(Time.time * 4f) * .08f), Time.deltaTime * 10f); l.T.Rotate(0, 120f * Time.deltaTime, 0); }
    }

    protected override void HudExtra()
    {
        if (Human == null) return;
        int t = Team[0];
        string line = Carrying[0] ? "¡llevas oro! a tu base (" + TeamNames[t] + ")" : steal[0] > 0f ? "robando… " + Mathf.RoundToInt(Stealing(Human) * 100f) + "%" : "lingotes en el banco: " + Vault + " · roba en la base rival · placa a quien lleve oro";
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), line, PartyHud.Small, Carrying[0] ? Accent : Color.white);
    }
}

/// <summary>Bot ladrón: lleva el oro a casa, recoge lingotes sueltos, va al banco, placa a los portadores rivales, roba o defiende.</summary>
public sealed class LadronBot : MonoBehaviour
{
    LadronesDeOro g; PartyMover me; float skill, think; Vector3 goal; PartyMover chase;
    public void Init(LadronesDeOro game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove) { if (me != null) me.InMove = Vector3.zero; return; }
        int t = g.TeamOf(me); var pos = me.transform.position;
        if (g.Carrying[me.Slot]) { TeamBot.Go(me, LadronesDeOro.BaseOf(t)); chase = null; return; }
        if (chase != null && !g.Carrying[chase.Slot] && !g.InBase(chase, t)) chase = null;
        if (Time.time >= think)
        {
            think = Time.time + Mathf.Lerp(.8f, .3f, skill);
            float best = -1e9f; chase = null;
            void Try(float s, Vector3 at, PartyMover who = null) { s += Random.value; if (s > best) { best = s; goal = at; chase = who; } }
            foreach (var l in g.Dropped) Try(8f - TeamBot.Flat(l.Pos, pos) * .6f, l.Pos);
            int mates = g.Of(t).Count(m => m != me && !g.Carrying[m.Slot] && TeamBot.Flat(m.transform.position, Vector3.zero) < 4f);
            if (g.Vault > 0) Try(5f - TeamBot.Flat(pos, Vector3.zero) * .25f - mates * 2.2f, Vector3.zero);
            foreach (var e in g.Of(1 - t)) if (g.Carrying[e.Slot]) Try(7f - TeamBot.Flat(e.transform.position, pos) * .4f + skill * 2f, e.transform.position, e);
            var thief = g.Of(1 - t).FirstOrDefault(e => g.InBase(e, t) && !g.Carrying[e.Slot]);
            if (thief != null) Try(6f - TeamBot.Flat(thief.transform.position, pos) * .3f, thief.transform.position, thief);
            if (g.Score[1 - t] > 0) Try(3f + g.Score[1 - t] * .3f - TeamBot.Flat(pos, LadronesDeOro.BaseOf(1 - t)) * .15f, LadronesDeOro.BaseOf(1 - t) + PartyDecor.XZ(Random.insideUnitCircle * .8f));
        }
        if (chase != null)
        {
            goal = chase.transform.position + chase.Velocity * .3f * skill;
            if (TeamBot.Flat(chase.transform.position, pos) < 2.1f && me.DashReady >= 1f && Random.value < skill + .3f) me.InDash = true;
        }
        TeamBot.Go(me, goal, .3f);
    }
}
