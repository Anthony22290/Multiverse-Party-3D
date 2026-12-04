using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// BOTÓN DEL CAOS (2026-11-25) · 2–6 jugadores sobre un suelo de baldosas en el vacío, con un botón en el centro.
/// Por turnos, a cada uno le toca pulsarlo (subirse encima). Si no lo pulsa en 7 s se pulsa solo y pierde una vida.
/// Cada pulsación saca un evento al azar. Todos empiezan con 3 vidas; caer al vacío deja fuera del todo.
///  1 CAEN BALDOSAS · parpadean y desaparecen un rato.
///  2 LLUVIA DE BOMBAS · marcas en el suelo; la explosión llega a una baldosa y media (−1 vida).
///  3 ¡EL SUELO ES LAVA! · suben algunos bloques; quien siga abajo cuando el suelo arde pierde una vida.
///  4 ¡BOOM! · uno al azar se pone a pitar y explota (−1 vida; empuja a los de al lado).
///  5 BENDICIÓN · quien pulsó gana una vida y un escudo de 20 s.
///  6 BARREDORA · una barra gira a ras de suelo: hay que saltarla (−1 vida).
///  7 BOLA GIGANTE · bolas enormes cruzan por filas marcadas (−1 vida).
///  8 TORMENTA · rayos caen donde estáis: sal del círculo (−1 vida).
/// Gana el último con vidas (o el que más tenga a los 4 minutos).
/// Por ahora solo sin conexión (en partidas en línea no sale en la votación).
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class BotonDirector : MonoBehaviour, IMoverHost
{
    public const float CountdownSeconds = 4f, TurnSeconds = 7f, WarnSeconds = 1.6f, MaxSeconds = 240f, FallY = -6f, ShieldSeconds = 20f;
    public const int N = 9, StartLives = 3, MaxLives = 5;
    public const float Tile = 2.2f;
    public static float Half => N * Tile * .5f;
    public static readonly PartySfx Sfx = new PartySfx("ColinaAudio");
    public static readonly string[] EventNames = { "¡CAEN BALDOSAS!", "¡LLUVIA DE BOMBAS!", "¡EL SUELO ES LAVA!", "¡BOOM!", "¡BENDICIÓN!", "¡BARREDORA!", "¡BOLA GIGANTE!", "¡TORMENTA!" };
    public static readonly string[] EventHints = { "sal de las baldosas que parpadean", "aléjate de las marcas rojas", "¡súbete a un bloque alto!", "alguien va a explotar…", "una vida y un escudo para quien pulsó", "¡salta la barra!", "sal de la fila marcada", "sal del círculo antes del rayo" };

    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    public static bool AutoHuman;

    public enum Phase { Waiting, Countdown, Turn, Warn, Event, Finished }
    public Phase State { get; private set; } = Phase.Waiting;
    public float Countdown { get; private set; } = CountdownSeconds;
    public float Elapsed { get; private set; }
    public float PhaseLeft => Mathf.Max(0f, phaseEnds - Time.time);
    public int Presser { get; private set; } = -1;
    public int CurrentEvent { get; private set; } = -1;
    public readonly List<PartyMover> Players = new();
    public int[] Lives { get; private set; }
    public float[] ShieldUntil { get; private set; }
    public float[] OutAt { get; private set; }
    public PartyMover Human { get; private set; }
    public int Seed { get; private set; }
    public string Result { get; private set; } = "";
    public int WinnerSlot { get; private set; } = -1;
    public string BigText { get; private set; } = ""; public Color BigColor { get; private set; } = Color.white; float bigUntil;
    public readonly List<string> Feed = new();
    public bool CanMove => State == Phase.Turn || State == Phase.Warn || State == Phase.Event;
    bool paused;
    public bool Paused { get => paused; set { paused = value; Time.timeScale = value ? 0f : 1f; } }
    public bool InputFree => !Paused && CanMove && Human != null && !Human.Out;
    public float CameraYaw => 0f;
    public int AliveCount => Players.Count(p => !p.Out);
    public bool Shielded(int slot) => Time.time < ShieldUntil[slot];
    public static Vector3 ButtonPos => new Vector3(0, 0, 0);

    float phaseEnds; int lastEvent = -1, turnIndex = -1;
    Camera cam; Vector3 camPos; bool snap = true; float trauma;
    Transform root; Material buttonMat, buttonRing; Transform buttonTop, turnArrow;

    // ---- tiles
    public sealed class TileInfo { public int X, Z; public Vector3 Center; public GameObject Go; public Collider Col; public Material Mat; public Color Base; public bool Gone, Warn, Raised; public float RaiseK; }
    public readonly List<TileInfo> Tiles = new();
    public TileInfo TileAt(Vector3 p) { int x = Mathf.FloorToInt((p.x + Half) / Tile), z = Mathf.FloorToInt((p.z + Half) / Tile); return x < 0 || z < 0 || x >= N || z >= N ? null : Tiles[z * N + x]; }
    static bool IsCenter(TileInfo t) => t.X == N / 2 && t.Z == N / 2;

    // ---- event state (public for the bots and the HUD)
    public sealed class Bomb { public Vector3 Target; public float LandAt; public Transform T, Marker; public bool Done; }
    public readonly List<Bomb> Bombs = new();
    public bool LavaOn { get; private set; }
    public int FuseTarget { get; private set; } = -1; float fuseAt; Transform fuseOrb;
    public float BarAngle { get; private set; } public bool BarOn { get; private set; } float barSpeed; Transform bar;
    public sealed class Ball { public Vector3 From, To; public float Start, Duration; public Transform T, Lane; public bool Rolling; public float Radius = 1.4f; }
    public readonly List<Ball> Balls = new();
    public sealed class Strike { public Vector3 At; public float HitAt; public Transform Marker; public bool Done; }
    public readonly List<Strike> Strikes = new();
    public const float BombRadius = Tile * 1.5f, StrikeRadius = 1.7f;
    readonly Dictionary<int, float> hurtCooldown = new();
    readonly List<GameObject> eventJunk = new();
    readonly HashSet<int> burned = new();

    void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        var roster = MultiverseParty.CurrentRoster();
        Seed = Random.Range(1, 999999);
        RenderSettings.ambientLight = new Color(.55f, .55f, .68f); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.2f, .14f, .32f); RenderSettings.fogStartDistance = 40f; RenderSettings.fogEndDistance = 110f;
        BuildWorld();
        int count = Mathf.Clamp(roster.Count, 2, MultiverseParty.MaxSize);
        Lives = Enumerable.Repeat(StartLives, count).ToArray(); ShieldUntil = new float[count]; OutAt = new float[count];
        for (int i = 0; i < count; i++)
        {
            int member = i < roster.Members.Length ? roster.Members[i] : i;
            string name = i < roster.Names.Length ? roster.Names[i] : "Jugador " + (i + 1);
            var go = new GameObject(name, typeof(CharacterController));
            float a = i * 360f / count + 30f; var at = Quaternion.Euler(0, a, 0) * Vector3.forward * 6f + Vector3.up * .2f;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-at.normalized));
            var p = go.AddComponent<PartyMover>();
            p.Speed = 6.2f; p.JumpSpeed = 7.6f; p.DashSpeed = 13f; p.DashCooldown = 2.4f;
            p.Init(this, i, member, name, i < roster.Colors.Length ? roster.Colors[i] : Color.white, i == 0, false, characterPrefab, unchecked(Seed + member * 3301 + 5));
            Players.Add(p); if (i == 0) Human = p;
            if (i != 0 || AutoHuman) { go.AddComponent<BotonBot>().Init(this, p); p.BotControlled = true; }
        }
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.18f, .12f, .3f); cam.fieldOfView = 50f; cam.farClipPlane = 200f;
        gameObject.AddComponent<BotonHUD>().Director = this;
        Sfx.Music(true);
    }

    void OnDestroy() { Time.timeScale = 1f; Sfx.Release(); }

    // ------------------------------------------------------------------ world

    void BuildWorld()
    {
        root = new GameObject("Tablero del caos").transform;
        Color[] tileCols = { new Color(.98f, .92f, .82f), new Color(.86f, .9f, 1f) };
        for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                var c = new Vector3(-Half + (x + .5f) * Tile, 0, -Half + (z + .5f) * Tile);
                var baseC = tileCols[(x + z) % 2];
                var mat = new Material(EscapeKit.Paint(baseC, .3f));
                var go = EscapeKit.Block(root, "Baldosa", c + Vector3.down * .5f, new Vector3(Tile - .08f, 1f, Tile - .08f), mat, .08f, true);
                Tiles.Add(new TileInfo { X = x, Z = z, Center = c, Go = go, Col = go.GetComponent<Collider>(), Mat = mat, Base = baseC });
            }
        // The button on the middle tile.
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Pedestal", new Vector3(0, .06f, 0), new Vector3(1.9f, .06f, 1.9f), EscapeKit.Paint(new Color(.25f, .25f, .3f), .6f), false);
        buttonMat = EscapeKit.Glow(new Color(1f, .25f, .3f), 1.2f);
        buttonTop = EscapeKit.Shape(PrimitiveType.Cylinder, root, "Botón", new Vector3(0, .16f, 0), new Vector3(1.3f, .1f, 1.3f), buttonMat, false).transform;
        buttonRing = EscapeKit.Glow(Color.white, .8f);
        for (int k = 0; k < 24; k++)
        {
            float a = k * 15f; var p = Quaternion.Euler(0, a, 0) * Vector3.forward * 1.15f;
            var s = EscapeKit.Block(root, "Aro", p + Vector3.up * .14f, new Vector3(.32f, .05f, .12f), buttonRing, .01f, false); s.transform.rotation = Quaternion.Euler(0, a + 90f, 0);
        }
        turnArrow = new GameObject("Flecha de turno").transform; turnArrow.SetParent(root, false);
        var arrowMat = EscapeKit.Glow(new Color(1f, .85f, .3f), 1.5f);
        EscapeKit.Shape(PrimitiveType.Cylinder, turnArrow, "Palo", new Vector3(0, .5f, 0), new Vector3(.18f, .4f, .18f), arrowMat, false);
        EscapeKit.Block(turnArrow, "Punta", new Vector3(0, 0, 0), new Vector3(.5f, .5f, .5f), arrowMat, .05f, false, new Vector3(45f, 0, 45f));
        // The bar for the sweeper (hidden until used).
        bar = new GameObject("Barredora").transform; bar.SetParent(root, false); bar.position = new Vector3(0, .45f, 0);
        EscapeKit.Block(bar, "Barra", new Vector3(Half * .5f + .2f, 0, 0), new Vector3(Half + .4f, .45f, .45f), EscapeKit.Glow(new Color(1f, .5f, .2f), 1.2f), .05f, false);
        EscapeKit.Block(bar, "Barra", new Vector3(-Half * .5f - .2f, 0, 0), new Vector3(Half + .4f, .45f, .45f), EscapeKit.Glow(new Color(1f, .5f, .2f), 1.2f), .05f, false);
        bar.gameObject.SetActive(false);
        // Decor: rock under the board, floating islands and stars.
        EscapeKit.Shape(PrimitiveType.Sphere, root, "Roca", new Vector3(0, -6f, 0), new Vector3(16f, 8f, 16f), EscapeKit.Paint(new Color(.35f, .3f, .5f), .2f), false);
        var island = EscapeKit.Paint(new Color(.45f, .4f, .65f), .2f); var rnd = new System.Random(2);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad, r = 28f + (i % 3) * 7f;
            var ip = new Vector3(Mathf.Cos(a) * r, -6f + (i % 4) * 3f, Mathf.Sin(a) * r);
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Isla", ip, new Vector3(6f, 3f, 6f), island, false);
            if (i % 2 == 0) PartyDecor.Tree(root, ip + Vector3.up * 1.2f, 1f, rnd);
        }
        for (int s = 0; s < 4; s++)
        {
            var c = new Vector3((s % 2 == 0 ? -1 : 1) * (Half + 2.5f), -1f, (s < 2 ? -1 : 1) * (Half + 2.5f));
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Islote", c, new Vector3(2.4f, 1.4f, 2.4f), island, false);
            PartyDecor.Pole(root, c + Vector3.up * .5f, 3.5f, PartyDecor.Party[s]);
        }
        PartyDecor.Floaters(root, 60, Vector3.zero, 40f, -12f, 10f, new[] { Color.white, new Color(1f, .8f, .5f), new Color(.7f, .6f, 1f) }, .22f, 1.2f, false);
        EscapeKit.PointLight(root, new Vector3(0, 6f, 0), new Color(1f, .8f, .7f), 20f, 1.5f);
        var sun = new GameObject("Luz").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(60f, 25f, 0);
    }

    // ------------------------------------------------------------------ loop

    void Update()
    {
        var k = Keyboard.current;
        if (k != null && k.rKey.wasPressedThisFrame && State == Phase.Finished && !MultiverseParty.InMatch) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        if (State == Phase.Turn || State == Phase.Warn || State == Phase.Event) Elapsed += Time.deltaTime;
        switch (State)
        {
            case Phase.Waiting: State = Phase.Countdown; Countdown = CountdownSeconds; break;
            case Phase.Countdown:
                float before = Countdown; Countdown -= Time.deltaTime;
                if (Mathf.CeilToInt(before) != Mathf.CeilToInt(Countdown) && Countdown > 0f && Countdown <= 3f) Sfx.UI("beep", .7f);
                if (Countdown <= 0f) { Countdown = 0f; Sfx.UI("go", .9f); NextTurn(); }
                break;
            case Phase.Turn:
                {
                    var p = Presser >= 0 ? Players[Presser] : null;
                    if (p == null || p.Out) { NextTurn(); break; }
                    if (OnButton(p)) Press(false);
                    else if (Time.time >= phaseEnds) Press(true);
                    else if (Mathf.CeilToInt(PhaseLeft) != Mathf.CeilToInt(PhaseLeft + Time.deltaTime) && PhaseLeft < 3f) Sfx.UI("tick", .4f);
                }
                break;
            case Phase.Warn: if (Time.time >= phaseEnds) StartEvent(); break;
            case Phase.Event: RunEvent(); break;
        }
        if (State != Phase.Finished && State != Phase.Countdown && State != Phase.Waiting)
        {
            Falls();
            if (AliveCount <= 1 || Elapsed >= MaxSeconds) Finish();
        }
        PresentButton(); PresentTiles();
        if (Time.time > bigUntil) BigText = "";
    }

    public bool OnButton(PartyMover p) { var d = p.transform.position - ButtonPos; d.y = 0; return d.magnitude < 1.05f && p.transform.position.y > -.2f && p.transform.position.y < 1.2f; }

    void NextTurn()
    {
        if (AliveCount == 0) return;
        for (int i = 0; i < Players.Count; i++) { turnIndex = (turnIndex + 1) % Players.Count; if (!Players[turnIndex].Out) break; }
        Presser = turnIndex; State = Phase.Turn; phaseEnds = Time.time + TurnSeconds; CurrentEvent = -1;
        var p = Players[Presser];
        if (p.IsHuman) Big("¡TE TOCA! Pulsa el botón del centro", new Color(1f, .85f, .3f), 1.8f);
        else Big("le toca a " + p.DisplayName, Color.Lerp(p.Color, Color.white, .3f), 1.4f);
    }

    void Press(bool late)
    {
        var p = Players[Presser];
        Sfx.UI("move", 1f); buttonTop.localScale = new Vector3(1.3f, .03f, 1.3f);
        MultiverseFX.Burst(ButtonPos + Vector3.up * .6f, new Color(1f, .3f, .3f), 22, 6);
        if (late) { FeedLine(p.DisplayName + " no pulsó a tiempo (−1 vida)"); Hurt(p, Vector3.zero, false, "¡TARDE! El botón se pulsa solo"); }
        // Pick an event (never the same twice in a row; the blessing a bit less often).
        float[] w = { 1.1f, 1.1f, 1f, .9f, .55f, 1f, 1f, 1f };
        if (lastEvent >= 0) w[lastEvent] = 0f;
        float sum = w.Sum(), r = Random.value * sum; int ev = 0;
        for (; ev < w.Length - 1; ev++) { r -= w[ev]; if (r <= 0f) break; }
        CurrentEvent = lastEvent = ev;
        State = Phase.Warn; phaseEnds = Time.time + WarnSeconds;
        Big(EventNames[ev], new Color(1f, .55f, .3f), WarnSeconds + .6f);
        FeedLine(p.DisplayName + " pulsa: " + EventNames[ev].Trim('¡', '!').ToLowerInvariant());
        PrepareEvent(ev);
    }

    // ------------------------------------------------------------------ events

    float eventEnds, step; int stepCount;

    void PrepareEvent(int ev)
    {
        var rnd = new System.Random(Random.Range(0, 99999));
        switch (ev)
        {
            case 0:   // tiles that will fall: marked now
                foreach (var t in Tiles) if (!IsCenter(t) && rnd.NextDouble() < .32) t.Warn = true;
                break;
            case 2:   // blocks that will rise (≈30 %, spread out) + the centre
                foreach (var t in Tiles) if (IsCenter(t) || rnd.NextDouble() < .3) t.Raised = true;
                break;
            case 3:
                var alive = Players.Where(p => !p.Out).ToList(); FuseTarget = alive[rnd.Next(alive.Count)].Slot;
                break;
        }
    }

    void StartEvent()
    {
        State = Phase.Event; step = 0f; stepCount = 0; burned.Clear();
        int ev = CurrentEvent;
        switch (ev)
        {
            case 0: foreach (var t in Tiles) if (t.Warn) { t.Warn = false; t.Gone = true; } Sfx.UI("boom", .7f); eventEnds = Time.time + 5f; break;
            case 1: eventEnds = Time.time + 5.5f; break;
            case 2: eventEnds = Time.time + 7f; break;   // rise 0–1.5 s, lava 2–6 s
            case 3: fuseAt = Time.time + 2.2f; eventEnds = Time.time + 3f; SpawnFuse(); break;
            case 4:
                {
                    var p = Players[Presser];
                    Lives[p.Slot] = Mathf.Min(MaxLives, Lives[p.Slot] + 1); ShieldUntil[p.Slot] = Time.time + ShieldSeconds;
                    MultiverseFX.Rainbow(p.transform.position + Vector3.up * 2f, 30, 6); Sfx.UI("win", .6f);
                    if (p.IsHuman) Big("+1 VIDA y ESCUDO 20 s", new Color(1f, .9f, .4f), 2f);
                    eventEnds = Time.time + 1.5f;
                }
                break;
            case 5: BarOn = true; BarAngle = Random.value * 360f; barSpeed = (Random.value < .5f ? 1 : -1) * 95f; bar.gameObject.SetActive(true); eventEnds = Time.time + 7.5f; break;
            case 6: eventEnds = Time.time + 9f; break;
            case 7: eventEnds = Time.time + 7f; break;
        }
    }

    void RunEvent()
    {
        int ev = CurrentEvent; float now = Time.time;
        switch (ev)
        {
            case 1:   // bombs: one every .45 s for 3.6 s, aimed near players or anywhere
                step -= Time.deltaTime;
                if (now < eventEnds - 1.9f && step <= 0f)
                {
                    step = .42f;
                    var alive = Players.Where(p => !p.Out).ToList();
                    Vector3 target = alive.Count > 0 && Random.value < .6f ? alive[Random.Range(0, alive.Count)].transform.position + PartyDecor.XZ(Random.insideUnitCircle * 2f) : new Vector3(Random.Range(-Half, Half), 0, Random.Range(-Half, Half));
                    target = new Vector3(Mathf.Clamp(target.x, -Half + 1f, Half - 1f), 0, Mathf.Clamp(target.z, -Half + 1f, Half - 1f));
                    SpawnBomb(target);
                }
                TickBombs();
                break;
            case 2:
                {
                    float t = Time.time - (eventEnds - 7f);
                    foreach (var tl in Tiles) tl.RaiseK = tl.Raised ? Mathf.Clamp01(t / 1.2f) * (t < 6.2f ? 1f : Mathf.Clamp01(1f - (t - 6.2f) / .8f)) : 0f;
                    bool lava = t > 2.2f && t < 6.2f;
                    if (lava && !LavaOn) { Sfx.UI("boom", .7f); Big("¡LAVA!", new Color(1f, .45f, .15f), 1f); }
                    LavaOn = lava;
                    if (LavaOn)
                        foreach (var p in Players)
                        {
                            if (p.Out) continue; var tl = TileAt(p.transform.position);
                            if (p.Grounded && tl != null && !tl.Raised && p.transform.position.y < .6f && burned.Add(p.Slot)) Hurt(p, Vector3.up * 9f, true, "¡TE QUEMASTE!");   // una vez por evento
                        }
                }
                break;
            case 3:
                if (FuseTarget >= 0 && now >= fuseAt)
                {
                    var p = Players[FuseTarget]; var at = p.transform.position;
                    MultiverseFX.Burst(at + Vector3.up, new Color(1f, .55f, .2f), 34, 8); SurvivalKit.Puff(at + Vector3.up, new Color(.3f, .3f, .3f), 8, .8f);
                    Sfx.UI("boom", 1f); trauma = .6f;
                    Hurt(p, Vector3.up * 8f, false, "¡EXPLOTASTE!");
                    foreach (var o in Players) if (o != p && !o.Out) { var d = o.transform.position - at; d.y = 0; if (d.magnitude < 2.6f) o.Knock(d.normalized * 10f + Vector3.up * 5f, .6f); }
                    FuseTarget = -1; if (fuseOrb != null) Destroy(fuseOrb.gameObject);
                }
                if (fuseOrb != null && FuseTarget >= 0)
                {
                    fuseOrb.position = Players[FuseTarget].transform.position + Vector3.up * 2.6f;
                    fuseOrb.localScale = Vector3.one * (.5f + .15f * Mathf.Sin(now * 18f));
                    if (Mathf.Repeat(now, .3f) < Time.deltaTime) Sfx.UI("tick", .5f);
                }
                break;
            case 5:
                BarAngle += barSpeed * Time.deltaTime; bar.rotation = Quaternion.Euler(0, BarAngle, 0);
                foreach (var p in Players)
                {
                    if (p.Out) continue; var pos = p.transform.position; if (pos.y > .55f) continue;   // jumped over
                    var arm = bar.right; Vector3 flat = new Vector3(pos.x, 0, pos.z); float along = Vector3.Dot(flat, arm);
                    if (Mathf.Abs(along) > Half + .5f) continue;
                    if ((flat - arm * along).magnitude < .55f) { Vector3 tang = Vector3.Cross(Vector3.up, arm) * Mathf.Sign(along) * Mathf.Sign(barSpeed); Hurt(p, tang * 9f + Vector3.up * 5f, true, "¡LA BARRA TE DIO!"); }
                }
                break;
            case 6:
                step -= Time.deltaTime;
                if (now < eventEnds - 2.2f && step <= 0f) { step = 2.1f; SpawnBall(); }
                TickBalls();
                break;
            case 7:
                step -= Time.deltaTime;
                if (now < eventEnds - 2f && step <= 0f)
                {
                    step = 1f;
                    var alive = Players.Where(p => !p.Out).ToList();
                    foreach (var p in alive) if (Random.value < .6f || alive.Count <= 2) SpawnStrike(p.transform.position);
                }
                TickStrikes();
                break;
        }
        if (now >= eventEnds) EndEvent();
    }

    void EndEvent()
    {
        foreach (var t in Tiles) { t.Gone = false; t.Warn = false; t.Raised = false; t.RaiseK = 0f; }
        LavaOn = false; BarOn = false; bar.gameObject.SetActive(false); FuseTarget = -1;
        if (fuseOrb != null) Destroy(fuseOrb.gameObject);
        foreach (var b in Bombs) { if (b.T != null) Destroy(b.T.gameObject); if (b.Marker != null) Destroy(b.Marker.gameObject); }
        foreach (var b in Balls) { if (b.T != null) Destroy(b.T.gameObject); if (b.Lane != null) Destroy(b.Lane.gameObject); }
        foreach (var s in Strikes) if (s.Marker != null) Destroy(s.Marker.gameObject);
        Bombs.Clear(); Balls.Clear(); Strikes.Clear();
        foreach (var g in eventJunk) if (g != null) Destroy(g); eventJunk.Clear();
        if (State != Phase.Finished) NextTurn();
    }

    void SpawnFuse()
    {
        fuseOrb = EscapeKit.Shape(PrimitiveType.Sphere, root, "Mecha", Vector3.zero, Vector3.one * .5f, EscapeKit.Glow(new Color(1f, .25f, .2f), 2f), false).transform;
        var p = Players[FuseTarget];
        if (p.IsHuman) Big("¡VAS A EXPLOTAR! aléjate de los demás", new Color(1f, .4f, .3f), 2f);
        else Big("¡" + p.DisplayName.ToUpperInvariant() + " VA A EXPLOTAR!", new Color(1f, .5f, .35f), 2f);
    }

    Transform Marker(Vector3 at, float radius, Color c)
    {
        var m = EscapeKit.Shape(PrimitiveType.Cylinder, root, "Marca", at + Vector3.up * .03f, new Vector3(radius * 2f, .01f, radius * 2f), EscapeKit.Glow(c, 1.2f), false).transform;
        return m;
    }

    void SpawnBomb(Vector3 target)
    {
        var b = new Bomb { Target = target, LandAt = Time.time + 1.3f };
        b.Marker = Marker(target, BombRadius, new Color(1f, .2f, .2f));
        b.T = new GameObject("Bomba").transform; b.T.SetParent(root, false); b.T.position = target + Vector3.up * 16f;
        EscapeKit.Shape(PrimitiveType.Sphere, b.T, "Cuerpo", Vector3.zero, Vector3.one * .7f, EscapeKit.Paint(new Color(.12f, .12f, .15f), .7f), false);
        EscapeKit.Shape(PrimitiveType.Sphere, b.T, "Chispa", new Vector3(0, .45f, 0), Vector3.one * .2f, EscapeKit.Glow(new Color(1f, .7f, .2f), 3f), false);
        Bombs.Add(b); Sfx.UI("throw", .35f);
    }

    void TickBombs()
    {
        foreach (var b in Bombs)
        {
            if (b.Done) continue;
            float k = 1f - (b.LandAt - Time.time) / 1.3f;
            if (b.T != null) b.T.position = b.Target + Vector3.up * Mathf.Lerp(16f, 0f, k * k);
            if (b.Marker != null) b.Marker.localScale = new Vector3(BombRadius * 2f, .01f, BombRadius * 2f) * (.85f + .15f * Mathf.Sin(Time.time * 14f));
            if (Time.time < b.LandAt) continue;
            b.Done = true;
            MultiverseFX.Burst(b.Target + Vector3.up * .5f, new Color(1f, .55f, .2f), 22, 7); Sfx.UI("boom", .8f); trauma = Mathf.Max(trauma, .35f);
            foreach (var p in Players)
            {
                if (p.Out) continue; var d = p.transform.position - b.Target; d.y = 0;
                if (d.magnitude < BombRadius && p.transform.position.y < 2.5f) Hurt(p, (d.sqrMagnitude > .01f ? d.normalized : Vector3.forward) * 9f + Vector3.up * 6f, true, "¡UNA BOMBA!");
            }
            if (b.T != null) Destroy(b.T.gameObject); if (b.Marker != null) Destroy(b.Marker.gameObject);
        }
    }

    void SpawnBall()
    {
        bool alongX = Random.value < .5f; int lane = Random.Range(0, N);
        float c = -Half + (lane + .5f) * Tile; float dir = Random.value < .5f ? 1 : -1;
        Vector3 from = alongX ? new Vector3(-dir * (Half + 3f), 1.4f, c) : new Vector3(c, 1.4f, -dir * (Half + 3f));
        Vector3 to = alongX ? new Vector3(dir * (Half + 3f), 1.4f, c) : new Vector3(c, 1.4f, dir * (Half + 3f));
        var b = new Ball { From = from, To = to, Start = Time.time + 1.5f, Duration = 2.2f };
        var laneGo = EscapeKit.Block(root, "Fila marcada", new Vector3(alongX ? 0 : c, .04f, alongX ? c : 0), alongX ? new Vector3(N * Tile, .02f, Tile * 1.25f) : new Vector3(Tile * 1.25f, .02f, N * Tile), EscapeKit.Glow(new Color(1f, .3f, .3f), 1f), .01f, false);
        b.Lane = laneGo.transform;
        b.T = EscapeKit.Shape(PrimitiveType.Sphere, root, "Bola gigante", from, Vector3.one * b.Radius * 2f, EscapeKit.Paint(new Color(.6f, .45f, 1f), .5f), false).transform;
        Balls.Add(b); Sfx.UI("tick", .6f);
    }

    void TickBalls()
    {
        foreach (var b in Balls)
        {
            if (b.T == null) continue;
            if (b.Lane != null) b.Lane.gameObject.SetActive(Time.time < b.Start + b.Duration && Mathf.Repeat(Time.time * 4f, 1f) < .7f || Time.time >= b.Start);
            if (Time.time < b.Start) continue;
            if (!b.Rolling) { b.Rolling = true; Sfx.UI("bump", .8f); }
            float k = (Time.time - b.Start) / b.Duration;
            if (k > 1f) { Destroy(b.T.gameObject); b.T = null; if (b.Lane != null) Destroy(b.Lane.gameObject); continue; }
            b.T.position = Vector3.Lerp(b.From, b.To, k);
            b.T.Rotate(Vector3.Cross(Vector3.up, (b.To - b.From).normalized), 360f * Time.deltaTime, Space.World);
            foreach (var p in Players)
            {
                if (p.Out) continue; var d = p.transform.position + Vector3.up * .8f - b.T.position;
                if (d.magnitude < b.Radius + .35f) Hurt(p, (b.To - b.From).normalized * 12f + Vector3.up * 6f, true, "¡TE ARROLLÓ LA BOLA!");
            }
        }
    }

    void SpawnStrike(Vector3 at)
    {
        at.y = 0; var s = new Strike { At = at, HitAt = Time.time + 1.4f };
        s.Marker = Marker(at, StrikeRadius, new Color(1f, 1f, .4f)); Strikes.Add(s);
    }

    void TickStrikes()
    {
        foreach (var s in Strikes)
        {
            if (s.Done) continue;
            if (s.Marker != null) s.Marker.localScale = new Vector3(StrikeRadius * 2f, .01f, StrikeRadius * 2f) * Mathf.Lerp(1.2f, .9f, 1f - (s.HitAt - Time.time) / 1.4f);
            if (Time.time < s.HitAt) continue;
            s.Done = true;
            var bolt = EscapeKit.Block(root, "Rayo", s.At + Vector3.up * 8f, new Vector3(.35f, 16f, .35f), EscapeKit.Glow(new Color(1f, 1f, .6f), 4f), .02f, false);
            eventJunk.Add(bolt); Destroy(bolt, .18f);
            MultiverseFX.Burst(s.At + Vector3.up * .3f, new Color(1f, 1f, .6f), 18, 6); Sfx.UI("boom", .6f); trauma = Mathf.Max(trauma, .3f);
            foreach (var p in Players)
            {
                if (p.Out) continue; var d = p.transform.position - s.At; d.y = 0;
                if (d.magnitude < StrikeRadius) Hurt(p, (d.sqrMagnitude > .01f ? d.normalized : Vector3.right) * 7f + Vector3.up * 6f, true, "¡TE CAYÓ UN RAYO!");
            }
            if (s.Marker != null) Destroy(s.Marker.gameObject);
        }
    }

    // ------------------------------------------------------------------ damage

    /// <summary>−1 life (unless shielded or just hurt); 0 lives = out.</summary>
    public void Hurt(PartyMover p, Vector3 push, bool knock, string humanText)
    {
        if (p.Out) return;
        if (hurtCooldown.TryGetValue(p.Slot, out var until) && Time.time < until) return;
        hurtCooldown[p.Slot] = Time.time + 1.1f;
        if (knock && push.sqrMagnitude > .01f) p.Knock(push, .6f);
        if (Shielded(p.Slot)) { MultiverseFX.Ring(p.transform.position + Vector3.up, 1.2f, new Color(1f, .9f, .4f)); if (p.IsHuman) Big("¡EL ESCUDO TE PROTEGE!", new Color(1f, .9f, .4f), 1.2f); return; }
        Lives[p.Slot]--;
        Sfx.UI("bump", p.IsHuman ? 1f : .4f); SurvivalKit.Puff(p.transform.position + Vector3.up, Color.white, 6, .4f);
        if (p.IsHuman) { trauma = Mathf.Max(trauma, .5f); Big(humanText + " (−1 vida)", new Color(1f, .45f, .4f), 1.4f); }
        if (Lives[p.Slot] <= 0) Eliminate(p, "se quedó sin vidas");
    }

    void Eliminate(PartyMover p, string why)
    {
        if (p.Out) return;
        Lives[p.Slot] = 0; OutAt[p.Slot] = Elapsed;
        MultiverseFX.Burst(p.transform.position + Vector3.up, p.Color, 26, 7);
        p.SetOut(); FeedLine(p.DisplayName + " " + why);
        Sfx.UI("lose", p.IsHuman ? .9f : .3f);
        if (p.IsHuman) Big("¡ESTÁS FUERA!", new Color(1f, .45f, .4f), 2.2f);
    }

    void Falls()
    {
        foreach (var p in Players) if (!p.Out && p.transform.position.y < FallY) { Sfx.UI("splash", p.IsHuman ? 1f : .4f); Eliminate(p, "cayó al vacío"); }
    }

    // ------------------------------------------------------------------ presentation

    void PresentButton()
    {
        buttonTop.localScale = Vector3.Lerp(buttonTop.localScale, new Vector3(1.3f, .1f, 1.3f), Time.deltaTime * 4f);
        bool turn = State == Phase.Turn && Presser >= 0;
        var c = turn ? Players[Presser].Color : new Color(.6f, .6f, .65f);
        EscapeKit.SetGlow(buttonRing, c, turn ? 1.2f + .6f * Mathf.Sin(Time.time * 8f) : .4f);
        turnArrow.gameObject.SetActive(turn && !Players[Presser].Out);
        if (turn) turnArrow.position = Players[Presser].transform.position + Vector3.up * (3.1f + .15f * Mathf.Sin(Time.time * 5f));
    }

    void PresentTiles()
    {
        bool blink = Mathf.Repeat(Time.time * 5f, 1f) < .5f;
        foreach (var t in Tiles)
        {
            bool show = !t.Gone; if (t.Go.activeSelf != show) t.Go.SetActive(show);
            Color c = t.Base;
            if (t.Warn) c = blink ? new Color(1f, .3f, .3f) : t.Base;
            else if (LavaOn && !t.Raised) c = Color.Lerp(new Color(1f, .35f, .05f), new Color(1f, .7f, .2f), .5f + .5f * Mathf.Sin(Time.time * 6f + t.X));
            else if (t.Raised && State == Phase.Warn && CurrentEvent == 2) c = blink ? new Color(.5f, 1f, .6f) : t.Base;
            if (t.Mat.color != c) { t.Mat.color = c; if (LavaOn && !t.Raised) { t.Mat.EnableKeyword("_EMISSION"); t.Mat.SetColor("_EmissionColor", c * .8f); } else t.Mat.SetColor("_EmissionColor", Color.black); }
            float y = -.5f + t.RaiseK * 1.05f;
            var lp = t.Go.transform.localPosition; if (Mathf.Abs(lp.y - y) > .001f) { t.Go.transform.localPosition = new Vector3(lp.x, y, lp.z); }
        }
        // Players standing on a rising block are lifted with it.
        if (CurrentEvent == 2 && State == Phase.Event)
            foreach (var p in Players)
            {
                if (p.Out) continue; var tl = TileAt(p.transform.position); if (tl == null || !tl.Raised) continue;
                float top = tl.RaiseK * 1.05f; if (p.transform.position.y < top - .02f && p.transform.position.y > top - .5f) p.Nudge(Vector3.up * (top - p.transform.position.y));
            }
    }

    void Finish()
    {
        if (State == Phase.Finished) return;
        State = Phase.Finished; EndEventVisuals();
        var rank = Ranking(); WinnerSlot = rank.Count > 0 && !rank[0].Out ? rank[0].Slot : -1;
        if (rank.Count > 1 && !rank[1].Out && Lives[rank[1].Slot] == Lives[rank[0].Slot]) WinnerSlot = -1;
        Result = WinnerSlot >= 0 ? "¡" + Players[WinnerSlot].DisplayName.ToUpperInvariant() + " SOBREVIVE AL CAOS!" : AliveCount == 0 ? "¡NADIE SOBREVIVE!" : "EMPATE DE VIDAS";
        foreach (var p in Players) if (!p.Out) p.Celebrating = true;
        Sfx.UI(WinnerSlot == 0 ? "win" : "lose", .9f); Sfx.FadeMusic(.15f);
        PartyRank.Report(rank, p => p.Slot, (a, b) => Key(a) == Key(b), Players.Count);
        PartyLink.Finish(WinnerSlot);
    }

    void EndEventVisuals()
    {
        BarOn = false; if (bar != null) bar.gameObject.SetActive(false);
        foreach (var t in Tiles) { t.Gone = t.Warn = t.Raised = false; t.RaiseK = 0f; }
        LavaOn = false;
    }

    float Key(PartyMover p) => p.Out ? OutAt[p.Slot] : 1000f + Lives[p.Slot];
    public List<PartyMover> Ranking() => Players.OrderByDescending(Key).ToList();
    void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    void FeedLine(string t) { Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }

    void LateUpdate()
    {
        if (cam == null) return;
        Vector3 want = new Vector3(0, 21f, -17.5f);
        camPos = snap ? want : Vector3.Lerp(camPos, want, Time.deltaTime * 2f); snap = false;
        Vector3 pos = camPos;
        if (trauma > 0f) { pos += Random.insideUnitSphere * trauma * trauma * .5f; trauma = Mathf.Max(0, trauma - Time.deltaTime * 2f); }
        cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, -1f, 1.2f) - camPos);
    }

    public void Quit()
    {
        Paused = false;
        if (MultiverseParty.InMatch) MultiverseParty.Instance.LeaveToMenu();
        else if (Application.CanStreamedLevelBeLoaded("MundoDeInicio")) SceneManager.LoadScene("MundoDeInicio");
    }
}

