using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// REMO LOCO (equipos, 2026-11-27) · Una regata: cada equipo en su barca. No vale machacar: hay un compás y hay que remar
/// (Espacio) justo cuando la aguja pasa por la zona verde. PERFECTO empuja mucho, fuera de tiempo casi nada, y remar dos
/// veces en el mismo compás es un ¡CANGREJO! (te quedas un momento sin remar). Si TODO el equipo rema bien en el mismo
/// compás: ¡SINCRONÍA! y un empujón extra. Primero en cruzar la meta gana la regata. Al mejor de 3.
/// </summary>
public sealed class RemoLoco : TeamGame
{
    protected override int MusicTrack => 2;
    public override string Title => "REMO LOCO";
    public override string Rules => "Rema con ESPACIO justo cuando la aguja pase por la zona VERDE. ¡No machaques!\nUna sola palada por compás: si repites, ¡CANGREJO! y te quedas sin remar un momento.\nSi todo tu equipo acierta en el mismo compás: ¡SINCRONÍA! y empujón extra. Al mejor de 3 regatas.";
    public override string Controls => "Espacio (o clic): remar · al ritmo de la aguja";
    public override Color Accent => new Color(.4f, .85f, 1f);
    public override float RoundSeconds => 180f;
    protected override float CameraDistance => 23f;
    protected override float CameraPitch => 42f;
    protected override Vector3 CameraFocus => new Vector3((boatX[0] + boatX[1]) * .5f + 4f, 0, 0);
    public const float Length = 75f, Period = 1f, Green = .12f, Perfect = .045f, K = 2.1f;
    public static float LaneZ(int t) => t == 0 ? -3f : 3f;

    readonly float[] boatX = new float[2], boatV = new float[2];
    readonly int[] cycleSeen = { -1, -1 }, goodCount = new int[2];
    readonly int[] lastCycle = new int[8]; readonly float[] crabUntil = new float[8], strokeAt = new float[8];
    public string LastText = ""; public Color LastColor = Color.white; float lastTextUntil;
    float t0, pauseUntil; int race = 1;
    Transform[] boats = new Transform[2]; Transform[] oars = new Transform[8]; Vector3[] seat = new Vector3[8];
    public float BoatX(int t) => boatX[t];
    public bool Paused => Time.time < pauseUntil;
    public float PhaseOf(int t) => Mathf.Repeat((Time.time - t0) / Period + t * .5f, 1f);
    public int CycleOf(int t) => Mathf.FloorToInt((Time.time - t0) / Period + t * .5f);

    protected override void SetupMover(PartyMover p) { p.Speed = 0f; p.JumpSpeed = 0f; p.Gravity = 0f; p.CanJump = false; p.CanDash = false; }
    protected override Vector3 SpawnPoint(int team, int i, int size) => new Vector3(-i * 1.15f, .55f, LaneZ(team));
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<RemoBot>().Init(this, p);

    protected override void BuildWorld()
    {
        var root = new GameObject("Río").transform;
        EscapeKit.Block(root, "Agua", new Vector3(Length * .5f, -.3f, 0), new Vector3(Length + 60f, .4f, 14f), EscapeKit.Glow(new Color(.2f, .55f, .85f), .55f), .05f, false);
        var grass = Mat(new Color(.42f, .72f, .36f), .05f);
        EscapeKit.Block(root, "Orilla", new Vector3(Length * .5f, -.2f, 11f), new Vector3(Length + 60f, 1f, 8f), grass, .1f, false);
        EscapeKit.Block(root, "Orilla", new Vector3(Length * .5f, -.2f, -11f), new Vector3(Length + 60f, 1f, 8f), grass, .1f, false);
        for (int k = -2; k < 20; k++) EscapeKit.Block(root, "Boya", new Vector3(k * 5f, -.05f, 0), new Vector3(.4f, .3f, .4f), Mat(k % 2 == 0 ? Color.white : new Color(1f, .5f, .3f), .3f), .1f, false);
        for (int t = 0; t < 2; t++) EscapeKit.Block(root, "Meta", new Vector3(Length, -.05f, LaneZ(t)), new Vector3(.3f, .1f, 5f), EscapeKit.Glow(TeamColors[t], 1.3f), .02f, false);
        PartyDecor.Pole(root, new Vector3(Length, 0, -7f), 5f, Accent); PartyDecor.Pole(root, new Vector3(Length, 0, 7f), 5f, Accent);
        PartyDecor.Bunting(root, new Vector3(Length, 5f, -7f), new Vector3(Length, 5f, 7f), 14, .8f);
        var rnd = new System.Random(9);
        for (int k = 0; k < 26; k++) { PartyDecor.Tree(root, new Vector3(-10f + k * 4f, .3f, 10f + (k % 3)), 1f, rnd); PartyDecor.Tree(root, new Vector3(-8f + k * 4f, .3f, -10f - (k % 3)), 1f, rnd); }
        for (int t = 0; t < 2; t++)
        {
            var b = new GameObject("Barca " + TeamNames[t]).transform; b.SetParent(root, false);
            EscapeKit.Block(b, "Casco", new Vector3(-2.2f, .05f, 0), new Vector3(6.4f, .5f, 1.5f), Mat(Color.Lerp(TeamColors[t], Color.white, .15f), .3f), .2f, false);
            EscapeKit.Block(b, "Proa", new Vector3(1.6f, .1f, 0), new Vector3(1.4f, .4f, .9f), Mat(Color.Lerp(TeamColors[t], Color.white, .3f), .3f), .2f, false, new Vector3(0, 45f, 0));
            EscapeKit.Block(b, "Borde", new Vector3(-2.2f, .33f, 0), new Vector3(6.2f, .08f, 1.55f), Mat(Color.white, .3f), .02f, false);
            boats[t] = b;
        }
        Sun(1.1f); Camera.main.backgroundColor = new Color(.6f, .85f, 1f);
    }

