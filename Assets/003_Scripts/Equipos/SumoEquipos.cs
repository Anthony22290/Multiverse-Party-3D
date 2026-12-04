using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// SUMO EN EQUIPO (equipos, 2026-11-27) · Una plataforma redonda de baldosas sobre el agua. Empuja a los rivales con el
/// acelerón para tirarlos. A partir de los 15 s el borde se va rompiendo (las baldosas parpadean en rojo antes de caer).
/// La ronda la gana el equipo al que le quede alguien arriba. Al mejor de 3 rondas.
/// </summary>
public sealed class SumoEquipos : TeamGame
{
    protected override int MusicTrack => 3;
    public override string Title => "SUMO EN EQUIPO";
    public override string Rules => "Todos a la plataforma. Empuja a los rivales con el acelerón para tirarlos al agua.\nA los 15 s el borde empieza a romperse: las baldosas parpadean en rojo y después caen.\nGana la ronda el equipo que siga arriba. Al mejor de 3 rondas.";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón (empujón fuerte)";
    public override Color Accent => new Color(1f, .5f, .55f);
    protected override float CameraDistance => 27f;
    protected override Vector3 CameraFocus => Vector3.zero;
    public const float StartR = 10.5f, MinR = 2.4f, Tile = 1.5f;

    sealed class Slab { public GameObject Go; public Vector3 Home; public float R; public Material M; public float WarnAt = -1f; public bool Down; public Color C; }
    readonly List<Slab> slabs = new();
    float roundStart, pauseUntil; int round = 1;
    public float CurrentR => Mathf.Max(MinR, StartR - Mathf.Max(0f, Time.time - roundStart - 12f) * .28f);
    public bool Paused => Time.time < pauseUntil;

    protected override void SetupMover(PartyMover p) { p.Speed = 6.2f; p.DashSpeed = 13f; p.DashCooldown = 2.1f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) { float a = (team == 0 ? 180f : 0f) + (i - (size - 1) * .5f) * 26f; return Quaternion.Euler(0, a + 90f, 0) * Vector3.forward * 6.5f + Vector3.up * .3f; }
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<SumoBot>().Init(this, p);

    protected override void BuildWorld()
    {
        var root = new GameObject("Dohyo flotante").transform;
        int n = Mathf.CeilToInt(StartR / Tile);
        for (int x = -n; x <= n; x++)
            for (int z = -n; z <= n; z++)
            {
                var c = new Vector3(x * Tile, -.5f, z * Tile); float r = new Vector2(c.x, c.z).magnitude;
                if (r > StartR) continue;
                var col = (x + z) % 2 == 0 ? new Color(.95f, .85f, .62f) : new Color(.9f, .78f, .55f);
                if (r < 2.2f) col = Color.Lerp(col, Accent, .35f);
                var m = new Material(Mat(col, .15f));
                slabs.Add(new Slab { Go = EscapeKit.Block(root, "Baldosa", c, new Vector3(Tile - .04f, 1f, Tile - .04f), m, .04f, true), Home = c, R = r, M = m, C = col });
            }
        for (int k = 0; k < 24; k++) { float a = k * 15f; EscapeKit.Block(root, "Cuerda del borde", Quaternion.Euler(0, a, 0) * Vector3.forward * (StartR + .8f) + Vector3.down * 1.4f, new Vector3(2.8f, .3f, .3f), Mat(new Color(.75f, .2f, .2f)), .05f, false, new Vector3(0, a + 90f, 0)); }
        EscapeKit.Block(root, "Agua", new Vector3(0, -6f, 0), new Vector3(120f, .5f, 120f), EscapeKit.Glow(new Color(.2f, .5f, .85f), .55f), .05f, false);
        for (int k = 0; k < 4; k++) { float a = k * 90f + 45f; var at = Quaternion.Euler(0, a, 0) * Vector3.forward * 17f; PartyDecor.Pole(root, at + Vector3.down * 5.8f, 9f, k % 2 == 0 ? TeamColors[0] : TeamColors[1]); }
        PartyDecor.Floaters(root, 40, Vector3.zero, 22f, -4f, 8f, new[] { new Color(1f, .6f, .7f), Color.white }, .25f, 1f, true);
        Sun(1f); Camera.main.backgroundColor = new Color(.95f, .7f, .55f);
    }

    protected override void OnBegin() { roundStart = Time.time; }

