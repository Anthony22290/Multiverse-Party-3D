using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// UNA BALA (2026-11-25) · 2–6 jugadores en una sala circular con columnas y cajas. Cada ronda:
///  1. COLOCARSE (8 s): todos son invisibles para los demás. Te mueves y apuntas con tu pistola; la mira (un láser)
///     llega hasta la primera columna, caja o pared (los jugadores no la cortan: no se ven).
///  2. ¡DISPARO!: al acabar el tiempo todos aparecen y disparan a la vez su única bala, recta hasta lo primero que
///     toque. A quien le dan, queda fuera.
///  3. La sala se encoge (como mucho 3 veces) y otra ronda, hasta que quede uno.
/// Por ahora solo sin conexión (en partidas en línea no sale en la votación).
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class BalaDirector : MonoBehaviour, IMoverHost
{
    public const float CountdownSeconds = 4f, PlaceSeconds = 8f, RevealSeconds = 3.2f, ShrinkSeconds = 2f, MaxRounds = 12;
    public static readonly float[] Radii = { 13f, 10.5f, 8f, 6f };   // 3 reducciones como mucho
    public static readonly PartySfx Sfx = new PartySfx("FrancoAudio");

    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    public static bool AutoHuman;

    public enum Phase { Waiting, Countdown, Place, Reveal, Shrink, Finished }
    public Phase State { get; private set; } = Phase.Waiting;
    public float Countdown { get; private set; } = CountdownSeconds;
    public float PhaseLeft => Mathf.Max(0f, phaseEnds - Time.time);
    public int Round { get; private set; }
    public int Size { get; private set; }   // índice en Radii
    public float Radius => Radii[Mathf.Min(Size, Radii.Length - 1)];
    public readonly List<PartyMover> Players = new();
    public float[] AimYaw { get; private set; }
    public int[] OutRound { get; private set; }
    public PartyMover Human { get; private set; }
    public int Seed { get; private set; }
    public string Result { get; private set; } = "";
    public int WinnerSlot { get; private set; } = -1;
    public string BigText { get; private set; } = ""; public Color BigColor { get; private set; } = Color.white; float bigUntil;
    public readonly List<string> Feed = new();
    public bool CanMove => State == Phase.Place;
    bool paused;
    public bool Paused { get => paused; set { paused = value; Time.timeScale = value ? 0f : 1f; } }
    public bool InputFree => !Paused && CanMove && Human != null && !Human.Out;
    public float CameraYaw => 0f;
    public int AliveCount => Players.Count(p => !p.Out);
    /// <summary>Last place each player was seen (at the reveal): what the bots aim at.</summary>
    public Vector3[] LastSeen { get; private set; }

    float phaseEnds;
    Camera cam; Vector3 camPos; bool snap = true; float trauma;
    Transform root, wallRoot; readonly List<GameObject> obstacles = new();
    readonly List<LineRenderer> lasers = new();
    readonly List<GameObject> guns = new();
    Material laserMat; Transform floorRing; Material ringMat;
    readonly List<(Vector3 a, Vector3 b, float until, Color c)> tracers = new();
    readonly List<LineRenderer> tracerPool = new();

    void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        var roster = MultiverseParty.CurrentRoster();
        Seed = Random.Range(1, 999999);
        RenderSettings.ambientLight = new Color(.5f, .5f, .6f); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.1f, .08f, .16f); RenderSettings.fogStartDistance = 30f; RenderSettings.fogEndDistance = 80f;
        BuildRoom();
        int count = Mathf.Clamp(roster.Count, 2, MultiverseParty.MaxSize);
        AimYaw = new float[count]; OutRound = Enumerable.Repeat(-1, count).ToArray(); LastSeen = new Vector3[count];
        laserMat = new Material(Shader.Find("Sprites/Default"));
        for (int i = 0; i < count; i++)
        {
            int member = i < roster.Members.Length ? roster.Members[i] : i;
            string name = i < roster.Names.Length ? roster.Names[i] : "Jugador " + (i + 1);
            var go = new GameObject(name, typeof(CharacterController));
            float a = i * 360f / count; var at = Quaternion.Euler(0, a, 0) * Vector3.forward * (Radius - 2f) + Vector3.up * .2f;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-at.normalized));
            var p = go.AddComponent<PartyMover>();
            p.Speed = 5.4f; p.CanDash = false; p.CanJump = false; p.LeftClickDashes = false;
            var color = i < roster.Colors.Length ? roster.Colors[i] : Color.white;
            p.Init(this, i, member, name, color, i == 0, false, characterPrefab, unchecked(Seed + member * 3301 + 5));
            Players.Add(p); if (i == 0) Human = p;
            AimYaw[i] = go.transform.eulerAngles.y; LastSeen[i] = at;
            if (i != 0 || AutoHuman) { go.AddComponent<BalaBot>().Init(this, p); p.BotControlled = true; }
            // The pistol (a small block in front of the chest) and the sight laser.
            var gun = EscapeKit.Block(go.transform, "Pistola", new Vector3(.32f, 1.05f, .45f), new Vector3(.14f, .16f, .5f), EscapeKit.Paint(new Color(.15f, .15f, .2f), .7f), .03f, false);
            guns.Add(gun);
            var lr = new GameObject("Mira").AddComponent<LineRenderer>(); lr.transform.SetParent(go.transform, false);
            lr.material = laserMat; lr.widthMultiplier = .06f; lr.positionCount = 2; lr.numCapVertices = 2;
            lr.startColor = lr.endColor = new Color(color.r, color.g, color.b, .9f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.enabled = false;
            lasers.Add(lr);
        }
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.08f, .06f, .14f); cam.fieldOfView = 50f; cam.farClipPlane = 160f;
        gameObject.AddComponent<BalaHUD>().Director = this;
        Sfx.Music(true);
    }

    void OnDestroy() { Time.timeScale = 1f; Sfx.Release(); }

    // ------------------------------------------------------------------ room

    void BuildRoom()
    {
        root = new GameObject("Sala circular").transform;
        PartyDecor.Disc(root, "Suelo", new Vector3(0, -.5f, 0), 40f, 1f, EscapeKit.Paint(new Color(.22f, .2f, .3f), .3f));
        // Checkered inner disc.
        for (int r = 0; r < 4; r++)
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Anillo del suelo", new Vector3(0, -.24f + r * .002f, 0), new Vector3(Radii[r] * 2f, .01f, Radii[r] * 2f), EscapeKit.Paint(r % 2 == 0 ? new Color(.32f, .28f, .42f) : new Color(.38f, .33f, .5f), .35f), false);
        var ringGo = new GameObject("Borde brillante"); ringGo.transform.SetParent(root, false); floorRing = ringGo.transform;
        ringMat = EscapeKit.Glow(new Color(1f, .35f, .45f), 1.4f);
        for (int k = 0; k < 48; k++)
        {
            float a = k * 7.5f;
            var seg = EscapeKit.Block(floorRing, "Segmento", Vector3.zero, new Vector3(.18f, .06f, 1.85f), ringMat, .01f, false);
            seg.transform.localPosition = Quaternion.Euler(0, a, 0) * Vector3.forward; seg.transform.localRotation = Quaternion.Euler(0, a + 90f, 0);
        }
        wallRoot = new GameObject("Pared").transform; wallRoot.SetParent(root, false);
        BuildWall(Radii[0]);
        // Obstacles that stop bullets: columns and crates, symmetrical-ish, inside the smallest room too.
        var rnd = new System.Random(9);
        var col = EscapeKit.Paint(new Color(.85f, .8f, .7f), .25f); var crate = EscapeKit.Paint(new Color(.75f, .52f, .3f), .15f);
        void Column(Vector3 p) { obstacles.Add(EscapeKit.Shape(PrimitiveType.Cylinder, root, "Columna", p + Vector3.up * 1.5f, new Vector3(1.1f, 1.5f, 1.1f), col, true)); }
        void Crate(Vector3 p, float yaw) { var c = EscapeKit.Block(root, "Caja", p + Vector3.up * .75f, new Vector3(1.4f, 1.5f, 1.4f), crate, .08f, true); c.transform.rotation = Quaternion.Euler(0, yaw, 0); obstacles.Add(c); }
        for (int k = 0; k < 6; k++) Column(Quaternion.Euler(0, k * 60f + 30f, 0) * Vector3.forward * 9f);
        for (int k = 0; k < 4; k++) Crate(Quaternion.Euler(0, k * 90f, 0) * Vector3.forward * 5.5f, k * 25f);
        for (int k = 0; k < 3; k++) Column(Quaternion.Euler(0, k * 120f + 60f, 0) * Vector3.forward * 3f);
        for (int k = 0; k < 6; k++) Crate(Quaternion.Euler(0, k * 60f + (float)rnd.NextDouble() * 20f, 0) * Vector3.forward * 11.5f, (float)rnd.NextDouble() * 90f);
        // Lights.
        EscapeKit.PointLight(root, new Vector3(0, 9f, 0), new Color(1f, .85f, .7f), 26f, 2.2f);
        var sun = new GameObject("Luz").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = .55f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(65f, 20f, 0);
        PartyDecor.Floaters(root, 40, Vector3.zero, 30f, 2f, 12f, new[] { new Color(1f, .4f, .5f), new Color(.6f, .5f, 1f) }, .18f, 1.2f, false);
    }

    void BuildWall(float r)
    {
        for (int i = wallRoot.childCount - 1; i >= 0; i--) Destroy(wallRoot.GetChild(i).gameObject);
        var wall = EscapeKit.Paint(new Color(.45f, .4f, .6f), .3f); var top = EscapeKit.Glow(new Color(1f, .35f, .45f), 1.1f);
        int n = 40; float seg = 2f * Mathf.PI * r / n + .25f;
        for (int k = 0; k < n; k++)
        {
            float a = k * 360f / n; var p = Quaternion.Euler(0, a, 0) * Vector3.forward * (r + .4f);
            var w = EscapeKit.Block(wallRoot, "Muro", p + Vector3.up * 1.6f, new Vector3(seg, 3.2f, .8f), wall, .05f, true);
            w.transform.rotation = Quaternion.Euler(0, a, 0);
            var t = EscapeKit.Block(wallRoot, "Remate", p + Vector3.up * 3.25f, new Vector3(seg, .12f, .85f), top, .02f, false);
            t.transform.rotation = Quaternion.Euler(0, a, 0);
        }
        floorRing.localScale = new Vector3(r, 1f, r); floorRing.position = new Vector3(0, -.22f, 0);
        // Obstacles outside the room are hidden.
        foreach (var o in obstacles) o.SetActive(new Vector2(o.transform.position.x, o.transform.position.z).magnitude < r - .6f);
    }

    // ------------------------------------------------------------------ loop

    void Update()
    {
        var k = Keyboard.current;
        if (k != null && k.rKey.wasPressedThisFrame && State == Phase.Finished && !MultiverseParty.InMatch) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        switch (State)
        {
            case Phase.Waiting: State = Phase.Countdown; Countdown = CountdownSeconds; break;
            case Phase.Countdown:
                float before = Countdown; Countdown -= Time.deltaTime;
                if (Mathf.CeilToInt(before) != Mathf.CeilToInt(Countdown) && Countdown > 0f && Countdown <= 3f) Sfx.UI("beep", .7f);
                if (Countdown <= 0f) { Countdown = 0f; BeginPlace(); }
                break;
            case Phase.Place:
                HumanAim();
                if (Time.time >= phaseEnds) Fire();
                else if (Mathf.CeilToInt(phaseEnds - Time.time) != Mathf.CeilToInt(phaseEnds - Time.time + Time.deltaTime) && phaseEnds - Time.time < 3.5f) Sfx.UI("beep", .5f);
                break;
            case Phase.Reveal: if (Time.time >= phaseEnds) AfterReveal(); break;
            case Phase.Shrink: if (Time.time >= phaseEnds) BeginPlace(); break;
        }
        KeepInside();
        PresentVisibility();
        PresentTracers();
        if (Time.time > bigUntil) BigText = "";
    }

    void BeginPlace()
    {
        Round++; State = Phase.Place; phaseEnds = Time.time + PlaceSeconds;
        Sfx.UI("round", .8f);
        Big("RONDA " + Round + " · ¡ESCÓNDETE Y APUNTA!", new Color(1f, .85f, .4f), 1.8f);
    }

    /// <summary>Human aim: mouse on the floor (PC) or the movement direction / drag (touch).</summary>
    void HumanAim()
    {
        var h = Human; if (h == null || h.Out || h.BotControlled || !InputFree) return;
        var m = Mouse.current;
        bool touch = MobileControls.Instance != null && MobileControls.Instance.Showing;
        if (m != null && !touch)
        {
            var ray = cam.ScreenPointToRay(m.position.ReadValue());
            if (new Plane(Vector3.up, new Vector3(0, 1f, 0)).Raycast(ray, out float dist))
            {
                Vector3 d = ray.GetPoint(dist) - h.transform.position; d.y = 0;
                if (d.sqrMagnitude > .04f) AimYaw[h.Slot] = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
        }
        else
        {
            if (m != null) AimYaw[h.Slot] += m.delta.ReadValue().x * .35f;   // drag on the right half rotates the aim
            else if (h.InMove.sqrMagnitude > .1f) AimYaw[h.Slot] = Mathf.Atan2(h.InMove.x, h.InMove.z) * Mathf.Rad2Deg;
        }
        var k = Keyboard.current;
        if (k != null) { if (k.qKey.isPressed) AimYaw[h.Slot] -= 140f * Time.deltaTime; if (k.eKey.isPressed) AimYaw[h.Slot] += 140f * Time.deltaTime; }
    }

    public Vector3 Muzzle(PartyMover p) => p.transform.position + Vector3.up * 1.05f;
    public Vector3 AimDir(int slot) => Quaternion.Euler(0, AimYaw[slot], 0) * Vector3.forward;

    /// <summary>Where the sight ends: first obstacle or wall (players do not cut it).</summary>
    public Vector3 SightEnd(PartyMover p)
    {
        var from = Muzzle(p); var dir = AimDir(p.Slot);
        var hits = Physics.RaycastAll(from, dir, 60f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance);
        foreach (var hit in hits) { if (hit.collider.GetComponent<CharacterController>() != null) continue; return hit.point; }
        return from + dir * 60f;
    }

    void Fire()
    {
        State = Phase.Reveal; phaseEnds = Time.time + RevealSeconds;
        Sfx.UI("shot", 1f); trauma = .5f;
        var alive = Players.Where(p => !p.Out).ToList();
        foreach (var p in alive) LastSeen[p.Slot] = p.transform.position;
        // Every bullet at the same moment: first thing on its line (an obstacle, a wall or a player other than the shooter).
        var hitSlots = new HashSet<int>(); var hitBy = new Dictionary<int, int>();
        foreach (var s in alive)
        {
            var from = Muzzle(s); var dir = AimDir(s.Slot);
            Vector3 end = from + dir * 60f; float best = 60f; int victim = -1;
            foreach (var hit in Physics.RaycastAll(from, dir, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best) continue;
                var cc = hit.collider.GetComponent<CharacterController>();
                if (cc != null) { var v = cc.GetComponent<PartyMover>(); if (v == s || v == null || v.Out) continue; best = hit.distance; end = hit.point; victim = v.Slot; }
                else { best = hit.distance; end = hit.point; victim = -1; }
            }
            tracers.Add((from, end, Time.time + .6f, s.Color));
            if (victim >= 0) { hitSlots.Add(victim); if (!hitBy.ContainsKey(victim)) hitBy[victim] = s.Slot; }
        }
        foreach (var v in hitSlots)
        {
            var p = Players[v]; OutRound[v] = Round;
            MultiverseFX.Burst(p.transform.position + Vector3.up, p.Color, 26, 7);
            p.SetOut();
            FeedLine(Players[hitBy[v]].DisplayName + " → " + p.DisplayName);
            if (p.IsHuman) Big("¡TE HAN DADO! " + Players[hitBy[v]].DisplayName + " te encontró", new Color(1f, .45f, .4f), 2.4f);
        }
        if (hitSlots.Count == 0) Big("¡NADIE HA ACERTADO!", new Color(.8f, .85f, 1f), 1.8f);
        else if (!hitSlots.Contains(0) && Human != null && hitBy.Values.Contains(Human.Slot)) Big("¡DIANA!", new Color(1f, .85f, .3f), 1.6f);
        Sfx.UI(hitSlots.Count > 0 ? "hit" : "empty", .9f);
    }

    void AfterReveal()
    {
        int alive = AliveCount;
        if (alive <= 1 || Round >= MaxRounds) { Finish(); return; }
        if (Size < Radii.Length - 1)
        {
            Size++; BuildWall(Radius); State = Phase.Shrink; phaseEnds = Time.time + ShrinkSeconds;
            Sfx.UI("boom", .8f); trauma = .4f;
            Big("¡LA SALA SE ENCOGE!", new Color(1f, .5f, .5f), 1.6f);
        }
        else BeginPlace();
    }

    void KeepInside()
    {
        foreach (var p in Players)
        {
            if (p.Out) continue;
            var pos = p.transform.position; var flat = new Vector2(pos.x, pos.z);
            if (flat.magnitude > Radius - .6f)
            {
                var n = flat.normalized * (Radius - .65f);
                p.Nudge(new Vector3(n.x - pos.x, 0, n.y - pos.y));
            }
        }
    }

    /// <summary>During the placement only you (and your own sight) are visible; the rest appear at the reveal.</summary>
    void PresentVisibility()
    {
        bool hidden = State == Phase.Place;
        for (int i = 0; i < Players.Count; i++)
        {
            var p = Players[i]; bool mine = p == Human;
            bool show = !p.Out && (!hidden || mine);
            var body = p.transform.Find("Cuerpo"); if (body != null && body.gameObject.activeSelf != show) body.gameObject.SetActive(show);
            var tag = p.transform.Find("Etiqueta"); if (tag != null && tag.gameObject.activeSelf != show) tag.gameObject.SetActive(show);
            if (guns[i].activeSelf != show) guns[i].SetActive(show);
            var lr = lasers[i];
            bool laser = !p.Out && ((hidden && mine) || State == Phase.Reveal && Time.time < phaseEnds - RevealSeconds + 1.2f);
            lr.enabled = laser;
            if (laser) { lr.SetPosition(0, Muzzle(p)); lr.SetPosition(1, SightEnd(p)); }
        }
    }

    void PresentTracers()
    {
        tracers.RemoveAll(t => Time.time > t.until);
        while (tracerPool.Count < tracers.Count)
        {
            var lr = new GameObject("Trazo").AddComponent<LineRenderer>(); lr.material = laserMat; lr.widthMultiplier = .14f; lr.positionCount = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tracerPool.Add(lr);
        }
        for (int i = 0; i < tracerPool.Count; i++)
        {
            bool on = i < tracers.Count; tracerPool[i].enabled = on; if (!on) continue;
            var t = tracers[i]; float k = Mathf.Clamp01((t.until - Time.time) / .6f);
            tracerPool[i].SetPosition(0, t.a); tracerPool[i].SetPosition(1, t.b);
            tracerPool[i].startColor = new Color(1f, 1f, .85f, k); tracerPool[i].endColor = new Color(t.c.r, t.c.g, t.c.b, k);
        }
    }

    void Finish()
    {
        if (State == Phase.Finished) return;
        State = Phase.Finished;
        var rank = Ranking(); WinnerSlot = rank.Count > 0 && !rank[0].Out ? rank[0].Slot : -1;
        int survivors = AliveCount;
        Result = survivors == 1 ? "¡" + Players[WinnerSlot].DisplayName.ToUpperInvariant() + " ES EL ÚLTIMO EN PIE!" : survivors == 0 ? "¡TODOS FUERA A LA VEZ! EMPATE" : "EMPATE ENTRE LOS SUPERVIVIENTES";
        if (survivors != 1) WinnerSlot = -1;
        foreach (var p in Players) if (!p.Out) p.Celebrating = true;
        Sfx.UI(WinnerSlot == 0 ? "win" : "lose", .9f); Sfx.FadeMusic(.15f);
        PartyRank.Report(rank, p => p.Slot, (a, b) => Score(a) == Score(b), Players.Count);
        PartyLink.Finish(WinnerSlot);
    }

    int Score(PartyMover p) => p.Out ? OutRound[p.Slot] : 999;
    public List<PartyMover> Ranking() => Players.OrderByDescending(Score).ToList();
    void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    void FeedLine(string t) { Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }

    void LateUpdate()
    {
        foreach (var p in Players) if (!p.Out && State != Phase.Finished) p.transform.rotation = Quaternion.Euler(0, AimYaw[p.Slot], 0);   // mira hacia donde apunta
        if (cam == null) return;
        float h = Mathf.Lerp(20f, 13f, Size / 3f);
        Vector3 want = new Vector3(0, h + 6f, -h * .62f);
        camPos = snap ? want : Vector3.Lerp(camPos, want, Time.deltaTime * 2f); snap = false;
        Vector3 pos = camPos;
        if (trauma > 0f) { pos += Random.insideUnitSphere * trauma * trauma * .5f; trauma = Mathf.Max(0, trauma - Time.deltaTime * 2f); }
        cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0, .8f) - camPos);
    }

    public void Quit()
    {
        Paused = false;
        if (MultiverseParty.InMatch) MultiverseParty.Instance.LeaveToMenu();
        else if (Application.CanStreamedLevelBeLoaded("MundoDeInicio")) SceneManager.LoadScene("MundoDeInicio");
    }
}

