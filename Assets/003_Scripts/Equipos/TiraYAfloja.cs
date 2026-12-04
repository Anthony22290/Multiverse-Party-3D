using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// TIRA Y AFLOJA (equipos, 2026-11-25) · Los dos equipos agarran la misma cuerda sobre un charco de barro. Machaca
/// Espacio para tirar: la cuerda va hacia el equipo que tira más fuerte (la fuerza se reparte por jugador, así que
/// los equipos desiguales están igualados). Cuando sale «¡TIRÓN!», cada pulsación cuenta el doble. Al mejor de 3.
/// </summary>
public sealed class TiraYAfloja : TeamGame
{
    protected override int MusicTrack => 0;
    public override string Title => "TIRA Y AFLOJA";
    public override string Rules => "Machaca ESPACIO para tirar de la cuerda. Si la marca llega a tu lado, tu equipo gana la ronda\ny el otro acaba en el barro.\nCuando salga «¡TIRÓN!», cada pulsación cuenta el doble. Gana el primero a 2 rondas.";
    public override string Controls => "Espacio (o clic): tirar · machaca lo más rápido que puedas";
    public override Color Accent => new Color(.95f, .8f, .45f);
    public override float RoundSeconds => 150f;
    protected override float CameraDistance => 20f;
    protected override float CameraPitch => 35f;
    protected override Vector3 CameraFocus => new Vector3(Rope * Reach * .5f, 1f, 0);

    public const float Reach = 5f;          // metres the marker must travel
    /// <summary>−1 … 1: −1 = la marca en el lado ROJO (gana el ROJO).</summary>
    public float Rope { get; private set; }
    readonly float[] power = new float[2];
    public bool Surge => Time.time < surgeUntil;
    float surgeUntil, nextSurge, pauseUntil; int round = 1; Transform rope, marker; Vector3[] slots;

