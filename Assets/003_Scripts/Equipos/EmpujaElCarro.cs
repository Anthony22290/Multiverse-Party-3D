using System.Linq;
using UnityEngine;

/// <summary>
/// EMPUJA EL CARRO (equipos, 2026-11-27) · Un carro con una tarta-bomba gigante en mitad de unas vías. El carro avanza
/// hacia el lado del equipo que tenga MÁS gente pegada a él (más gente = más rápido; empate = se para). El ROJO lo empuja
/// hacia la base AZUL (derecha) y el AZUL hacia la base ROJA (izquierda). Si llega a la base rival, ¡BOOM! y gana.
/// </summary>
public sealed class EmpujaElCarro : TeamGame
{
    protected override int MusicTrack => 1;
    public override string Title => "EMPUJA EL CARRO";
    public override string Rules => "El carro avanza a favor del equipo que tenga MÁS gente pegada a él (empate = se para).\nEl ROJO lo lleva a la base AZUL (derecha) y el AZUL a la base ROJA (izquierda). Más gente = más rápido.\nEcha a los rivales con el acelerón. Si llega a la base rival, gana. Si no, gana el que lo tenga más lejos.";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón (empujón)";
    public override Color Accent => new Color(1f, .62f, .85f);
    public override float RoundSeconds => 180f;
    protected override float CameraDistance => 27f;
    protected override Vector3 CameraFocus => new Vector3(CartX * .8f, 0, 0);
    public const float End = 18f, PushR = 3.2f, HalfZ = 8f;

    public float CartX { get; private set; }
    float contested;
    public int Pushing { get; private set; } = -1;
    Transform cart, cake; Material flag; float wheelSpin;

