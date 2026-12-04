using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// COMBA GIGANTE (equipos, 2026-11-27) · Cada equipo en su plataforma redonda con una barra enorme que gira a ras de
/// suelo: hay que saltarla. Cada vez va más rápido y a los 50 s sale una segunda barra. Cada jugador aguanta 3 golpes.
/// De vez en cuando aparece un botón de SABOTAJE en tu plataforma: písalo y la barra del rival acelera y cambia de
/// sentido. Gana el equipo al que le quede alguien (o el que tenga más gente en pie en 2:30).
/// </summary>
public sealed class CombaGigante : TeamGame
{
    protected override int MusicTrack => 3;
    public override string Title => "COMBA GIGANTE";
    public override string Rules => "Una barra gigante gira a ras de suelo en tu plataforma: ¡SALTA cuando llegue! Cada vez va más rápida.\nCada jugador aguanta 3 golpes. A los 50 s sale una segunda barra.\nPisa el botón de SABOTAJE cuando aparezca: la barra del rival acelera y cambia de sentido. Gana el que siga en pie.";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón";
    public override Color Accent => new Color(.6f, 1f, .6f);
    public override float RoundSeconds => 150f;
    protected override float CameraDistance => 27f;
    protected override Vector3 CameraFocus => Vector3.zero;
    public const float PlatR = 6f, PostR = 1.4f, BarY = .35f, Lives = 3;
    public static Vector3 Centre(int t) => new Vector3(t == 0 ? -8.5f : 8.5f, 0, 0);

    readonly float[] prevAngle = new float[2];
    readonly float[] angle = new float[2], dirSign = { 1f, -1f }, saboUntil = new float[2], padAt = new float[2];
    readonly bool[] padOn = new bool[2]; readonly Vector3[] pad = new Vector3[2];
    readonly int[] lives = new int[8]; readonly float[] safe = new float[8];
    Transform[,] bars = new Transform[2, 2]; Transform[] pads = new Transform[2];
    public static bool DebugHits;
    public bool Double => Elapsed >= 50f;
    public int LivesOf(PartyMover p) => lives[p.Slot];
    public bool PadOn(int t) => padOn[t];
    public Vector3 PadPos(int t) => pad[t];
    /// <summary>Signed angular speed (degrees/s) of team <paramref name="t"/>'s bars.</summary>
    public float Omega(int t) => dirSign[t] * (50f + Elapsed * .8f) * (Time.time < saboUntil[t] ? 1.7f : 1f);
    /// <summary>Angles (degrees) of the bars of a platform; each bar has two arms, so they repeat every 180°.</summary>
    public IEnumerable<float> Bars(int t) { yield return angle[t]; if (Double) yield return angle[t] + 90f; }