    protected override void SetupMover(PartyMover p) { p.Speed = 0f; p.JumpSpeed = 0f; p.DashSpeed = 0f; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => new Vector3((team == 0 ? -1 : 1) * (3.2f + i * 1.35f), .3f, (i % 2 == 0 ? .35f : -.35f));
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<TiraBot>().Init(this, p);
    protected override void OnBegin()
    {
        slots = new Vector3[Players.Count];
        int[] idx = new int[2]; int[] size = { Of(0).Count(), Of(1).Count() };
        foreach (var p in Players) { int t = TeamOf(p); slots[p.Slot] = SpawnPoint(t, idx[t]++, size[t]); }
        nextSurge = 8f;
    }

    protected override void BuildWorld()
    {
        var root = new GameObject("Campo de la cuerda").transform;
        EscapeKit.Block(root, "Hierba", new Vector3(0, -.5f, 0), new Vector3(60f, 1f, 30f), Mat(new Color(.45f, .74f, .38f), .05f), .05f, true);
        for (int t = 0; t < 2; t++)
            EscapeKit.Block(root, "Lado", new Vector3((t == 0 ? -1 : 1) * 9f, .01f, 0), new Vector3(14f, .02f, 4f), Mat(Color.Lerp(TeamColors[t], new Color(.45f, .74f, .38f), .6f), .1f), .005f, false);
        PartyDecor.Disc(root, "Barro", new Vector3(0, -.02f, 0), 5.2f, .06f, Mat(new Color(.4f, .27f, .16f), .7f)).GetComponent<Collider>().enabled = false;
        for (int k = 0; k < 9; k++) { var r = Random.insideUnitCircle * 2f; EscapeKit.Shape(PrimitiveType.Sphere, root, "Burbuja", new Vector3(r.x, .03f, r.y), new Vector3(.4f, .08f, .4f), Mat(new Color(.5f, .34f, .2f), .8f), false); }
        for (int s = -1; s <= 1; s += 2)
        {
            EscapeKit.Block(root, "Marca de victoria", new Vector3(s * Reach, .03f, 0), new Vector3(.2f, .02f, 4f), EscapeKit.Glow(TeamColors[s < 0 ? 0 : 1], 1.2f), .005f, false);
            PartyDecor.Pole(root, new Vector3(s * Reach, 0, 2.6f), 3f, TeamColors[s < 0 ? 0 : 1]);
            PartyDecor.Pole(root, new Vector3(s * Reach, 0, -2.6f), 3f, TeamColors[s < 0 ? 0 : 1]);
        }
        rope = new GameObject("Cuerda").transform; rope.SetParent(root, false);
        var cord = EscapeKit.Shape(PrimitiveType.Cylinder, rope, "Soga", new Vector3(0, 1f, 0), new Vector3(.12f, 11f, .12f), Mat(new Color(.85f, .7f, .45f), .1f), false);
        cord.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        marker = EscapeKit.Block(rope, "Pañuelo", new Vector3(0, .65f, 0), new Vector3(.25f, .6f, .05f), EscapeKit.Glow(Color.white, 1.4f), .01f, false).transform;
        var rnd = new System.Random(11);
        for (int k = 0; k < 18; k++) { float a = k * 20f * Mathf.Deg2Rad; PartyDecor.Tree(root, new Vector3(Mathf.Cos(a) * 24f, 0, 8f + Mathf.Abs(Mathf.Sin(a)) * 8f), 1.2f, rnd); }
        PartyDecor.Bunting(root, new Vector3(-Reach, 3f, 2.6f), new Vector3(Reach, 3f, 2.6f), 12);
        Sun(); Camera.main.backgroundColor = new Color(.6f, .82f, 1f);
    }

    /// <summary>A tug from <paramref name="p"/> (one key press).</summary>
    public void Pull(PartyMover p)
    {
        if (!CanMove || Time.time < pauseUntil) return;
        int t = TeamOf(p); int n = Mathf.Max(1, Of(t).Count());
        power[t] += (Surge ? 2f : 1f) * 4f / n; Credit(p, 1f);
        p.ShowDash();
    }

    protected override void Tick(float dt)
    {
        var k = Keyboard.current; var m = Mouse.current;
        if (Human != null && !Human.BotControlled && ((k != null && k.spaceKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame))) Pull(Human);
        if (Time.time < pauseUntil) { power[0] = power[1] = 0f; return; }
        if (Elapsed >= nextSurge) { surgeUntil = Time.time + 2f; nextSurge = Elapsed + Random.Range(9f, 15f); Big("¡TIRÓN! ×2", Accent, 1.6f); Play("whistle", .6f); }
        // Each team's power decays; the rope moves by the difference.
        for (int t = 0; t < 2; t++) power[t] *= Mathf.Exp(-2.5f * dt);
        Rope = Mathf.Clamp(Rope + (power[1] - power[0]) * .06f * dt, -1f, 1f);
        if (Mathf.Abs(Rope) >= 1f)
        {
            int w = Rope < 0 ? 0 : 1; Score[w]++; Play("goal", .9f); Play("splash", .6f);
            MultiverseFX.Rainbow(new Vector3(0, 1f, 0), 30, 7); trauma = .45f;
            foreach (var p in Of(1 - w)) SurvivalKit.Puff(p.transform.position + Vector3.up * .3f, new Color(.45f, .3f, .18f), 6, .5f);
            FeedLine("ronda " + round + " para el " + TeamNames[w]);
            if (Score[w] >= 2) { Finish(w); return; }
            Big("¡RONDA PARA EL " + TeamNames[w] + "!", TeamColors[w], 2.4f);
            round++; pauseUntil = Time.time + 2.6f; Invoke(nameof(NextRound), 2.6f);
        }
    }

    void NextRound() { Rope = 0f; power[0] = power[1] = 0f; Big("RONDA " + round, Accent, 1.2f); }

    protected override void EndByTime() => Finish(Score[0] != Score[1] ? (Score[0] > Score[1] ? 0 : 1) : Rope < 0 ? 0 : Rope > 0 ? 1 : -1);

    protected override void Present()
    {
        if (rope == null) return;
        float off = Rope * Reach;
        rope.position = new Vector3(off, 0, 0);
        if (slots == null) return;
        bool lost = Time.time < pauseUntil;
        foreach (var p in Players)
        {
            var s = slots[p.Slot]; int t = TeamOf(p);
            float lean = Mathf.Sin(Time.time * 9f + p.Slot) * .05f * Mathf.Min(1f, power[t]);
            var at = new Vector3(s.x + off + (t == 0 ? -lean : lean), 0f, s.z);
            // The losers slide into the mud.
            if (lost && (Rope < 0 ? 1 : 0) == t) at.x = Mathf.Lerp(at.x, Mathf.Sign(at.x) * .8f, .5f);
            p.Teleport(at + Vector3.up * .05f, false);
            p.transform.rotation = Quaternion.LookRotation(new Vector3(t == 0 ? -1 : 1, 0, 0));
        }
    }

    protected override void HudExtra()
    {
        float W = PartyHud.W, H = PartyHud.H;
        var bar = new Rect(W * .5f - 300, H - 110, 600, 26);
        MultiverseUI.DrawPanel(bar, new Color(.1f, .1f, .16f, .9f), PartyHud.Edge);
        float mid = bar.x + bar.width * .5f, x = mid + Rope * (bar.width * .5f - 8);
        MultiverseUI.DrawPanel(new Rect(Mathf.Min(mid, x), bar.y + 4, Mathf.Abs(x - mid), bar.height - 8), Rope < 0 ? TeamColors[0] : TeamColors[1], Color.clear);
        MultiverseUI.DrawPanel(new Rect(x - 4, bar.y - 6, 8, bar.height + 12), Color.white, Color.clear);
        PartyHud.Label(new Rect(0, H - 76, W, 26), "ronda " + round + " · ¡machaca " + Key("ESPACIO", "¡TIRAR!") + "!" + (Surge ? "  ×2" : ""), PartyHud.Small, Surge ? Accent : Color.white);
    }
}

/// <summary>Bot de la cuerda: pulsa a su propio ritmo (más rápido en el «¡TIRÓN!», con rachas de cansancio).</summary>
public sealed class TiraBot : MonoBehaviour
{
    TiraYAfloja g; PartyMover me; float rate, next, tiredUntil;
    public void Init(TiraYAfloja game, PartyMover mover) { g = game; me = mover; rate = Mathf.Lerp(4.5f, 8.5f, MultiverseSettings.BotSkill(.3f + Random.value * .6f)); }

    void Update()
    {
        if (g == null || !g.CanMove || Time.time < next) return;
        if (Time.time < tiredUntil) return;
        if (Random.value < .01f) { tiredUntil = Time.time + Random.Range(.4f, 1f); return; }
        g.Pull(me);
        float r = rate * (g.Surge ? 1.25f : 1f);
        next = Time.time + Random.Range(.75f, 1.25f) / r;
    }
}