    protected override void Tick(float dt)
    {
        if (Paused) { roundStart = Time.time; return; }
        foreach (var (by, hit) in DashHits(1.4f, 9f + Mathf.Max(0f, Time.time - roundStart) * .06f, .5f)) { Credit(by, .3f); Play("bump", by.IsHuman || hit.IsHuman ? .9f : .4f); }
        foreach (var p in Players) if (!p.Out) Credit(p, dt * .1f);
        // Crumbling edge.
        float cr = CurrentR;
        foreach (var s in slabs)
        {
            if (s.Down) { s.Go.transform.position += Vector3.down * 6f * dt; continue; }
            if (s.WarnAt < 0f && s.R > cr + .3f) s.WarnAt = Time.time + 1.5f;
            if (s.WarnAt > 0f && Time.time >= s.WarnAt) { if (Random.value < .15f) Play("crack", .35f); s.Down = true; s.Go.GetComponent<Collider>().enabled = false; }
        }
        foreach (var p in Players)
        {
            if (p.Out || p.transform.position.y > -2.5f) continue;
            p.SetOut(); PlayFor(p, "splash", .9f); MultiverseFX.Burst(p.transform.position + Vector3.up * 2f, new Color(.4f, .7f, 1f), 18, 6);
            FeedLine(Tag(p) + " cae al agua");
            if (p.IsHuman) Big("¡AL AGUA!", new Color(.5f, .8f, 1f), 1.6f);
        }
        bool redAlive = Of(0).Any(p => !p.Out), blueAlive = Of(1).Any(p => !p.Out);
        if (redAlive && blueAlive) return;
        int w = redAlive ? 0 : blueAlive ? 1 : -1;
        Play("round", .8f);
        if (w >= 0) { Score[w]++; FeedLine("ronda " + round + " para el " + TeamNames[w]); if (Score[w] >= 2) { Finish(w); return; } Big("¡RONDA PARA EL " + TeamNames[w] + "!", TeamColors[w], 2.2f); }
        else Big("¡RONDA NULA!", Color.white, 2f);
        round++; pauseUntil = Time.time + 2.6f; Invoke(nameof(NextRound), 2.4f);
    }

    void NextRound()
    {
        if (State == Phase.Finished) return;
        foreach (var s in slabs) { s.Down = false; s.WarnAt = -1f; s.Go.transform.position = s.Home; s.Go.GetComponent<Collider>().enabled = true; s.M.SetColor("_BaseColor", s.C); }
        int[] idx = new int[2]; int[] size = { Of(0).Count(), Of(1).Count() };
        foreach (var p in Players) { int t = TeamOf(p); var at = SpawnPoint(t, idx[t]++, size[t]); if (p.Out) p.Revive(at); else p.Teleport(at); }
        Big("RONDA " + round, Accent, 1.4f);
    }

    protected override void EndByTime()
    {
        if (Score[0] != Score[1]) { Finish(Score[0] > Score[1] ? 0 : 1); return; }
        int a = Of(0).Count(p => !p.Out), b = Of(1).Count(p => !p.Out);
        Finish(a > b ? 0 : b > a ? 1 : -1);
    }

    protected override void Present()
    {
        foreach (var s in slabs)
            if (!s.Down && s.WarnAt > 0f) s.M.SetColor("_BaseColor", Mathf.Repeat(Time.time * 6f, 1f) < .5f ? new Color(1f, .3f, .25f) : s.C);
    }

    protected override void HudExtra()
    {
        if (Human == null) return;
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), "ronda " + round + " · al mejor de 3 · " + (Human.Out ? "estás en el agua, ¡anima!" : "¡empuja con el acelerón!"), PartyHud.Small, Color.white);
    }
}

/// <summary>Bot de sumo: se pone entre el centro y un rival y lo embiste hacia fuera; si está cerca del borde, vuelve al centro.</summary>
public sealed class SumoBot : MonoBehaviour
{
    SumoEquipos g; PartyMover me; float skill, think; PartyMover target; Vector3 goal;
    public void Init(SumoEquipos game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove || me.Out || g.Paused) { if (me != null) me.InMove = Vector3.zero; return; }
        var pos = me.transform.position; Vector3 flat = new Vector3(pos.x, 0, pos.z);
        if (Time.time >= think || target == null || target.Out)
        {
            think = Time.time + Mathf.Lerp(.9f, .35f, skill);
            target = g.Of(1 - g.TeamOf(me)).Where(e => !e.Out).OrderBy(e => TeamBot.Flat(e.transform.position, pos) - e.transform.position.magnitude * .3f + Random.value).FirstOrDefault();
        }
        if (flat.magnitude > g.CurrentR - Mathf.Min(1.8f, g.CurrentR * .35f)) { TeamBot.Go(me, Vector3.zero); return; }   // too close to the edge
        if (target == null) { TeamBot.Go(me, Vector3.zero); return; }
        Vector3 ep = target.transform.position; ep.y = 0;
        Vector3 outward = ep.sqrMagnitude > .1f ? ep.normalized : Vector3.forward;
        goal = ep - outward * 1.3f;
        Vector3 toE = ep - flat; float d = toE.magnitude;
        if (d < 2.4f && flat.magnitude < g.CurrentR - Mathf.Min(3.2f, g.CurrentR * .45f) && Vector3.Dot(toE.normalized, outward) > .5f - skill * .2f && me.DashReady >= 1f && Random.value < (skill + .2f) * Time.deltaTime * 4f)
        { TeamBot.Go(me, ep); me.InDash = true; return; }
        // Sidestep a rival dash coming at us.
        if (target.Dashing && d < 3f && Random.value < skill * .5f) { goal = flat + Vector3.Cross(Vector3.up, toE.normalized) * 2f; }
        TeamBot.Go(me, TeamBot.Flat(flat, goal) > 2.5f ? goal : Vector3.Lerp(goal, ep, .35f));
    }
}
