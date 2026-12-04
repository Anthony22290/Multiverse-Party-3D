using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// BALDOSAS DE COLORES (equipos, 2026-11-27) · Un suelo de baldosas de 4 colores sobre el vacío. Se canta un color y hay
/// unos segundos para subirse a una baldosa de ese color: las demás caen. Luego vuelven con colores nuevos y cada vez hay
/// menos tiempo. Empuja a los rivales fuera de las baldosas buenas con el acelerón. Gana el equipo al que le quede gente.
/// </summary>
public sealed class BaldosasColores : TeamGame
{
    protected override int MusicTrack => 4;
    public override string Title => "BALDOSAS DE COLORES";
    public override string Rules => "Se canta un color: súbete a una baldosa de ESE color antes de que acabe la barra. Las demás caen.\nLuego vuelven con colores nuevos y cada vez hay menos tiempo.\nEmpuja a los rivales con el acelerón para tirarlos. Gana el equipo que siga en pie (o con más gente en 2:30).";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón (empujón)";
    public override Color Accent => new Color(.85f, .6f, 1f);
    public override float RoundSeconds => 150f;
    protected override float CameraDistance => 26f;
    protected override Vector3 CameraFocus => Vector3.zero;
    public const int N = 8; public const float Size = 2.2f;
    public static readonly string[] Names = { "VERDE", "AMARILLO", "MORADO", "NARANJA" };
    public static readonly Color[] Colors = { new Color(.35f, .9f, .4f), new Color(1f, .9f, .25f), new Color(.65f, .4f, 1f), new Color(1f, .55f, .2f) };

    public sealed class Tile { public GameObject Go; public Material M; public int C; public Vector3 Home; public bool Down; }
    public readonly List<Tile> Tiles = new();
    public enum Step { Idle, Call, Drop }
    public Step Now { get; private set; } = Step.Idle;
    public int Called { get; private set; } = -1;
    float stepEnd, callLen; int calls;
    public float CallLeft => Mathf.Clamp01((stepEnd - Time.time) / Mathf.Max(.01f, callLen));

    protected override void SetupMover(PartyMover p) { p.Speed = 6.8f; p.DashSpeed = 15f; p.DashCooldown = 1.9f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => new Vector3((team == 0 ? -1 : 1) * 4.5f, .3f, (i - (size - 1) * .5f) * 2.4f);
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<BaldosasBot>().Init(this, p);
    protected override string ScoreText(int team) => Of(team).Count(p => !p.Out) + " en pie";

    protected override void BuildWorld()
    {
        var root = new GameObject("Suelo de colores").transform;
        for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                var pos = new Vector3((x - (N - 1) * .5f) * Size, -.25f, (z - (N - 1) * .5f) * Size);
                var m = new Material(Mat(Color.white, .25f));
                var go = EscapeKit.Block(root, "Baldosa", pos, new Vector3(Size - .08f, .5f, Size - .08f), m, .06f, true);
                Tiles.Add(new Tile { Go = go, M = m, Home = pos });
            }
        Shuffle();
        EscapeKit.Block(root, "Vacío", new Vector3(0, -14f, 0), new Vector3(120f, .5f, 120f), EscapeKit.Glow(new Color(.18f, .08f, .28f), .5f), .05f, false);
        for (int k = 0; k < 4; k++) { float a = k * 90f + 45f; PartyDecor.Pole(root, Quaternion.Euler(0, a, 0) * Vector3.forward * 13.5f + Vector3.down * 6f, 9f, Colors[k]); }
        PartyDecor.Floaters(root, 60, Vector3.zero, 18f, -10f, 6f, Colors, .3f, 1f, true);
        Sun(1f); Camera.main.backgroundColor = new Color(.14f, .08f, .22f);
    }

    void Shuffle()
    {
        var bag = new List<int>(); for (int i = 0; i < Tiles.Count; i++) bag.Add(i % 4);
        for (int i = bag.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (bag[i], bag[j]) = (bag[j], bag[i]); }
        for (int i = 0; i < Tiles.Count; i++) { Tiles[i].C = bag[i]; Tiles[i].M.SetColor("_BaseColor", Colors[bag[i]]); }
    }

    protected override void OnBegin() { Now = Step.Idle; stepEnd = 0f; }

