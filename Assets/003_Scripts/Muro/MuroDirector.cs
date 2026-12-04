using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// MURO LOCO (2026-11-21) · 2–6 jugadores sobre una plataforma cuadrada flotando en el vacío. Desde los lados llegan
/// paredes con huecos con forma de figura (puerta, persona, casa, estrella, corazón…): colócate justo en el hueco y
/// quédate quieto, porque si la pared te pilla te arrastra y te tira al vacío. Cada vez más rápidas, con huecos más
/// estrechos y, al final, dos paredes a la vez. Gana el último en pie.
/// Las paredes salen de la semilla y del reloj del anfitrión; cada ordenador empuja a sus jugadores y avisa si caen.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class MuroDirector : MonoBehaviour, IMoverHost
{
    public const float CountdownSeconds = 4f, Half = 7f, StartDist = 12f, Thick = .8f, Radius = .35f, FallY = -6f, MaxSeconds = 180f;
    public const int Cols = 16, Rows = 4;
    public static readonly PartySfx Sfx = new PartySfx("MuroAudio");

    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    public static bool AutoHuman;

    public enum Phase { Waiting, Countdown, Playing, Finished }
    public Phase State { get; private set; } = Phase.Waiting;
    public float Countdown { get; private set; } = CountdownSeconds;
    public float Elapsed { get; private set; }
    public readonly List<PartyMover> Players = new();
    public readonly List<int> OutOrder = new();
    public PartyMover Human { get; private set; }
    public MuroNet Net { get; private set; }
    public bool IsClient => Net != null && PartyLink.IsClient;
    public int Seed { get; private set; }
    public string Result { get; private set; } = "";
    public int WinnerSlot { get; private set; } = -1;
    public string BigText { get; private set; } = ""; public Color BigColor { get; private set; } = Color.white; float bigUntil;
    public readonly List<string> Feed = new();
    public string WaitingText => Net != null ? PartyLink.WaitingText : "";
    bool paused;
    public bool Paused { get => paused; set { paused = value; if (Net == null) Time.timeScale = value ? 0f : 1f; } }
    public bool CanMove => State == Phase.Playing;
    public bool InputFree => !Paused && CanMove && Human != null && !Human.Out;
    public float CameraYaw => 0f;
    public bool Dirty { get; set; }
    public int AliveCount => Players.Count(p => !p.Out);
    public PartyMover Watching { get; private set; }
    public int WallsPassed { get; private set; }

    // ------------------------------------------------------------------ walls
    static readonly string[][] Figures =
    {
        new[] { "oo", "oo", "oo", ".." },                 // puerta (rows top → bottom: row 3, 2, 1, 0) — see Mask()
        new[] { ".o.", "ooo", ".o.", ".o." },             // persona
        new[] { ".o.", "ooo", "ooo", "ooo" },             // casa
        new[] { "ooo", ".o.", ".o.", ".o." },             // T
        new[] { "o..", "o..", "ooo", "ooo" },             // bota
        new[] { "o.o", "ooo", "ooo", ".o." },             // corazón
        new[] { "o.o", ".o.", "ooo", "o.o" },             // estrella (pies separados: 2 huecos de 1)
        new[] { "oooo", "oooo", "o..o", "o..o" },         // mesa (dos patas de 1)
        new[] { ".", "o", "o", "o" },                     // rendija
        new[] { "o.", "oo", "oo", "oo" },                 // bandera
    };
    static readonly string[] FigureNames = { "PUERTA", "PERSONA", "CASA", "T", "BOTA", "CORAZÓN", "ESTRELLA", "MESA", "RENDIJA", "BANDERA" };

    public sealed class Wall
    {
        public int Index, Dir; public float Start, Speed; public bool[,] Hole = new bool[Cols, Rows]; public string Name; public Color Color;
        public Transform T; public GameObject Guide; public bool Passed;
        public Vector3 Travel => Dir switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.forward, _ => Vector3.back };
        public Vector3 Lateral => Dir < 2 ? Vector3.forward : Vector3.right;
        public float S(float t) => -StartDist + Speed * (t - Start);
        public float End => Start + StartDist * 2f / Speed;
        public bool Stand(int c) => c >= 0 && c < Cols && Hole[c, 0] && Hole[c, 1];
    }
    public readonly List<Wall> Walls = new();

    Camera cam; Vector3 focus; bool snap = true; float trauma, finishAt = -1f; Transform root;

    void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        var roster = MultiverseParty.CurrentRoster();
        Seed = PartyLink.Active ? unchecked(PartyLink.Seed * 2687 + PartyLink.Round * 23) : Random.Range(1, 999999);
        RenderSettings.ambientLight = new Color(.5f, .5f, .62f); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.25f, .2f, .45f); RenderSettings.fogStartDistance = 35f; RenderSettings.fogEndDistance = 90f;
        BuildWorld();
        int count = Mathf.Clamp(roster.Count, 2, MultiverseParty.MaxSize);
        PlanWalls(count);
        for (int i = 0; i < count; i++)
        {
            int member = PartyLink.Active ? PartyLink.MemberOfSlot(i) : (i < roster.Members.Length ? roster.Members[i] : i);
            string name = i < roster.Names.Length ? roster.Names[i] : "Jugador " + (i + 1);
            var go = new GameObject(name, typeof(CharacterController));
            float a = (member / (float)count * 360f + 45f) * Mathf.Deg2Rad;
            var at = new Vector3(Mathf.Cos(a) * 3f, .1f, Mathf.Sin(a) * 3f);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-new Vector3(at.x, 0, at.z)));
            var p = go.AddComponent<PartyMover>(); bool puppet = PartyLink.IsPuppet(i);
            p.Speed = 5.6f; p.DashSpeed = 11f; p.DashCooldown = 2.4f;
            p.Init(this, i, member, name, i < roster.Colors.Length ? roster.Colors[i] : Color.white, i == 0, puppet, characterPrefab, unchecked(Seed + member * 3301 + 5));
            Players.Add(p); if (i == 0) Human = p;
            if (!puppet && (i != 0 || AutoHuman) && !PartyLink.IsRemoteHuman(i)) { var b = go.AddComponent<MuroBot>(); b.Init(this, p); p.BotControlled = true; }
        }
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.25f, .2f, .45f); cam.fieldOfView = 50f; cam.farClipPlane = 200f;
        gameObject.AddComponent<MuroHUD>().Director = this;
        Sfx.Music(true);
        if (PartyLink.Active) { Net = gameObject.AddComponent<MuroNet>(); Net.Init(this); }
    }

    void OnDestroy() { Time.timeScale = 1f; Sfx.Release(); }

    void BuildWorld()
    {
        root = new GameObject("Plataforma en el vacío").transform;
        var a = EscapeKit.Paint(new Color(.95f, .95f, 1f), .4f); var b = EscapeKit.Paint(new Color(.82f, .84f, .95f), .4f);
        EscapeKit.Block(root, "Plataforma", new Vector3(0, -.5f, 0), new Vector3(Half * 2f, 1f, Half * 2f), a, .12f, true);
        for (int x = 0; x < 14; x++) for (int z = 0; z < 14; z++) if ((x + z) % 2 == 0)
            EscapeKit.Block(root, "Baldosa", new Vector3(-6.5f + x, .005f, -6.5f + z), new Vector3(.98f, .01f, .98f), b, .005f, false);
        EscapeKit.Block(root, "Base", new Vector3(0, -2.2f, 0), new Vector3(10f, 2.4f, 10f), EscapeKit.Paint(new Color(.45f, .4f, .65f), .3f), .3f, false);
        EscapeKit.Shape(PrimitiveType.Sphere, root, "Roca", new Vector3(0, -4.6f, 0), new Vector3(8f, 4f, 8f), EscapeKit.Paint(new Color(.38f, .33f, .55f), .2f), false);
        // Floating islands far away for depth.
        for (int i = 0; i < 10; i++)
        {
            float ang = i * 36f * Mathf.Deg2Rad, r = 32f + (i % 3) * 8f;
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Isla", new Vector3(Mathf.Cos(ang) * r, -6f + (i % 4) * 3f, Mathf.Sin(ang) * r), new Vector3(5f, 2.5f, 5f), EscapeKit.Paint(new Color(.5f, .45f, .75f), .2f), false);
        }
        // 2026-11-25 · Decorado: borde brillante bajo la plataforma, faros en las esquinas (fuera del paso de las
        // paredes), estrellas alrededor y cristales colgando de la roca.
        var rimMat = EscapeKit.Glow(new Color(.55f, .45f, 1f), 1.3f);
        for (int s = 0; s < 4; s++)
        {
            var dir = Quaternion.Euler(0, s * 90f, 0);
            EscapeKit.Block(root, "Borde brillante", dir * new Vector3(0, -.95f, Half + .02f), new Vector3(Half * 2f, .12f, .08f), rimMat, .02f, false).transform.rotation = dir;
        }
        Color[] beacon = { new Color(1f, .45f, .6f), new Color(.4f, .8f, 1f), new Color(1f, .85f, .35f), new Color(.5f, 1f, .6f) };
        for (int s = 0; s < 4; s++)
        {
            var c = new Vector3((s % 2 == 0 ? -1 : 1) * (Half + 3.2f), -1.5f, (s < 2 ? -1 : 1) * (Half + 3.2f));
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Islote del faro", c + Vector3.down * .6f, new Vector3(2.6f, 1.4f, 2.6f), EscapeKit.Paint(new Color(.42f, .37f, .62f), .2f), false);
            PartyDecor.Pole(root, c, 3.4f, beacon[s]);
            EscapeKit.PointLight(root, c + Vector3.up * 3.6f, beacon[s], 7f, 1.2f);
        }
        var crystal = EscapeKit.Glow(new Color(.7f, .55f, 1f), 1f);
        for (int k = 0; k < 9; k++)
        {
            float ca = k * 40f * Mathf.Deg2Rad, cr = 2f + (k % 3) * 1.1f;
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Cristal", new Vector3(Mathf.Cos(ca) * cr, -6.8f - (k % 2) * .8f, Mathf.Sin(ca) * cr), new Vector3(.45f, 1.1f + (k % 3) * .4f, .45f), crystal, false);
        }
        PartyDecor.Floaters(root, 60, Vector3.zero, 40f, -10f, 6f, new[] { Color.white, new Color(.75f, .7f, 1f), new Color(1f, .9f, .6f) }, .22f, 1.3f, false);
        var sun = new GameObject("Sol").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(55f, 25f, 0);
    }

    void PlanWalls(int players)
    {
        var rng = new System.Random(Seed);
        float t = 2.5f; int i = 0; int lastDir = -1;
        while (t < MaxSeconds + 20f)
        {
            float k = Mathf.Clamp01(t / 85f);   // 2026-11-25: se pone difícil antes (antes 120 s)
            var w = MakeWall(rng, i, t, k, players, ref lastDir);
            Walls.Add(w);
            // Late game: sometimes a second wall at the same time from a perpendicular side.
            if (k > .3f && rng.NextDouble() < .35f + k * .3f) { Walls.Add(MakeWall(rng, ++i, t + (float)rng.NextDouble() * .8f, k, players, ref lastDir, perpendicular: w.Dir)); }   // 2026-11-25: paredes dobles antes y más a menudo
            t += Mathf.Lerp(6.2f, 3.3f, k) + (float)rng.NextDouble() * 1.0f + StartDist * 2f / w.Speed * .35f;
            i++;
        }
    }

    Wall MakeWall(System.Random rng, int index, float start, float k, int players, ref int lastDir, int perpendicular = -1)
    {
        var w = new Wall { Index = index, Start = start, Speed = Mathf.Lerp(4f, 8.4f, k) + (float)rng.NextDouble() * .7f };   // 2026-11-25: más rápidas
        if (perpendicular >= 0) w.Dir = perpendicular < 2 ? 2 + rng.Next(2) : rng.Next(2);
        else { do w.Dir = rng.Next(4); while (w.Dir == lastDir && rng.NextDouble() < .6); lastDir = w.Dir; }
        // Holes: wide figures early, narrow ones later; always at least one gap.
        int holes = k < .15f ? 3 : k < .45f ? 2 + rng.Next(2) : 1 + rng.Next(2);   // 2026-11-25: menos huecos antes
        int[] early = { 0, 2, 4, 9 }, all = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
        var names = new List<string>(); var used = new bool[Cols];
        for (int h = 0; h < holes; h++)
        {
            int f = k < .18f ? early[rng.Next(early.Length)] : all[rng.Next(all.Length)];
            var fig = Figures[f]; int width = fig[0].Length;
            int c0 = -1;
            for (int tries = 0; tries < 20 && c0 < 0; tries++)
            {
                int c = 1 + rng.Next(Cols - 2 - width + 1);
                bool free = true; for (int x = c - 1; x <= c + width; x++) if (x >= 0 && x < Cols && used[x]) free = false;
                if (free) c0 = c;
            }
            if (c0 < 0) continue;
            for (int x = 0; x < width; x++)
            {
                used[c0 + x] = true;
                for (int r = 0; r < Rows; r++) if (fig[Rows - 1 - r][x] == 'o') w.Hole[c0 + x, r] = true;
            }
            names.Add(FigureNames[f]);
        }
        if (names.Count == 0) { for (int r = 0; r < 3; r++) { w.Hole[7, r] = w.Hole[8, r] = true; } names.Add("PUERTA"); }
        w.Name = string.Join(" · ", names.Distinct());
        w.Color = Color.HSVToRGB((float)rng.NextDouble(), .55f, 1f);
        return w;
    }

    void SpawnWall(Wall w)
    {
        w.T = new GameObject("Pared " + w.Index + " · " + w.Name).transform; w.T.SetParent(root, false);
        w.T.rotation = Quaternion.LookRotation(w.Travel);
        var mat = EscapeKit.Paint(w.Color, .45f); var rim = EscapeKit.Glow(Color.Lerp(w.Color, Color.white, .5f), 1.2f);
        // Local space: x = lateral (cells), y = up, z = travel. Merge solid cells of each row into runs.
        for (int r = 0; r < Rows; r++)
        {
            int c = 0;
            while (c < Cols)
            {
                if (w.Hole[c, r]) { c++; continue; }
                int c1 = c; while (c1 + 1 < Cols && !w.Hole[c1 + 1, r]) c1++;
                float x0 = -Cols * .5f + c, x1 = -Cols * .5f + c1 + 1;
                var blk = EscapeKit.Block(w.T, "Bloque", new Vector3((x0 + x1) * .5f, r + .5f, 0), new Vector3(x1 - x0, 1f, Thick), mat, .06f, false);
                c = c1 + 1;
            }
            for (int x = 0; x < Cols; x++) if (w.Hole[x, r] && (r == Rows - 1 || !w.Hole[x, r + 1]))
                EscapeKit.Block(w.T, "Borde", new Vector3(-Cols * .5f + x + .5f, r + 1f, -Thick * .5f - .02f), new Vector3(1f, .08f, .05f), rim, .01f, false);
        }
        // Lateral mapping: the wall's local +x must match Lateral for the hole test.
        if (Vector3.Dot(w.T.right, w.Lateral) < 0f) w.T.localScale = new Vector3(-1f, 1f, 1f);
        // Guides on the floor: the standing gaps, in the wall's colour.
        w.Guide = new GameObject("Guía").gameObject; w.Guide.transform.SetParent(root, false);
        var gm = EscapeKit.Glow(w.Color, .8f);
        for (int x = 0; x < Cols; x++)
            if (w.Stand(x))
            {
                float lat = -Cols * .5f + x + .5f;
                if (Mathf.Abs(lat) > Half) continue;
                var p = w.Lateral * lat + Vector3.up * .02f;
                var size = w.Dir < 2 ? new Vector3(Half * 2f, .02f, .9f) : new Vector3(.9f, .02f, Half * 2f);
                EscapeKit.Block(w.Guide.transform, "Hueco", p, size, gm, .005f, false);
            }
        Sfx.UI("wall", .7f);
    }

    /// <summary>Is the lateral span [lat − r, lat + r] fully inside standing gaps?</summary>
    public static bool Safe(Wall w, float lat, float r)
    {
        int c0 = Mathf.FloorToInt(lat - r + Cols * .5f), c1 = Mathf.FloorToInt(lat + r + Cols * .5f);
        for (int c = c0; c <= c1; c++) if (!w.Stand(c)) return false;
        return true;
    }

    public IEnumerable<Wall> Active() { foreach (var w in Walls) if (Elapsed >= w.Start - 2.5f && Elapsed <= w.End + .5f) yield return w; }

    // ------------------------------------------------------------------ loop

    void Update()
    {
        var k = Keyboard.current;
        if (k != null && k.rKey.wasPressedThisFrame && State == Phase.Finished && !MultiverseParty.InMatch) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        if (!IsClient)
        {
            switch (State)
            {
                case Phase.Waiting: if (Net == null || PartyLink.AllReady) { State = Phase.Countdown; Countdown = CountdownSeconds; } break;
                case Phase.Countdown:
                    float before = Countdown; Countdown -= Time.deltaTime;
                    if (Mathf.CeilToInt(before) != Mathf.CeilToInt(Countdown) && Countdown > 0f && Countdown <= 3f) Sfx.UI("beep", .7f);
                    if (Countdown <= 0f) { Countdown = 0f; State = Phase.Playing; Elapsed = 0f; GoFx(); Dirty = true; }
                    break;
                case Phase.Playing:
                    Elapsed += Time.deltaTime;
                    if (finishAt < 0f && (AliveCount <= (Players.Count > 1 ? 1 : 0) || Elapsed >= MaxSeconds)) finishAt = Elapsed + (Elapsed >= MaxSeconds ? 0f : 1.2f);
                    if (finishAt >= 0f && Elapsed >= finishAt) Finish();
                    break;
            }
        }
        else if (State == Phase.Playing) Elapsed += Time.deltaTime;
        if (State == Phase.Playing || State == Phase.Finished) MoveWalls();
        if (State == Phase.Playing) OwnerRules();
        if (Time.time > bigUntil) BigText = "";
    }

    void GoFx() { Sfx.UI("go", .9f); Big("¡PONTE EN EL HUECO!", new Color(1f, .85f, .4f), 1.8f); }

    void MoveWalls()
    {
        foreach (var w in Walls)
        {
            bool on = Elapsed >= w.Start - 2.5f && Elapsed <= w.End + .5f;
            if (on && w.T == null) { SpawnWall(w); Big("¡" + w.Name + "!", w.Color, 1.4f); }
            if (w.T == null) continue;
            if (!on) { Destroy(w.T.gameObject); Destroy(w.Guide); w.T = null; continue; }
            w.T.position = w.Travel * Mathf.Max(-StartDist - 6f, w.S(Elapsed));
            if (Elapsed < w.Start) w.T.position = w.Travel * (-StartDist - (w.Start - Elapsed) * 2f);
            if (!w.Passed && w.S(Elapsed) > Half + 1f) { w.Passed = true; WallsPassed++; if (Human != null && !Human.Out) Sfx.UI("pass", .6f); }
            if (w.Guide != null) w.Guide.SetActive(w.S(Elapsed) < Half);
        }
    }

    /// <summary>This computer's players: the walls push whoever is not in a gap; falling = out.</summary>
    void OwnerRules()
    {
        if (finishAt >= 0f) return;   // the winner is decided: no more pushing
        foreach (var p in Players)
        {
            if (p.Puppet || p.Out) continue;
            var pos = p.transform.position;
            foreach (var w in Active())
            {
                if (Elapsed < w.Start) continue;
                float s = w.S(Elapsed), u = Vector3.Dot(pos, w.Travel), lat = Vector3.Dot(pos, w.Lateral);
                if (pos.y > Rows - .3f) continue;
                if (u + Radius > s - Thick * .5f && u - Radius < s + Thick * .5f && !Safe(w, lat, Radius * .8f))
                {
                    float push = s + Thick * .5f + Radius + .02f - u;
                    if (push > 0f) { p.Nudge(w.Travel * push); pos = p.transform.position; if (!p.Stunned) { p.ShowStun(.25f); if (p.IsHuman) { Sfx.UI("push", .6f); trauma = Mathf.Max(trauma, .25f); } } }
                }
            }
            if (pos.y < FallY) OwnerOut(p);
        }
    }

    void OwnerOut(PartyMover p)
    {
        p.SetOut();
        if (IsClient) { Net?.SendOut(p.Member); OutFx(p); return; }
        HostOut(p.Slot);
    }

    public void HostOut(int slot)
    {
        if (OutOrder.Contains(slot)) return;
        OutOrder.Add(slot); OutFx(Players[slot]);
        if (!Players[slot].Out) Players[slot].SetOut();
        Dirty = true;
    }

    public void OutFx(PartyMover p)
    {
        Sfx.UI("fall", p.IsHuman ? 1f : .5f);
        MultiverseFX.Burst(p.transform.position + Vector3.up, p.Color, 20, 6);
        string line = p.DisplayName + " cae al vacío";
        if (!Feed.Contains(line)) FeedLine(line);
        if (p.IsHuman) Big("¡AL VACÍO! Mira cómo acaban los demás", new Color(1f, .5f, .4f), 2.2f);
    }

    void Finish()
    {
        if (State == Phase.Finished) return;
        var r = Ranking();
        WinnerSlot = r.Count > 0 ? r[0].Slot : -1;
        State = Phase.Finished;
        Result = WinnerSlot >= 0 ? "¡" + Players[WinnerSlot].DisplayName.ToUpperInvariant() + " ES EL ÚLTIMO EN PIE!" : "SIN GANADOR";
        Celebrate(); Dirty = true; Net?.SendWorld();
        PartyRank.Report(Ranking(), p => p.Slot, (a, b) => !a.Out && !b.Out, Players.Count);
        PartyLink.Finish(WinnerSlot);
    }

    void Celebrate()
    {
        if (WinnerSlot >= 0 && WinnerSlot < Players.Count && !Players[WinnerSlot].Out) { Players[WinnerSlot].Celebrating = true; MultiverseFX.Rainbow(Players[WinnerSlot].transform.position + Vector3.up * 2f, 40, 8); }
        Sfx.UI(WinnerSlot == 0 ? "win" : "lose", .9f); Sfx.FadeMusic(.15f); Paused = false;
    }

    /// <summary>Alive first (closest to the centre), then the eliminated, last out first.</summary>
    public List<PartyMover> Ranking()
    {
        var list = Players.Where(p => !p.Out).OrderBy(p => p.Slot == WinnerSlot ? 0 : 1).ThenBy(p => new Vector2(p.transform.position.x, p.transform.position.z).magnitude).ToList();
        for (int i = OutOrder.Count - 1; i >= 0; i--) if (!list.Contains(Players[OutOrder[i]])) list.Add(Players[OutOrder[i]]);
        foreach (var p in Players) if (!list.Contains(p)) list.Add(p);
        return list;
    }

    /// <summary>The wall that will reach this point first (for the HUD arrow and the bots).</summary>
    public Wall Next(Vector3 pos, out float eta)
    {
        Wall best = null; eta = 999f;
        foreach (var w in Walls)
        {
            if (w.Passed || Elapsed > w.End) continue;
            float u = Vector3.Dot(pos, w.Travel), s = w.S(Elapsed);
            if (s > u + Radius + Thick) continue;
            float t = (u - Radius - Thick * .5f - s) / w.Speed;
            if (Elapsed < w.Start) t = (w.Start - Elapsed) + (u + StartDist) / w.Speed;
            if (t < eta) { eta = t; best = w; }
            if (w.Start > Elapsed + 12f) break;
        }
        return best;
    }

    void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    void FeedLine(string t) { Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }

    void LateUpdate()
    {
        if (cam == null) return;
        Vector3 want; float dist = 21f;
        var h = Human;
        if (State == Phase.Finished && WinnerSlot >= 0 && WinnerSlot < Players.Count) { want = Players[WinnerSlot].transform.position; dist = 12f; }
        else if (h != null && h.Out && State == Phase.Playing)
        {
            var alive = Players.FindAll(p => !p.Out);
            Watching = alive.Count > 0 ? alive[PartySpectate.Pick(alive.Count)] : null;
            if (PartySpectate.Overview) Watching = null;
            want = Watching != null ? Vector3.Lerp(Vector3.zero, Watching.transform.position, .5f) : Vector3.zero;
        }
        else { want = h != null && State == Phase.Playing ? Vector3.Lerp(Vector3.zero, h.transform.position, .35f) : Vector3.zero; Watching = null; }
        want.y = 0f;
        focus = snap ? want : Vector3.Lerp(focus, want, Time.deltaTime * 3f); snap = false;
        var rot = Quaternion.Euler(47f, 0, 0);
        var pos = focus + Vector3.up * .5f - rot * Vector3.forward * dist;
        if (trauma > 0f) { pos += Random.insideUnitSphere * trauma * trauma * .3f; trauma = Mathf.Max(0, trauma - Time.deltaTime * 2f); }
        cam.transform.SetPositionAndRotation(pos, rot);
    }

    // ------------------------------------------------------------------ client

    public void ApplyWorld(Phase phase, float countdown, float elapsed, List<int> outSlots, int winner, string result)
    {
        if (State == Phase.Finished) return;
        if (phase == Phase.Countdown && Mathf.CeilToInt(Countdown) != Mathf.CeilToInt(countdown) && countdown > 0f && countdown <= 3f) Sfx.UI("beep", .7f);
        if (phase == Phase.Playing && State != Phase.Playing) { GoFx(); Elapsed = elapsed; }
        Countdown = countdown;
        if (phase == Phase.Playing) { float diff = elapsed - Elapsed; Elapsed = Mathf.Abs(diff) > .4f ? elapsed : Elapsed + diff * .25f; }
        foreach (var s in outSlots) if (!OutOrder.Contains(s)) { OutOrder.Add(s); if (Players[s].Puppet) OutFx(Players[s]); if (!Players[s].Out) Players[s].SetOut(); }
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

/// <summary>Bot for Muro Loco: when a wall is coming, walks to the nearest free gap and stays there.</summary>
public sealed class MuroBot : MonoBehaviour
{
    MuroDirector d; PartyMover p; float skill, decideAt; MuroDirector.Wall target; float targetLat, err;

    public void Init(MuroDirector director, PartyMover mover) { d = director; p = mover; skill = MultiverseSettings.BotSkill(.4f + Random.value * .55f); }

    void Update()
    {
        if (d == null || p == null || p.Out || d.State != MuroDirector.Phase.Playing) { if (p != null) p.InMove = Vector3.zero; return; }
        var pos = p.transform.position;
        var w = d.Next(pos, out float eta);
        float react = Mathf.Lerp(2.6f, 5.5f, skill) / MultiverseSettings.BotDelay;
        if (w == null || eta > react)
        {
            // Nothing close: drift back towards the middle.
            var home = new Vector3(0, 0, 0) - pos; home.y = 0;
            p.InMove = home.magnitude > 2f ? home.normalized * .6f : Vector3.zero; target = null; return;
        }
        if (w != target || Time.time > decideAt)
        {
            target = w; decideAt = Time.time + Random.Range(.6f, 1.1f);
            float lat = Vector3.Dot(pos, w.Lateral), best = 99f; targetLat = lat;
            for (int c = 0; c < MuroDirector.Cols; c++)
            {
                if (!w.Stand(c)) continue;
                float cl = -MuroDirector.Cols * .5f + c + .5f; if (Mathf.Abs(cl) > MuroDirector.Half - .4f) continue;
                // Prefer the middle of wide gaps; avoid gaps others already fill.
                bool wide = w.Stand(c - 1) && w.Stand(c + 1);
                int crowd = d.Players.Count(o => o != p && !o.Out && Mathf.Abs(Vector3.Dot(o.transform.position, w.Lateral) - cl) < .7f);
                float score = Mathf.Abs(cl - lat) + (wide ? -.6f : .3f) + crowd * 1.6f;
                if (score < best) { best = score; targetLat = cl; }
            }
            err = Random.Range(-1f, 1f) * Mathf.Lerp(.45f, .05f, skill);
        }
        float latNow = Vector3.Dot(pos, w.Lateral), u = Vector3.Dot(pos, w.Travel);
        float dl = targetLat + err - latNow;
        // Stay well inside the platform along the travel axis (the wall pushes you that way).
        float du = Mathf.Clamp(-1.5f - u, -1f, 1f) * .5f;
        var move = w.Lateral * Mathf.Clamp(dl * 2f, -1f, 1f) + w.Travel * du;
        p.InMove = Mathf.Abs(dl) < .12f ? w.Travel * du * .3f : Vector3.ClampMagnitude(move, 1f);
    }
}
