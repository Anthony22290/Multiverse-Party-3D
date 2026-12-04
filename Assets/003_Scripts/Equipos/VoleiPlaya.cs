using System.Linq;
using UnityEngine;

/// <summary>
/// VOLEI PLAYA (equipos, 2026-11-27) · Un balón de playa que flota mucho y una red en medio. Tócalo para devolverlo al
/// otro lado (sale hacia donde miras). Salta y usa el acelerón con el balón alto para hacer un REMATE rápido y raso.
/// Si el balón cae en tu campo, punto para el rival; si lo mandas fuera, también. Primero a 10 (o más puntos en 3 min).
/// </summary>
public sealed class VoleiPlaya : TeamGame
{
    protected override int MusicTrack => 2;
    public override string Title => "VOLEI PLAYA";
    public override string Rules => "Toca el balón para mandarlo al otro campo (sale hacia donde miras). ¡Que no caiga en tu arena!\nSalta y pulsa acelerón con el balón alto para un REMATE rápido. La sombra te dice dónde va a caer.\nSi cae en tu campo o lo mandas fuera, punto para el otro equipo. Gana el primero a 10.";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: remate (con el balón alto)";
    public override Color Accent => new Color(1f, .78f, .35f);
    protected override float CameraDistance => 25f;
    protected override float CameraPitch => 50f;
    protected override Vector3 CameraFocus => new Vector3(Ball.x * .25f, 0, -1f);
    public const float HalfX = 10f, HalfZ = 6f, NetH = 2.5f, R = .55f, G = 12f, Goal = 10f;

    public Vector3 Ball, Vel; public int LastTeam = -1; int lastSlot = -1;
    readonly float[] cool = new float[8]; float serveAt = -1f; int server; int lastTouchTeam = -1;
    Transform ball, shadow;
    public bool Live => serveAt < 0f;
    public static float SideSign(int team) => team == 0 ? -1f : 1f;

