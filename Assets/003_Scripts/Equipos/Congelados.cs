using System.Linq;
using UnityEngine;

/// <summary>
/// CONGELADOS (equipos, 2026-11-27) · Pilla-pilla congelado en dos mitades. En la 1.ª caza el ROJO y huye el AZUL; en
/// la 2.ª, al revés. Tocar a un rival lo congela (+1 punto para los cazadores). Un compañero libre que se quede 1,5 s
/// junto a un congelado lo descongela. Si congeláis a todos: +3 y se descongelan. Más puntos gana.
/// </summary>
public sealed class Congelados : TeamGame
{
    protected override int MusicTrack => 4;
    public override string Title => "CONGELADOS";
    public override string Rules => "Dos mitades: en la primera caza el ROJO y huye el AZUL; en la segunda, al revés.\nSi un cazador te toca, te quedas congelado (+1 para ellos). Quédate 1,5 s junto a un compañero congelado para salvarlo.\nCongelar a todos da +3 (y se descongelan). Gana el equipo con más puntos.";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón (solo al huir)";
    public override Color Accent => new Color(.55f, .9f, 1f);
    public override float RoundSeconds => 140f;
    public const float Half = 70f, ArenaR = 19f, TagR = .85f, RescueR = 1.5f, RescueTime = 1.2f;
    protected override float CameraDistance => 38f;

    public int Hunters => half == 0 ? 0 : 1;
    int half; float halfPause;
    public readonly bool[] Frozen = new bool[8];
    readonly float[] rescue = new float[8]; readonly float[] safeUntil = new float[8];
    GameObject[] ice = new GameObject[8];
    public bool IsFrozen(PartyMover p) => Frozen[p.Slot];
    public bool Paused => Time.time < halfPause;

    protected override Vector3 SpawnPoint(int team, int i, int size) { float a = (team == 0 ? 180f : 0f) + (i - (size - 1) * .5f) * 22f; return Quaternion.Euler(0, a, 0) * Vector3.forward * 11f + Vector3.up * .3f; }
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<CongeladosBot>().Init(this, p);

    protected override void BuildWorld()
    {
        var root = new GameObject("Pista helada").transform;
        PartyDecor.Disc(root, "Suelo", new Vector3(0, -.5f, 0), ArenaR * 2f + 2f, 1f, Mat(new Color(.78f, .88f, .96f), .6f));
        for (int r = 0; r < 4; r++) PartyDecor.Disc(root, "Anillo", new Vector3(0, -.004f - r * .001f, 0), ArenaR * 2f - r * 7f, .01f, Mat(r % 2 == 0 ? new Color(.82f, .92f, 1f) : new Color(.74f, .86f, .96f), .7f));
        var wall = Mat(new Color(.6f, .78f, .95f), .5f);
        for (int k = 0; k < 48; k++) { float a = k * 7.5f; var w = EscapeKit.Block(root, "Muro de hielo", Quaternion.Euler(0, a, 0) * Vector3.forward * (ArenaR + .6f) + Vector3.up * .9f, new Vector3(2.7f, 1.8f, .8f), wall, .1f, true); w.transform.rotation = Quaternion.Euler(0, a, 0); }
        var pillar = Mat(new Color(.9f, .96f, 1f), .7f);
        foreach (var p in new[] { new Vector3(-6f, 0, 0), new Vector3(6f, 0, 0), new Vector3(0, 0, 7f), new Vector3(0, 0, -7f), new Vector3(-11f, 0, 9f), new Vector3(11f, 0, -9f), new Vector3(11f, 0, 9f), new Vector3(-11f, 0, -9f), new Vector3(-15f, 0, 0), new Vector3(15f, 0, 0) })
        {
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Columna", p + Vector3.up * 1.2f, new Vector3(1.4f, 1.2f, 1.4f), pillar, true);
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Bola de nieve", p + Vector3.up * 2.6f, Vector3.one * 1.2f, Mat(Color.white, .3f), false);
        }
        var rnd = new System.Random(8);
        for (int k = 0; k < 16; k++) { float a = k * 22.5f * Mathf.Deg2Rad; var at = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (ArenaR + 4f); EscapeKit.Shape(PrimitiveType.Cylinder, root, "Pino", at + Vector3.up * 1.5f, new Vector3(.5f, 1.5f, .5f), Mat(new Color(.4f, .3f, .2f)), false); EscapeKit.Shape(PrimitiveType.Sphere, root, "Copa nevada", at + Vector3.up * (3.4f + (float)rnd.NextDouble()), new Vector3(2.2f, 2.8f, 2.2f), Mat(new Color(.85f, .95f, 1f), .4f), false); }
        PartyDecor.Floaters(root, 70, Vector3.zero, ArenaR + 6f, .5f, 12f, new[] { Color.white, new Color(.85f, .95f, 1f) }, .12f, .6f, false);
        Sun(1f); Camera.main.backgroundColor = new Color(.62f, .76f, .9f);
    }

