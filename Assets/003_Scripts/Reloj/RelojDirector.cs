using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// TIEMPO EXACTO (2026-11-21) · 2–6 jugadores. Cada ronda aparece un tiempo objetivo al azar (p. ej. 6,4 s); el
/// cronómetro gigante arranca desde cero y, al poco, se tapa. Cada uno pulsa su botón cuando crea que ha pasado
/// justo ese tiempo. El más cercano gana la ronda (3 · 2 · 1 puntos; dar en el clavo, ±0,05 s, +1 extra).
/// 5 rondas, cada una se tapa antes. Gana quien más puntos suma (desempata el error total).
/// El objetivo sale de la semilla y el reloj es el del anfitrión; cada ordenador mide la pulsación de su jugador y se
/// la manda al anfitrión, que decide los puntos (los bots juegan en el anfitrión).
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class RelojDirector : MonoBehaviour
{
    public const float CountdownSeconds = 4f, ShowSeconds = 2.6f, RevealSeconds = 4.2f, Overtime = 4f, Exact = .05f;
    public const int Rounds = 5;
    public static readonly PartySfx Sfx = new PartySfx("RelojAudio");

    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    public static bool AutoHuman;

    public enum Phase { Waiting, Countdown, Show, Running, Reveal, Finished }
    public Phase State { get; private set; } = Phase.Waiting;
    public float Countdown { get; private set; } = CountdownSeconds;
    public float Elapsed { get; private set; }
    public int Round { get; private set; } = 1;
    public float ShowStart { get; private set; }
    public float RunStart => ShowStart + ShowSeconds;
    public float Target => targets[(Round - 1) % targets.Length];
    public float Visible => Mathf.Lerp(2.4f, .9f, (Round - 1) / (float)(Rounds - 1));
    public float Cutoff => Target + Overtime;
    public float Clock => Mathf.Max(0f, Elapsed - RunStart);
    public readonly List<RelojPlayer> Players = new();
    public RelojPlayer Human { get; private set; }
    public RelojNet Net { get; private set; }
    public bool IsClient => Net != null && PartyLink.IsClient;
    public int Seed { get; private set; }
    public string Result { get; private set; } = "";
    public int WinnerSlot { get; private set; } = -1;
    public string BigText { get; private set; } = ""; public Color BigColor { get; private set; } = Color.white; float bigUntil;
    public readonly List<string> Feed = new();
    public string WaitingText => Net != null ? PartyLink.WaitingText : "";
    bool paused;
    public bool Paused { get => paused; set { paused = value; if (Net == null) Time.timeScale = value ? 0f : 1f; } }
    public bool Dirty { get; set; }

    /// <summary>Per slot, this round: stopped time (−1 = still running).</summary>
    public float[] Stopped { get; private set; }
    public int[] Points { get; private set; }
    public int[] RoundPoints { get; private set; }
    public float[] TotalError { get; private set; }
    public float MyStop { get; private set; } = -1f;

    readonly float[] targets = new float[Rounds];
    readonly Dictionary<int, float> botStop = new();
    TextMesh clockText, targetText, roundText; Transform hand; Material faceMat, coverMat; Transform cover;
    Camera cam; float trauma; Phase shownPhase = Phase.Waiting; int shownRound = -1; readonly Vector3 camHome = new Vector3(0, 5.6f, 15.5f);

    void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        var roster = MultiverseParty.CurrentRoster();
        Seed = PartyLink.Active ? unchecked(PartyLink.Seed * 7177 + PartyLink.Round * 31) : Random.Range(1, 999999);
        var rng = new System.Random(Seed);
        for (int i = 0; i < Rounds; i++) targets[i] = Mathf.Round((3f + (float)rng.NextDouble() * 7f) * 10f) / 10f;
        RenderSettings.ambientLight = new Color(.45f, .42f, .5f); RenderSettings.fog = false;
        BuildStage();
        int count = Mathf.Clamp(roster.Count, 2, MultiverseParty.MaxSize);
        Stopped = Enumerable.Repeat(-1f, count).ToArray(); Points = new int[count]; RoundPoints = new int[count]; TotalError = new float[count];
        for (int i = 0; i < count; i++)
        {
            int member = PartyLink.Active ? PartyLink.MemberOfSlot(i) : (i < roster.Members.Length ? roster.Members[i] : i);
            string name = i < roster.Names.Length ? roster.Names[i] : "Jugador " + (i + 1);
            float x = (member - (count - 1) * .5f) * 2.7f;
            var p = new GameObject(name).AddComponent<RelojPlayer>();
            p.Init(i, member, name, i < roster.Colors.Length ? roster.Colors[i] : Color.white, i == 0, PartyLink.IsPuppet(i), characterPrefab, unchecked(Seed + member * 3301 + 5), new Vector3(x, 0, 2.5f));
            p.IsBot = !p.Puppet && (i != 0 || AutoHuman) && !PartyLink.IsRemoteHuman(i);
            Players.Add(p); if (i == 0) Human = p;
        }
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.08f, .1f, .16f); cam.fieldOfView = 50f;
        cam.transform.SetPositionAndRotation(camHome, Quaternion.LookRotation(new Vector3(0, 3.9f, 0) - camHome));
        gameObject.AddComponent<RelojHUD>().Director = this;
        Sfx.Music(true);
        if (PartyLink.Active) { Net = gameObject.AddComponent<RelojNet>(); Net.Init(this); }
    }

    void OnDestroy() { Time.timeScale = 1f; Sfx.Release(); }

    void BuildStage()
    {
        var root = new GameObject("Plató del reloj").transform;
        EscapeKit.Block(root, "Suelo", new Vector3(0, -.25f, 3f), new Vector3(24f, .5f, 16f), EscapeKit.Paint(new Color(.2f, .24f, .35f), .5f), .1f, false);
        for (int x = -5; x <= 5; x++) EscapeKit.Block(root, "Franja", new Vector3(x * 2.2f, .01f, 3f), new Vector3(1f, .02f, 15f), EscapeKit.Paint(x % 2 == 0 ? new Color(.26f, .3f, .44f) : new Color(.22f, .26f, .38f), .4f), .01f, false);
        EscapeKit.Block(root, "Pared", new Vector3(0, 5f, -5f), new Vector3(24f, 10f, .5f), EscapeKit.Paint(new Color(.14f, .16f, .26f), .4f), .1f, false);
        // The giant stopwatch.
        var dial = new Vector3(0, 4.9f, -4.6f);
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Caja del cronómetro", dial, new Vector3(6.6f, .3f, 6.6f), EscapeKit.Paint(new Color(.85f, .2f, .25f), .7f), false, new Vector3(90f, 0, 0));
        faceMat = new Material(EscapeKit.Paint(new Color(.97f, .96f, .9f), .3f));
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Esfera", dial + Vector3.forward * .34f, new Vector3(5.9f, .03f, 5.9f), faceMat, false, new Vector3(90f, 0, 0));
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Corona", dial + Vector3.up * 3.55f, new Vector3(.8f, .35f, .8f), EscapeKit.Paint(new Color(.85f, .75f, .3f), .8f), false);
        EscapeKit.Block(root, "Botón de arriba", dial + Vector3.up * 3.95f, new Vector3(1.3f, .35f, .7f), EscapeKit.Paint(new Color(.85f, .2f, .25f), .7f), .12f, false);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            EscapeKit.Block(root, "Marca", dial + new Vector3(Mathf.Sin(a) * 2.55f, Mathf.Cos(a) * 2.55f, .39f), new Vector3(.12f, i % 3 == 0 ? .5f : .28f, .04f), EscapeKit.Paint(new Color(.15f, .15f, .2f)), .01f, false, new Vector3(0, 0, -i * 30f));
        }
        hand = new GameObject("Aguja").transform; hand.SetParent(root, false); hand.position = dial + Vector3.forward * .42f;
        EscapeKit.Block(hand, "Aguja", new Vector3(0, 1.1f, 0), new Vector3(.12f, 2.3f, .05f), EscapeKit.Paint(new Color(.9f, .2f, .2f)), .02f, false);
        clockText = EscapeKit.Text(root, "0.00", dial + new Vector3(0, -1.1f, .45f), new Vector3(0, 180f, 0), .14f, new Color(.12f, .12f, .18f));
        clockText.fontSize = 90; clockText.characterSize = .07f;
        cover = new GameObject("Tapa").transform; cover.SetParent(root, false); cover.position = dial + new Vector3(0, -1.1f, .5f);
        coverMat = new Material(EscapeKit.Paint(new Color(.2f, .2f, .3f), .5f));
        EscapeKit.Block(cover, "Tapa", Vector3.zero, new Vector3(3.2f, 1.2f, .08f), coverMat, .2f, false);
        var q = EscapeKit.Text(cover, "?", new Vector3(0, 0, .06f), new Vector3(0, 180f, 0), .12f, new Color(1f, .85f, .3f)); q.fontSize = 90; q.characterSize = .09f;
        cover.gameObject.SetActive(false);
        targetText = EscapeKit.Text(root, "", new Vector3(0, 9.4f, -4.7f), new Vector3(0, 180f, 0), .14f, new Color(1f, .85f, .35f));
        roundText = EscapeKit.Text(root, "", new Vector3(-8.2f, 8.6f, -4.7f), new Vector3(0, 180f, 0), .09f, new Color(.7f, .85f, 1f));
        foreach (var x in new[] { -9f, 9f })
        {
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Columna", new Vector3(x, 3f, -4f), new Vector3(1.1f, 3f, 1.1f), EscapeKit.Paint(new Color(.85f, .75f, .3f), .8f), false);
            EscapeKit.PointLight(root, new Vector3(x, 6.5f, -2f), new Color(1f, .8f, .5f), 12f, 1.6f);
        }
        var sun = new GameObject("Luz").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = .9f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(45f, 160f, 0);
        var spot = new GameObject("Foco").AddComponent<Light>(); spot.type = LightType.Spot; spot.range = 30f; spot.spotAngle = 45f; spot.intensity = 3f; spot.color = new Color(1f, .95f, .85f);
        spot.transform.SetPositionAndRotation(new Vector3(0, 10f, 6f), Quaternion.LookRotation(dial - new Vector3(0, 10f, 6f)));
    }

    void Update()
    {
        var k = Keyboard.current;
        if (k != null && k.rKey.wasPressedThisFrame && State == Phase.Finished && !MultiverseParty.InMatch) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        if (!IsClient) HostLoop(); else if (State != Phase.Waiting && State != Phase.Countdown && State != Phase.Finished) Elapsed += Time.deltaTime;
        LocalInput();
        Present();
        if (Time.time > bigUntil) BigText = "";
    }

    // ------------------------------------------------------------------ host

    float revealAt;
    void HostLoop()
    {
        switch (State)
        {
            case Phase.Waiting: if (Net == null || PartyLink.AllReady) { State = Phase.Countdown; Countdown = CountdownSeconds; } break;
            case Phase.Countdown:
                float before = Countdown; Countdown -= Time.deltaTime;
                if (Mathf.CeilToInt(before) != Mathf.CeilToInt(Countdown) && Countdown > 0f && Countdown <= 3f) Sfx.UI("beep", .7f);
                if (Countdown <= 0f) { Countdown = 0f; Elapsed = 0f; StartRound(); }
                break;
            case Phase.Show:
                Elapsed += Time.deltaTime;
                if (Elapsed >= RunStart) { State = Phase.Running; PlanBots(); Dirty = true; }
                break;
            case Phase.Running:
                Elapsed += Time.deltaTime;
                foreach (var kv in botStop) if (Stopped[kv.Key] < 0f && Clock >= kv.Value) { HostStop(kv.Key, kv.Value); Players[kv.Key].Press(); }
                bool all = Players.All(p => Stopped[p.Slot] >= 0f);
                if (all || Clock >= Cutoff) Reveal();
                break;
            case Phase.Reveal:
                Elapsed += Time.deltaTime;
                if (Elapsed >= revealAt + RevealSeconds) { if (Round >= Rounds) Finish(); else { Round++; StartRound(); } }
                break;
        }
    }

    void StartRound()
    {
        for (int s = 0; s < Stopped.Length; s++) { Stopped[s] = -1f; RoundPoints[s] = 0; }
        ShowStart = Elapsed + .3f; State = Phase.Show; Dirty = true;
    }

    void PlanBots()
    {
        botStop.Clear();
        foreach (var p in Players)
        {
            if (!p.IsBot) continue;
            var r = new System.Random(unchecked(Seed + p.Slot * 977 + Round * 53));
            float skill = MultiverseSettings.BotSkill(.3f + (float)r.NextDouble() * .6f);
            float sd = Mathf.Lerp(1.1f, .1f, skill) * (.6f + Target / 10f);
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            float gauss = (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Sin(2.0 * System.Math.PI * u2));
            botStop[p.Slot] = Mathf.Clamp(Target + gauss * sd + .05f, .4f, Cutoff - .05f);
        }
    }

    public void HostStop(int slot, float time)
    {
        if (slot < 0 || slot >= Players.Count || State != Phase.Running || Stopped[slot] >= 0f) return;
        Stopped[slot] = Mathf.Max(0f, time); Dirty = true;
    }

    void Reveal()
    {
        for (int s = 0; s < Stopped.Length; s++) if (Stopped[s] < 0f) Stopped[s] = Cutoff;
        var order = Players.OrderBy(p => Error(p.Slot)).ToList();
        int rank = 0; float last = -1f; int[] prize = { 3, 2, 1 };
        for (int i = 0; i < order.Count; i++)
        {
            float e = Error(order[i].Slot);
            if (i == 0 || Mathf.Abs(e - last) > .0005f) rank = i;
            last = e;
            int pts = rank < prize.Length ? prize[rank] : 0;
            if (e <= Exact) pts++;
            if (Stopped[order[i].Slot] >= Cutoff) pts = 0;
            RoundPoints[order[i].Slot] = pts; Points[order[i].Slot] += pts; TotalError[order[i].Slot] += Mathf.Min(e, Overtime);
        }
        State = Phase.Reveal; revealAt = Elapsed; Dirty = true;
        Net?.SendWorld();
    }

    public float Error(int slot) => Stopped[slot] < 0f ? 99f : Mathf.Abs(Stopped[slot] - Target);

    void Finish()
    {
        if (State == Phase.Finished) return;
        var best = Ranking().FirstOrDefault();
        State = Phase.Finished; WinnerSlot = best != null ? best.Slot : -1;
        Result = best != null ? "¡" + best.DisplayName.ToUpperInvariant() + " TIENE UN RELOJ EN LA CABEZA!" : "SIN GANADOR";
        Celebrate(); Dirty = true; Net?.SendWorld();
        PartyRank.Report(Ranking(), p => p.Slot, (a, b) => Points[a.Slot] == Points[b.Slot] && PartyRank.Eq(TotalError[a.Slot], TotalError[b.Slot]), Players.Count);
        PartyLink.Finish(WinnerSlot);
    }

    void Celebrate()
    {
        if (WinnerSlot >= 0 && WinnerSlot < Players.Count) { Players[WinnerSlot].Act("Victory", 999f); MultiverseFX.Rainbow(Players[WinnerSlot].transform.position + Vector3.up * 2.5f, 50, 8); }
        foreach (var p in Players) if (p.Slot != WinnerSlot) p.Act("Clap", 999f);
        Sfx.UI(WinnerSlot == 0 ? "win" : "lose", .9f); Sfx.FadeMusic(.15f); Paused = false;
    }

    public List<RelojPlayer> Ranking() => Players.OrderByDescending(p => Points[p.Slot]).ThenBy(p => TotalError[p.Slot]).ThenBy(p => p.Slot == WinnerSlot ? 0 : 1).ToList();

    // ------------------------------------------------------------------ this computer's player

    void LocalInput()
    {
        if (Paused || Human == null || Human.IsBot) return;
        bool running = State == Phase.Running || (IsClient && State == Phase.Show && Elapsed >= RunStart);
        if (!running || MyStop >= 0f) return;
        var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
        bool press = (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame))
                     || (m != null && m.leftButton.wasPressedThisFrame && !PartyPauseMenu.IsOpen)
                     || (g != null && (g.buttonSouth.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame));
        if (!press) return;
        float t = Clock;
        MyStop = t; Human.Press(); Sfx.UI("stop", 1f); trauma = .25f;
        Big("¡PARADO!", new Color(1f, .9f, .5f), 1f);
        if (IsClient) Net?.SendStop(Human.Member, Round, t); else HostStop(Human.Slot, t);
    }

    // ------------------------------------------------------------------ presentation

    int lastTick = -1;
    void Present()
    {
        if (State != shownPhase || Round != shownRound)
        {
            if (State == Phase.Show) { MyStop = -1f; foreach (var p in Players) p.ResetRound(); /* 2026-11-25: sin texto grande; el objetivo ya sale en el letrero, la cabecera y el panel */ Sfx.UI("round", .7f); }
            if (State == Phase.Running && shownPhase != Phase.Running) { Sfx.UI("go", .8f); if (MyStop < 0f && Human != null && !Human.IsBot) { MyStop = -1f; } }
            if (State == Phase.Reveal && shownPhase != Phase.Reveal) ShowReveal();
            shownPhase = State; shownRound = Round;
        }
        bool hidden = (State == Phase.Running || (State == Phase.Show && Elapsed >= RunStart)) && Clock > Visible;
        float shown = State == Phase.Running || State == Phase.Show && Elapsed >= RunStart ? Clock : State == Phase.Reveal ? Mathf.Min(Clock, Cutoff) : 0f;
        if (State == Phase.Reveal) { shown = Target; hidden = false; }
        clockText.text = shown.ToString("0.00");
        cover.gameObject.SetActive(hidden);
        hand.localRotation = Quaternion.Euler(0, 0, -shown * 36f);
        targetText.text = State == Phase.Waiting || State == Phase.Countdown ? "TIEMPO EXACTO" : "OBJETIVO: " + Target.ToString("0.0") + " s";
        roundText.text = State == Phase.Waiting || State == Phase.Countdown ? "" : "RONDA " + Mathf.Min(Round, Rounds) + "/" + Rounds;
        if (State == Phase.Running && !hidden) { int tick = Mathf.FloorToInt(Clock * 2f); if (tick != lastTick) { lastTick = tick; Sfx.UI("tick", .35f); } }
        if (hidden && coverWas == false) Sfx.UI("hide", .7f);
        coverWas = hidden;
        for (int s = 0; s < Players.Count; s++)
        {
            var p = Players[s];
            bool stopped = (s == Human?.Slot && !Human.IsBot) ? MyStop >= 0f : Stopped[s] >= 0f;
            if (State == Phase.Reveal || State == Phase.Finished)
            {
                if (State == Phase.Finished) p.Status(Points[s] + " pts", Color.white);
                else
                {
                    float e = Error(s); bool late = Stopped[s] >= Cutoff;
                    string sign = Stopped[s] >= Target ? "+" : "−";
                    p.Status(late ? "¡SE PASÓ!" : Stopped[s].ToString("0.00") + " s\n" + sign + e.ToString("0.00") + (RoundPoints[s] > 0 ? "  +" + RoundPoints[s] : ""),
                             late ? new Color(1f, .45f, .4f) : e <= Exact ? new Color(1f, .9f, .3f) : RoundPoints[s] >= 3 ? new Color(.5f, 1f, .55f) : Color.white);
                }
            }
            else if (State == Phase.Running || State == Phase.Show && Elapsed >= RunStart) p.Status(stopped ? "¡YA!" : "…", stopped ? new Color(1f, .85f, .4f) : new Color(1, 1, 1, .6f));
            else p.Status("", Color.white);
            if (stopped && !p.Pressed) p.Press();
        }
        if (cam != null && trauma > 0f) { cam.transform.position = camHome + Random.insideUnitSphere * trauma * trauma * .25f; trauma = Mathf.Max(0f, trauma - Time.deltaTime * 2f); }
    }
    bool coverWas;

    void ShowReveal()
    {
        var best = Players.OrderBy(p => Error(p.Slot)).First();
        float e = Error(best.Slot);
        FeedLine("Ronda " + Round + " (" + Target.ToString("0.0") + " s): " + best.DisplayName + " a " + e.ToString("0.00") + " s");
        if (e <= Exact) { Big("¡" + best.DisplayName.ToUpperInvariant() + " LO CLAVA!", new Color(1f, .9f, .3f), 2.4f); Sfx.UI("exact", 1f); MultiverseFX.Rainbow(best.transform.position + Vector3.up * 3f, 30, 6); }
        else Big("¡GANA LA RONDA " + best.DisplayName.ToUpperInvariant() + "!", best.Color, 2.2f);
        Sfx.UI("reveal", .8f);
        foreach (var p in Players) p.Act(RoundPoints[p.Slot] >= 3 ? "Victory" : RoundPoints[p.Slot] == 0 ? "Hit" : "Clap", 2.4f);
    }

    void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    void FeedLine(string t) { Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }

    // ------------------------------------------------------------------ client

    public void ApplyWorld(Phase phase, float countdown, float elapsed, int round, float showStart, float[] stopped, int[] points, int[] roundPoints, float[] totalError, int winner, string result)
    {
        if (State == Phase.Finished) return;
        if (phase == Phase.Countdown && Mathf.CeilToInt(Countdown) != Mathf.CeilToInt(countdown) && countdown > 0f && countdown <= 3f) Sfx.UI("beep", .7f);
        Countdown = countdown;
        if (phase != Phase.Waiting && phase != Phase.Countdown)
        {
            if (State == Phase.Waiting || State == Phase.Countdown) Elapsed = elapsed;
            float diff = elapsed - Elapsed; Elapsed = Mathf.Abs(diff) > .35f ? elapsed : Elapsed + diff * .2f;
        }
        Round = round; ShowStart = showStart;
        for (int s = 0; s < Players.Count; s++) { Stopped[s] = stopped[s]; Points[s] = points[s]; RoundPoints[s] = roundPoints[s]; TotalError[s] = totalError[s]; }
        if (phase == Phase.Finished) { State = Phase.Finished; WinnerSlot = winner; Result = result; Celebrate(); PartyLink.Finish(-1); return; }
        State = phase;
    }

    public void Quit()
    {
        Paused = false;
        if (MultiverseParty.InMatch) MultiverseParty.Instance.LeaveToMenu();
        else if (Application.CanStreamedLevelBeLoaded("MundoDeInicio")) SceneManager.LoadScene("MundoDeInicio");
    }
}

