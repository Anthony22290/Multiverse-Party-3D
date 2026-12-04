using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// QUEMADOS (equipos, 2026-11-25) · Balón prisionero. Cada equipo en su mitad de la pista; hay 4 balones. Pasa por
/// encima de un balón de tu lado para cogerlo y lánzalo (E o clic derecho) al rival más cercano que tengas delante.
/// A quien le da un balón, queda fuera. Gana el equipo que deje al otro sin nadie (o el que tenga más vivos al final).
/// </summary>
public sealed class Quemados : TeamGame
{
    protected override int MusicTrack => 4;
    public override string Title => "QUEMADOS";
    public override string Rules => "Cada equipo en su mitad. Pasa por encima de un balón para cogerlo y lánzalo al otro equipo.\nCada jugador aguanta 2 golpes: al segundo, queda fuera. ¡Esquiva los que te tiran!\nGana el equipo que deje al otro sin nadie (o el que tenga más vivos en 2 minutos y medio).";
    public override string Controls => "WASD moverte · Espacio saltar · E o clic derecho: lanzar · Shift o clic: acelerón (esquivar)";
    public override Color Accent => new Color(1f, .6f, .3f);
    public override float RoundSeconds => 150f;
    protected override float CameraDistance => 27f;
    protected override Vector3 CameraFocus => new Vector3(0, 0, -1f);
    public const float HalfX = 13f, HalfZ = 8f, ThrowSpeed = 17f, BallR = .38f, HitR = .8f;
    public const int Lives = 2;
    public readonly int[] LivesLeft = { Lives, Lives, Lives, Lives, Lives, Lives, Lives, Lives };

    public sealed class Ball { public Transform T; public Vector3 Pos, Vel; public int Holder = -1, Team = -1, Owner = -1; public bool Flying; public float Since; }
    public readonly List<Ball> Balls = new();
    readonly float[] pickAfter = new float[8];