    protected override void SetupMover(PartyMover p) { p.Speed = 6.5f; p.DashSpeed = 15f; p.DashCooldown = 2.2f; }

    protected override void OnBegin()
    {
        foreach (var p in Players)
        {
            var c = EscapeKit.Shape(PrimitiveType.Cube, p.transform, "Cubito de hielo", Vector3.up * .85f, new Vector3(1.1f, 1.8f, 1.1f), EscapeKit.Glow(new Color(.6f, .9f, 1f), .8f), false);
            c.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; c.SetActive(false); ice[p.Slot] = c;
        }
        ApplyRoles();
        foreach (var p in Players) safeUntil[p.Slot] = Time.time + 4f + 3f;   // countdown + a head start
    }

    void ApplyRoles()
    {
        foreach (var p in Players) { bool hunter = TeamOf(p) == Hunters; p.Speed = hunter ? 5.8f : 7.6f; p.DashCooldown = 1.5f; p.CanDash = !hunter; }
    }

    void SetFrozen(PartyMover p, bool on)
    {
        Frozen[p.Slot] = on; rescue[p.Slot] = 0f;
        p.Speed = on ? 0f : TeamOf(p) == Hunters ? 5.8f : 7.6f; p.CanJump = !on; p.CanDash = !on && TeamOf(p) != Hunters;
        if (ice[p.Slot] != null) ice[p.Slot].SetActive(on);
        if (!on) safeUntil[p.Slot] = Time.time + 1.5f;
    }

    protected override void Tick(float dt)
    {
        if (Paused) return;
        int h = Hunters;
        var hunters = Of(h).ToList(); var runners = Of(1 - h).ToList();
        foreach (var hu in hunters)
            foreach (var ru in runners)
            {
                if (Frozen[ru.Slot] || Time.time < safeUntil[ru.Slot] || hu.Stunned) continue;
                if (TeamBot.Flat(hu.transform.position, ru.transform.position) > TagR) continue;
                SetFrozen(ru, true); Score[h]++; Credit(hu, 1f); Play("freeze", ru.IsHuman || hu.IsHuman ? .9f : .45f); hu.Knock(Vector3.up * 2f, 1.3f);   // the hunter stops for a second after a catch
                MultiverseFX.Burst(ru.transform.position + Vector3.up, new Color(.6f, .9f, 1f), 20, 6); trauma = Mathf.Max(trauma, ru.IsHuman ? .5f : .15f);
                FeedLine(Tag(hu) + " congela a " + Tag(ru));
                if (ru.IsHuman) Big("¡TE HAN CONGELADO!", Accent, 1.6f);
            }
        // Rescues.
        foreach (var fr in runners)
        {
            if (!Frozen[fr.Slot]) continue;
            bool helped = runners.Any(m => m != fr && !Frozen[m.Slot] && TeamBot.Flat(m.transform.position, fr.transform.position) < RescueR);
            rescue[fr.Slot] = helped ? rescue[fr.Slot] + dt : Mathf.Max(0, rescue[fr.Slot] - dt * .5f);
            if (rescue[fr.Slot] >= RescueTime) { SetFrozen(fr, false); PlayFor(fr, "thaw", .8f); FeedLine(Tag(fr) + " vuelve a estar libre"); MultiverseFX.Burst(fr.transform.position + Vector3.up, fr.Color, 14, 5); if (fr.IsHuman) Big("¡LIBRE!", TeamColors[1 - h], 1f); }
        }
        foreach (var p in Players) if (p.transform.position.y < -4f) p.Teleport(Vector3.up * .5f);
        if (runners.All(r => Frozen[r.Slot]))
        {
            // Everyone caught: bonus, and the runners thaw with a moment of safety (the half goes on).
            Score[h] += 3; FeedLine("¡el " + TeamNames[h] + " congela a todos! +3"); Big("¡TODOS CONGELADOS! +3", TeamColors[h], 2f);
            // Thaw them on the far side from the hunters' middle.
            Vector3 hc = Vector3.zero; foreach (var hu in hunters) hc += hu.transform.position; hc /= Mathf.Max(1, hunters.Count); hc.y = 0;
            float baseA = Mathf.Atan2(-hc.x, -hc.z) * Mathf.Rad2Deg; int k = 0;
            foreach (var r in runners) { SetFrozen(r, false); safeUntil[r.Slot] = Time.time + 3f; r.Teleport(Quaternion.Euler(0, baseA + (k++ - (runners.Count - 1) * .5f) * 20f, 0) * Vector3.forward * (ArenaR - 4f) + Vector3.up * .3f); }
        }
        if (half == 0 && Elapsed >= Half) NextHalf();
    }

    void NextHalf()
    {
        half = 1; Elapsed = Half; halfPause = Time.time + 2.5f;
        foreach (var p in Players) SetFrozen(p, false);
        ApplyRoles();
        foreach (var p in Players) safeUntil[p.Slot] = Time.time + 2.5f + 3f;
        int[] idx = new int[2]; int[] size = { Of(0).Count(), Of(1).Count() };
        foreach (var p in Players) { int t = TeamOf(p); p.Teleport(SpawnPoint(t, idx[t]++, size[t])); }
        Big("¡CAMBIO! ahora caza el " + TeamNames[Hunters], TeamColors[Hunters], 2.4f); Play("whistle", .8f);
        FeedLine("segunda mitad: caza el " + TeamNames[Hunters]);
    }