/// <summary>A contestant of Tiempo Exacto: the party character on a podium behind a big push button.</summary>
public sealed class RelojPlayer : MonoBehaviour
{
    public int Slot { get; private set; }
    public int Member { get; private set; }
    public string DisplayName { get; private set; }
    public Color Color { get; private set; }
    public bool IsHuman { get; private set; }
    public bool Puppet { get; private set; }
    public bool IsBot { get; set; }
    public bool Pressed { get; private set; }

    Animator anim; string animState = ""; float actionUntil; string action = "";
    TextMesh nameTag, status; Transform cap; float capDownUntil;

    public void Init(int slot, int member, string name, Color color, bool human, bool puppet, GameObject prefab, int lookSeed, Vector3 at)
    {
        Slot = slot; Member = member; DisplayName = name; Color = color; IsHuman = human; Puppet = puppet;
        transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.forward));
        EscapeKit.Shape(PrimitiveType.Cylinder, transform, "Podio", new Vector3(0, .3f, 0), new Vector3(1.6f, .3f, 1.6f), EscapeKit.Paint(new Color(.95f, .95f, .98f), .5f), false);
        EscapeKit.Shape(PrimitiveType.Cylinder, transform, "Aro", new Vector3(0, .62f, 0), new Vector3(1.65f, .03f, 1.65f), EscapeKit.Paint(Color.Lerp(color, Color.white, .15f), .4f), false);
        // The push button in front.
        EscapeKit.Block(transform, "Pie del botón", new Vector3(.85f, .45f, .75f), new Vector3(.5f, .9f, .5f), EscapeKit.Paint(new Color(.25f, .25f, .3f), .6f), .06f, false);
        cap = EscapeKit.Shape(PrimitiveType.Cylinder, transform, "Seta", new Vector3(.85f, .96f, .75f), new Vector3(.62f, .1f, .62f), EscapeKit.Glow(color, .6f), false).transform;
        var stand = new GameObject("Personaje").transform; stand.SetParent(transform, false); stand.localPosition = Vector3.up * .64f;
        anim = PartyCharacter.Spawn(prefab, stand, 1.6f, member, color, lookSeed);
        stand.localRotation = Quaternion.identity;
        nameTag = PartyCharacter.Tag(transform, "Nombre", 2.75f, .045f, color); nameTag.text = human ? name + " (tú)" : name;
        status = PartyCharacter.Tag(transform, "Estado", 3.45f, .055f, Color.white);
        PartyCharacter.Play(anim, ref animState, "Idle");
    }

    public void Act(string state, float seconds) { action = state; actionUntil = Time.time + seconds; }
    public void Status(string text, Color c) { status.text = text; status.color = c; }
    public void Press() { if (Pressed) return; Pressed = true; capDownUntil = Time.time + .25f; Act("Punch", .5f); SurvivalKit.Puff(cap.position, Color, 4, .25f); }
    public void ResetRound() { Pressed = false; action = ""; actionUntil = 0f; }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null) { nameTag.transform.rotation = cam.transform.rotation; status.transform.rotation = cam.transform.rotation; }
        cap.localPosition = new Vector3(.85f, Time.time < capDownUntil ? .89f : .96f, .75f);
        PartyCharacter.Play(anim, ref animState, Time.time < actionUntil ? action : "Idle");
    }
}
