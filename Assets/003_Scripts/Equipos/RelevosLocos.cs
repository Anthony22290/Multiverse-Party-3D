using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// RELEVOS LOCOS (equipos, 2026-11-27) · Cada equipo tiene su calle con vallas y barras giratorias. Corre uno a la vez:
/// llega a la bandera del fondo, vuelve y le pasa el testigo al siguiente. Salta las vallas y las barras. A mitad de
/// calle hay un botón de SABOTAJE: si lo pisas, las barras del rival giran el doble durante 4 s. Gana quien acabe antes.
/// </summary>
public sealed class RelevosLocos : TeamGame
{
    protected override int MusicTrack => 0;
    public override string Title => "RELEVOS LOCOS";
    public override string Rules => "Corre uno a la vez: ve hasta la bandera del fondo, vuelve y pasa el testigo al siguiente.\nSalta las vallas y las barras que giran (si te dan, sales volando).\nPisa el botón amarillo de SABOTAJE y las barras del rival irán el doble de rápido. ¡Gana el que termine antes!";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón · espera tu turno en la cola";
    public override Color Accent => new Color(1f, .85f, .3f);
    protected override float CameraDistance => 27f;
    protected override Vector3 CameraFocus { get { float x = 0; int n = 0; for (int t = 0; t < 2; t++) { var r = Runner(t); if (r != null) { x += r.transform.position.x; n++; } } return new Vector3(n > 0 ? x / n * .7f : 0, 0, 0); } }

    public const float StartX = -15f, TurnX = 15f, LaneHalf = 2.4f, BarR = 2.3f;
    public static float LaneZ(int t) => t == 0 ? -3.5f : 3.5f;
    public static readonly float[] Hurdles = { -11f, -3f, 3f, 11f };
    public static readonly float[] Sweepers = { -7f, 7f };
    public static Vector3 PadPos(int t) => new Vector3(0, 0, LaneZ(t) + (t == 0 ? -1.4f : 1.4f));

    readonly List<PartyMover>[] order = { new(), new() };
    readonly int[] leg = new int[2], phase = new int[2];
    readonly float[] saboUntil = new float[2], hitCool = new float[8];
    readonly bool[] padUsed = new bool[2];
    public int Legs { get; private set; }
    readonly float[,] angle = new float[2, 2];
    Transform[,] bars = new Transform[2, 2]; Material[] padMats = new Material[2]; Transform[] batons = new Transform[2];

    public PartyMover Runner(int t) => order[t].Count == 0 ? null : order[t][leg[t] % order[t].Count];
    public int LegPhase(int t) => phase[t];
    public bool PadReady(int t) => !padUsed[t];
    public float AngularSpeed(int t) => 120f * (1f + Elapsed / 240f) * (Time.time < saboUntil[t] ? 2.2f : 1f);
    public float Angle(int t, int k) => angle[t, k];
    public static Vector3 Pivot(int t, int k) => new Vector3(Sweepers[k], 0, LaneZ(t));

