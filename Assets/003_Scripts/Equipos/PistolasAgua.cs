using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PISTOLAS DE AGUA (equipos, 2026-11-27) · Guerra de pistolas de agua entre cajas. Dispara (clic izq. o E) hacia donde
/// miras, con un poco de autoapuntado. Tres chorros y el rival queda EMPAPADO: fuera 3 s y +1 para tu equipo.
/// El depósito tiene 6 disparos: se rellena despacio solo, o muy rápido en la fuente de tu base. Primero a 25.
/// </summary>
public sealed class PistolasAgua : TeamGame
{
    protected override int MusicTrack => 2;
    public override string Title => "PISTOLAS DE AGUA";
    public override string Rules => "Dispara agua hacia donde miras (con algo de autoapuntado). 3 chorros y el rival queda EMPAPADO.\nCada empapado da +1 a tu equipo y el rival vuelve a su base a los 3 s. Escóndete tras las cajas.\nTienes 6 disparos: rellena en la FUENTE de tu base. Gana el primero a 25 (o el que más tenga en 3 min).";
    public override string Controls => "WASD moverte · clic izq. o E: disparar · Shift o clic der.: acelerón · Espacio saltar";
    public override Color Accent => new Color(.35f, .8f, 1f);
    protected override float CameraDistance => 29f;
    public const float HalfX = 16f, HalfZ = 10f, ShotSpeed = 21f, Life = .85f, HitR = .7f, FountainR = 2.2f, Cooldown = .5f, Goal = 25f;
    public const int Tank = 6, WetMax = 3;
    public static Vector3 BaseOf(int t) => new Vector3(t == 0 ? -13.5f : 13.5f, 0, 0);

    sealed class Shot { public Transform T; public Vector3 Pos, Vel; public int Team, Owner; public float Age; }
    readonly List<Shot> shots = new();
    public readonly int[] Ammo = new int[8], Wet = new int[8];
    readonly float[] nextShot = new float[8], refill = new float[8], dryAt = new float[8], backAt = new float[8], safeUntil = new float[8];
    Material water;