/// <summary>
/// Bot del Botón del Caos: en su turno va al botón; el resto del tiempo se queda cerca del centro y huye de lo que
/// viene (baldosas que parpadean, marcas de bombas y rayos, la fila de la bola, el suelo de lava) y salta la barredora.
/// </summary>
public sealed class BotonBot : MonoBehaviour
{
    BotonDirector d; PartyMover me; float skill, think, reactAt; Vector3 goal; int seenEvent = -2;

    public void Init(BotonDirector director, PartyMover mover) { d = director; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); goal = mover.transform.position; }

    bool Danger(Vector3 p)
    {
        var t = d.TileAt(p); if (t == null || t.Gone || t.Warn) return true;
        if (d.CurrentEvent == 2 && (d.State == BotonDirector.Phase.Warn || d.State == BotonDirector.Phase.Event) && !t.Raised) return true;
        foreach (var b in d.Bombs) if (!b.Done && Flat(p - b.Target) < BotonDirector.BombRadius + .6f) return true;
        foreach (var s in d.Strikes) if (!s.Done && Flat(p - s.At) < BotonDirector.StrikeRadius + .6f) return true;
        foreach (var b in d.Balls) if (b.T != null) { Vector3 dir = (b.To - b.From).normalized; Vector3 off = p - b.From; off.y = 0; float side = Vector3.Cross(dir, off).magnitude; if (side < b.Radius + .9f) return true; }
        if (d.FuseTarget >= 0 && d.FuseTarget != me.Slot && Flat(p - d.Players[d.FuseTarget].transform.position) < 3f) return true;
        if (d.FuseTarget == me.Slot) foreach (var o in d.Players) if (o != me && !o.Out && Flat(p - o.transform.position) < 3f) return true;
        return false;
    }
    static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

    void Update()
    {
        if (d == null || me == null || me.Out || !d.CanMove) { if (me != null) me.InMove = Vector3.zero; return; }
        var pos = me.transform.position;
        if (d.CurrentEvent != seenEvent) { seenEvent = d.CurrentEvent; reactAt = Time.time + Mathf.Lerp(.7f, .15f, skill) * MultiverseSettings.BotDelay; }
        if (Time.time >= think && Time.time >= reactAt)
        {
            think = Time.time + Mathf.Lerp(.35f, .12f, skill);
            bool myTurn = d.State == BotonDirector.Phase.Turn && d.Presser == me.Slot;
            if (myTurn && !Danger(BotonDirector.ButtonPos)) goal = BotonDirector.ButtonPos;
            else if (Danger(pos) || (goal - pos).sqrMagnitude < .3f || Danger(goal) || (d.State == BotonDirector.Phase.Turn && Flat(goal) < 1.5f && !myTurn))
            {
                // Nearest safe tile (prefer near the middle but off the button).
                BotonDirector.TileInfo best = null; float bs = 1e9f;
                foreach (var t in d.Tiles)
                {
                    if (Danger(t.Center + Vector3.up * .1f)) continue;
                    float s = Flat(t.Center - pos) + Flat(t.Center) * .25f + (t.X == BotonDirector.N / 2 && t.Z == BotonDirector.N / 2 ? 3f : 0f) + Random.value * .8f;
                    if (s < bs) { bs = s; best = t; }
                }
                if (best != null) goal = best.Center + PartyDecor.XZ(Random.insideUnitCircle * .4f);
            }
        }
        Vector3 to = goal - pos; to.y = 0;
        me.InMove = to.magnitude > .25f ? to.normalized * Mathf.Clamp01(to.magnitude * 1.5f) : Vector3.zero;
        // Climb a raised block (lava) and jump the sweeper.
        var tl = d.TileAt(goal);
        if (tl != null && tl.Raised && tl.RaiseK > .5f && me.Grounded && Flat(to) < 2.2f && pos.y < tl.RaiseK - .3f) me.InJump = true;
        if (d.BarOn && me.Grounded)
        {
            Vector3 flat = new Vector3(pos.x, 0, pos.z); if (flat.magnitude > .5f)
            {
                float myAng = Mathf.Atan2(flat.z, flat.x) * Mathf.Rad2Deg;
                float barAng = -d.BarAngle;   // bar.right rotates with -yaw in the XZ angle convention
                float diff = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(myAng, barAng)), Mathf.Abs(Mathf.DeltaAngle(myAng, barAng + 180f)));
                if (diff < Mathf.Lerp(12f, 22f, skill) && Random.value < skill + .35f) me.InJump = true;
            }
        }
    }
}