    protected override void SetupMover(PartyMover p) { p.Speed = 7f; p.JumpSpeed = 8f; p.DashSpeed = 11f; p.DashCooldown = 1.2f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => new Vector3(SideSign(team) * (i % 2 == 0 ? 6.5f : 3f), .3f, ((i / 2) - (size - 1) / 4f) * 4f * (i % 2 == 0 ? 1 : -1));
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<VoleiBot>().Init(this, p);

    protected override void BuildWorld()
    {
        var root = new GameObject("Playa").transform;
        EscapeKit.Block(root, "Arena", new Vector3(0, -.5f, 0), new Vector3(40f, 1f, 38f), Mat(new Color(.96f, .86f, .6f), .05f), .05f, true);
        EscapeKit.Block(root, "Mar", new Vector3(0, -.3f, 24f), new Vector3(90f, .4f, 20f), EscapeKit.Glow(new Color(.25f, .65f, .9f), .6f), .05f, false);
        var line = Mat(Color.white, .3f);
        EscapeKit.Block(root, "Línea", new Vector3(0, .02f, HalfZ), new Vector3(HalfX * 2f, .02f, .14f), line, .005f, false);
        EscapeKit.Block(root, "Línea", new Vector3(0, .02f, -HalfZ), new Vector3(HalfX * 2f, .02f, .14f), line, .005f, false);
        EscapeKit.Block(root, "Línea", new Vector3(HalfX, .02f, 0), new Vector3(.14f, .02f, HalfZ * 2f), line, .005f, false);
        EscapeKit.Block(root, "Línea", new Vector3(-HalfX, .02f, 0), new Vector3(.14f, .02f, HalfZ * 2f), line, .005f, false);
        for (int t = 0; t < 2; t++) EscapeKit.Block(root, "Campo", new Vector3(SideSign(t) * HalfX * .5f, .01f, 0), new Vector3(HalfX, .01f, HalfZ * 2f), Mat(Color.Lerp(TeamColors[t], new Color(.96f, .86f, .6f), .72f), .05f), .005f, false);
        // Net (players can't cross; the ball is simulated by hand).
        var wallMid = EscapeKit.Block(root, "Pared red", new Vector3(0, 3f, 0), new Vector3(.4f, 6f, 24f), line, .01f, true); wallMid.GetComponent<Renderer>().enabled = false;
        EscapeKit.Block(root, "Red", new Vector3(0, NetH - .6f, 0), new Vector3(.06f, 1.2f, HalfZ * 2f + 1f), Mat(new Color(.2f, .2f, .25f), .1f), .01f, false);
        EscapeKit.Block(root, "Cinta", new Vector3(0, NetH, 0), new Vector3(.1f, .12f, HalfZ * 2f + 1f), Mat(Color.white, .4f), .01f, false);
        for (int s = -1; s <= 1; s += 2) EscapeKit.Shape(PrimitiveType.Cylinder, root, "Poste", new Vector3(0, NetH * .5f, s * (HalfZ + .6f)), new Vector3(.18f, NetH * .5f, .18f), Mat(new Color(.9f, .9f, .95f), .5f), false);
        var low = Mat(new Color(.85f, .7f, .5f), .2f);
        EscapeKit.Block(root, "Borde", new Vector3(0, .5f, 13f), new Vector3(40f, 1f, .6f), low, .05f, true);
        EscapeKit.Block(root, "Borde", new Vector3(0, .5f, -13f), new Vector3(40f, 1f, .6f), low, .05f, true);
        EscapeKit.Block(root, "Borde", new Vector3(19.5f, .5f, 0), new Vector3(.6f, 1f, 26f), low, .05f, true);
        EscapeKit.Block(root, "Borde", new Vector3(-19.5f, .5f, 0), new Vector3(.6f, 1f, 26f), low, .05f, true);
        var rnd = new System.Random(2);
        for (int k = 0; k < 8; k++)
        {
            var at = new Vector3(-16f + k * 4.5f, 0, 11f);
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Palmera", at + Vector3.up * 2.2f, new Vector3(.35f, 2.2f, .35f), Mat(new Color(.6f, .45f, .3f)), false);
            for (int f = 0; f < 5; f++) EscapeKit.Block(root, "Hoja", at + Vector3.up * 4.4f + Quaternion.Euler(0, f * 72f + k * 13f, 0) * Vector3.forward * .9f, new Vector3(.4f, .08f, 1.9f), Mat(new Color(.3f, .7f, .35f)), .02f, false, new Vector3(-15f, f * 72f + k * 13f, 0));
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Sombrilla", new Vector3(-15f + k * 4.2f, 2f, -16f), new Vector3(2.4f, .05f, 2.4f), Mat(Color.HSVToRGB((float)rnd.NextDouble(), .6f, 1f)), false);
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Palo", new Vector3(-15f + k * 4.2f, 1f, -16f), new Vector3(.08f, 1f, .08f), Mat(Color.white), false);
        }
        var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); b.name = "Balón de playa"; Object.Destroy(b.GetComponent<Collider>());
        b.transform.localScale = Vector3.one * R * 2f; b.GetComponent<Renderer>().sharedMaterial = Mat(Color.white, .5f);
        for (int k = 0; k < 3; k++) EscapeKit.Shape(PrimitiveType.Sphere, b.transform, "Gajo", Vector3.zero, new Vector3(1.02f, 1.02f, .35f), Mat(new[] { new Color(1f, .35f, .35f), new Color(.35f, .6f, 1f), new Color(1f, .85f, .3f) }[k], .5f), false, new Vector3(0, k * 60f, 0));
        ball = b.transform;
        shadow = PartyDecor.Disc(root, "Sombra", Vector3.up * .03f, 1f, .01f, Mat(new Color(.2f, .15f, .1f), 0f)).transform; shadow.GetComponent<Collider>().enabled = false;
        Sun(1.15f); Camera.main.backgroundColor = new Color(.55f, .82f, 1f);
        server = Random.Range(0, 2); Serve();
    }

    void Serve()
    {
        serveAt = Time.time + 1.6f; if (State == Phase.Playing) Play("whistle", .5f);
        Ball = new Vector3(SideSign(server) * 6f, 5f, Random.Range(-2f, 2f)); Vel = Vector3.zero; LastTeam = -1; lastTouchTeam = -1; lastSlot = -1;
    }

    /// <summary>Where the ball will be when it falls to height <paramref name="h"/> (ignores the net).</summary>
    public Vector3 Predict(float h)
    {
        Vector3 p = Ball, v = Vel;
        if (!Live) return new Vector3(p.x, 0, p.z);
        for (int i = 0; i < 200; i++) { v.y -= G * .02f; p += v * .02f; if (v.y < 0 && p.y <= h) break; }
        p.y = 0; return p;
    }