    protected override void SetupMover(PartyMover p) { p.Speed = 0f; p.JumpSpeed = 7.5f; p.CanJump = false; p.CanDash = false; p.DashSpeed = 13f; p.DashCooldown = 2f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => new Vector3(StartX - 2.5f - i * 1.3f, .3f, LaneZ(team));
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<RelevosBot>().Init(this, p);
    protected override string ScoreText(int team) => Legs == 0 ? "0" : leg[team] + "/" + Legs;

    protected override void BuildWorld()
    {
        var root = new GameObject("Pista de relevos").transform;
        EscapeKit.Block(root, "Suelo", new Vector3(-2f, -.5f, 0), new Vector3(44f, 1f, 16f), Mat(new Color(.42f, .7f, .38f), .05f), .05f, true);
        var wall = Mat(new Color(.95f, .95f, 1f), .3f);
        EscapeKit.Block(root, "Muro central", new Vector3(-2f, .7f, 0), new Vector3(42f, 1.4f, .6f), wall, .08f, true);
        EscapeKit.Block(root, "Muro", new Vector3(-2f, .7f, -6.3f), new Vector3(42f, 1.4f, .6f), wall, .08f, true);
        EscapeKit.Block(root, "Muro", new Vector3(-2f, .7f, 6.3f), new Vector3(42f, 1.4f, .6f), wall, .08f, true);
        EscapeKit.Block(root, "Fondo", new Vector3(TurnX + 2.5f, .7f, 0), new Vector3(.6f, 1.4f, 13f), wall, .08f, true);
        EscapeKit.Block(root, "Fondo", new Vector3(-22.7f, .7f, 0), new Vector3(.6f, 1.4f, 13f), wall, .08f, true);
        for (int t = 0; t < 2; t++)
        {
            float z = LaneZ(t);
            EscapeKit.Block(root, "Calle", new Vector3(0, .005f, z), new Vector3(TurnX - StartX + 4f, .01f, LaneHalf * 2f), Mat(Color.Lerp(TeamColors[t], new Color(.85f, .45f, .35f), .5f), .2f), .005f, false);
            EscapeKit.Block(root, "Salida", new Vector3(StartX, .02f, z), new Vector3(.25f, .02f, LaneHalf * 2f), Mat(Color.white, .3f), .005f, false);
            EscapeKit.Block(root, "Meta", new Vector3(TurnX, .02f, z), new Vector3(.25f, .02f, LaneHalf * 2f), EscapeKit.Glow(TeamColors[t], 1.1f), .005f, false);
            PartyDecor.Pole(root, new Vector3(TurnX + 1.3f, 0, z), 3.2f, TeamColors[t]);
            foreach (var hx in Hurdles)
            {
                EscapeKit.Block(root, "Valla", new Vector3(hx, .3f, z), new Vector3(.35f, .6f, LaneHalf * 2f), Mat(new Color(1f, 1f, 1f), .3f), .05f, true);
                EscapeKit.Block(root, "Franja valla", new Vector3(hx, .55f, z), new Vector3(.38f, .1f, LaneHalf * 2f + .02f), Mat(TeamColors[t], .3f), .02f, false);
            }
            for (int k = 0; k < 2; k++)
            {
                var pv = Pivot(t, k);
                EscapeKit.Shape(PrimitiveType.Cylinder, root, "Eje", pv + Vector3.up * .5f, new Vector3(.4f, .5f, .4f), Mat(new Color(.3f, .3f, .38f), .4f), true);
                var b = new GameObject("Barra giratoria").transform; b.SetParent(root, false); b.position = pv;
                EscapeKit.Block(b, "Barra", new Vector3(0, .42f, 0), new Vector3(BarR * 2f, .25f, .25f), EscapeKit.Glow(new Color(1f, .45f, .3f), 1.2f), .03f, false);
                bars[t, k] = b; angle[t, k] = k * 90f + t * 45f;
            }
            padMats[t] = EscapeKit.Glow(new Color(1f, .9f, .2f), 1.4f);
            PartyDecor.Disc(root, "Botón sabotaje", PadPos(t) + Vector3.up * .03f, 1.6f, .06f, padMats[t]).GetComponent<Collider>().enabled = false;
            var lbl = EscapeKit.Text(root, "SABOTAJE", PadPos(t) + new Vector3(0, .12f, t == 0 ? -1.05f : 1.05f), new Vector3(90, 0, 0), .09f, new Color(1f, .95f, .5f));
            batons[t] = EscapeKit.Shape(PrimitiveType.Cylinder, null, "Testigo", Vector3.zero, new Vector3(.22f, .35f, .22f), EscapeKit.Glow(TeamColors[t], 1.5f), false).transform;
        }
        PartyDecor.Bunting(root, new Vector3(StartX, 3.4f, -6.3f), new Vector3(StartX, 3.4f, 6.3f), 10);
        PartyDecor.Bunting(root, new Vector3(TurnX, 3.4f, -6.3f), new Vector3(TurnX, 3.4f, 6.3f), 10);
        var rnd = new System.Random(5);
        for (int k = 0; k < 14; k++) { PartyDecor.Tree(root, new Vector3(-20f + k * 3f, 0, 10f + (k % 2) * 2f), 1.1f, rnd); PartyDecor.Tree(root, new Vector3(-19f + k * 3f, 0, -10f - (k % 2) * 2f), 1.1f, rnd); }
        Sun(); Camera.main.backgroundColor = new Color(.6f, .82f, 1f);
    }

    protected override void OnBegin()
    {
        for (int t = 0; t < 2; t++) order[t] = Of(t).OrderBy(p => p.Slot).ToList();
        Legs = Mathf.Max(order[0].Count, order[1].Count);
        for (int t = 0; t < 2; t++) Activate(t);
    }

    void Activate(int t)
    {
        var run = Runner(t);
        for (int i = 0; i < order[t].Count; i++)
        {
            var p = order[t][i]; bool on = p == run;
            p.Speed = on ? 7f : 0f; p.CanJump = on; p.CanDash = on;
        }
        // Queue the others behind the start line, in running order.
        int q = 0;
        for (int k = 1; k < order[t].Count; k++) { var p = order[t][(leg[t] + k) % order[t].Count]; if (p != run) p.Teleport(new Vector3(StartX - 2.5f - q++ * 1.3f, .3f, LaneZ(t))); }
        run.Teleport(new Vector3(StartX - .8f, .3f, LaneZ(t)));
        phase[t] = 0; padUsed[t] = false;
        if (run.IsHuman && State != Phase.Menu) { Big("¡TE TOCA! ¡CORRE!", TeamColors[t], 1.4f); Play("go", .8f); }
    }

    protected override void Tick(float dt)
    {
        for (int t = 0; t < 2; t++)
            for (int k = 0; k < 2; k++) angle[t, k] = (angle[t, k] + AngularSpeed(t) * dt * (k == 0 ? 1f : -1f)) % 360f;
        for (int t = 0; t < 2; t++)
        {
            var r = Runner(t); if (r == null) continue;
            var pos = r.transform.position;
            // Sweeping bars.
            for (int k = 0; k < 2; k++)
            {
                Vector3 local = pos - Pivot(t, k); local.y = 0; float dist = local.magnitude;
                if (dist > BarR + .3f || dist < .2f || pos.y > .7f || Time.time < hitCool[r.Slot]) continue;
                float a = angle[t, k] * Mathf.Deg2Rad; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float off = Mathf.Abs(d.x * local.z - d.z * local.x);
                if (off > .4f) continue;
                hitCool[r.Slot] = Time.time + 1f;
                var away = new Vector3(-d.z, 0, d.x) * Mathf.Sign(Vector3.Dot(local, d)) * (k == 0 ? 1f : -1f);
                r.Knock(away * 7f + Vector3.up * 5f, .9f); PlayFor(r, "hit", .9f);
                MultiverseFX.Burst(pos + Vector3.up, new Color(1f, .5f, .3f), 14, 6); trauma = Mathf.Max(trauma, r.IsHuman ? .4f : .15f);
                FeedLine(Tag(r) + " se come una barra");
            }
            // Sabotage pad.
            if (!padUsed[t] && TeamBot.Flat(pos, PadPos(t)) < 1f)
            {
                padUsed[t] = true; saboUntil[1 - t] = Time.time + 4f; Credit(r, .5f);
                Big("¡SABOTAJE DEL " + TeamNames[t] + "!", TeamColors[t], 1.4f); Play("zap", .8f); FeedLine(Tag(r) + " sabotea al " + TeamNames[1 - t]);
                MultiverseFX.Burst(PadPos(t) + Vector3.up, new Color(1f, .9f, .2f), 20, 6);
            }
            if (pos.y < -4f) r.Teleport(new Vector3(phase[t] == 0 ? StartX : TurnX, .3f, LaneZ(t)));
            // Progress.
            if (phase[t] == 0 && pos.x > TurnX - .3f) { phase[t] = 1; MultiverseFX.Burst(pos + Vector3.up * 2f, TeamColors[t], 16, 6); if (r.IsHuman) Big("¡AHORA VUELVE!", TeamColors[t], 1.1f); }
            else if (phase[t] == 1 && pos.x < StartX + .3f)
            {
                leg[t]++; Score[t] = leg[t]; Credit(r, 1f); Play("ding", t == Team[0] ? .8f : .45f);
                FeedLine(Tag(r) + " pasa el testigo (" + leg[t] + "/" + Legs + ")");
                if (leg[t] >= Legs) { Finish(t); return; }
                Activate(t);
            }
        }
    }

    protected override void EndByTime()
    {
        float Prog(int t) { var r = Runner(t); if (r == null) return 0; float x = Mathf.InverseLerp(StartX, TurnX, r.transform.position.x); return leg[t] + (phase[t] == 0 ? x * .5f : .5f + (1f - x) * .5f); }
        float a = Prog(0), b = Prog(1);
        Finish(a > b ? 0 : b > a ? 1 : -1);
    }

    protected override void Present()
    {
        for (int t = 0; t < 2; t++)
        {
            for (int k = 0; k < 2; k++) if (bars[t, k] != null) bars[t, k].rotation = Quaternion.Euler(0, -angle[t, k], 0);
            EscapeKit.SetGlow(padMats[t], padUsed[t] ? new Color(.4f, .4f, .4f) : new Color(1f, .9f, .2f), padUsed[t] ? .4f : 1.2f + .5f * Mathf.Sin(Time.time * 6f));
            var r = Runner(t);
            if (r != null && batons[t] != null) { batons[t].position = r.transform.position + Vector3.up * 2.2f; batons[t].Rotate(0, 200f * Time.deltaTime, 0, Space.World); }
        }
    }

    protected override void HudExtra()
    {
        if (Human == null || State != Phase.Playing) return;
        int t = Team[0]; var r = Runner(t);
        string line = r == Human ? (phase[t] == 0 ? "→ corre hasta la bandera del fondo · salta vallas y barras" : "← ¡vuelve a la salida para pasar el testigo!")
            : "espera tu turno · corre " + r.DisplayName;
        if (Time.time < saboUntil[t]) line = "¡TE HAN SABOTEADO! las barras van el doble de rápido";
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), line, PartyHud.Small, Time.time < saboUntil[t] ? new Color(1f, .6f, .4f) : Color.white);
    }
}