    protected override void Tick(float dt)
    {
        if (stepEnd <= 0f) stepEnd = Time.time + 1.5f;
        DashHits(1.35f, 11f, .6f);
        foreach (var p in Players) if (!p.Out) Credit(p, dt);
        if (Time.time >= stepEnd)
        {
            switch (Now)
            {
                case Step.Idle:
                    Called = Random.Range(0, 4); calls++;
                    callLen = Mathf.Max(1.5f, 4.2f - calls * .22f);
                    Now = Step.Call; stepEnd = Time.time + callLen;
                    Big("¡" + Names[Called] + "!", Colors[Called], callLen); Play("round", .8f);
                    break;
                case Step.Call:
                    foreach (var t in Tiles) if (t.C != Called) { t.Down = true; t.Go.GetComponent<Collider>().enabled = false; }
                    Now = Step.Drop; stepEnd = Time.time + 2.2f; Play("crack", .8f);
                    break;
                case Step.Drop:
                    foreach (var t in Tiles) { t.Down = false; t.Go.transform.position = t.Home; t.Go.GetComponent<Collider>().enabled = true; }
                    Shuffle(); Now = Step.Idle; stepEnd = Time.time + Mathf.Max(.6f, 1.4f - calls * .05f); Called = -1;
                    break;
            }
        }
        foreach (var t in Tiles) if (t.Down) t.Go.transform.position += Vector3.down * 9f * dt;
        foreach (var p in Players)
        {
            if (p.Out || p.transform.position.y > -3f) continue;
            p.SetOut(); PlayFor(p, "fall", .9f); FeedLine(Tag(p) + " cae al vacío");
            if (p.IsHuman) Big("¡TE HAS CAÍDO!", new Color(1f, .5f, .5f), 1.6f);
        }
        for (int t = 0; t < 2; t++) if (!Of(t).Any(p => !p.Out)) { Finish(Of(1 - t).Any(p => !p.Out) ? 1 - t : -1); return; }
    }

    protected override void EndByTime()
    {
        int a = Of(0).Count(p => !p.Out), b = Of(1).Count(p => !p.Out);
        Finish(a > b ? 0 : b > a ? 1 : -1);
    }

    protected override void Present()
    {
        if (Now == Step.Call)
            foreach (var t in Tiles) t.M.SetColor("_BaseColor", t.C == Called ? Colors[t.C] * (1.05f + .2f * Mathf.Sin(Time.time * 12f)) : Color.Lerp(Colors[t.C], new Color(.3f, .3f, .35f), (1f - CallLeft) * .6f));
    }

    protected override void HudExtra()
    {
        float W = PartyHud.W, H = PartyHud.H;
        if (Now == Step.Call)
        {
            var r = new Rect(W * .5f - 220, H - 120, 440, 30);
            MultiverseUI.DrawMeter(r, CallLeft, new Color(.1f, .1f, .16f, .9f), Colors[Called]);
            PartyHud.Label(new Rect(0, H - 86, W, 30), "¡súbete a una baldosa " + Names[Called] + "!", PartyHud.Small, Colors[Called]);
        }
        else if (Human != null) PartyHud.Label(new Rect(0, H - 40, W, 26), Human.Out ? "estás fuera · ¡anima a tu equipo!" : "atento al próximo color…", PartyHud.Small, Color.white);
    }
}

/// <summary>Bot de baldosas: reacciona al color (más o menos rápido), elige una baldosa buena cercana y poco disputada, y empuja rivales.</summary>
public sealed class BaldosasBot : MonoBehaviour
{
    BaldosasColores g; PartyMover me; float skill, reactAt = -1f; int seenCall = -2; Vector3 goal; bool hasGoal;
    public void Init(BaldosasColores game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove || me.Out) { if (me != null) me.InMove = Vector3.zero; return; }
        var pos = me.transform.position;
        if (g.Now == BaldosasColores.Step.Call)
        {
            if (seenCall != g.Called || !hasGoal && reactAt < 0f) { seenCall = g.Called; reactAt = Time.time + Mathf.Lerp(.9f, .2f, skill) + Random.value * .3f; hasGoal = false; }
            if (!hasGoal && Time.time >= reactAt)
            {
                int c = g.Called; if (Random.value > .9f + skill * .1f) c = Random.Range(0, 4);   // a bad bot sometimes misreads
                var best = g.Tiles.Where(t => t.C == c).OrderBy(t => TeamBot.Flat(t.Home, pos) + g.Players.Count(o => o != me && !o.Out && TeamBot.Flat(o.transform.position, t.Home) < 1.2f) * 2.5f).FirstOrDefault();
                if (best != null) { goal = best.Home; hasGoal = true; }
            }
            if (hasGoal)
            {
                TeamBot.Go(me, goal, .5f);
                var enemy = g.Of(1 - g.TeamOf(me)).Where(e => !e.Out && TeamBot.Flat(e.transform.position, pos) < 1.8f).FirstOrDefault();
                if (enemy != null && me.DashReady >= 1f && TeamBot.Flat(pos, goal) < 1f && Random.value < skill * Time.deltaTime * 4f) { TeamBot.Go(me, enemy.transform.position); me.InDash = true; }
                return;
            }
            me.InMove = Vector3.zero; return;
        }
        hasGoal = false; reactAt = -1f;
        if (g.Now == BaldosasColores.Step.Drop) { me.InMove = Vector3.zero; return; }
        // Idle: drift towards the middle area, away from the very edge.
        Vector3 flat = new Vector3(pos.x, 0, pos.z);
        TeamBot.Go(me, flat.magnitude > 5f ? flat * .6f : flat, .6f);
    }
}