    /// <summary>Sends the ball from <paramref name="p"/> to <paramref name="target"/> (on the other side).</summary>
    public void Hit(PartyMover p, Vector3 target, bool spike)
    {
        int t = TeamOf(p);
        target.x = -SideSign(t) * Mathf.Clamp(Mathf.Abs(target.x), 1.5f, HalfX - .6f); target.z = Mathf.Clamp(target.z, -HalfZ + .5f, HalfZ - .5f); target.y = R;
        if (spike)
        {
            Vector3 d = target - Ball; Vel = d.normalized * 17f; Vel.y = Mathf.Min(Vel.y, -1.5f);
            if (Ball.y < NetH + .6f) Vel.y = 2f;
            MultiverseFX.Burst(Ball, p.Color, 18, 8); trauma = Mathf.Max(trauma, .3f); PlayFor(p, "kick", 1f);
            FeedLine(Tag(p) + " ¡REMATA!");
        }
        else
        {
            float apex = Mathf.Max(Ball.y + 1f, 3.9f + Random.Range(-.4f, .5f));
            float vy = Mathf.Sqrt(2f * G * (apex - Ball.y));
            float tf = vy / G + Mathf.Sqrt(2f * (apex - R) / G);
            Vector3 flat = target - Ball; flat.y = 0;
            Vel = flat / tf + Vector3.up * vy;
            SurvivalKit.Puff(Ball, Color.white, 4, .3f); PlayFor(p, "bump", .8f);
        }
        LastTeam = t; lastTouchTeam = t; lastSlot = p.Slot; cool[p.Slot] = Time.time + .45f;
    }

    protected override void Tick(float dt)
    {
        if (serveAt > 0f) { if (Time.time < serveAt) return; serveAt = -1f; Vel = new Vector3(0, -1f, 0); }
        // Touches.
        foreach (var p in Players)
        {
            if (Time.time < cool[p.Slot] || p.Stunned) continue;
            int t = TeamOf(p);
            if (Mathf.Sign(Ball.x) != SideSign(t) && Mathf.Abs(Ball.x) > .3f) continue;
            float dy = Ball.y - p.transform.position.y;
            if (dy < .25f || dy > 2.6f || TeamBot.Flat(Ball, p.transform.position) > 1.2f) continue;
            bool spike = p.Dashing && dy > 1.5f && Ball.y > NetH - .2f;
            Vector3 target;
            if (p.IsHuman && !p.BotControlled) { var f = p.transform.forward; target = new Vector3(-SideSign(t) * (spike ? 7.5f : 6f), 0, p.transform.position.z + f.z * 6f); }
            else target = GetComponentTarget(p, spike);
            Hit(p, target, spike);
            break;
        }
        Vector3 prev = Ball;
        Vel.y -= G * dt; Ball += Vel * dt;
        // Net.
        if (Mathf.Sign(prev.x) != Mathf.Sign(Ball.x) && Ball.y < NetH + R * .6f && Mathf.Abs(Ball.z) < HalfZ + .6f)
        { Ball.x = Mathf.Sign(prev.x) * (R + .1f); Vel.x = -Vel.x * .3f; Vel.z *= .5f; SurvivalKit.Puff(Ball, Color.white, 4, .3f); }
        if (Ball.y <= R)
        {
            int point;
            bool inside = Mathf.Abs(Ball.x) <= HalfX + .1f && Mathf.Abs(Ball.z) <= HalfZ + .1f;
            int landedSide = Ball.x < 0 ? 0 : 1;
            if (inside) point = 1 - landedSide;
            else point = lastTouchTeam >= 0 ? 1 - lastTouchTeam : 1 - landedSide;
            Score[point]++; Play("point", .8f); if (lastSlot >= 0 && LastTeam == point) Credit(Players[lastSlot], 1f);
            MultiverseFX.Burst(new Vector3(Ball.x, .5f, Ball.z), TeamColors[point], 26, 7); trauma = .35f;
            Big((inside ? "¡PUNTO DEL " : "¡FUERA! punto del ") + TeamNames[point] + "!", TeamColors[point], 1.4f);
            FeedLine((inside ? "punto del " : "fuera · punto del ") + TeamNames[point] + " (" + Score[0] + " - " + Score[1] + ")");
            if (Score[point] >= Goal) { Finish(point); return; }
            server = point; Serve();
        }
        foreach (var p in Players) if (p.transform.position.y < -4f) p.Teleport(SpawnPoint(TeamOf(p), 0, 1));
    }

    Vector3 GetComponentTarget(PartyMover p, bool spike)
    {
        var bot = p.GetComponent<VoleiBot>();
        return bot != null ? bot.Aim(spike) : new Vector3(-SideSign(TeamOf(p)) * 6f, 0, 0);
    }