    protected override void SetupMover(PartyMover p) { p.Speed = 6.5f; p.DashSpeed = 15f; p.DashCooldown = 1.8f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => new Vector3((team == 0 ? -1 : 1) * (5f + (i % 2) * 2f), .3f, (i - (size - 1) * .5f) * 2.6f);
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<CarroBot>().Init(this, p);
    protected override string ScoreText(int team) => Mathf.FloorToInt(Mathf.Max(0, team == 0 ? CartX : -CartX)) + " m";

    protected override void BuildWorld()
    {
        var root = new GameObject("Vías del carro").transform;
        EscapeKit.Block(root, "Suelo", new Vector3(0, -.5f, 0), new Vector3(50f, 1f, HalfZ * 2f + 4f), Mat(new Color(.72f, .6f, .48f), .1f), .05f, true);
        for (int t = 0; t < 2; t++)
        {
            float s = t == 0 ? -1 : 1;
            EscapeKit.Block(root, "Base", new Vector3(s * (End + 2.5f), .01f, 0), new Vector3(5f, .02f, HalfZ * 2f), Mat(Color.Lerp(TeamColors[t], new Color(.72f, .6f, .48f), .45f), .1f), .005f, false);
            EscapeKit.Block(root, "Puerta", new Vector3(s * (End + 3.5f), 2.2f, 0), new Vector3(1f, 4.4f, 5f), Mat(Color.Lerp(TeamColors[t], Color.white, .2f), .2f), .1f, true);
            EscapeKit.Block(root, "Arco", new Vector3(s * (End + 3.5f), 4.8f, 0), new Vector3(1.2f, .8f, 7f), EscapeKit.Glow(TeamColors[t], 1.2f), .1f, false);
            EscapeKit.Block(root, "Línea de base", new Vector3(s * End, .02f, 0), new Vector3(.3f, .02f, HalfZ * 2f), EscapeKit.Glow(TeamColors[t], 1.2f), .005f, false);
        }
        var wall = Mat(new Color(.55f, .4f, .32f), .2f);
        EscapeKit.Block(root, "Muro", new Vector3(0, .9f, HalfZ + .4f), new Vector3(50f, 1.8f, .8f), wall, .1f, true);
        EscapeKit.Block(root, "Muro", new Vector3(0, .9f, -HalfZ - .4f), new Vector3(50f, 1.8f, .8f), wall, .1f, true);
        EscapeKit.Block(root, "Muro", new Vector3(24.5f, .9f, 0), new Vector3(.8f, 1.8f, HalfZ * 2f), wall, .1f, true);
        EscapeKit.Block(root, "Muro", new Vector3(-24.5f, .9f, 0), new Vector3(.8f, 1.8f, HalfZ * 2f), wall, .1f, true);
        var rail = Mat(new Color(.5f, .5f, .55f), .6f); var sleeper = Mat(new Color(.45f, .3f, .2f), .1f);
        for (int s = -1; s <= 1; s += 2) EscapeKit.Block(root, "Raíl", new Vector3(0, .08f, s * .7f), new Vector3(End * 2f + 4f, .12f, .12f), rail, .02f, false);
        for (int k = -19; k <= 19; k++) EscapeKit.Block(root, "Traviesa", new Vector3(k, .03f, 0), new Vector3(.35f, .05f, 2f), sleeper, .01f, false);
        for (int k = -15; k <= 15; k += 5) if (k != 0) EscapeKit.Text(root, Mathf.Abs(k) + "", new Vector3(k, .07f, -1.6f), new Vector3(90, 0, 0), .1f, new Color(1, 1, 1, .7f));
        var crate = Mat(new Color(.75f, .55f, .35f), .1f);
        foreach (var p in new[] { new Vector3(-10f, 0, 4.5f), new Vector3(10f, 0, -4.5f), new Vector3(-4f, 0, -5f), new Vector3(4f, 0, 5f), new Vector3(-14f, 0, -4f), new Vector3(14f, 0, 4f) })
            EscapeKit.Block(root, "Caja", p + Vector3.up * .7f, new Vector3(1.6f, 1.4f, 1.6f), crate, .08f, true);
        cart = new GameObject("Carro").transform; cart.SetParent(root, false);
        EscapeKit.Block(cart, "Plataforma", new Vector3(0, .6f, 0), new Vector3(2.4f, .5f, 1.8f), Mat(new Color(.4f, .3f, .25f), .1f), .06f, false);
        for (int i = 0; i < 4; i++) EscapeKit.Shape(PrimitiveType.Cylinder, cart, "Rueda", new Vector3(i < 2 ? -.8f : .8f, .35f, i % 2 == 0 ? .75f : -.75f), new Vector3(.6f, .08f, .6f), Mat(new Color(.2f, .2f, .22f), .3f), false, new Vector3(90, 0, 0));
        cake = new GameObject("Tarta bomba").transform; cake.SetParent(cart, false);
        EscapeKit.Shape(PrimitiveType.Cylinder, cake, "Piso 1", new Vector3(0, 1.2f, 0), new Vector3(1.8f, .35f, 1.8f), Mat(new Color(1f, .75f, .85f), .3f), false);
        EscapeKit.Shape(PrimitiveType.Cylinder, cake, "Piso 2", new Vector3(0, 1.8f, 0), new Vector3(1.3f, .3f, 1.3f), Mat(new Color(1f, .95f, .85f), .3f), false);
        EscapeKit.Shape(PrimitiveType.Cylinder, cake, "Mecha", new Vector3(0, 2.4f, 0), new Vector3(.08f, .3f, .08f), Mat(new Color(.2f, .2f, .2f)), false);
        flag = EscapeKit.Glow(Color.white, 1.2f);
        EscapeKit.Shape(PrimitiveType.Sphere, cake, "Chispa", new Vector3(0, 2.8f, 0), Vector3.one * .35f, flag, false);
        var area = PartyDecor.Disc(root, "Área de empuje", new Vector3(0, .015f, 0), PushR * 2f, .01f, EscapeKit.Glow(new Color(1f, 1f, 1f), .25f)); area.GetComponent<Collider>().enabled = false; area.transform.SetParent(cart, true);
        Sun(1.05f); Camera.main.backgroundColor = new Color(.95f, .78f, .6f);
    }

    public int Near(int team) => Of(team).Count(p => !p.Out && !p.Stunned && TeamBot.Flat(p.transform.position, new Vector3(CartX, 0, 0)) < PushR);
    /// <summary>Pushers weighted by team size, so 4 against 3 is still a fair fight.</summary>
    float Weight(int team) => Near(team) * (Count * .5f) / Mathf.Max(1, Of(team).Count());

    protected override void Tick(float dt)
    {
        foreach (var (by, hit) in DashHits(1.35f, 11f, .9f)) { Play("bump", by.IsHuman || hit.IsHuman ? .9f : .4f); if (hit.IsHuman) Big("¡EMPUJÓN!", TeamColors[TeamOf(by)], .8f); }
        foreach (var p in Players) if (!p.Out && TeamBot.Flat(p.transform.position, new Vector3(CartX, 0, 0)) < PushR) Credit(p, dt);
        float r = Weight(0), b = Weight(1);
        int before = Pushing;
        Pushing = r > b + .05f ? 0 : b > r + .05f ? 1 : (r > 0 ? -2 : -1);
        // A long stalemate makes the cake spit cream: everyone near the cart is blown away.
        contested = Pushing == -2 ? contested + dt : 0f;
        if (contested > 3.5f)
        {
            contested = 0f; var c = new Vector3(CartX, 0, 0);
            foreach (var p in Players) { Vector3 d = p.transform.position - c; d.y = 0; if (d.magnitude < PushR + .5f) p.Knock((d.sqrMagnitude > .01f ? d.normalized : Random.insideUnitSphere) * 11f + Vector3.up * 6f, .9f); }
            MultiverseFX.Burst(c + Vector3.up * 2.5f, new Color(1f, .95f, .9f), 40, 10); trauma = Mathf.Max(trauma, .35f);
            Big("¡LA TARTA ESCUPE NATA!", new Color(1f, .9f, .95f), 1.2f); Play("splash", .9f); FeedLine("¡la tarta escupe nata y echa a todos!");
        }
        if (Pushing >= 0)
        {
            float diff = Mathf.Abs(r - b);
            float v = Mathf.Min(1.5f, .6f + .3f * (diff - 1f));
            CartX = Mathf.Clamp(CartX + (Pushing == 0 ? 1 : -1) * v * dt, -End, End);
            wheelSpin += v * dt * (Pushing == 0 ? 1 : -1);
        }
        
        Score[0] = Mathf.Max(0, CartX); Score[1] = Mathf.Max(0, -CartX);
        if (Mathf.Abs(CartX) >= End)
        {
            int w = CartX > 0 ? 0 : 1;
            Play("boom", 1f); MultiverseFX.Rainbow(new Vector3(CartX, 2f, 0), 60, 12); MultiverseFX.Burst(new Vector3(CartX, 2f, 0), new Color(1f, .7f, .85f), 40, 12); trauma = .8f;
            FeedLine("¡la tarta-bomba explota en la base " + TeamNames[1 - w] + "!");
            Finish(w); return;
        }
        foreach (var p in Players) if (p.transform.position.y < -4f) p.Teleport(SpawnPoint(TeamOf(p), 0, 1));
    }

    protected override void EndByTime() => Finish(CartX > .5f ? 0 : CartX < -.5f ? 1 : -1);

    protected override void Present()
    {
        if (cart == null) return;
        cart.position = new Vector3(CartX, 0, 0);
        cake.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 7f) * (Pushing >= 0 ? 3f : .5f));
        Color c = Pushing >= 0 ? TeamColors[Pushing] : Pushing == -2 ? new Color(1f, 1f, .4f) : Color.white;
        EscapeKit.SetGlow(flag, c, 1.2f + .6f * Mathf.Sin(Time.time * 10f));
        foreach (Transform t in cart) if (t.name == "Rueda") t.localRotation = Quaternion.Euler(90, 0, -wheelSpin * 120f);
    }

    protected override void HudExtra()
    {
        float W = PartyHud.W, H = PartyHud.H;
        var bar = new Rect(W * .5f - 300, H - 100, 600, 22);
        MultiverseUI.DrawPanel(bar, new Color(.1f, .1f, .16f, .9f), PartyHud.Edge);
        float x = bar.x + bar.width * (.5f + CartX / End * .5f);
        MultiverseUI.DrawPanel(new Rect(bar.x + 2, bar.y + 3, 30, bar.height - 6), TeamColors[0], Color.clear);
        MultiverseUI.DrawPanel(new Rect(bar.xMax - 32, bar.y + 3, 30, bar.height - 6), TeamColors[1], Color.clear);
        MultiverseUI.DrawPanel(new Rect(x - 7, bar.y - 6, 14, bar.height + 12), Color.white, Color.clear);
        string who = Pushing >= 0 ? "empuja el " + TeamNames[Pushing] + " (" + Near(0) + " contra " + Near(1) + ")" : Pushing == -2 ? "¡disputado! " + Near(0) + " contra " + Near(1) : "nadie empuja";
        PartyHud.Label(new Rect(0, H - 70, W, 26), who + " · " + (Team != null && Team[0] == 0 ? "llévalo a la DERECHA →" : "← llévalo a la IZQUIERDA"), PartyHud.Small, Pushing >= 0 ? TeamColors[Pushing] : Color.white);
    }
}

