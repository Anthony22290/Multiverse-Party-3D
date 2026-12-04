using System.Linq;
using UnityEngine;

/// <summary>
/// CAPTURA LA BANDERA (equipos, 2026-11-25) · Cada equipo tiene su bandera en su base. Toca la bandera rival para
/// cogerla y llévala a tu base (+1). Un acelerón contra quien lleva una bandera se la hace soltar; si tu equipo toca
/// su propia bandera caída, vuelve a casa. Primero a 3 capturas o más capturas en 3 minutos.
/// </summary>
public sealed class CapturaBandera : TeamGame
{
    protected override int MusicTrack => 1;
    public override string Title => "CAPTURA LA BANDERA";
    public override string Rules => "Roba la bandera del otro equipo (tócala) y llévala a tu base: +1.\nChoca con un acelerón contra quien lleva una bandera y la soltará; toca tu bandera caída para devolverla a casa.\nGana el primero a 3 capturas (o el que más tenga en 3 minutos).";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón (placaje)";
    public override Color Accent => new Color(1f, .85f, .35f);
    protected override float CameraDistance => 32f;
    public const float HalfX = 18f, HalfZ = 11f, Goal = 3f;

    public sealed class Flag { public int Team; public Vector3 Home, Pos; public int Carrier = -1; public bool AtHome => Carrier < 0 && (Pos - Home).sqrMagnitude < .01f; public Transform T; }
    public readonly Flag[] Flags = new Flag[2];
    public static Vector3 Base(int team) => new Vector3(team == 0 ? -HalfX + 3f : HalfX - 3f, 0, 0);
    float[] pickCooldown = new float[8];