    protected override void SetupMover(PartyMover p) { p.Speed = 5.5f; p.JumpSpeed = 7f; p.DashSpeed = 12f; p.DashCooldown = 2f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => Centre(team) + Quaternion.Euler(0, i * 360f / Mathf.Max(1, size) + 30f, 0) * Vector3.forward * 3.6f + Vector3.up * .3f;
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<CombaBot>().Init(this, p);
    protected override string ScoreText(int team) => Of(team).Count(p => !p.Out) + " en pie";

    protected override void BuildWorld()
    {
        var root = new GameObject("Plataformas de la comba").transform;
        EscapeKit.Block(root, "Abismo", new Vector3(0, -10f, 0), new Vector3(120f, .5f, 120f), EscapeKit.Glow(new Color(.1f, .25f, .18f), .5f), .05f, false);
        for (int t = 0; t < 2; t++)
        {
            var c = Centre(t);
            PartyDecor.Disc(root, "Plataforma " + TeamNames[t], c + Vector3.down * .5f, PlatR * 2f + .6f, 1f, Mat(Color.Lerp(TeamColors[t], new Color(.9f, .9f, .85f), .55f), .2f));
            PartyDecor.Disc(root, "Anillo", c + Vector3.up * .005f, PlatR * 1.2f, .01f, Mat(Color.Lerp(TeamColors[t], new Color(.9f, .9f, .85f), .4f), .2f)).GetComponent<Collider>().enabled = false;
            for (int k = 0; k < 28; k++)
            {
                float a = k * 360f / 28f; var at = c + Quaternion.Euler(0, a, 0) * Vector3.forward * (PlatR + .25f);
                var w = EscapeKit.Block(root, "Barandilla", at + Vector3.up * 1f, new Vector3(1.45f, 2f, .2f), Mat(Color.white, .3f), .03f, true); w.transform.rotation = Quaternion.Euler(0, a, 0);
                w.GetComponent<Renderer>().enabled = false;
                EscapeKit.Block(root, "Borde", at + Vector3.up * .2f, new Vector3(1.45f, .4f, .2f), Mat(TeamColors[t], .3f), .03f, false, new Vector3(0, a, 0));
            }
            PartyDecor.Disc(root, "Eje", c + Vector3.up * .6f, PostR * 2f, 1.2f, Mat(new Color(.3f, .3f, .38f), .4f));
            for (int b = 0; b < 2; b++)
            {
                var bar = new GameObject("Comba").transform; bar.SetParent(root, false); bar.position = c;
                EscapeKit.Block(bar, "Barra", new Vector3(0, BarY, 0), new Vector3(PlatR * 2f, .28f, .28f), EscapeKit.Glow(b == 0 ? new Color(1f, .4f, .3f) : new Color(1f, .8f, .2f), 1.3f), .04f, false);
                bars[t, b] = bar; bar.gameObject.SetActive(b == 0);
            }
            pads[t] = PartyDecor.Disc(root, "Sabotaje", c, 1.5f, .08f, EscapeKit.Glow(new Color(1f, .9f, .2f), 1.5f)).transform;
            pads[t].GetComponent<Collider>().enabled = false; pads[t].gameObject.SetActive(false);
            angle[t] = t * 45f; padAt[t] = 8f + t * 2f;
        }
        PartyDecor.Floaters(root, 50, Vector3.zero, 22f, -6f, 8f, new[] { new Color(.6f, 1f, .6f), new Color(1f, 1f, .6f) }, .25f, 1f, true);
        Sun(1f); Camera.main.backgroundColor = new Color(.18f, .3f, .25f);
    }

    protected override void OnBegin() { foreach (var p in Players) lives[p.Slot] = (int)Lives; }

    protected override void Tick(float dt)
    {
        var swept = new float[2];
        for (int t = 0; t < 2; t++) { swept[t] = Mathf.Abs(Omega(t)) * dt; prevAngle[t] = angle[t]; angle[t] = Mathf.Repeat(angle[t] + Omega(t) * dt, 360f); }
        foreach (var p in Players)
        {
            if (p.Out) continue;
            Credit(p, dt);
            int t = TeamOf(p); var pos = p.transform.position;
            if (pos.y < -3f) { p.Teleport(SpawnPoint(t, p.Slot, 8)); continue; }
            if (pos.y > .38f || Time.time < safe[p.Slot]) continue;
            Vector3 local = pos - Centre(t); local.y = 0; float r = local.magnitude;
            if (r < PostR + .2f || r > PlatR + .2f) continue;
            float phi = Mathf.Atan2(local.z, local.x) * Mathf.Rad2Deg;
            foreach (var a in Bars(t))
            {
                // Hit only when a bar sweeps across our angle during this frame (fair at any frame rate).
                float toUs = Mathf.Repeat((phi - (a - Mathf.Sign(Omega(t)) * swept[t])) * Mathf.Sign(Omega(t)), 180f);
                if (toUs > swept[t] + .5f) continue;
                float rad = a * Mathf.Deg2Rad; var d = new Vector3(Mathf.Cos(rad), 0, Mathf.Sin(rad));
                safe[p.Slot] = Time.time + 1f;
                if (DebugHits) Debug.LogWarning($"[Comba] hit {p.DisplayName} y={pos.y:0.00} r={r:0.0} grounded={p.Grounded} vy={p.Velocity.y:0.0} lastJump={(p.GetComponent<CombaBot>() != null ? Time.time - p.GetComponent<CombaBot>().LastJump : -1):0.00} stunned={p.Stunned} sabo={(Time.time < saboUntil[t])} a={a:0} phi={Mathf.Atan2(local.z, local.x) * Mathf.Rad2Deg:0} w={Omega(t):0} T={Time.time:0.00}");
                lives[p.Slot]--; PlayFor(p, "hit", .9f);
                var push = new Vector3(-d.z, 0, d.x) * Mathf.Sign(Vector3.Dot(local, d)) * -Mathf.Sign(Omega(t));
                MultiverseFX.Burst(pos + Vector3.up, new Color(1f, .5f, .3f), 18, 6); trauma = Mathf.Max(trauma, p.IsHuman ? .5f : .15f);
                if (lives[p.Slot] <= 0) { p.SetOut(); FeedLine(Tag(p) + " queda eliminado"); if (p.IsHuman) Big("¡ELIMINADO!", new Color(1f, .5f, .4f), 1.8f); }
                else { p.Knock(push * 5f + Vector3.up * 4f, .5f); FeedLine(Tag(p) + " tropieza (le quedan " + lives[p.Slot] + ")"); if (p.IsHuman) Big("¡AY! te quedan " + lives[p.Slot], new Color(1f, .7f, .4f), 1.4f); }
                break;
            }
        }
        // Sabotage pads.
        for (int t = 0; t < 2; t++)
        {
            if (!padOn[t] && Elapsed >= padAt[t])
            {
                padOn[t] = true; float a = Random.Range(0f, 360f) * Mathf.Deg2Rad; float r = Random.Range(2.2f, PlatR - 1f);
                pad[t] = Centre(t) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                pads[t].position = pad[t] + Vector3.up * .03f; pads[t].gameObject.SetActive(true);
            }
            if (!padOn[t]) continue;
            var who = Of(t).FirstOrDefault(p => !p.Out && TeamBot.Flat(p.transform.position, pad[t]) < .9f);
            if (who == null) continue;
            padOn[t] = false; pads[t].gameObject.SetActive(false); Credit(who, 2f); padAt[t] = Elapsed + Random.Range(8f, 12f);
            saboUntil[1 - t] = Time.time + 4f; dirSign[1 - t] = -dirSign[1 - t];
            Big("¡SABOTAJE DEL " + TeamNames[t] + "!", TeamColors[t], 1.4f); Play("zap", .8f); FeedLine(Tag(who) + " sabotea la comba del " + TeamNames[1 - t]);
            MultiverseFX.Burst(pad[t] + Vector3.up, new Color(1f, .9f, .2f), 20, 6);
        }
        if (Double && !bars[0, 1].gameObject.activeSelf) { bars[0, 1].gameObject.SetActive(true); bars[1, 1].gameObject.SetActive(true); Big("¡DOBLE COMBA!", Accent, 1.8f); Play("whistle", .8f); }
        for (int t = 0; t < 2; t++) if (!Of(t).Any(p => !p.Out)) { Finish(Of(1 - t).Any(p => !p.Out) ? 1 - t : -1); return; }
    }

    protected override void EndByTime()
    {
        int a = Of(0).Count(p => !p.Out), b = Of(1).Count(p => !p.Out);
        if (a == b) { a = Of(0).Sum(p => p.Out ? 0 : lives[p.Slot]); b = Of(1).Sum(p => p.Out ? 0 : lives[p.Slot]); }
        Finish(a > b ? 0 : b > a ? 1 : -1);
    }

    protected override void Present()
    {
        for (int t = 0; t < 2; t++)
        {
            for (int b = 0; b < 2; b++) bars[t, b].rotation = Quaternion.Euler(0, -(angle[t] + b * 90f), 0);
            if (padOn[t]) pads[t].localScale = new Vector3(1.5f, .04f, 1.5f) * (1f + .12f * Mathf.Sin(Time.time * 8f));
        }
    }

    protected override void HudExtra()
    {
        if (Human == null) return;
        int t = Team[0];
        string line = Human.Out ? "estás fuera · ¡anima a tu equipo!" : "vidas: " + lives[0] + " · ¡salta la barra!" + (padOn[t] ? " · ¡hay un botón de SABOTAJE en tu plataforma!" : "");
        if (Time.time < saboUntil[t]) line = "¡OS HAN SABOTEADO! la barra va más rápida y ha cambiado de sentido";
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), line, PartyHud.Small, Time.time < saboUntil[t] ? new Color(1f, .6f, .4f) : Color.white);
    }
}

