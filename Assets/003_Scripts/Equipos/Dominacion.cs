using System.Linq;
using UnityEngine;

/// <summary>
/// DOMINACIÓN (equipos, 2026-11-25) · Tres zonas. Una zona se va tiñendo del equipo que tenga más gente dentro; ya
/// conquistada, da 1 punto por segundo a su equipo. Echa a los rivales con el acelerón. Primero a 150 o más en 3 min.
/// </summary>
public sealed class Dominacion : TeamGame
{
    protected override int MusicTrack => 3;
    public override string Title => "DOMINACIÓN";
    public override string Rules => "Hay 3 zonas. Si en una zona hay más de tu equipo que del otro, se va pintando de tu color.\nCada zona conquistada da 1 punto por segundo a su equipo.\nEcha a los rivales con el acelerón. Gana el primero a 150 (o el que más tenga en 3 minutos).";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón (empujón)";
    public override Color Accent => new Color(.75f, .6f, 1f);
    protected override float CameraDistance => 30f;
    public const float ZoneR = 3.4f, CaptureSeconds = 3f, Goal = 150f;
    public static readonly Vector3[] Zones = { new Vector3(-10f, 0, 3f), new Vector3(0, 0, -2f), new Vector3(10f, 0, 3f) };
    /// <summary>−1 … 1: −1 = ROJO del todo, 1 = AZUL del todo.</summary>
    public readonly float[] Control = new float[3];
    readonly int[] owner = { -1, -1, -1 };
    /// <summary>Who owns zone z: it is conquered at 100 %, and lost only when the colour drops back to neutral.</summary>
    public int Owner(int z) => owner[z];
    Material[] zoneMats = new Material[3]; Transform[] beacons = new Transform[3];

    protected override void SetupMover(PartyMover p) { p.Speed = 6.4f; p.DashSpeed = 15f; p.DashCooldown = 1.8f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => new Vector3((i - (size - 1) * .5f) * 2.2f, .3f, team == 0 ? -12f : 12f);
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<DominacionBot>().Init(this, p);
    protected override string ScoreText(int team) => Mathf.FloorToInt(Score[team]).ToString();

    protected override void BuildWorld()
    {
        var root = new GameObject("Arena de zonas").transform;
        PartyDecor.Disc(root, "Suelo", new Vector3(0, -.5f, 0), 36f, 1f, Mat(new Color(.3f, .27f, .42f), .3f));
        for (int r = 0; r < 3; r++) PartyDecor.Disc(root, "Anillo", new Vector3(0, -.005f - r * .001f, 0), 34f - r * 8f, .01f, Mat(r % 2 == 0 ? new Color(.36f, .32f, .5f) : new Color(.33f, .29f, .46f), .3f));
        var wall = Mat(new Color(.5f, .45f, .7f), .3f);
        for (int k = 0; k < 36; k++) { float a = k * 10f; var w = EscapeKit.Block(root, "Muro", Quaternion.Euler(0, a, 0) * Vector3.forward * 18.4f + Vector3.up * .8f, new Vector3(3.4f, 1.6f, .8f), wall, .08f, true); w.transform.rotation = Quaternion.Euler(0, a, 0); }
        for (int z = 0; z < 3; z++)
        {
            zoneMats[z] = EscapeKit.Glow(Color.white, .6f);
            PartyDecor.Disc(root, "Zona " + (z + 1), Zones[z] + Vector3.up * .02f, ZoneR * 2f, .04f, zoneMats[z]).GetComponent<Collider>().enabled = false;
            var b = new GameObject("Faro " + (z + 1)).transform; b.SetParent(root, false); b.position = Zones[z];
            EscapeKit.Shape(PrimitiveType.Cylinder, b, "Poste", new Vector3(0, 2f, 0), new Vector3(.25f, 2f, .25f), Mat(new Color(.9f, .9f, .95f), .4f), false);
            EscapeKit.Shape(PrimitiveType.Sphere, b, "Luz", new Vector3(0, 4.3f, 0), Vector3.one * .9f, zoneMats[z], false);
            var label = EscapeKit.Text(b, ((char)('A' + z)).ToString(), new Vector3(0, 5.6f, 0), Vector3.zero, .2f, Color.white); label.gameObject.AddComponent<HubBillboard>();
            beacons[z] = b;
        }
        var cover = Mat(new Color(.7f, .6f, .9f), .25f);
        foreach (var p in new[] { new Vector3(-5f, 0, -6f), new Vector3(5f, 0, -6f), new Vector3(-5f, 0, 8f), new Vector3(5f, 0, 8f), new Vector3(-14f, 0, -4f), new Vector3(14f, 0, -4f) })
            EscapeKit.Block(root, "Bloque", p + Vector3.up * .8f, new Vector3(2f, 1.6f, 1.2f), cover, .08f, true);
        PartyDecor.Floaters(root, 50, Vector3.zero, 35f, 1f, 12f, new[] { new Color(.8f, .6f, 1f), new Color(1f, .5f, .5f), new Color(.5f, .7f, 1f) }, .22f, 1.2f, false);
        Sun(.9f); Camera.main.backgroundColor = new Color(.16f, .12f, .26f);
    }

    protected override void Tick(float dt)
    {
        DashHits(1.35f, 11f, .8f);
        for (int z = 0; z < 3; z++)
        {
            int red = 0, blue = 0;
            foreach (var p in Players) if (!p.Out && TeamBot.Flat(p.transform.position, Zones[z]) < ZoneR && p.transform.position.y < 2f) { if (TeamOf(p) == 0) red++; else blue++; Credit(p, dt); }
            int before = Owner(z);
            if (red != blue) Control[z] = Mathf.Clamp(Control[z] + Mathf.Sign(blue - red) * dt / CaptureSeconds * Mathf.Min(2f, 1f + Mathf.Abs(blue - red) * .25f), -1f, 1f);
            if (Control[z] <= -.999f) owner[z] = 0; else if (Control[z] >= .999f) owner[z] = 1;
            else if (owner[z] == 0 && Control[z] >= 0f || owner[z] == 1 && Control[z] <= 0f) { owner[z] = -1; FeedLine("la zona " + (char)('A' + z) + " queda neutral"); }
            int after = Owner(z);
            if (after != before && after >= 0) { Play("point", after == Team[0] ? .9f : .5f); FeedLine("el " + TeamNames[after] + " conquista la zona " + (char)('A' + z)); Big("ZONA " + (char)('A' + z) + " · " + TeamNames[after], TeamColors[after], 1.4f); MultiverseFX.Burst(Zones[z] + Vector3.up * 2f, TeamColors[after], 26, 7); }
            if (after >= 0) Score[after] += dt;
        }
        for (int t = 0; t < 2; t++) if (Score[t] >= Goal) { Finish(t); return; }
        foreach (var p in Players) if (p.transform.position.y < -5f) p.Teleport(SpawnPoint(TeamOf(p), 0, 1));
    }

    protected override void Present()
    {
        for (int z = 0; z < 3; z++)
        {
            float c = Control[z];
            Color col = c < 0 ? Color.Lerp(Color.white, TeamColors[0], -c) : Color.Lerp(Color.white, TeamColors[1], c);
            EscapeKit.SetGlow(zoneMats[z], col, Owner(z) >= 0 ? 1.3f + .3f * Mathf.Sin(Time.time * 4f) : .7f);
        }
    }

    protected override void HudExtra()
    {
        float W = PartyHud.W;
        for (int z = 0; z < 3; z++)
        {
            var r = new Rect(W * .5f - 165 + z * 115, 86, 100, 30);
            int o = Owner(z);
            MultiverseUI.DrawPanel(r, o >= 0 ? new Color(TeamColors[o].r, TeamColors[o].g, TeamColors[o].b, .9f) : new Color(.25f, .25f, .35f, .9f), PartyHud.Edge);
            PartyHud.Label(r, "ZONA " + (char)('A' + z), PartyHud.Small, Color.white);
        }
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), "primero a " + (int)Goal + " · las zonas de tu color suman", PartyHud.Small, new Color(1, 1, 1, .85f));
    }
}