    protected override void SetupMover(PartyMover p) { p.Speed = 6.6f; p.DashSpeed = 14f; p.DashCooldown = 2f; p.LeftClickDashes = false; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => BaseOf(team) + new Vector3(team == 0 ? 2f : -2f, .3f, (i - (size - 1) * .5f) * 1.8f);
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<AguaBot>().Init(this, p);

    protected override void BuildWorld()
    {
        var root = new GameObject("Parque acuático").transform;
        water = EscapeKit.Glow(new Color(.4f, .8f, 1f), 1.1f);
        EscapeKit.Block(root, "Suelo", new Vector3(0, -.5f, 0), new Vector3(HalfX * 2f + 2f, 1f, HalfZ * 2f + 2f), Mat(new Color(.55f, .78f, .5f), .1f), .05f, true);
        for (int x = -3; x <= 3; x++) EscapeKit.Block(root, "Franja", new Vector3(x * 4.6f, .005f, 0), new Vector3(2.3f, .01f, HalfZ * 2f), Mat(new Color(.5f, .74f, .46f), .1f), .005f, false);
        var wall = Mat(new Color(.95f, .95f, 1f), .3f);
        EscapeKit.Block(root, "Valla", new Vector3(0, .8f, HalfZ + .4f), new Vector3(HalfX * 2f + 2f, 1.6f, .8f), wall, .1f, true);
        EscapeKit.Block(root, "Valla", new Vector3(0, .8f, -HalfZ - .4f), new Vector3(HalfX * 2f + 2f, 1.6f, .8f), wall, .1f, true);
        EscapeKit.Block(root, "Valla", new Vector3(HalfX + .4f, .8f, 0), new Vector3(.8f, 1.6f, HalfZ * 2f), wall, .1f, true);
        EscapeKit.Block(root, "Valla", new Vector3(-HalfX - .4f, .8f, 0), new Vector3(.8f, 1.6f, HalfZ * 2f), wall, .1f, true);
        for (int t = 0; t < 2; t++)
        {
            var b = BaseOf(t);
            PartyDecor.Disc(root, "Base", b + Vector3.up * .02f, FountainR * 2f, .04f, Mat(Color.Lerp(TeamColors[t], Color.white, .4f), .3f)).GetComponent<Collider>().enabled = false;
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Fuente", b + Vector3.up * .3f, new Vector3(1.6f, .3f, 1.6f), Mat(Color.Lerp(TeamColors[t], Color.white, .2f), .4f), true);
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Agua fuente", b + Vector3.up * .62f, new Vector3(1.3f, .03f, 1.3f), water, false);
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Chorro", b + Vector3.up * 1.4f, new Vector3(.2f, .8f, .2f), water, false);
        }
        var crate = new[] { Mat(new Color(1f, .6f, .3f), .2f), Mat(new Color(1f, .85f, .35f), .2f), Mat(new Color(.6f, .45f, 1f), .2f) };
        var rnd = new System.Random(4);
        foreach (var p in new[] { new Vector3(0, 0, 0), new Vector3(-6f, 0, 4f), new Vector3(6f, 0, -4f), new Vector3(-6f, 0, -5f), new Vector3(6f, 0, 5f), new Vector3(0, 0, 6.5f), new Vector3(0, 0, -6.5f), new Vector3(-10f, 0, 7f), new Vector3(10f, 0, -7f), new Vector3(-10.5f, 0, -3.5f), new Vector3(10.5f, 0, 3.5f), new Vector3(-3f, 0, 0), new Vector3(3f, 0, 0) })
        {
            bool tall = p.x == 0 && p.z == 0;
            EscapeKit.Block(root, "Caja", p + Vector3.up * (tall ? 1.1f : .75f), new Vector3(1.6f, tall ? 2.2f : 1.5f, p.x == 0 ? 3f : 1.6f), crate[rnd.Next(3)], .1f, true);
        }
        var duckMat = Mat(new Color(1f, .9f, .2f), .4f);
        for (int k = 0; k < 6; k++) { var at = new Vector3(-12f + k * 5f, 0, HalfZ + 2.5f); EscapeKit.Shape(PrimitiveType.Sphere, root, "Patito", at + Vector3.up * .6f, new Vector3(1.4f, 1f, 1.2f), duckMat, false); EscapeKit.Shape(PrimitiveType.Sphere, root, "Cabeza patito", at + new Vector3(.4f, 1.4f, 0), Vector3.one * .7f, duckMat, false); }
        Sun(1.1f); Camera.main.backgroundColor = new Color(.55f, .85f, 1f);
    }

    protected override void OnBegin() { for (int i = 0; i < 8; i++) Ammo[i] = Tank; }

    public bool LineClear(Vector3 a, Vector3 b)
    {
        if (!Physics.Linecast(a, b, out var hit, ~0, QueryTriggerInteraction.Ignore)) return true;
        return hit.collider.GetComponent<CharacterController>() != null;
    }

    /// <summary>Where <paramref name="p"/> would shoot: its facing, bent towards a visible enemy inside a small cone.</summary>
    public Vector3 AimDir(PartyMover p)
    {
        Vector3 f = p.transform.forward; f.y = 0; f.Normalize();
        Vector3 eye = p.transform.position + Vector3.up * 1.1f;
        PartyMover best = null; float bd = 1e9f;
        foreach (var e in Of(1 - TeamOf(p)))
        {
            if (e.Out) continue;
            Vector3 d = e.transform.position - p.transform.position; d.y = 0; float m = d.magnitude;
            if (m > 17f || Vector3.Angle(f, d) > 22f || !LineClear(eye, e.transform.position + Vector3.up * 1f)) continue;
            if (m < bd) { bd = m; best = e; }
        }
        if (best == null) return f;
        Vector3 to = best.transform.position + best.Velocity * (bd / ShotSpeed) * .6f - p.transform.position; to.y = 0;
        return to.normalized;
    }

    public bool CanShoot(PartyMover p) => !p.Out && Ammo[p.Slot] > 0 && Time.time >= nextShot[p.Slot] && !p.Stunned;

    public void Shoot(PartyMover p, Vector3 dir)
    {
        if (!CanShoot(p) || !CanMove) return;
        dir.y = 0; dir.Normalize();
        Ammo[p.Slot]--; nextShot[p.Slot] = Time.time + Cooldown;
        var go = EscapeKit.Shape(PrimitiveType.Sphere, null, "Chorro", Vector3.zero, Vector3.one * .32f, water, false);
        var s = new Shot { T = go.transform, Pos = p.transform.position + Vector3.up * 1.1f + dir * .6f, Vel = dir * ShotSpeed + Vector3.up * 1.2f, Team = TeamOf(p), Owner = p.Slot };
        go.transform.position = s.Pos; shots.Add(s);
        if (p.IsHuman) Play("throw", .35f);
        p.transform.rotation = Quaternion.LookRotation(dir);
    }

    protected override void Tick(float dt)
    {
        if (Human != null && !Human.BotControlled && !Human.Out)
        {
            var k = Keyboard.current; var m = Mouse.current; var gp = Gamepad.current;
            bool fire = (k != null && (k.eKey.isPressed || k.fKey.isPressed)) || (m != null && m.leftButton.isPressed) || (gp != null && (gp.buttonNorth.isPressed || gp.rightShoulder.isPressed));
            if (fire) Shoot(Human, AimDir(Human));
        }
        DashHits(1.2f, 7f, .4f);
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var s = shots[i]; s.Age += dt;
            Vector3 prev = s.Pos; s.Vel += Vector3.down * 4f * dt; s.Pos += s.Vel * dt;
            bool gone = s.Age > Life || s.Pos.y < .1f;
            if (!gone && Physics.Linecast(prev, s.Pos, out var hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponent<CharacterController>() == null) gone = true;
            if (!gone)
                foreach (var p in Players)
                {
                    if (p.Out || TeamOf(p) == s.Team) continue;
                    if ((p.transform.position + Vector3.up * .9f - s.Pos).sqrMagnitude > HitR * HitR) continue;
                    gone = true;
                    if (Time.time < safeUntil[p.Slot]) break;
                    Wet[p.Slot]++; dryAt[p.Slot] = Time.time + 4f;
                    SurvivalKit.Puff(s.Pos, new Color(.5f, .85f, 1f), 6, .35f);
                    if (p.IsHuman || Players[s.Owner].IsHuman) Play("hit", .4f);
                    if (Wet[p.Slot] >= WetMax) Soak(p, Players[s.Owner]);
                    else if (p.IsHuman) trauma = Mathf.Max(trauma, .2f);
                    break;
                }
            if (gone) { SurvivalKit.Puff(s.Pos, new Color(.5f, .85f, 1f), 4, .25f); Destroy(s.T.gameObject); shots.RemoveAt(i); }
        }
        foreach (var p in Players)
        {
            int i = p.Slot;
            if (p.Out) { if (Time.time >= backAt[i]) { p.Revive(SpawnPoint(TeamOf(p), Random.Range(0, 3), 3)); Wet[i] = 0; Ammo[i] = Tank; safeUntil[i] = Time.time + 1.5f; } continue; }
            bool home = TeamBot.Flat(p.transform.position, BaseOf(TeamOf(p))) < FountainR + .6f;
            refill[i] += dt * (home ? 5f : .55f);
            if (refill[i] >= 1f) { refill[i] = 0f; if (Ammo[i] < Tank) Ammo[i]++; }
            if (Wet[i] > 0 && Time.time >= dryAt[i]) { Wet[i]--; dryAt[i] = Time.time + 4f; }
            if (p.transform.position.y < -4f) p.Teleport(SpawnPoint(TeamOf(p), 0, 1));
        }
    }

    void Soak(PartyMover p, PartyMover by)
    {
        int t = TeamOf(by); Score[t]++; Credit(by, 1f); Play("splash", by.IsHuman || p.IsHuman ? 1f : .5f);
        MultiverseFX.Burst(p.transform.position + Vector3.up, new Color(.4f, .8f, 1f), 26, 7);
        FeedLine(Tag(by) + " empapa a " + Tag(p));
        if (p.IsHuman) { Big("¡EMPAPADO! vuelves en 3 s", new Color(.5f, .85f, 1f), 2f); trauma = .5f; }
        if (by.IsHuman) Big("¡EMPAPADO!", TeamColors[t], 1f);
        p.SetOut(); backAt[p.Slot] = Time.time + 3f;
        if (Score[t] >= Goal) Finish(t);
    }

    protected override void Present() { foreach (var s in shots) s.T.position = s.Pos; }

    protected override void HudExtra()
    {
        if (Human == null) return;
        float W = PartyHud.W, H = PartyHud.H;
        var r = new Rect(W * .5f - 150, H - 80, 300, 22);
        MultiverseUI.DrawMeter(r, Ammo[0] / (float)Tank, new Color(.1f, .1f, .16f, .9f), Accent);
        PartyHud.Label(new Rect(r.x, r.y - 26, r.width, 24), "agua " + Ammo[0] + "/" + Tank + (Ammo[0] == 0 ? " · ¡a la fuente!" : "") + (Wet[0] > 0 ? " · mojado " + Wet[0] + "/" + WetMax : ""), PartyHud.Small, Ammo[0] == 0 ? new Color(1f, .6f, .4f) : Color.white);
        PartyHud.Label(new Rect(0, H - 40, W, 26), Human.Out ? "¡empapado! vuelves enseguida" : "primero a " + (int)Goal + " empapados · " + Key("clic izq. o E dispara", "DISPARAR para disparar"), PartyHud.Small, Color.white);
    }
}

/// <summary>Bot de agua: busca a un rival a la vista, mantiene distancia moviéndose de lado, dispara con error y va a la fuente sin agua.</summary>
public sealed class AguaBot : MonoBehaviour
{
    PistolasAgua g; PartyMover me; float skill, think, strafe = 1f; Vector3 goal; PartyMover target;
    public void Init(PistolasAgua game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove || me.Out) { if (me != null) me.InMove = Vector3.zero; return; }
        int t = g.TeamOf(me); var pos = me.transform.position;
        if (g.Ammo[me.Slot] == 0 || (g.Ammo[me.Slot] < 2 && target == null)) { TeamBot.Go(me, PistolasAgua.BaseOf(t)); if (g.Ammo[me.Slot] < PistolasAgua.Tank && TeamBot.Flat(pos, PistolasAgua.BaseOf(t)) < 2.5f) me.InMove = Vector3.zero; return; }
        if (Time.time >= think)
        {
            think = Time.time + Mathf.Lerp(.7f, .25f, skill);
            if (Random.value < .2f) strafe = -strafe;
            target = g.Of(1 - t).Where(e => !e.Out).OrderBy(e => TeamBot.Flat(e.transform.position, pos) + (g.LineClear(pos + Vector3.up * 1.1f, e.transform.position + Vector3.up) ? 0f : 8f)).FirstOrDefault();
            if (target != null)
            {
                Vector3 to = target.transform.position - pos; to.y = 0; float d = to.magnitude; Vector3 dir = to / Mathf.Max(.01f, d);
                Vector3 side = Vector3.Cross(Vector3.up, dir) * strafe;
                goal = pos + (d > 10f ? dir * 3f : d < 6f ? -dir * 2f : Vector3.zero) + side * 2.5f;
            }
            else goal = new Vector3(0, 0, Random.Range(-6f, 6f));
            goal.x = Mathf.Clamp(goal.x, -PistolasAgua.HalfX + 1f, PistolasAgua.HalfX - 1f); goal.z = Mathf.Clamp(goal.z, -PistolasAgua.HalfZ + 1f, PistolasAgua.HalfZ - 1f);
        }
        TeamBot.Go(me, goal, .4f);
        if (target == null || target.Out) return;
        float dist = TeamBot.Flat(target.transform.position, pos);
        if (dist < 15f && g.CanShoot(me) && Random.value < (.35f + skill * .6f) && g.LineClear(pos + Vector3.up * 1.1f, target.transform.position + Vector3.up))
        {
            Vector3 lead = target.Velocity * (dist / PistolasAgua.ShotSpeed) * skill;
            Vector3 aim = target.transform.position + lead + PartyDecor.XZ(Random.insideUnitCircle * Mathf.Lerp(1.6f, .4f, skill)) - pos;
            g.Shoot(me, aim);
        }
        // Dodge sideways now and then.
        if (me.DashReady >= 1f && dist < 9f && Random.value < skill * Time.deltaTime * .8f) { TeamBot.Go(me, pos + Vector3.Cross(Vector3.up, (target.transform.position - pos).normalized) * strafe * 3f); me.InDash = true; }
    }
}