    protected override void SetupMover(PartyMover p) { p.Speed = 6.8f; p.DashSpeed = 16f; p.DashCooldown = 1.7f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => new Vector3((team == 0 ? -1 : 1) * (5f + (i % 2) * 3f), .3f, (i - (size - 1) * .5f) * 2.6f);
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<QuemadosBot>().Init(this, p);
    protected override string ScoreText(int team) => Of(team).Count(p => !p.Out) + " vivos";
    public static int SideOf(Vector3 p) => p.x < 0 ? 0 : 1;

    protected override void BuildWorld()
    {
        var root = new GameObject("Pista de quemados").transform;
        EscapeKit.Block(root, "Suelo", new Vector3(0, -.5f, 0), new Vector3(HalfX * 2f + 6f, 1f, HalfZ * 2f + 6f), Mat(new Color(.78f, .55f, .38f), .35f), .05f, true);
        for (int t = 0; t < 2; t++)
            EscapeKit.Block(root, "Mitad", new Vector3((t == 0 ? -1 : 1) * HalfX * .5f, .005f, 0), new Vector3(HalfX, .01f, HalfZ * 2f), Mat(Color.Lerp(TeamColors[t], new Color(.85f, .62f, .42f), .7f), .35f), .005f, false);
        var white = Mat(Color.white, .3f);
        EscapeKit.Block(root, "Línea", new Vector3(0, .02f, 0), new Vector3(.25f, .02f, HalfZ * 2f), white, .005f, false);
        EscapeKit.Block(root, "Línea", new Vector3(0, .02f, HalfZ), new Vector3(HalfX * 2f, .02f, .15f), white, .005f, false);
        EscapeKit.Block(root, "Línea", new Vector3(0, .02f, -HalfZ), new Vector3(HalfX * 2f, .02f, .15f), white, .005f, false);
        // Invisible wall in the middle (players stay in their half; the balls are not physical).
        var mid = EscapeKit.Block(root, "Red central", new Vector3(0, 2f, 0), new Vector3(.4f, 4f, HalfZ * 2f + 2f), white, .01f, true); mid.GetComponent<Renderer>().enabled = false;
        for (int k = -4; k <= 4; k++) EscapeKit.Shape(PrimitiveType.Cylinder, root, "Poste red", new Vector3(0, .5f, k * HalfZ / 4f), new Vector3(.12f, .5f, .12f), Mat(new Color(.95f, .95f, 1f), .5f), false);
        EscapeKit.Block(root, "Cinta red", new Vector3(0, 1f, 0), new Vector3(.08f, .12f, HalfZ * 2f), EscapeKit.Glow(Accent, 1f), .01f, false);
        var wall = Mat(new Color(.4f, .42f, .6f), .3f);
        EscapeKit.Block(root, "Pared", new Vector3(0, 1f, HalfZ + .5f), new Vector3(HalfX * 2f + 2f, 2f, 1f), wall, .1f, true);
        EscapeKit.Block(root, "Pared", new Vector3(0, 1f, -HalfZ - .5f), new Vector3(HalfX * 2f + 2f, 2f, 1f), wall, .1f, true);
        EscapeKit.Block(root, "Pared", new Vector3(HalfX + .5f, 1f, 0), new Vector3(1f, 2f, HalfZ * 2f), wall, .1f, true);
        EscapeKit.Block(root, "Pared", new Vector3(-HalfX - .5f, 1f, 0), new Vector3(1f, 2f, HalfZ * 2f), wall, .1f, true);
        // Gym: back wall, banners and lights.
        EscapeKit.Block(root, "Fondo", new Vector3(0, 5f, HalfZ + 4f), new Vector3(HalfX * 2f + 10f, 10f, 1f), Mat(new Color(.55f, .5f, .7f), .2f), .1f, false);
        PartyDecor.Bunting(root, new Vector3(-HalfX - 2f, 7.5f, HalfZ + 3.4f), new Vector3(HalfX + 2f, 7.5f, HalfZ + 3.4f), 16);
        for (int k = -2; k <= 2; k++) EscapeKit.PointLight(root, new Vector3(k * 6f, 9f, 0), new Color(1f, .95f, .85f), 18f, 1.1f);
        var mat = Mat(new Color(1f, .3f, .25f), .6f);
        for (int b = 0; b < 4; b++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = "Balón " + (b + 1); Object.Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * BallR * 2f; go.GetComponent<Renderer>().sharedMaterial = mat;
            Balls.Add(new Ball { T = go.transform });
        }
        ResetBalls();
        Sun(.9f); Camera.main.backgroundColor = new Color(.2f, .18f, .3f);
    }

    void ResetBalls()
    {
        for (int b = 0; b < Balls.Count; b++)
        {
            var x = Balls[b];
            x.Holder = -1; x.Flying = false; x.Team = -1; x.Vel = Vector3.zero;
            x.Pos = new Vector3((b % 2 == 0 ? -1 : 1) * 2.2f, BallR, (b < 2 ? -1 : 1) * 3f); x.T.position = x.Pos;
        }
    }

    public Ball HeldBy(PartyMover p) => Balls.FirstOrDefault(b => b.Holder == p.Slot);

    /// <summary>Throws the ball <paramref name="p"/> holds towards <paramref name="at"/>.</summary>
    public void Throw(PartyMover p, Vector3 at)
    {
        var b = HeldBy(p); if (b == null) return;
        Vector3 from = p.transform.position + Vector3.up * 1.2f;
        Vector3 d = at + Vector3.up * .9f - from; d.y *= .5f;
        b.Holder = -1; b.Flying = true; b.Team = TeamOf(p); b.Owner = p.Slot; b.Pos = from + d.normalized * .6f; b.Vel = d.normalized * ThrowSpeed; b.Since = 0f;
        pickAfter[p.Slot] = Time.time + .4f;
        PlayFor(p, "throw", .7f);
    }

    /// <summary>The best target for a throw: the nearest living enemy, preferring those in front of <paramref name="p"/>.</summary>
    public PartyMover AimFor(PartyMover p)
    {
        var f = p.transform.forward; f.y = 0;
        return Of(1 - TeamOf(p)).Where(e => !e.Out).OrderBy(e =>
        {
            Vector3 d = e.transform.position - p.transform.position; d.y = 0;
            return d.magnitude * (Vector3.Dot(d.normalized, f.normalized) > .4f ? .5f : 1.2f);
        }).FirstOrDefault();
    }

    protected override void Tick(float dt)
    {
        // Human throw.
        if (Human != null && !Human.Out && !Human.BotControlled && HeldBy(Human) != null)
        {
            var k = Keyboard.current; var m = Mouse.current;
            if ((k != null && (k.eKey.wasPressedThisFrame || k.fKey.wasPressedThisFrame)) || (m != null && m.rightButton.wasPressedThisFrame))
            {
                var t = AimFor(Human);
                Throw(Human, t != null ? t.transform.position + t.Velocity * .15f : Human.transform.position + Human.transform.forward * 10f);
            }
        }
        foreach (var b in Balls)
        {
            if (b.Holder >= 0)
            {
                var h = Players[b.Holder];
                if (h.Out) { b.Holder = -1; b.Pos = h.transform.position + Vector3.up * .4f; continue; }
                b.Pos = h.transform.position + Vector3.up * 1.7f + h.transform.forward * .2f;
                continue;
            }
            if (b.Flying)
            {
                b.Since += dt; b.Vel += Vector3.down * 6f * dt; b.Pos += b.Vel * dt;
                foreach (var p in Players)
                {
                    if (p.Out || TeamOf(p) == b.Team) continue;
                    Vector3 c = p.transform.position + Vector3.up * .9f;
                    if ((b.Pos - c).sqrMagnitude > HitR * HitR) continue;
                    // Hit!
                    b.Flying = false; b.Vel = -b.Vel.normalized * 3f + Vector3.up * 3f;
                    MultiverseFX.Burst(c, p.Color, 22, 7); trauma = Mathf.Max(trauma, p.IsHuman ? .6f : .25f);
                    if (b.Owner >= 0) Credit(Players[b.Owner], 1f);
                    PlayFor(p, "hit", .9f);
                    if (--LivesLeft[p.Slot] > 0)
                    {
                        FeedLine(Tag(p) + " recibe un golpe (le queda 1)");
                        if (p.IsHuman) Big("¡TOCADO! te queda 1 vida", new Color(1f, .7f, .4f), 1.6f);
                        p.Knock(new Vector3(b.Vel.x, 0, b.Vel.z).normalized * 4f + Vector3.up * 3f, .5f);
                        break;
                    }
                    FeedLine(Tag(p) + " queda quemado");
                    if (p.IsHuman) Big("¡TE HAN QUEMADO!", new Color(1f, .5f, .4f), 2f);
                    p.SetOut(); PlayFor(p, "fall", .8f);
                    break;
                }
                if (b.Flying && (b.Pos.y < BallR || Mathf.Abs(b.Pos.x) > HalfX || Mathf.Abs(b.Pos.z) > HalfZ || b.Since > 2.5f)) { b.Flying = false; b.Vel = new Vector3(b.Vel.x * .25f, 2f, b.Vel.z * .25f); }
                continue;
            }
            // Loose ball: small bounce, then rolls to a stop.
            b.Vel += Vector3.down * 18f * dt; b.Pos += b.Vel * dt;
            if (b.Pos.y < BallR) { b.Pos.y = BallR; b.Vel.y = Mathf.Abs(b.Vel.y) > 1.5f ? -b.Vel.y * .4f : 0f; b.Vel.x *= .96f; b.Vel.z *= .96f; }
            b.Pos.x = Mathf.Clamp(b.Pos.x, -HalfX + .5f, HalfX - .5f); b.Pos.z = Mathf.Clamp(b.Pos.z, -HalfZ + .5f, HalfZ - .5f);
            if (Mathf.Abs(b.Pos.x) < .7f) b.Pos.x = b.Pos.x < 0 || (b.Pos.x == 0 && Random.value < .5f) ? -.7f : .7f;   // never stuck under the net
            b.Team = -1;
            if (b.Pos.y > 1.2f) continue;
            foreach (var p in Players)
            {
                if (p.Out || p.Stunned || Time.time < pickAfter[p.Slot] || HeldBy(p) != null || SideOf(b.Pos) != TeamOf(p)) continue;
                if (TeamBot.Flat(p.transform.position, b.Pos) > 1f) continue;
                b.Holder = p.Slot; b.Vel = Vector3.zero;
                if (p.IsHuman && !p.BotControlled) Big("¡LANZA! (" + Key("E o clic derecho", "botón LANZAR") + ")", Accent, 1.2f);
                break;
            }
        }
        for (int t = 0; t < 2; t++)
            if (!Of(t).Any(p => !p.Out)) { Score[1 - t] = 1; Finish(1 - t); return; }
    }

    protected override void EndByTime()
    {
        int a = Of(0).Count(p => !p.Out), b = Of(1).Count(p => !p.Out);
        Finish(a > b ? 0 : b > a ? 1 : -1);
    }

    protected override void Present()
    {
        foreach (var b in Balls) { b.T.position = Vector3.Lerp(b.T.position, b.Pos, b.Holder >= 0 ? Time.deltaTime * 20f : 1f); if (!b.Flying && b.Holder < 0) b.T.Rotate(b.Vel.z * 40f * Time.deltaTime, 0, -b.Vel.x * 40f * Time.deltaTime, Space.World); }
    }

    protected override void HudExtra()
    {
        if (Human == null) return;
        string line = Human.Out ? "estás fuera · ¡anima a tu equipo!" : HeldBy(Human) != null ? "¡tienes un balón! " + Key("E o clic derecho", "botón LANZAR") + " para lanzar" : "coge un balón de tu mitad pasando por encima";
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), line, PartyHud.Small, Color.white);
    }
}