    protected override void OnBegin()
    {
        int[] idx = new int[2];
        foreach (var p in Players)
        {
            int t = TeamOf(p); int i = idx[t]++;
            seat[p.Slot] = new Vector3(-.2f - i * 1.1f, .3f, 0);
            var pivot = new GameObject("Remo").transform; pivot.SetParent(boats[t], false); pivot.localPosition = seat[p.Slot] + new Vector3(.2f, .45f, 0);
            float side = i % 2 == 0 ? 1f : -1f;
            EscapeKit.Shape(PrimitiveType.Cylinder, pivot, "Pértiga", new Vector3(0, -.2f, side * 1.1f), new Vector3(.07f, 1.1f, .07f), Mat(new Color(.75f, .55f, .35f)), false, new Vector3(90f - side * 25f, 0, 0));
            EscapeKit.Block(pivot, "Pala", new Vector3(0, -.65f, side * 2.05f), new Vector3(.35f, .05f, .5f), Mat(TeamColors[t], .3f), .02f, false);
            oars[p.Slot] = pivot;
            lastCycle[p.Slot] = -99;
        }
        t0 = Time.time;
    }

    /// <summary>One oar stroke from <paramref name="p"/>.</summary>
    public void Stroke(PartyMover p)
    {
        if (!CanMove || Paused || Time.time < crabUntil[p.Slot]) return;
        int t = TeamOf(p); int c = CycleOf(t); float d = Mathf.Abs(PhaseOf(t) - .5f);
        string txt; Color col; float q;
        if (lastCycle[p.Slot] == c) { crabUntil[p.Slot] = Time.time + .9f; q = -.4f; txt = "¡CANGREJO!"; col = new Color(1f, .45f, .4f); }
        else if (d < Perfect) { q = 1f; txt = "¡PERFECTO!"; col = new Color(.5f, 1f, .5f); goodCount[t]++; }
        else if (d < Green) { q = .65f; txt = "BIEN"; col = new Color(.8f, 1f, .6f); goodCount[t]++; }
        else { q = .12f; txt = d < .3f ? "a destiempo" : "¡FATAL!"; col = new Color(1f, .8f, .5f); }
        lastCycle[p.Slot] = c; strokeAt[p.Slot] = Time.time; Credit(p, Mathf.Max(0f, q));
        int n = Mathf.Max(1, Of(t).Count());
        boatV[t] = Mathf.Max(0f, boatV[t] + q * K / n);
        if (p.IsHuman) { LastText = txt; LastColor = col; lastTextUntil = Time.time + .7f; Play(q < 0f ? "crab" : "stroke", q < 0f ? .8f : .3f + .6f * q); }
    }

    protected override void Tick(float dt)
    {
        var k = Keyboard.current; var m = Mouse.current; var gp = Gamepad.current;
        if (Human != null && !Human.BotControlled && ((k != null && k.spaceKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame) || (gp != null && gp.buttonSouth.wasPressedThisFrame))) Stroke(Human);
        if (Paused) return;
        for (int t = 0; t < 2; t++)
        {
            int c = CycleOf(t);
            if (c != cycleSeen[t])
            {
                int n = Of(t).Count();
                if (cycleSeen[t] >= 0 && goodCount[t] >= n && n > 0)
                {
                    boatV[t] += .6f; MultiverseFX.Burst(new Vector3(boatX[t], .8f, LaneZ(t)), TeamColors[t], 14, 5);
                    if (Team[0] == t) { Play("sync", .8f); LastText = "¡SINCRONÍA!"; LastColor = Accent; lastTextUntil = Time.time + .8f; }
                }
                cycleSeen[t] = c; goodCount[t] = 0;
            }
            boatV[t] *= Mathf.Exp(-.55f * dt);
            boatX[t] += boatV[t] * dt;
        }
        int w = boatX[0] >= Length && boatX[0] >= boatX[1] ? 0 : boatX[1] >= Length ? 1 : -1;
        if (w < 0) return;
        Score[w]++; Play("goal", .9f);
        MultiverseFX.Rainbow(new Vector3(Length, 2f, LaneZ(w)), 40, 9); trauma = .4f;
        FeedLine("regata " + race + " para el " + TeamNames[w]);
        if (Score[w] >= 2) { Finish(w); return; }
        Big("¡REGATA PARA EL " + TeamNames[w] + "!", TeamColors[w], 2.4f);
        race++; pauseUntil = Time.time + 3f; Invoke(nameof(NextRace), 2.8f);
    }