/// <summary>Bot de comba: salta calculando cuándo le llega la barra (con error según nivel) y corre a por el sabotaje.</summary>
public sealed class CombaBot : MonoBehaviour
{
    CombaGigante g; PartyMover me; float skill, lead, nextJump, think; Vector3 spot;
    public float LastJump = -9f;
    public void Init(CombaGigante game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove || me.Out) { if (me != null) me.InMove = Vector3.zero; return; }
        int t = g.TeamOf(me); var c = CombaGigante.Centre(t); var pos = me.transform.position;
        // Move only in and out along our own radius (walking around the circle runs into the bar from behind).
        if (Time.time >= think) { think = Time.time + Random.Range(1.5f, 3f); Vector3 l0 = pos - c; l0.y = 0; if (l0.sqrMagnitude < .01f) l0 = Vector3.forward; spot = c + l0.normalized * Random.Range(2.8f, 4.8f); }
        Vector3 goal = g.PadOn(t) && (Random.value < .6f + skill * .4f || TeamBot.Flat(pos, g.PadPos(t)) < 3f) ? g.PadPos(t) : spot;
        Vector3 local = pos - c; local.y = 0;
        float phi = Mathf.Atan2(local.z, local.x) * Mathf.Rad2Deg;
        float w = g.Omega(t); float soon = 99f;
        foreach (var a in g.Bars(t))
        {
            float delta = Mathf.Repeat((phi - a) * Mathf.Sign(w), 180f);   // degrees the bar still has to turn to reach us
            soon = Mathf.Min(soon, delta / Mathf.Abs(w));
        }
        // Stand still while the bar is coming (moving around the circle ruins the timing); walk right after it passes.
        float since = 99f; foreach (var a in g.Bars(t)) since = Mathf.Min(since, Mathf.Repeat((a - phi) * Mathf.Sign(w), 180f) / Mathf.Abs(w));   // time since a bar passed us
        bool padRun = g.PadOn(t) && goal == g.PadPos(t);
        if (soon < .85f || !me.Grounded || (padRun && since < .35f)) me.InMove = Vector3.zero; else TeamBot.Go(me, goal, 1f);
        if (!me.Grounded || Time.time < nextJump || local.magnitude < CombaGigante.PostR + .1f) return;
        if (lead <= 0f) lead = .33f + (Random.value - .5f) * Mathf.Lerp(.24f, .06f, skill);
        if (soon < lead + Time.deltaTime)
        {
            nextJump = Time.time + .45f; lead = 0f;
            if (Random.value < .75f + skill * .25f) { me.InJump = true; LastJump = Time.time; }
            if (CombaGigante.DebugHits) Debug.LogWarning($"[Comba] jump {me.DisplayName} soon={soon:0.00} t={Time.time:0.00} r={local.magnitude:0.0}");
        }
    }
}