/// <summary>Bot de quemados: va a por balones de su lado, apunta con algo de error y esquiva lo que le tiran.</summary>
public sealed class QuemadosBot : MonoBehaviour
{
    Quemados g; PartyMover me; float skill, think, throwAt = -1f; Vector3 goal, home;
    public void Init(Quemados game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); home = mover.transform.position; }

    void Update()
    {
        if (g == null || !g.CanMove || me.Out) { if (me != null) me.InMove = Vector3.zero; return; }
        int t = g.TeamOf(me); float side = t == 0 ? -1f : 1f;
        var held = g.HeldBy(me);
        // Dodge an incoming ball.
        foreach (var b in g.Balls)
        {
            if (!b.Flying || b.Team == t) continue;
            Vector3 to = me.transform.position - b.Pos; to.y = 0;
            if (to.magnitude > 7f || Vector3.Dot(to.normalized, new Vector3(b.Vel.x, 0, b.Vel.z).normalized) < .85f) continue;
            if (Random.value < (.3f + skill) * Time.deltaTime * 10f)
            {
                Vector3 perp = Vector3.Cross(Vector3.up, b.Vel).normalized; if (Random.value < .5f) perp = -perp;
                goal = me.transform.position + perp * 3f;
                if (me.DashReady >= 1f && Random.value < skill) me.InDash = true;
                think = Time.time + .5f;
            }
        }
        if (held != null)
        {
            if (throwAt < 0f) throwAt = Time.time + Random.Range(.9f, 2.2f) * Mathf.Lerp(1.4f, .8f, skill);
            if (Time.time >= throwAt)
            {
                var target = g.AimFor(me);
                if (target != null)
                {
                    float d = TeamBot.Flat(me.transform.position, target.transform.position);
                    Vector3 lead = target.Velocity * (d / Quemados.ThrowSpeed) * skill * .7f;
                    Vector3 err = PartyDecor.XZ(Random.insideUnitCircle * Mathf.Lerp(3f, 1.1f, skill));
                    g.Throw(me, target.transform.position + lead + err);
                }
                throwAt = -1f;
            }
            else if (Time.time >= think) { think = Time.time + .4f; goal = new Vector3(side * Random.Range(1.5f, 4f), 0, Mathf.Clamp(me.transform.position.z + Random.Range(-3f, 3f), -6f, 6f)); }
        }
        else if (Time.time >= think)
        {
            think = Time.time + Mathf.Lerp(.5f, .2f, skill);
            throwAt = -1f;
            var loose = g.Balls.Where(b => b.Holder < 0 && !b.Flying && Quemados.SideOf(b.Pos) == t).OrderBy(b => TeamBot.Flat(b.Pos, me.transform.position)).FirstOrDefault();
            bool mateCloser = loose != null && g.Of(t).Any(p => p != me && !p.Out && g.HeldBy(p) == null && TeamBot.Flat(p.transform.position, loose.Pos) < TeamBot.Flat(me.transform.position, loose.Pos) - 1f);
            if (loose != null && !mateCloser) goal = loose.Pos;
            else goal = new Vector3(side * Random.Range(6f, 11f), 0, Random.Range(-6f, 6f));   // stay back, far from the net
        }
        goal.x = t == 0 ? Mathf.Clamp(goal.x, -Quemados.HalfX + .8f, -.8f) : Mathf.Clamp(goal.x, .8f, Quemados.HalfX - .8f);
        goal.z = Mathf.Clamp(goal.z, -Quemados.HalfZ + .8f, Quemados.HalfZ - .8f);
        TeamBot.Go(me, goal, .4f);
    }
}
