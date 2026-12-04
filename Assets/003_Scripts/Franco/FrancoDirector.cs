using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// FRANCOTIRADOR (2026-11-21) · 2–6 jugadores, por turnos: en cada ronda uno es el francotirador, desde una torre fija
/// al fondo del campo, y los demás corren desde la salida hasta el círculo rojo bajo la torre, escondiéndose tras
/// cajas, muros y barriles. Quien llega estalla (¡BOOM!) y suma 3 puntos; cada corredor abatido da 2 puntos al
/// francotirador. Hay una ronda por jugador, así todos son francotirador una vez. Gana quien más puntos sume.
/// Red: cada ordenador mueve a sus corredores y apunta con su francotirador; quien dispara decide si acierta (raycast
/// en su pantalla) y el anfitrión lleva rondas, estados, puntos y ganador. El láser de la mira se ve en todas partes.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class FrancoDirector : MonoBehaviour, IMoverHost
{
    public const float CountdownSeconds = 4f, IntroSeconds = 3f, RoundSeconds = 26f, EndSeconds = 3.2f, Cooldown = 1.4f;
    public const float StartZ = -25f, GoalZ = 24.5f, GoalR = 3.2f, HalfWidth = 13f;
    public const int BoomPoints = 3, KillPoints = 2;
    public static readonly Vector3 Eye = new Vector3(0, 11.55f, 28.85f);
    public static readonly PartySfx Sfx = new PartySfx("FrancoAudio");

    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    public static bool AutoHuman;

    public enum Phase { Waiting, Countdown, Intro, Playing, RoundEnd, Finished }
    public Phase State { get; private set; } = Phase.Waiting;
    public float Countdown { get; private set; } = CountdownSeconds;
    public float Elapsed { get; private set; }
    public int Round { get; private set; } = 0;           // 1-based once started
    public float RoundStart { get; private set; }
    public float RoundLeft => Mathf.Max(0f, RoundStart + IntroSeconds + RoundSeconds - Elapsed);
    public int Rounds => Players.Count;
    public int SniperSlot => Round >= 1 && order.Count > 0 ? order[(Round - 1) % order.Count] : -1;
    public readonly List<PartyMover> Players = new();
    public PartyMover Human { get; private set; }
    public FrancoNet Net { get; private set; }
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
    public bool CanMove => State == Phase.Playing;
    public bool InputFree => !Paused && CanMove && Human != null && !Human.Out && !IAmSniper;
    public float CameraYaw => 0f;
    public bool IAmSniper => Human != null && SniperSlot == Human.Slot && !BotSniper;
    public bool BotSniper => SniperSlot >= 0 && SniperSlot < Players.Count && botSlots.Contains(SniperSlot);
    public bool MySniper => SniperSlot >= 0 && SniperSlot < Players.Count && !Players[SniperSlot].Puppet;   // this computer aims

    /// <summary>Per slot this round: 0 running, 1 shot, 2 boom, 3 sniper.</summary>
    public int[] Status { get; private set; }
    public int[] Points { get; private set; }
    public int[] Kills { get; private set; }
    public int[] Booms { get; private set; }
    public float AimYaw, AimPitch = 18f; public bool Zoom;
    public float NextShot { get; private set; }
    public PartyMover Watching { get; private set; }

    readonly List<int> order = new(); readonly HashSet<int> botSlots = new();
    public readonly List<Bounds> Covers = new();
    Camera cam; float camYaw, camPitch; Vector3 camFocus; bool snap = true; float trauma;
    LineRenderer laser; Transform laserDot; Transform sniperStand; GameObject sniperBody; int sniperBodyFor = -1;
    Phase shownPhase = Phase.Waiting; int shownRound = -1;
    readonly Dictionary<int, FrancoBot> bots = new();
    // bot sniper
    int botTarget = -1; float botSettled, botThinkAt;

    void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        var roster = MultiverseParty.CurrentRoster();
        Seed = PartyLink.Active ? unchecked(PartyLink.Seed * 9091 + PartyLink.Round * 37) : Random.Range(1, 999999);
        RenderSettings.ambientLight = new Color(.55f, .55f, .6f); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.62f, .72f, .85f); RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 120f;
        BuildWorld();
        int count = Mathf.Clamp(roster.Count, 2, MultiverseParty.MaxSize);
        Status = new int[count]; Points = new int[count]; Kills = new int[count]; Booms = new int[count];
        for (int i = 0; i < count; i++)
        {
            int member = PartyLink.Active ? PartyLink.MemberOfSlot(i) : (i < roster.Members.Length ? roster.Members[i] : i);
            string name = i < roster.Names.Length ? roster.Names[i] : "Jugador " + (i + 1);
            var go = new GameObject(name, typeof(CharacterController));
            go.transform.SetPositionAndRotation(StartPos(member, count), Quaternion.identity);
            var p = go.AddComponent<PartyMover>(); bool puppet = PartyLink.IsPuppet(i);
            p.LeftClickDashes = false; p.Speed = 6.2f; p.DashCooldown = 2.6f;
            p.Init(this, i, member, name, i < roster.Colors.Length ? roster.Colors[i] : Color.white, i == 0, puppet, characterPrefab, unchecked(Seed + member * 3301 + 5));
            var hit = new GameObject("Diana"); hit.transform.SetParent(go.transform, false);
            var cap = hit.AddComponent<CapsuleCollider>(); cap.isTrigger = true; cap.center = Vector3.up * .82f; cap.height = 1.7f; cap.radius = .42f;
            Players.Add(p); if (i == 0) Human = p;
            if (!puppet && (i != 0 || AutoHuman) && !PartyLink.IsRemoteHuman(i)) { botSlots.Add(i); p.BotControlled = true; bots[i] = go.AddComponent<FrancoBot>(); bots[i].Init(this, p); }
        }
        // Everybody snipes once, in the same order on every computer.
        order.AddRange(Enumerable.Range(0, count).OrderBy(s => Players[s].Member));
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .78f, .95f); cam.farClipPlane = 250f;
        gameObject.AddComponent<FrancoHUD>().Director = this;
        Sfx.Music(true);
        if (PartyLink.Active) { Net = gameObject.AddComponent<FrancoNet>(); Net.Init(this); }
    }

    void OnDestroy() { Time.timeScale = 1f; Sfx.Release(); }

    public static Vector3 StartPos(int member, int count)
    {
        float x = (member - (count - 1) * .5f) * 2.4f;
        return new Vector3(x, .1f, StartZ);
    }
    public static Vector3 GoalCenter => new Vector3(0, 0, GoalZ);

    // ------------------------------------------------------------------ world

    void BuildWorld()
    {
        var root = new GameObject("Campo").transform;
        var grass = EscapeKit.Paint(new Color(.45f, .72f, .35f), .2f); var grass2 = EscapeKit.Paint(new Color(.4f, .66f, .31f), .2f);
        EscapeKit.Block(root, "Suelo", new Vector3(0, -.5f, 0), new Vector3(HalfWidth * 2f + 2f, 1f, 64f), grass, .05f, true);
        for (int i = 0; i < 12; i++) EscapeKit.Block(root, "Franja", new Vector3(0, .005f, -27f + i * 5f), new Vector3(HalfWidth * 2f, .01f, 2.5f), grass2, .005f, false);
        var fence = EscapeKit.Paint(new Color(.85f, .7f, .45f), .3f);
        foreach (var x in new[] { -HalfWidth - .6f, HalfWidth + .6f }) EscapeKit.Block(root, "Valla", new Vector3(x, 1f, 0), new Vector3(.4f, 2f, 64f), fence, .1f, true);
        EscapeKit.Block(root, "Valla de salida", new Vector3(0, 1f, -31.5f), new Vector3(HalfWidth * 2f + 2f, 2f, .4f), fence, .1f, true);
        // Start line and goal circle.
        EscapeKit.Block(root, "Salida", new Vector3(0, .02f, StartZ + 1.6f), new Vector3(HalfWidth * 2f, .02f, .35f), EscapeKit.Paint(Color.white), .01f, false);
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Meta", GoalCenter + Vector3.up * .02f, new Vector3(GoalR * 2f, .02f, GoalR * 2f), EscapeKit.Glow(new Color(1f, .25f, .2f), .8f), false);
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Meta centro", GoalCenter + Vector3.up * .04f, new Vector3(GoalR * 1.1f, .02f, GoalR * 1.1f), EscapeKit.Glow(new Color(1f, .9f, .9f), .6f), false);
        EscapeKit.Text(root, "¡BOOM!", GoalCenter + new Vector3(0, .1f, -GoalR - .6f), new Vector3(90f, 0, 0), .12f, new Color(1f, .3f, .25f));
        // The sniper tower.
        var wood = EscapeKit.Paint(new Color(.55f, .38f, .25f), .25f); var dark = EscapeKit.Paint(new Color(.3f, .22f, .16f), .2f);
        foreach (var dx in new[] { -1.6f, 1.6f }) foreach (var dz in new[] { -1.4f, 1.4f })
            EscapeKit.Block(root, "Pata", new Vector3(dx, 5f, 31f + dz), new Vector3(.45f, 10f, .45f), dark, .05f, true);
        EscapeKit.Block(root, "Plataforma", new Vector3(0, 10.1f, 31f), new Vector3(4.4f, .4f, 4f), wood, .08f, true);
        EscapeKit.Block(root, "Barandilla", new Vector3(0, 10.8f, 29.2f), new Vector3(4.4f, 1f, .2f), wood, .05f, false);
        EscapeKit.Block(root, "Tejado", new Vector3(0, 13.8f, 31f), new Vector3(5f, .3f, 4.6f), EscapeKit.Paint(new Color(.75f, .2f, .2f), .3f), .1f, false);
        foreach (var dx in new[] { -2f, 2f }) EscapeKit.Block(root, "Poste", new Vector3(dx, 12.3f, 31f), new Vector3(.2f, 3f, .2f), dark, .03f, false);
        for (int i = 0; i < 9; i++) EscapeKit.Block(root, "Peldaño", new Vector3(0, 1f + i * 1.05f, 33.15f), new Vector3(1.2f, .12f, .12f), dark, .02f, false);
        EscapeKit.Block(root, "Muro del fondo", new Vector3(0, 3f, 35f), new Vector3(HalfWidth * 2f + 2f, 6f, .6f), EscapeKit.Paint(new Color(.6f, .58f, .55f), .2f), .1f, true);
        EscapeKit.Block(root, "Lateral meta izq", new Vector3(-8f, .8f, 29f), new Vector3(10f, 1.6f, .5f), EscapeKit.Paint(new Color(.6f, .58f, .55f), .2f), .1f, true);
        EscapeKit.Block(root, "Lateral meta der", new Vector3(8f, .8f, 29f), new Vector3(10f, 1.6f, .5f), EscapeKit.Paint(new Color(.6f, .58f, .55f), .2f), .1f, true);
        sniperStand = new GameObject("Puesto del francotirador").transform; sniperStand.SetParent(root, false);
        sniperStand.SetPositionAndRotation(new Vector3(0, 10.3f, 29.75f), Quaternion.LookRotation(Vector3.back));
        // Cover from the seed: crates, walls and barrels in rows, never on the start or the goal.
        var rng = new System.Random(Seed);
        var crate = EscapeKit.Paint(new Color(.75f, .55f, .3f), .25f); var stone = EscapeKit.Paint(new Color(.62f, .62f, .66f), .2f); var barrel = EscapeKit.Paint(new Color(.35f, .45f, .65f), .4f);
        for (float z = -18f; z <= 18.5f; z += 4.6f)
        {
            int n = 3 + rng.Next(3);
            var used = new List<float>();
            for (int i = 0; i < n; i++)
            {
                float x = 0;
                for (int tries = 0; tries < 12; tries++) { x = -HalfWidth + 2f + (float)rng.NextDouble() * (HalfWidth * 2f - 4f); if (used.All(u => Mathf.Abs(u - x) > 4f)) break; }
                used.Add(x);
                float zz = z + ((float)rng.NextDouble() - .5f) * 1.6f;
                int kind = rng.Next(4);
                Vector3 size; Material m; string name;
                if (kind == 0) { size = new Vector3(1.7f, 1.75f, 1.7f); m = crate; name = "Caja"; }
                else if (kind == 1) { size = new Vector3(3.4f, 1.9f, .7f); m = stone; name = "Muro"; }
                else if (kind == 2) { size = new Vector3(2.4f, 1.15f, .8f); m = stone; name = "Muro bajo"; }
                else { size = new Vector3(1.2f, 1.6f, 1.2f); m = barrel; name = "Barril"; }
                var at = new Vector3(x, size.y * .5f, zz);
                if (kind == 3) EscapeKit.Shape(PrimitiveType.Cylinder, root, name, at, new Vector3(size.x, size.y * .5f, size.z), m, true);
                else
                {
                    EscapeKit.Block(root, name, at, size, m, .1f, true);
                    if (kind == 0) { EscapeKit.Block(root, "Tabla", at + new Vector3(0, 0, -size.z * .5f - .01f), new Vector3(size.x * .9f, .18f, .03f), dark, .01f, false, new Vector3(0, 0, 45f)); }
                }
                Covers.Add(new Bounds(at, size));
            }
        }
        // Trees and hills outside the field.
        var leaf = EscapeKit.Paint(new Color(.3f, .6f, .3f), .2f); var trunk = EscapeKit.Paint(new Color(.45f, .3f, .2f), .2f);
        for (int i = 0; i < 18; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f; float z = -30f + (i / 2) * 7.5f; float x = side * (HalfWidth + 4f + (i * 37 % 5));
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Tronco", new Vector3(x, 1.2f, z), new Vector3(.5f, 1.2f, .5f), trunk, false);
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Copa", new Vector3(x, 3.6f, z), new Vector3(3f, 3.2f, 3f), leaf, false);
        }
        var sun = new GameObject("Sol").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.15f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(50f, -30f, 0);
        // Laser sight.
        laser = new GameObject("Láser").AddComponent<LineRenderer>(); laser.positionCount = 2; laser.widthMultiplier = .07f; laser.numCapVertices = 2;
        laser.material = EscapeKit.Glow(new Color(1f, .05f, .05f), 4f); laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laserDot = EscapeKit.Shape(PrimitiveType.Sphere, root, "Punto rojo", Vector3.zero, Vector3.one * .28f, EscapeKit.Glow(new Color(1f, .15f, .1f), 3f), false).transform;
    }

    // ------------------------------------------------------------------ loop

    void Update()
    {
        var k = Keyboard.current;
        if (k != null && k.rKey.wasPressedThisFrame && State == Phase.Finished && !MultiverseParty.InMatch) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        if (!IsClient) HostLoop(); else if (State != Phase.Waiting && State != Phase.Countdown && State != Phase.Finished) Elapsed += Time.deltaTime;
        Present();
        OwnerRules();
        if (MySniper && (State == Phase.Playing || State == Phase.Intro)) { if (BotSniper) BotAim(); else SniperInput(); }
        UpdateLaser();
        if (Time.time > bigUntil) BigText = "";
    }

    float endAt;
    void HostLoop()
    {
        switch (State)
        {
            case Phase.Waiting: if (Net == null || PartyLink.AllReady) { State = Phase.Countdown; Countdown = CountdownSeconds; } break;
            case Phase.Countdown:
                float before = Countdown; Countdown -= Time.deltaTime;
                if (Mathf.CeilToInt(before) != Mathf.CeilToInt(Countdown) && Countdown > 0f && Countdown <= 3f) Sfx.UI("beep", .7f);
                if (Countdown <= 0f) { Countdown = 0f; Elapsed = 0f; NextRound(); }
                break;
            case Phase.Intro:
                Elapsed += Time.deltaTime;
                if (Elapsed >= RoundStart + IntroSeconds) { State = Phase.Playing; Dirty = true; }
                break;
            case Phase.Playing:
                Elapsed += Time.deltaTime;
                bool open = false; for (int s = 0; s < Status.Length; s++) if (Status[s] == 0) open = true;
                if (!open || RoundLeft <= 0f) { State = Phase.RoundEnd; endAt = Elapsed; Dirty = true; Net?.SendWorld(); }
                break;
            case Phase.RoundEnd:
                Elapsed += Time.deltaTime;
                if (Elapsed >= endAt + EndSeconds) { if (Round >= Rounds) Finish(); else NextRound(); }
                break;
        }
    }

    void NextRound()
    {
        Round++; RoundStart = Elapsed;
        for (int s = 0; s < Status.Length; s++) Status[s] = s == SniperSlot ? 3 : 0;
        State = Phase.Intro; Dirty = true; Net?.SendWorld();
    }

    /// <summary>A new round on this computer: runners back to the start, aim reset, the sniper on the tower.</summary>
    void OnRoundShown()
    {
        int count = Players.Count;
        foreach (var p in Players)
        {
            if (p.Slot == SniperSlot) { if (!p.Out) p.SetOut(); continue; }
            if (p.Puppet) { if (p.Out) p.Revive(StartPos(p.Member, count)); continue; }
            if (p.Out) p.Revive(StartPos(p.Member, count)); else p.Teleport(StartPos(p.Member, count));
            p.transform.rotation = Quaternion.identity;
        }
        foreach (var b in bots.Values) b.NewRound();
        AimYaw = 0f; AimPitch = 22f; Zoom = false; NextShot = 0f; botTarget = -1;
        ShowSniperBody();
        snap = true;
        var sn = SniperSlot >= 0 ? Players[SniperSlot] : null;
        if (sn != null)
        {
            Big(IAmSniper ? "¡ERES EL FRANCOTIRADOR!" : "RONDA " + Round + " · " + sn.DisplayName.ToUpperInvariant() + " ES EL FRANCOTIRADOR", IAmSniper ? new Color(1f, .45f, .35f) : sn.Color, IntroSeconds);
            FeedLine("Ronda " + Round + ": " + sn.DisplayName + " apunta desde la torre");
        }
        Sfx.UI("round", .8f);
    }

    void ShowSniperBody()
    {
        if (sniperBodyFor == SniperSlot) return;
        if (sniperBody != null) Destroy(sniperBody);
        sniperBodyFor = SniperSlot; if (SniperSlot < 0) return;
        var p = Players[SniperSlot];
        sniperBody = new GameObject("Francotirador " + p.DisplayName);
        sniperBody.transform.SetParent(sniperStand, false);
        PartyCharacter.Spawn(characterPrefab, sniperBody.transform, 1.6f, p.Member, p.Color, unchecked(Seed + p.Member * 3301 + 5));
        EscapeKit.Block(sniperBody.transform, "Rifle", new Vector3(.25f, 1.15f, .6f), new Vector3(.12f, .14f, 1.5f), EscapeKit.Paint(new Color(.15f, .15f, .18f), .6f), .02f, false);
        EscapeKit.Block(sniperBody.transform, "Mira", new Vector3(.25f, 1.3f, .45f), new Vector3(.1f, .12f, .5f), EscapeKit.Paint(new Color(.1f, .1f, .1f), .8f), .02f, false);
        var tag = PartyCharacter.Tag(sniperBody.transform, "Nombre", 2.3f, .045f, p.Color); tag.text = p.DisplayName;
    }

    /// <summary>This computer's runners: goal reached = boom; fell off = back to the start.</summary>
    void OwnerRules()
    {
        if (State != Phase.Playing) return;
        foreach (var p in Players)
        {
            if (p.Puppet || p.Out || Status[p.Slot] != 0) continue;
            var d = p.transform.position - GoalCenter; d.y = 0;
            if (d.magnitude < GoalR && p.transform.position.y < 2f) { OwnerBoom(p); continue; }
            if (p.transform.position.y < -6f) p.Teleport(StartPos(p.Member, Players.Count));
        }
    }

    void OwnerBoom(PartyMover p)
    {
        BoomFx(p.transform.position); p.SetOut();
        if (IsClient) Net?.SendBoom(p.Member, Round); else HostBoom(p.Slot);
    }

    public void HostBoom(int slot)
    {
        if (State != Phase.Playing || slot < 0 || slot >= Status.Length || Status[slot] != 0) return;
        Status[slot] = 2; Points[slot] += BoomPoints; Booms[slot]++; Dirty = true;
        FeedLine("¡BOOM! " + Players[slot].DisplayName + " llega a la torre (+" + BoomPoints + ")");
        if (Players[slot].Puppet || !Players[slot].Out) { BoomFx(Players[slot].transform.position); Players[slot].SetOut(); }
    }

    public void BoomFx(Vector3 at)
    {
        Sfx.UI("boom", 1f); trauma = Mathf.Max(trauma, .5f);
        MultiverseFX.Burst(at + Vector3.up, new Color(1f, .55f, .15f), 40, 10); MultiverseFX.Rainbow(at + Vector3.up * 1.5f, 25, 7);
        SurvivalKit.Puff(at + Vector3.up, new Color(.35f, .3f, .3f), 8, .8f); MultiverseFX.Ring(at + Vector3.up * .2f, 4f, new Color(1f, .6f, .2f), .5f);
    }

    public void HostHit(int sniper, int target)
    {
        if (State != Phase.Playing || target < 0 || target >= Status.Length || Status[target] != 0 || sniper != SniperSlot) return;
        Status[target] = 1; Points[sniper] += KillPoints; Kills[sniper]++; Dirty = true;
        FeedLine(Players[sniper].DisplayName + " abate a " + Players[target].DisplayName + " (+" + KillPoints + ")");
        HitFx(Players[target]);
    }

    void HitFx(PartyMover p)
    {
        if (p.Out) return;
        MultiverseFX.Burst(p.transform.position + Vector3.up, p.Color, 22, 6); SurvivalKit.Puff(p.transform.position + Vector3.up, Color.white, 5, .5f);
        Sfx.UI("hit", p.IsHuman ? 1f : .7f); p.SetOut();
        if (p.IsHuman && p == Human) Big("¡TE HAN DADO! Mira a los demás", new Color(1f, .45f, .4f), 2f);
    }

    /// <summary>Makes every mover match the round status (also hides the ones the host says are down).</summary>
    void Present()
    {
        if (Round != shownRound && Round >= 1) { shownRound = Round; OnRoundShown(); }
        if (State != shownPhase)
        {
            if (State == Phase.Playing && shownPhase != Phase.Playing) { Sfx.UI("go", .9f); if (!IAmSniper) Big("¡CORRE A LA TORRE!", new Color(1f, .85f, .4f), 1.4f); else Big("¡DISPARA!", new Color(1f, .4f, .35f), 1.2f); }
            if (State == Phase.RoundEnd && shownPhase != Phase.RoundEnd) { Sfx.UI("end", .8f); Big("FIN DE LA RONDA " + Round, Color.white, 2f); }
            shownPhase = State;
        }
        if (Round < 1) return;
        for (int s = 0; s < Players.Count; s++)
        {
            var p = Players[s];
            if (Status[s] == 1 && !p.Out) HitFx(p);
            else if (Status[s] == 2 && !p.Out) { BoomFx(p.transform.position); p.SetOut(); }
            else if (Status[s] == 3 && !p.Out) p.SetOut();
        }
    }

    // ------------------------------------------------------------------ sniper

    void SniperInput()
    {
        if (Paused || PartyPauseMenu.IsOpen) return;
        var m = Mouse.current; var k = Keyboard.current; var g = Gamepad.current;
        Zoom = (m != null && m.rightButton.isPressed) || (k != null && (k.leftShiftKey.isPressed || k.zKey.isPressed)) || (g != null && g.leftTrigger.isPressed);
        float f = Zoom ? .28f : 1f;
        Vector2 d = Vector2.zero;
        if (m != null) d += m.delta.ReadValue() * .09f * MultiverseSettings.Sensitivity;
        if (g != null) d += g.rightStick.ReadValue() * 110f * Time.unscaledDeltaTime;
        if (k != null) d += new Vector2((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0),
                                        (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0)) * 70f * Time.unscaledDeltaTime;
        AimYaw = Mathf.Clamp(AimYaw + d.x * f, -50f, 50f); AimPitch = Mathf.Clamp(AimPitch - d.y * f, 2f, 72f);
        bool fire = (m != null && m.leftButton.wasPressedThisFrame) || (k != null && k.spaceKey.wasPressedThisFrame) || (g != null && (g.rightTrigger.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame));
        if (fire && State == Phase.Playing) Fire();
    }

    public Vector3 AimDir => Quaternion.Euler(AimPitch, 180f + AimYaw, 0) * Vector3.forward;

    void Fire()
    {
        if (Elapsed < NextShot) { Sfx.UI("empty", .5f); return; }
        NextShot = Elapsed + Cooldown;
        Vector3 end = Eye + AimDir * 120f; int target = -1;
        var hits = Physics.RaycastAll(Eye, AimDir, 120f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance);
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(sniperStand)) continue;
            var mover = h.collider.GetComponentInParent<PartyMover>();
            if (mover != null) { if (mover.Out || mover.Slot == SniperSlot) continue; target = Status[mover.Slot] == 0 ? mover.Slot : -1; end = h.point; break; }
            if (h.collider.isTrigger) continue;
            end = h.point; break;
        }
        ShotFx(Eye, end);
        if (IsClient) Net?.SendShot(Players[SniperSlot].Member, Round, end, target >= 0 ? Players[target].Member : -1);
        else { Net?.SendShotFx(Eye, end); if (target >= 0) HostHit(SniperSlot, target); }
    }

    public void ShotFx(Vector3 from, Vector3 to)
    {
        Sfx.UI("shot", 1f);
        var lr = new GameObject("Disparo").AddComponent<LineRenderer>(); lr.positionCount = 2; lr.SetPosition(0, from + Vector3.down * .2f); lr.SetPosition(1, to);
        lr.widthMultiplier = .09f; lr.material = EscapeKit.Glow(new Color(1f, .95f, .6f), 3f); lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(lr.gameObject, .12f);
        SurvivalKit.Puff(to, new Color(.85f, .8f, .7f), 3, .25f);
        if (IAmSniper) trauma = Mathf.Max(trauma, .35f);
    }

    /// <summary>Bot sniper (host): pick a visible runner (nearest to the goal), track it with some lag and noise, fire when settled.</summary>
    void BotAim()
    {
        if (State != Phase.Playing) return;
        float skill = MultiverseSettings.BotSkill(.35f + (float)new System.Random(unchecked(Seed + SniperSlot * 131)).NextDouble() * .55f);
        if (Time.time >= botThinkAt || botTarget < 0 || Status[botTarget] != 0 || !Visible(Players[botTarget]))
        {
            botThinkAt = Time.time + Random.Range(.6f, 1.4f);
            var cand = Players.Where(p => Status[p.Slot] == 0 && !p.Out && Visible(p)).OrderBy(p => (p.transform.position - GoalCenter).sqrMagnitude).ToList();
            int pick = cand.Count == 0 ? -1 : cand[Random.value < .7f ? 0 : Random.Range(0, cand.Count)].Slot;
            if (pick != botTarget) { botTarget = pick; botSettled = 0f; }
        }
        if (botTarget < 0) { AimYaw = Mathf.MoveTowards(AimYaw, Mathf.Sin(Time.time * .7f) * 25f, 20f * Time.deltaTime); return; }
        var t = Players[botTarget]; var aimAt = t.transform.position + Vector3.up * .9f + t.Velocity * Mathf.Lerp(0f, .25f, skill);
        var dir = (aimAt - Eye).normalized;
        float wantYaw = Mathf.DeltaAngle(180f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg), wantPitch = -Mathf.Asin(dir.y) * Mathf.Rad2Deg;
        float noise = Mathf.Lerp(3.4f, 1.05f, skill);
        wantYaw += (Mathf.PerlinNoise(Time.time * 1.3f, 1f) - .5f) * 2f * noise; wantPitch += (Mathf.PerlinNoise(2f, Time.time * 1.3f) - .5f) * 2f * noise;
        float speed = Mathf.Lerp(20f, 58f, skill) / MultiverseSettings.BotDelay;
        AimYaw = Mathf.MoveTowards(AimYaw, wantYaw, speed * Time.deltaTime); AimPitch = Mathf.MoveTowards(AimPitch, wantPitch, speed * Time.deltaTime);
        Zoom = true;
        float err = Mathf.Abs(Mathf.DeltaAngle(AimYaw, wantYaw)) + Mathf.Abs(AimPitch - wantPitch);
        botSettled = err < 2.5f ? botSettled + Time.deltaTime : 0f;
        if (botSettled > Mathf.Lerp(1.4f, .6f, skill) * MultiverseSettings.BotDelay && Elapsed >= NextShot) { Fire(); botSettled = 0f; }
    }

    public bool Visible(PartyMover p)
    {
        var to = p.transform.position + Vector3.up * 1.1f; var dir = to - Eye;
        foreach (var h in Physics.RaycastAll(Eye, dir.normalized, dir.magnitude - .3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(sniperStand) || h.collider.GetComponentInParent<PartyMover>() != null) continue;
            if (h.collider.name.StartsWith("Plataforma") || h.collider.name.StartsWith("Pata")) continue;
            return false;
        }
        return true;
    }

    void UpdateLaser()
    {
        bool on = State == Phase.Playing || State == Phase.Intro;
        laser.enabled = on && !IAmSniper; laserDot.gameObject.SetActive(on);
        if (!on) return;
        Vector3 end = Eye + AimDir * 120f;
        foreach (var h in Physics.RaycastAll(Eye, AimDir, 120f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
        {
            if (h.collider.transform.IsChildOf(sniperStand)) continue;
            if (h.collider.name.StartsWith("Plataforma") || h.collider.name.StartsWith("Pata")) continue;
            end = h.point; break;
        }
        laser.SetPosition(0, Eye + Vector3.down * .25f); laser.SetPosition(1, end);
        laserDot.position = end; laserDot.localScale = Vector3.one * (IAmSniper ? .12f : .3f);
    }

    // ------------------------------------------------------------------ camera

    bool cursorLocked;
    void LateUpdate()
    {
        if (cam == null) return;
        bool sniping = IAmSniper && (State == Phase.Playing || State == Phase.Intro);
        if (sniping != cursorLocked || (sniping && PartyPauseMenu.IsOpen))
        {
            cursorLocked = sniping && !PartyPauseMenu.IsOpen && !(MobileControls.Instance != null && MobileControls.Instance.Showing);
            Cursor.lockState = cursorLocked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !cursorLocked;
            cursorLocked = sniping;
        }
        if (sniperBody != null && sniperBody.activeSelf == sniping) sniperBody.SetActive(!sniping);   // the local sniper does not see its own head
        if (sniping)
        {
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, Zoom ? 15f : 55f, Time.deltaTime * 12f);
            var pos = Eye; if (trauma > 0f) { pos += Random.insideUnitSphere * trauma * trauma * .15f; trauma = Mathf.Max(0, trauma - Time.deltaTime * 3f); }
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(AimDir));
            snap = true; return;
        }
        cam.fieldOfView = 55f;
        Vector3 focus; float dist = 9f, height = 5.5f;
        var h = Human;
        if (State == Phase.Finished && WinnerSlot >= 0) { focus = sniperStand.position + Vector3.down * 9f; dist = 22f; height = 10f; }
        else if (h != null && !h.Out && Status != null && Round >= 1 && Status[h.Slot] == 0) { focus = h.transform.position; Watching = null; }
        else if (Round >= 1 && (State == Phase.Playing || State == Phase.Intro))
        {
            var alive = Players.FindAll(p => !p.Out && Status[p.Slot] == 0);
            Watching = alive.Count > 0 ? alive[PartySpectate.Pick(alive.Count)] : null;
            if (PartySpectate.Overview) Watching = null;
            focus = Watching != null ? Watching.transform.position : new Vector3(0, 0, 0); if (Watching == null) { dist = 34f; height = 24f; }
        }
        else { focus = new Vector3(0, 0, -6f); dist = 26f; height = 16f; }
        camFocus = snap ? focus : Vector3.Lerp(camFocus, focus, Time.deltaTime * 6f); snap = false;
        var p2 = camFocus + new Vector3(0, height, -dist);
        if (trauma > 0f) { p2 += Random.insideUnitSphere * trauma * trauma * .4f; trauma = Mathf.Max(0, trauma - Time.deltaTime * 2f); }
        cam.transform.SetPositionAndRotation(p2, Quaternion.LookRotation(camFocus + Vector3.forward * 6f + Vector3.up * 1f - p2));
    }

    // ------------------------------------------------------------------ end

    void Finish()
    {
        if (State == Phase.Finished) return;
        var best = Ranking().FirstOrDefault();
        State = Phase.Finished; WinnerSlot = best != null ? best.Slot : -1;
        Result = best != null ? "¡" + best.DisplayName.ToUpperInvariant() + " GANA EL DUELO!" : "SIN GANADOR";
        Celebrate(); Dirty = true; Net?.SendWorld();
        PartyRank.Report(Ranking(), p => p.Slot, (a, b) => Points[a.Slot] == Points[b.Slot] && Booms[a.Slot] == Booms[b.Slot], Players.Count);
        PartyLink.Finish(WinnerSlot);
    }

    void Celebrate()
    {
        laser.enabled = false;
        if (WinnerSlot >= 0 && WinnerSlot < Players.Count)
        {
            var w = Players[WinnerSlot];
            w.Revive(GoalCenter + Vector3.back * 5f); w.Celebrating = true; MultiverseFX.Rainbow(w.transform.position + Vector3.up * 2f, 50, 8);
            w.transform.rotation = Quaternion.LookRotation(Vector3.back);
        }
        if (sniperBody != null) Destroy(sniperBody);
        Sfx.UI(WinnerSlot == 0 ? "win" : "lose", .9f); Sfx.FadeMusic(.15f); Paused = false;
    }

    public List<PartyMover> Ranking() => Players.OrderByDescending(p => Points[p.Slot]).ThenByDescending(p => Booms[p.Slot]).ThenBy(p => p.Slot == WinnerSlot ? 0 : 1).ToList();

    void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    void FeedLine(string t) { if (Feed.Count > 0 && Feed[0] == t) return; Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }

    // ------------------------------------------------------------------ client

    public void ApplyWorld(Phase phase, float countdown, float elapsed, int round, float roundStart, int[] status, int[] points, int[] kills, int[] booms, int winner, string result)
    {
        if (State == Phase.Finished) return;
        if (phase == Phase.Countdown && Mathf.CeilToInt(Countdown) != Mathf.CeilToInt(countdown) && countdown > 0f && countdown <= 3f) Sfx.UI("beep", .7f);
        Countdown = countdown;
        if (phase != Phase.Waiting && phase != Phase.Countdown)
        {
            if (State == Phase.Waiting || State == Phase.Countdown) Elapsed = elapsed;
            float diff = elapsed - Elapsed; Elapsed = Mathf.Abs(diff) > .4f ? elapsed : Elapsed + diff * .2f;
        }
        Round = round; RoundStart = roundStart;
        for (int s = 0; s < Players.Count; s++)
        {
            // A runner this computer moves only goes from 0 to "down" by the host's word; a boom it reported stays.
            if (status[s] == 0 && Status[s] == 2 && !Players[s].Puppet && round == shownRound && phase == Phase.Playing) continue;
            Status[s] = status[s]; Points[s] = points[s]; Kills[s] = kills[s]; Booms[s] = booms[s];
        }
        if (phase == Phase.Finished) { State = Phase.Finished; WinnerSlot = winner; Result = result; Celebrate(); PartyLink.Finish(-1); return; }
        State = phase;
    }

    public void ApplyAim(float yaw, float pitch, bool zoom) { if (MySniper) return; AimYaw = yaw; AimPitch = pitch; Zoom = zoom; }

    public void Quit()
    {
        Paused = false;
        if (MultiverseParty.InMatch) MultiverseParty.Instance.LeaveToMenu();
        else if (Application.CanStreamedLevelBeLoaded("MundoDeInicio")) SceneManager.LoadScene("MundoDeInicio");
    }
}