/// <summary>Bot del carro: casi todos se pegan al carro; uno hace de "cazador" y echa a los rivales que están junto a él.</summary>
public sealed class CarroBot : MonoBehaviour
{
    EmpujaElCarro g; PartyMover me; float skill, think; Vector3 goal; bool hunter;
    public void Init(EmpujaElCarro game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); hunter = Random.value < .35f; }

    void Update()
    {
        if (g == null || !g.CanMove) { if (me != null) me.InMove = Vector3.zero; return; }
        int t = g.TeamOf(me); var pos = me.transform.position; var cart = new Vector3(g.CartX, 0, 0);
        if (Time.time >= think)
        {
            think = Time.time + Mathf.Lerp(.9f, .35f, skill);
            float back = t == 0 ? -1f : 1f;   // stand on the side we push from
            goal = cart + new Vector3(back * Random.Range(.6f, 1.8f), 0, Random.Range(-2f, 2f));
            var enemy = g.Of(1 - t).Where(e => TeamBot.Flat(e.transform.position, cart) < EmpujaElCarro.PushR + 1.5f && !e.Stunned).OrderBy(e => TeamBot.Flat(e.transform.position, pos)).FirstOrDefault();
            bool needMe = g.Near(t) < g.Near(1 - t) || TeamBot.Flat(pos, cart) > EmpujaElCarro.PushR + 4f && g.Near(t) <= g.Near(1 - t);
            if (enemy != null && !needMe && (hunter || Random.value < .3f) && TeamBot.Flat(enemy.transform.position, pos) < 5f)
            {
                goal = enemy.transform.position;
                if (TeamBot.Flat(enemy.transform.position, pos) < 2f && me.DashReady >= 1f && Random.value < skill + .25f) me.InDash = true;
            }
        }
        TeamBot.Go(me, goal, .5f);
    }
}