/// <summary>Bot de dominación: se reparte por las zonas (prioriza las que no son de su equipo y las disputadas) y empuja rivales.</summary>
public sealed class DominacionBot : MonoBehaviour
{
    Dominacion g; PartyMover me; float skill, think; Vector3 goal; int zone = -1;
    public void Init(Dominacion game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove) { if (me != null) me.InMove = Vector3.zero; return; }
        if (Time.time >= think)
        {
            think = Time.time + Mathf.Lerp(1.2f, .5f, skill);
            int t = g.TeamOf(me); float best = -1e9f;
            for (int z = 0; z < 3; z++)
            {
                int mates = g.Of(t).Count(p => p != me && TeamBot.Flat(p.transform.position, Dominacion.Zones[z]) < Dominacion.ZoneR + 1f);
                int foes = g.Of(1 - t).Count(p => TeamBot.Flat(p.transform.position, Dominacion.Zones[z]) < Dominacion.ZoneR + 1f);
                bool ours = g.Owner(z) == t;
                float s = (ours ? 0f : 3f) + (foes - mates) * 1.5f - TeamBot.Flat(me.transform.position, Dominacion.Zones[z]) * .12f + (z == zone ? 1f : 0f) + Random.value;
                if (ours && foes == 0 && mates >= 1) s -= 4f;
                if (s > best) { best = s; zone = z; }
            }
            goal = Dominacion.Zones[zone] + PartyDecor.XZ(Random.insideUnitCircle * 1.6f);
            // Shove enemies inside the zone.
            var enemy = g.Of(1 - g.TeamOf(me)).Where(e => TeamBot.Flat(e.transform.position, me.transform.position) < 3f).OrderBy(e => TeamBot.Flat(e.transform.position, me.transform.position)).FirstOrDefault();
            if (enemy != null) { goal = enemy.transform.position; if (TeamBot.Flat(enemy.transform.position, me.transform.position) < 1.8f && me.DashReady >= 1f && Random.value < skill + .2f) me.InDash = true; }
        }
        TeamBot.Go(me, goal);
    }
}