    void NextRace() { boatX[0] = boatX[1] = 0f; boatV[0] = boatV[1] = 0f; t0 = Time.time + .2f; Big("REGATA " + race, Accent, 1.3f); }

    protected override void EndByTime() => Finish(Score[0] != Score[1] ? (Score[0] > Score[1] ? 0 : 1) : boatX[0] > boatX[1] ? 0 : boatX[1] > boatX[0] ? 1 : -1);

    protected override void Present()
    {
        for (int t = 0; t < 2; t++) if (boats[t] != null) boats[t].position = new Vector3(boatX[t], Mathf.Sin(Time.time * 2f + t) * .05f, LaneZ(t));
        if (seat == null) return;
        foreach (var p in Players)
        {
            int t = TeamOf(p); if (boats[t] == null) continue;
            p.Teleport(boats[t].TransformPoint(seat[p.Slot]), true);
            p.transform.rotation = Quaternion.LookRotation(Vector3.right);
            if (oars[p.Slot] != null)
            {
                float s = Mathf.Clamp01((Time.time - strokeAt[p.Slot]) / .45f);
                float sweep = Time.time < crabUntil[p.Slot] ? Mathf.Sin(Time.time * 30f) * 10f : Mathf.Lerp(-35f, 35f, s);
                oars[p.Slot].localRotation = Quaternion.Euler(0, sweep, 0);
            }
        }
    }

    protected override void HudExtra()
    {
        float W = PartyHud.W, H = PartyHud.H;
        if (Human == null) return;
        int t = Team[0];
        var bar = new Rect(W * .5f - 250, H - 130, 500, 34);
        MultiverseUI.DrawPanel(bar, new Color(.1f, .1f, .16f, .92f), PartyHud.Edge);
        MultiverseUI.DrawPanel(new Rect(bar.x + bar.width * (.5f - Green), bar.y + 3, bar.width * Green * 2f, bar.height - 6), new Color(.35f, .8f, .35f, .95f), Color.clear);
        MultiverseUI.DrawPanel(new Rect(bar.x + bar.width * (.5f - Perfect), bar.y + 3, bar.width * Perfect * 2f, bar.height - 6), new Color(.6f, 1f, .5f, 1f), Color.clear);
        float x = bar.x + bar.width * PhaseOf(t);
        MultiverseUI.DrawPanel(new Rect(x - 4, bar.y - 8, 8, bar.height + 16), Color.white, Color.clear);
        if (Time.time < lastTextUntil) PartyHud.Label(new Rect(0, H - 180, W, 44), LastText, PartyHud.Mid, LastColor);
        // Race progress.
        for (int i = 0; i < 2; i++)
        {
            var r = new Rect(W * .5f - 250, 90 + i * 22, 500, 16);
            MultiverseUI.DrawMeter(r, Mathf.Clamp01(boatX[i] / Length), new Color(.1f, .1f, .16f, .9f), TeamColors[i]);
        }
        PartyHud.Label(new Rect(0, H - 88, W, 26), Paused ? "¡preparados!" : "regata " + race + " · rema en la zona VERDE (una palada por compás)", PartyHud.Small, Color.white);
    }
}

/// <summary>Bot remero: una palada por compás, cerca del centro de la zona verde (con más o menos error según su nivel).</summary>
public sealed class RemoBot : MonoBehaviour
{
    RemoLoco g; PartyMover me; float skill, aim; int planned = -999; bool done;
    public void Init(RemoLoco game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove || g.Paused) return;
        int t = g.TeamOf(me); int c = g.CycleOf(t);
        if (c != planned)
        {
            planned = c; done = Random.value < .04f * (1.2f - skill);   // sometimes just misses a beat
            float sigma = Mathf.Lerp(.15f, .03f, skill);
            aim = Mathf.Clamp(.5f + (Random.value + Random.value + Random.value - 1.5f) * sigma * 1.4f, .05f, .95f);
        }
        if (!done && g.PhaseOf(t) >= aim) { done = true; g.Stroke(me); }
    }
}