/// <summary>Bot runner: hops from cover to cover towards the tower, waits behind each one, dashes across the open.</summary>
public sealed class FrancoBot : MonoBehaviour
{
    FrancoDirector d; PartyMover p; Vector3 goal; float waitUntil, stuckSince; Vector3 lastPos; float skill; bool final;

    public void Init(FrancoDirector director, PartyMover mover) { d = director; p = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .55f); NewRound(); }

    public void NewRound() { final = false; waitUntil = Time.time + Random.Range(0f, .8f); goal = p.transform.position; Pick(); }

    void Pick()
    {
        var at = p.transform.position;
        if (at.z > 15f || final) { final = true; goal = FrancoDirector.GoalCenter + new Vector3(Random.Range(-1.2f, 1.2f), 0, Random.Range(-1.2f, 1.2f)); return; }
        var options = d.Covers.Where(c => c.center.z > at.z + 2.5f && c.center.z < at.z + 10f && Mathf.Abs(c.center.x - at.x) < 9f).OrderBy(c => Mathf.Abs(c.center.x - at.x) + Random.value * 4f).ToList();
        if (options.Count == 0) { goal = new Vector3(at.x * .8f, 0, at.z + 6f); return; }
        var cov = options[0];
        goal = new Vector3(cov.center.x + Random.Range(-.3f, .3f) * cov.size.x, 0, cov.min.z - .8f);
        stuckSince = Time.time; lastPos = at;
    }

    void Update()
    {
        if (d == null || p == null || p.Out || d.State != FrancoDirector.Phase.Playing) { if (p != null) p.InMove = Vector3.zero; return; }
        var at = p.transform.position; var to = goal - at; to.y = 0;
        if (Time.time < waitUntil) { p.InMove = Vector3.zero; return; }
        if (to.magnitude < .7f)
        {
            if (final) { p.InMove = to.normalized; return; }
            // Wait longer when the laser is close.
            bool watched = (d.AimDir.y < 0 && Vector3.Distance(LaserGround(), at) < 6f);
            waitUntil = Time.time + Random.Range(.15f, .8f) * (watched ? 1.8f : 1f) * Mathf.Lerp(1.3f, .7f, skill);
            Pick(); return;
        }
        p.InMove = to.normalized;
        if (Random.value < Time.deltaTime * Mathf.Lerp(.3f, 1.2f, skill)) p.InDash = true;
        if (Random.value < Time.deltaTime * .25f) p.InJump = true;
        if ((at - lastPos).magnitude > .5f) { lastPos = at; stuckSince = Time.time; }
        else if (Time.time - stuckSince > 1.6f) { goal = at + new Vector3(Random.Range(-4f, 4f), 0, 2f); stuckSince = Time.time; p.InJump = true; }
    }

    Vector3 LaserGround()
    {
        var dir = d.AimDir; if (dir.y >= -.01f) return new Vector3(0, -99f, 0);
        float t = -FrancoDirector.Eye.y / dir.y; return FrancoDirector.Eye + dir * t;
    }
}