    protected override void SetupMover(PartyMover p) { p.Speed = 6.6f; p.DashSpeed = 15f; p.DashCooldown = 2f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => Base(team) + new Vector3((team == 0 ? 1 : -1) * (1.5f + (i % 2) * 1.6f), .3f, (i - (size - 1) * .5f) * 2f);
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<BanderaBot>().Init(this, p);

    protected override void BuildWorld()
    {
        var root = new GameObject("Campo de banderas").transform;
        EscapeKit.Block(root, "Suelo", new Vector3(0, -.5f, 0), new Vector3(HalfX * 2f + 2f, 1f, HalfZ * 2f + 2f), Mat(new Color(.82f, .78f, .62f), .05f), .05f, true);
        for (int t = 0; t < 2; t++)
        {
            var c = TeamColors[t];
            EscapeKit.Block(root, "Mitad", new Vector3((t == 0 ? -1 : 1) * HalfX * .5f, .005f, 0), new Vector3(HalfX, .01f, HalfZ * 2f), Mat(Color.Lerp(c, new Color(.82f, .78f, .62f), .75f), .05f), .005f, false);
            PartyDecor.Disc(root, "Base", Base(t) + Vector3.down * .05f, Goal * 2f, .14f, EscapeKit.Glow(Color.Lerp(c, Color.white, .3f), .8f));
            var f = new Flag { Team = t, Home = Base(t), Pos = Base(t) };
            f.T = new GameObject("Bandera " + TeamNames[t]).transform; f.T.SetParent(root, false);
            EscapeKit.Shape(PrimitiveType.Cylinder, f.T, "Mástil", new Vector3(0, 1.4f, 0), new Vector3(.12f, 1.4f, .12f), Mat(new Color(.9f, .9f, .95f), .5f), false);
            EscapeKit.Block(f.T, "Tela", new Vector3(.6f, 2.3f, 0), new Vector3(1.1f, .7f, .05f), EscapeKit.Glow(c, 1.1f), .02f, false);
            Flags[t] = f;
        }
        EscapeKit.Block(root, "Línea central", new Vector3(0, .02f, 0), new Vector3(.2f, .02f, HalfZ * 2f), Mat(Color.white), .005f, false);
        var wall = Mat(new Color(.6f, .45f, .32f), .15f);
        EscapeKit.Block(root, "Valla", new Vector3(0, .7f, HalfZ + .4f), new Vector3(HalfX * 2f + 2.6f, 1.4f, .8f), wall, .1f, true);
        EscapeKit.Block(root, "Valla", new Vector3(0, .7f, -HalfZ - .4f), new Vector3(HalfX * 2f + 2.6f, 1.4f, .8f), wall, .1f, true);
        EscapeKit.Block(root, "Valla", new Vector3(HalfX + .4f, .7f, 0), new Vector3(.8f, 1.4f, HalfZ * 2f), wall, .1f, true);
        EscapeKit.Block(root, "Valla", new Vector3(-HalfX - .4f, .7f, 0), new Vector3(.8f, 1.4f, HalfZ * 2f), wall, .1f, true);
        // Cover in the middle (symmetrical).
        var crate = Mat(new Color(.75f, .55f, .32f), .15f); var bush = Mat(new Color(.4f, .7f, .35f), .1f);
        foreach (var p in new[] { new Vector3(0, 0, 5f), new Vector3(0, 0, -5f), new Vector3(7f, 0, 2.5f), new Vector3(-7f, 0, -2.5f), new Vector3(7f, 0, -6f), new Vector3(-7f, 0, 6f), new Vector3(11f, 0, 7f), new Vector3(-11f, 0, -7f) })
            EscapeKit.Block(root, "Caja", p + Vector3.up * .75f, new Vector3(1.6f, 1.5f, 1.6f), crate, .08f, true);
        foreach (var p in new[] { new Vector3(3.5f, 0, 0), new Vector3(-3.5f, 0, 0), new Vector3(12f, 0, -3f), new Vector3(-12f, 0, 3f) })
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Arbusto", p + Vector3.up * .6f, new Vector3(2.2f, 1.3f, 2.2f), bush, false);
        var rnd = new System.Random(6);
        for (int k = 0; k < 22; k++) { float a = k * 16.4f * Mathf.Deg2Rad; PartyDecor.Tree(root, new Vector3(Mathf.Cos(a) * 30f, 0, Mathf.Sin(a) * 19f), 1.3f, rnd); }
        EscapeKit.Block(root, "Hierba", new Vector3(0, -.55f, 0), new Vector3(90f, 1f, 70f), Mat(new Color(.45f, .74f, .38f), .05f), .05f, false);
        Sun(); Camera.main.backgroundColor = new Color(.55f, .8f, 1f);
    }

    protected override void Tick(float dt)
    {
        // Pick up / return / capture.
        foreach (var f in Flags)
        {
            if (f.Carrier >= 0)
            {
                var c = Players[f.Carrier];
                f.Pos = c.transform.position;
                if (TeamBot.Flat(c.transform.position, Base(TeamOf(c))) < Goal)
                {
                    int t = TeamOf(c); Score[t]++; Credit(c, 1f); Play("goal", .9f);
                    MultiverseFX.Rainbow(c.transform.position + Vector3.up * 2f, 40, 8); trauma = .4f;
                    Big("¡CAPTURA DEL " + TeamNames[t] + "!", TeamColors[t], 2f); FeedLine(Tag(c) + " captura la bandera");
                    f.Carrier = -1; f.Pos = f.Home;
                    if (Score[t] >= 3) { Finish(t); return; }
                }
                continue;
            }
            foreach (var p in Players)
            {
                if (p.Stunned || Time.time < pickCooldown[p.Slot] || TeamBot.Flat(p.transform.position, f.Pos) > 1.1f) continue;
                if (TeamOf(p) == f.Team) { if (!f.AtHome) { f.Pos = f.Home; FeedLine(Tag(p) + " devuelve su bandera"); Big("bandera " + TeamNames[f.Team] + " a casa", TeamColors[f.Team], 1f); } }
                else if (Flags[1 - f.Team].Carrier != p.Slot)
                {
                    f.Carrier = p.Slot; FeedLine(Tag(p) + " roba la bandera " + TeamNames[f.Team]); Play("steal", TeamOf(p) == Team[0] ? .8f : .6f);
                    if (p.IsHuman) Big("¡TIENES LA BANDERA! llévala a tu base", Accent, 1.8f);
                    else if (TeamOf(p) != TeamOf(Human)) Big("¡" + p.DisplayName.ToUpperInvariant() + " SE LLEVA VUESTRA BANDERA!", TeamColors[TeamOf(p)], 1.6f);
                    break;
                }
            }
        }
        // Tackles: the carrier drops the flag.
        foreach (var (by, hit) in DashHits(1.4f, 9f, .8f))
        {
            foreach (var f in Flags) if (f.Carrier == hit.Slot) { f.Carrier = -1; f.Pos = hit.transform.position; pickCooldown[hit.Slot] = Time.time + 1.5f; FeedLine(Tag(by) + " placa a " + Tag(hit)); Play("hit", .7f); }
        }
        foreach (var p in Players) if (p.transform.position.y < -5f) p.Teleport(Base(TeamOf(p)) + Vector3.up);
    }

    protected override void Present()
    {
        foreach (var f in Flags)
        {
            if (f.T == null) continue;
            var at = f.Carrier >= 0 ? Players[f.Carrier].transform.position + Vector3.up * 1.2f : f.Pos;
            f.T.position = Vector3.Lerp(f.T.position, at, Time.deltaTime * 14f);
            f.T.rotation = Quaternion.Euler(0, Time.time * 40f, 0);
        }
    }

    protected override void HudExtra()
    {
        if (Human == null) return;
        int my = TeamOf(Human);
        string line = Flags[1 - my].Carrier == Human.Slot ? "¡llévala a tu base!" : !Flags[my].AtHome ? "¡vuestra bandera está fuera! recupérala" : "roba la bandera " + TeamNames[1 - my];
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), line, PartyHud.Small, Color.white);
    }
}