    protected override void Present()
    {
        if (ball == null) return;
        ball.position = Ball; ball.Rotate(new Vector3(Vel.z, 0, -Vel.x) * 30f * Time.deltaTime, Space.World);
        float h = Mathf.Max(0, Ball.y - R);
        shadow.position = new Vector3(Ball.x, .03f, Ball.z); shadow.localScale = new Vector3(1.3f - Mathf.Min(.8f, h * .08f), .005f, 1.3f - Mathf.Min(.8f, h * .08f));
    }

    protected override void HudExtra()
    {
        if (Human == null) return;
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), Live ? "primero a " + (int)Goal + " · toca el balón para devolverlo · salta + acelerón = remate" : "saca el " + TeamNames[server] + "…", PartyHud.Small, Color.white);
    }
}

/// <summary>Bot de vóley: el más cercano va a donde caerá el balón; los demás se colocan delante y detrás. Salta y remata cerca de la red.</summary>
public sealed class VoleiBot : MonoBehaviour
{
    VoleiPlaya g; PartyMover me; float skill, think, nextJump, seenAt; Vector3 goal, err, lastVel;
    public void Init(VoleiPlaya game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    /// <summary>Picks a spot on the other side far from the rivals (better bots choose better).</summary>
    public Vector3 Aim(bool spike)
    {
        int t = g.TeamOf(me); Vector3 best = Vector3.zero; float bs = -1f;
        int tries = 1 + Mathf.RoundToInt(skill * 4f);
        for (int i = 0; i < tries; i++)
        {
            var c = new Vector3(-VoleiPlaya.SideSign(t) * Random.Range(2f, VoleiPlaya.HalfX - 1f), 0, Random.Range(-VoleiPlaya.HalfZ + 1f, VoleiPlaya.HalfZ - 1f));
            float s = g.Of(1 - t).Min(e => TeamBot.Flat(e.transform.position, c));
            if (s > bs) { bs = s; best = c; }
        }
        // Weak bots sometimes overshoot.
        if (Random.value > .75f + skill * .25f) best.z += Random.Range(-3f, 3f);
        return best;
    }

    void Update()
    {
        if (g == null || !g.CanMove) { if (me != null) me.InMove = Vector3.zero; return; }
        int t = g.TeamOf(me); float side = VoleiPlaya.SideSign(t); var pos = me.transform.position;
        if (Time.time >= think)
        {
            think = Time.time + Mathf.Lerp(.35f, .1f, skill);
            Vector3 hv = new Vector3(g.Vel.x, 0, g.Vel.z), hl = new Vector3(lastVel.x, 0, lastVel.z);
            if ((hv - hl).sqrMagnitude > 4f) { seenAt = Time.time + Mathf.Lerp(.45f, .12f, skill); err = PartyDecor.XZ(Random.insideUnitCircle * Mathf.Lerp(1.5f, .25f, skill)); }
            lastVel = g.Vel;
            Vector3 land = g.Predict(1.4f) + err;
            bool coming = g.Live && (Mathf.Sign(land.x) == side) && Mathf.Abs(land.x) < VoleiPlaya.HalfX + 2.5f;
            var mates = g.Of(t).OrderBy(p => TeamBot.Flat(p.transform.position, land)).ToList();
            int rank = mates.IndexOf(me);
            if (coming && rank == 0) { if (Time.time >= seenAt) goal = land + new Vector3(side * .35f, 0, 0); }
            else
            {
                int idx = g.Of(t).OrderBy(p => p.Slot).ToList().IndexOf(me), n = mates.Count;
                float zz = (idx - (n - 1) * .5f) * (VoleiPlaya.HalfZ * 1.6f / Mathf.Max(1, n));
                goal = new Vector3(side * (idx % 2 == 0 ? 6.5f : 3f), 0, zz);
            }
            goal.x = side < 0 ? Mathf.Min(goal.x, -.6f) : Mathf.Max(goal.x, .6f);
        }
        TeamBot.Go(me, goal, .3f);
        // Jump to meet a high ball; spike near the net.
        if (Time.time >= nextJump && g.Live && me.Grounded && Mathf.Sign(g.Ball.x) == side)
        {
            float d = TeamBot.Flat(g.Ball, pos), h = g.Ball.y - pos.y;
            if (d < 1.6f && h > 2f && h < 3.6f && g.Vel.y < 1f)
            {
                nextJump = Time.time + .8f;
                if (Random.value < .4f + skill * .5f) { me.InJump = true; if (Mathf.Abs(pos.x) < 4.5f && Random.value < skill) Invoke(nameof(Spike), .18f); }
            }
        }
    }

    void Spike() { if (me != null && me.DashReady >= 1f) me.InDash = true; }
}