    protected override void Present()
    {
        foreach (var p in Players) if (ice[p.Slot] != null && Frozen[p.Slot]) ice[p.Slot].transform.localScale = new Vector3(1.1f, 1.8f, 1.1f) * (1f - rescue[p.Slot] / RescueTime * .35f);
    }

    protected override void HudExtra()
    {
        if (Human == null) return;
        bool hunter = Team[0] == Hunters;
        string line = Paused ? "¡preparaos!" : Frozen[0] ? "estás congelado · espera a que un compañero se quede a tu lado" : hunter ? "CAZAS: toca a los del " + TeamNames[1 - Hunters] + " para congelarlos" : "HUYE de los del " + TeamNames[Hunters] + " · salva a tus compañeros congelados";
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), (half == 0 ? "1.ª mitad · " : "2.ª mitad · ") + line, PartyHud.Small, hunter ? TeamColors[Team[0]] : Color.white);
    }
}

/// <summary>Bot de congelados: cazando persigue al rival libre más cercano (con anticipación); huyendo escapa y rescata si es seguro.</summary>
public sealed class CongeladosBot : MonoBehaviour
{
    Congelados g; PartyMover me; float skill, think; Vector3 goal; PartyMover prey;
    public void Init(Congelados game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove || g.IsFrozen(me) || g.Paused) { if (me != null) me.InMove = Vector3.zero; return; }
        int t = g.TeamOf(me); var pos = me.transform.position;
        if (t == g.Hunters)
        {
            if (Time.time >= think || prey == null || g.IsFrozen(prey))
            {
                think = Time.time + Mathf.Lerp(1.6f, .7f, skill);
                // Spread out: prefer prey that no mate is already chasing closely.
                prey = g.Of(1 - t).Where(r => !g.IsFrozen(r)).OrderBy(r => TeamBot.Flat(r.transform.position, pos) + g.Of(t).Count(m => m != me && TeamBot.Flat(m.transform.position, r.transform.position) < 3f) * 4f + Random.value * 2f).FirstOrDefault();
            }
            if (prey == null) { me.InMove = Vector3.zero; return; }
            float d = TeamBot.Flat(prey.transform.position, pos);
            goal = prey.transform.position + prey.Velocity * Mathf.Min(.4f, d / 10f) * skill * skill;
            if (d < 2.4f && me.DashReady >= 1f && Random.value < (skill + .2f) * Time.deltaTime * 4f) me.InDash = true;
            TeamBot.Go(me, goal, .2f); return;
        }
        if (Time.time < think) { TeamBot.Go(me, goal, .3f); return; }
        think = Time.time + Mathf.Lerp(.5f, .2f, skill);
        var hunters = g.Of(g.Hunters).ToList();
        var threat = hunters.OrderBy(h => TeamBot.Flat(h.transform.position, pos)).FirstOrDefault();
        float td = threat != null ? TeamBot.Flat(threat.transform.position, pos) : 99f;
        var frozen = g.Of(t).Where(m => m != me && g.IsFrozen(m)).OrderBy(m => TeamBot.Flat(m.transform.position, pos)).FirstOrDefault();
        if (frozen != null && (td > 5f || TeamBot.Flat(frozen.transform.position, pos) < 1.3f && td > 2.5f) && hunters.All(h => TeamBot.Flat(h.transform.position, frozen.transform.position) > 3.5f - skill))
        { goal = frozen.transform.position; return; }
        if (threat == null) { goal = pos; return; }
        // Flee: try 16 directions and keep the spot that ends farthest from every hunter, staying off the wall
        // (running straight away just gets you cornered).
        float best = -1e9f; Vector3 flat = new Vector3(pos.x, 0, pos.z);
        for (int k = 0; k < 16; k++)
        {
            Vector3 cand = flat + Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward * 4f;
            float edge = cand.magnitude - (Congelados.ArenaR - 3.5f);   // keep off the wall
            float s0 = 0f; if (Physics.Raycast(flat + Vector3.up * .8f, (cand - flat).normalized, out var hh, 4.5f, ~0, QueryTriggerInteraction.Ignore) && hh.collider.GetComponent<CharacterController>() == null) s0 = 6f;   // a pillar or the wall in the way
            float s = Mathf.Min(20f, hunters.Min(h => TeamBot.Flat(h.transform.position + h.Velocity * .4f, cand))) - Mathf.Max(0f, edge) * 3f - s0 + Random.value * (1.5f - skill);
            if (s > best) { best = s; goal = cand; }
        }
        if (td < 2.6f && me.DashReady >= 1f && Random.value < skill + .3f) me.InDash = true;
    }
}