/// <summary>Bot de banderas: unos atacan (a por la bandera rival o la llevan a casa), otros defienden y placan.</summary>
public sealed class BanderaBot : MonoBehaviour
{
    CapturaBandera g; PartyMover me; float skill, think; Vector3 goal; bool attacker;
    public void Init(CapturaBandera game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); attacker = mover.Slot / 2 != 1; }   // one defender per team, the rest attack

    void Update()
    {
        if (g == null || !g.CanMove) { if (me != null) me.InMove = Vector3.zero; return; }
        if (Time.time < think) { TeamBot.Go(me, goal); return; }
        think = Time.time + Mathf.Lerp(.35f, .12f, skill);
        int t = g.TeamOf(me); var mine = g.Flags[t]; var theirs = g.Flags[1 - t];
        if (theirs.Carrier == me.Slot) goal = CapturaBandera.Base(t);
        else if (mine.Carrier >= 0 && (!attacker || TeamBot.Flat(me.transform.position, g.Players[mine.Carrier].transform.position) < 6f))
        {
            // Chase whoever has our flag and tackle.
            var c = g.Players[mine.Carrier]; goal = c.transform.position + c.Velocity * .3f;
            if (TeamBot.Flat(me.transform.position, c.transform.position) < 2.4f && me.DashReady >= 1f && Random.value < skill + .3f) me.InDash = true;
        }
        else if (!mine.AtHome && mine.Carrier < 0 && (!attacker || TeamBot.Flat(me.transform.position, mine.Pos) < 5f)) goal = mine.Pos;
        else if (attacker) goal = theirs.Carrier >= 0 ? g.Players[theirs.Carrier].transform.position + new Vector3(0, 0, 2f) : theirs.Pos;
        else
        {
            // Guard: between our flag and the nearest enemy.
            var enemy = g.Of(1 - t).OrderBy(e => TeamBot.Flat(e.transform.position, mine.Home)).FirstOrDefault();
            goal = enemy != null ? Vector3.Lerp(mine.Home, enemy.transform.position, .35f) : mine.Home;
            if (enemy != null && TeamBot.Flat(me.transform.position, enemy.transform.position) < 2f && me.DashReady >= 1f && Random.value < skill * .5f) me.InDash = true;
        }
        TeamBot.Go(me, goal);
    }
}