/// <summary>
/// Bot de Una Bala: elige un sitio (a veces detrás de una columna o caja) y apunta adonde vio por última vez a un
/// rival, o a un sitio probable, con más o menos puntería.
/// </summary>
public sealed class BalaBot : MonoBehaviour
{
    BalaDirector d; PartyMover me; float skill; int planned = -1; Vector3 spot; float targetYaw;

    public void Init(BalaDirector director, PartyMover mover) { d = director; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (d == null || me == null || me.Out) { if (me != null) me.InMove = Vector3.zero; return; }
        if (d.State != BalaDirector.Phase.Place) { me.InMove = Vector3.zero; return; }
        if (planned != d.Round) Plan();
        Vector3 to = spot - me.transform.position; to.y = 0;
        me.InMove = to.magnitude > .3f ? to.normalized * Mathf.Clamp01(to.magnitude) : Vector3.zero;
        // Turn towards the chosen aim near the end (so the aim matches the final position).
        if (d.PhaseLeft < 3.5f)
        {
            var target = AimPoint(); Vector3 dir = target - me.transform.position; dir.y = 0;
            if (dir.sqrMagnitude > .1f) targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + err;
            d.AimYaw[me.Slot] = Mathf.MoveTowardsAngle(d.AimYaw[me.Slot], targetYaw, 300f * Time.deltaTime);
        }
    }