/// <summary>Bot de relevos: solo se mueve cuando le toca; salta vallas y barras (con algo de error) y pisa el sabotaje.</summary>
public sealed class RelevosBot : MonoBehaviour
{
    RelevosLocos g; PartyMover me; float skill, nextJump;
    public void Init(RelevosLocos game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove) { if (me != null) me.InMove = Vector3.zero; return; }
        int t = g.TeamOf(me);
        if (g.Runner(t) != me) { me.InMove = Vector3.zero; return; }
        var pos = me.transform.position; float dir = g.LegPhase(t) == 0 ? 1f : -1f;
        Vector3 goal = new Vector3(dir > 0 ? RelevosLocos.TurnX + 1f : RelevosLocos.StartX - 1f, 0, RelevosLocos.LaneZ(t));
        var pad = RelevosLocos.PadPos(t);
        if (dir > 0 && g.PadReady(t) && pos.x > -3f && pos.x < 1.5f) goal = pad + Vector3.right * 1.2f;
        else goal.z = Mathf.Lerp(pos.z, RelevosLocos.LaneZ(t) + (t == 0 ? .9f : -.9f), .5f);   // keep away from the bar pivots a bit
        TeamBot.Go(me, goal, .3f);
        if (Time.time < nextJump) return;
        bool danger = false;
        foreach (var h in RelevosLocos.Hurdles) { float ahead = (h - pos.x) * dir; if (ahead > .45f && ahead < 1.25f) danger = true; }
        for (int k = 0; k < 2; k++)
        {
            Vector3 local = pos + me.Velocity * .12f - RelevosLocos.Pivot(t, k); local.y = 0; float dist = local.magnitude;
            if (dist > RelevosLocos.BarR + .4f) continue;
            float a = (g.Angle(t, k) + g.AngularSpeed(t) * .16f * (k == 0 ? 1f : -1f)) * Mathf.Deg2Rad; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            if (Mathf.Abs(d.x * local.z - d.z * local.x) < .55f) danger = true;
        }
        if (danger && me.Grounded)
        {
            nextJump = Time.time + .45f;
            if (Random.value < .55f + skill * .45f) me.InJump = true;
        }
    }
}