    float err; PartyMover victim; Vector3 guess;
    void Plan()
    {
        planned = d.Round;
        float r = d.Radius - 1.4f;
        // La mitad de las veces se mueve poco (como un jugador de verdad); si no, a cualquier sitio.
        if (Random.value < .5f) { var here = me.transform.position; var c = Random.insideUnitCircle * 2.5f; spot = new Vector3(here.x + c.x, 0, here.z + c.y); }
        else { float a = Random.value * 360f, rr = Mathf.Sqrt(Random.value) * r; spot = Quaternion.Euler(0, a, 0) * Vector3.forward * rr; }
        spot.y = 0; if (spot.magnitude > r) spot = spot.normalized * r;
        var rivals = d.Players.Where(p => p != me && !p.Out).ToList();
        victim = rivals.Count > 0 ? rivals[Random.Range(0, rivals.Count)] : null;
        // Where will the victim be? Their last seen spot, moved a bit (and pulled into the smaller room).
        guess = victim != null ? d.LastSeen[victim.Slot] + PartyDecor.XZ(Random.insideUnitCircle * Mathf.Lerp(2.5f, .6f, skill)) : Vector3.zero;
        guess.y = 0; if (guess.magnitude > d.Radius - 1f) guess = guess.normalized * (d.Radius - 1.5f);
        err = Random.Range(-1f, 1f) * Mathf.Lerp(9f, 1.5f, skill);
    }

    Vector3 AimPoint()
    {
        // Good bots sometimes "read" the room and aim at the centre of the crowd instead.
        if (victim == null) return Vector3.zero;
        if (Random.value < .002f) guess = d.LastSeen[victim.Slot];
        return new Vector3(guess.x, 0, guess.z);
    }
}
