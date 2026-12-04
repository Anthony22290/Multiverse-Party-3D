using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// PARKOUR LOCO (2026-11-25) · 2–6 jugadores. Carrera de obstáculos en el cielo, siempre hacia delante (+Z):
/// piedras con huecos, barra giratoria, vigas estrechas, escaleras, plataformas que se mueven, camas elásticas,
/// péndulos y la meta. Si caes vuelves al último punto de control. Gana el primero en la meta; el resto por orden
/// de llegada y, si no llegan, por lo lejos que estén. 2 minutos como mucho.
/// Por ahora solo sin conexión (en partidas en línea no sale en la votación).
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class ParkourDirector : MonoBehaviour, IMoverHost
{
    public const float CountdownSeconds = 4f, MaxSeconds = 120f, FallY = -12f, AfterFirst = 25f;
    public static readonly PartySfx Sfx = new PartySfx("GravedadAudio");

    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    public static bool AutoHuman;

    public enum Phase { Waiting, Countdown, Playing, Finished }
    public Phase State { get; private set; } = Phase.Waiting;
    public float Countdown { get; private set; } = CountdownSeconds;
    public float Elapsed { get; private set; }
    public float TimeLeft => Mathf.Max(0f, (firstAt >= 0f ? Mathf.Min(MaxSeconds, firstAt + AfterFirst) : MaxSeconds) - Elapsed);
    public readonly List<PartyMover> Players = new();
    public readonly List<int> FinishOrder = new();
    public PartyMover Human { get; private set; }
    public int Seed { get; private set; }
    public string Result { get; private set; } = "";
    public int WinnerSlot { get; private set; } = -1;
    public string BigText { get; private set; } = ""; public Color BigColor { get; private set; } = Color.white; float bigUntil;
    public readonly List<string> Feed = new();
    public bool CanMove => State == Phase.Playing;
    bool paused;
    public bool Paused { get => paused; set { paused = value; Time.timeScale = value ? 0f : 1f; } }
    public bool InputFree => !Paused && CanMove && Human != null && !Finished(Human);
    public float CameraYaw => 0f;
    public float FinishZ { get; private set; }

    /// <summary>Puntos de control (posición de reaparición) en orden.</summary>
    public readonly List<Vector3> Checkpoints = new();
    /// <summary>Camino para los bots: puntos a los que ir y si hay que saltar para llegar.</summary>
    public readonly List<(Vector3 at, bool jump)> Path = new();
    int[] lastCheckpoint; float firstAt = -1f;
    Camera cam; Vector3 camPos; bool snap = true; float trauma;
    Transform root;

    sealed class Mover { public Transform T; public Vector3 A, B; public float Speed, Phase; public Vector3 Last; public Collider Col; }
    readonly List<Mover> movers = new();
    sealed class Spinner { public Transform T; public float Speed; public float Reach; public float Height; }
    readonly List<Spinner> spinners = new();
    sealed class Pendulum { public Transform Pivot; public float Amp, Speed, Phase, Length; public Transform Ball; }
    readonly List<Pendulum> pendulums = new();
    readonly List<Collider> pads = new();
    readonly Dictionary<PartyMover, float> hitCooldown = new();

    public bool Finished(PartyMover p) => FinishOrder.Contains(p.Slot);
    public float Progress(PartyMover p) => Finished(p) ? 1f + (10 - FinishOrder.IndexOf(p.Slot)) : Mathf.Clamp01(p.transform.position.z / FinishZ);

    void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        var roster = MultiverseParty.CurrentRoster();
        Seed = Random.Range(1, 999999);
        RenderSettings.ambientLight = new Color(.66f, .7f, .78f); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.6f, .82f, 1f); RenderSettings.fogStartDistance = 50f; RenderSettings.fogEndDistance = 140f;
        BuildCourse();
        int count = Mathf.Clamp(roster.Count, 2, MultiverseParty.MaxSize);
        lastCheckpoint = new int[count];
        for (int i = 0; i < count; i++)
        {
            int member = i < roster.Members.Length ? roster.Members[i] : i;
            string name = i < roster.Names.Length ? roster.Names[i] : "Jugador " + (i + 1);
            var go = new GameObject(name, typeof(CharacterController));
            go.transform.SetPositionAndRotation(StartSpot(i, count), Quaternion.identity);
            var p = go.AddComponent<PartyMover>();
            p.Speed = 7f; p.JumpSpeed = 8.2f; p.Gravity = 22f; p.DashSpeed = 13f; p.DashCooldown = 2.6f;
            p.Init(this, i, member, name, i < roster.Colors.Length ? roster.Colors[i] : Color.white, i == 0, false, characterPrefab, unchecked(Seed + member * 3301 + 5));
            Players.Add(p); if (i == 0) Human = p;
            if (i != 0 || AutoHuman) { go.AddComponent<ParkourBot>().Init(this, p); p.BotControlled = true; }
        }
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .8f, 1f); cam.fieldOfView = 55f; cam.farClipPlane = 260f;
        gameObject.AddComponent<ParkourHUD>().Director = this;
        Sfx.Music(true);
    }

    void OnDestroy() { Time.timeScale = 1f; Sfx.Release(); }

    Vector3 StartSpot(int i, int count) => new Vector3((i - (count - 1) * .5f) * 1.6f, .3f, 1.5f);

    // ------------------------------------------------------------------ course

    Material M(Color c, float s = .2f) => EscapeKit.Paint(c, s);
    GameObject Box(string name, Vector3 center, Vector3 size, Material m, bool solid = true) => EscapeKit.Block(root, name, center, size, m, .08f, solid);

    void BuildCourse()
    {
        root = new GameObject("Circuito de parkour").transform;
        var rnd = new System.Random(4);
        var stone = M(new Color(.95f, .93f, .88f)); var stone2 = M(new Color(.82f, .88f, 1f));
        var pink = M(new Color(1f, .55f, .7f)); var yellow = M(new Color(1f, .85f, .35f)); var green = M(new Color(.5f, .9f, .55f));
        var blue = M(new Color(.4f, .7f, 1f)); var red = M(new Color(1f, .4f, .4f)); var purple = M(new Color(.75f, .55f, 1f));
        float z = 0f, y = 0f;
        void Check(Vector3 p) { Checkpoints.Add(p + Vector3.up * .4f); }
        void Way(Vector3 p, bool jump = false) => Path.Add((p, jump));

        // 1 · Salida.
        Box("Salida", new Vector3(0, -.5f, 3f), new Vector3(12f, 1f, 10f), stone);
        EscapeKit.Block(root, "Línea de salida", new Vector3(0, .02f, 5.2f), new Vector3(12f, .04f, .4f), M(Color.white), .01f, false);
        Check(new Vector3(0, 0, 3f)); z = 8f;
        Way(new Vector3(0, 0, 7.5f));

        // 2 · Piedras con huecos (tres carriles).
        for (int k = 0; k < 6; k++)
        {
            z += 2.6f + (float)rnd.NextDouble() * .6f;
            for (int lane = -1; lane <= 1; lane++)
            {
                float x = lane * 3.6f + ((float)rnd.NextDouble() - .5f) * 1.2f;
                Box("Piedra", new Vector3(x, y - .4f, z), new Vector3(2.2f, .8f, 2.2f), (k + lane) % 2 == 0 ? pink : yellow);
                if (lane == 0) Way(new Vector3(x, y, z), true);
            }
            z += 1.1f;
        }
        z += 3f;
        Box("Descanso 1", new Vector3(0, y - .5f, z + 2f), new Vector3(10f, 1f, 5f), stone2); Check(new Vector3(0, y, z + 2f)); Way(new Vector3(0, y, z + .5f), true); Way(new Vector3(0, y, z + 3.5f));
        z += 5f;

        // 3 · Barra giratoria sobre una plataforma redonda.
        z += 7f;
        PartyDecor.Disc(root, "Plato giratorio", new Vector3(0, y - .5f, z), 13f, 1f, blue);
        var bar = new GameObject("Barra").transform; bar.SetParent(root, false); bar.position = new Vector3(0, y, z);
        EscapeKit.Shape(PrimitiveType.Cylinder, bar, "Eje", new Vector3(0, .8f, 0), new Vector3(.8f, .8f, .8f), red, false);
        EscapeKit.Block(bar, "Brazo", new Vector3(0, .55f, 0), new Vector3(12f, .4f, .4f), red, .05f, false);
        spinners.Add(new Spinner { T = bar, Speed = 70f, Reach = 6f, Height = .55f });
        Box("Puente a la barra", new Vector3(0, y - .5f, z - 7.5f), new Vector3(3f, 1f, 3f), stone2);
        Way(new Vector3(0, y, z - 4f)); Way(new Vector3(-3.5f, y, z)); Way(new Vector3(0, y, z + 5f));
        Box("Puente desde la barra", new Vector3(0, y - .5f, z + 7.5f), new Vector3(3f, 1f, 3f), stone2);
        z += 9f;
        Check(new Vector3(0, y, z)); Way(new Vector3(0, y, z));

        // 4 · Vigas estrechas en zigzag.
        float bx = 0f;
        for (int k = 0; k < 4; k++)
        {
            float nx = k % 2 == 0 ? 3f : -3f; Vector3 a = new Vector3(bx, y, z), b = new Vector3(nx, y, z + 6f);
            var beam = Box("Viga", (a + b) * .5f + Vector3.down * .2f, new Vector3(.9f, .4f, Vector3.Distance(a, b) + .6f), purple);
            beam.transform.rotation = Quaternion.LookRotation(b - a);
            Box("Apoyo", b + Vector3.down * .3f, new Vector3(1.8f, .6f, 1.8f), yellow);
            Way(b); bx = nx; z += 6f;
        }
        z += 3f;
        Box("Descanso 2", new Vector3(0, y - .5f, z), new Vector3(10f, 1f, 5f), stone2); Way(new Vector3(0, y, z - 1f), true); Check(new Vector3(0, y, z));
        z += 2.5f;

        // 5 · Escalera de bloques.
        for (int k = 0; k < 5; k++)
        {
            z += 2.4f; y += .9f;
            Box("Escalón", new Vector3((k % 2 == 0 ? -1 : 1) * 1.2f, y - .5f, z), new Vector3(3f, 1f, 2.2f), k % 2 == 0 ? green : pink);
            Way(new Vector3((k % 2 == 0 ? -1 : 1) * 1.2f, y, z), true);
        }
        z += 3f;
        Box("Mirador", new Vector3(0, y - .5f, z), new Vector3(8f, 1f, 4f), stone2); Way(new Vector3(0, y, z)); Check(new Vector3(0, y, z));
        z += 2f;

        // 6 · Plataformas que se mueven de lado sobre el vacío.
        for (int k = 0; k < 3; k++)
        {
            z += 4.2f;
            var go = Box("Plataforma móvil", new Vector3(0, y - .4f, z), new Vector3(3.2f, .8f, 3f), k % 2 == 0 ? yellow : blue);
            movers.Add(new Mover { T = go.transform, A = new Vector3(-4f, y - .4f, z), B = new Vector3(4f, y - .4f, z), Speed = .45f + k * .1f, Phase = k * 1.7f, Col = go.GetComponent<Collider>() });
            Way(new Vector3(0, y, z), true);
        }
        z += 4.5f;
        Box("Descanso 3", new Vector3(0, y - .5f, z + 1.5f), new Vector3(10f, 1f, 5f), stone2); Way(new Vector3(0, y, z + .5f), true); Check(new Vector3(0, y, z + 1.5f));
        z += 4f;

        // 7 · Camas elásticas hasta una plataforma alta.
        for (int k = 0; k < 2; k++)
        {
            z += 5f;
            Box("Base cama", new Vector3(0, y - .6f, z), new Vector3(3f, .8f, 3f), stone);
            var pad = EscapeKit.Block(root, "Cama elástica", new Vector3(0, y - .15f, z), new Vector3(2.6f, .15f, 2.6f), EscapeKit.Glow(new Color(.4f, 1f, .6f), 1f), .03f, true);
            pads.Add(pad.GetComponent<Collider>());
            Way(new Vector3(0, y, z), true);
        }
        z += 7f; y += 3f;
        Box("Plataforma alta", new Vector3(0, y - .5f, z), new Vector3(9f, 1f, 6f), stone2); Way(new Vector3(0, y, z)); Check(new Vector3(0, y, z));
        z += 3f;

        // 8 · Pasillo de péndulos.
        Box("Pasillo de péndulos", new Vector3(0, y - .5f, z + 9f), new Vector3(4.5f, 1f, 18f), stone);
        for (int k = 0; k < 4; k++)
        {
            float pz = z + 2.5f + k * 4.2f;
            var pivot = new GameObject("Péndulo").transform; pivot.SetParent(root, false); pivot.position = new Vector3(0, y + 6f, pz);
            EscapeKit.Shape(PrimitiveType.Cylinder, pivot, "Cuerda", new Vector3(0, -2.6f, 0), new Vector3(.12f, 2.6f, .12f), M(new Color(.4f, .3f, .25f)), false);
            var ball = EscapeKit.Shape(PrimitiveType.Sphere, pivot, "Bola", new Vector3(0, -5.3f, 0), Vector3.one * 1.6f, red, false).transform;
            pendulums.Add(new Pendulum { Pivot = pivot, Amp = 60f, Speed = 1.6f + k * .15f, Phase = k * 1.3f, Length = 5.3f, Ball = ball });
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Poste", new Vector3(-2.6f, y + 3f, pz), new Vector3(.25f, 3f, .25f), M(new Color(.9f, .9f, .95f)), false);
            EscapeKit.Shape(PrimitiveType.Cylinder, root, "Poste", new Vector3(2.6f, y + 3f, pz), new Vector3(.25f, 3f, .25f), M(new Color(.9f, .9f, .95f)), false);
            EscapeKit.Block(root, "Viga del péndulo", new Vector3(0, y + 6f, pz), new Vector3(5.4f, .3f, .3f), M(new Color(.9f, .9f, .95f)), .03f, false);
        }
        Way(new Vector3(0, y, z + 9f)); Way(new Vector3(0, y, z + 17f));
        z += 18f;

        // 9 · Último salto y meta.
        z += 3.2f;
        Box("Último salto", new Vector3(0, y - .5f, z), new Vector3(2.2f, 1f, 2.2f), pink); Way(new Vector3(0, y, z), true);
        z += 4.2f;
        Box("Meta", new Vector3(0, y - .5f, z + 4f), new Vector3(12f, 1f, 10f), stone); Way(new Vector3(0, y, z + 1f), true); Way(new Vector3(0, y, z + 4f));
        FinishZ = z + 1f;
        var arch = M(new Color(1f, .8f, .3f), .4f);
        EscapeKit.Block(root, "Arco meta", new Vector3(-5.5f, y + 2f, FinishZ), new Vector3(.6f, 4f, .6f), arch, .05f, false);
        EscapeKit.Block(root, "Arco meta", new Vector3(5.5f, y + 2f, FinishZ), new Vector3(.6f, 4f, .6f), arch, .05f, false);
        EscapeKit.Block(root, "Arco meta", new Vector3(0, y + 4.2f, FinishZ), new Vector3(11.6f, .6f, .6f), arch, .05f, false);
        for (int i = 0; i < 12; i++) EscapeKit.Block(root, "Cuadro", new Vector3(-5.25f + i * .95f, y + .02f, FinishZ), new Vector3(.95f, .04f, .5f), M(i % 2 == 0 ? Color.white : new Color(.15f, .15f, .2f)), .01f, false);
        var sign = EscapeKit.Text(root, "META", new Vector3(0, y + 4.25f, FinishZ - .35f), Vector3.zero, .12f, new Color(.2f, .12f, .05f));
        sign.transform.rotation = Quaternion.identity;

        // Decorado: nubes, islas y chispas.
        var cloud = M(new Color(.97f, .98f, 1f), .05f);
        for (int i = 0; i < 40; i++)
        {
            float cz = -10f + i * (FinishZ + 30f) / 40f; float cx = (i % 2 == 0 ? -1 : 1) * (14f + (i * 37 % 17));
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Nube", new Vector3(cx, -8f - (i % 4) * 2f + (i % 3) * 4f, cz), new Vector3(8f + i % 4 * 2f, 2f, 6f), cloud, false);
        }
        for (int i = 0; i < 16; i++)
        {
            float iz = i * FinishZ / 15f; float ix = (i % 2 == 0 ? -1 : 1) * (22f + (i * 13 % 9));
            EscapeKit.Shape(PrimitiveType.Sphere, root, "Isla", new Vector3(ix, -3f + (i % 3) * 3f, iz), new Vector3(5f, 2.4f, 5f), M(new Color(.5f, .8f, .45f), .1f), false);
            PartyDecor.Tree(root, new Vector3(ix, -3f + (i % 3) * 3f + 1f, iz), 1f, rnd);
        }
        PartyDecor.Floaters(root, 40, new Vector3(0, 0, FinishZ * .5f), FinishZ * .6f, -4f, 12f, PartyDecor.Party, .25f, 1.1f, false);
        var sun = new GameObject("Sol").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(50f, -30f, 0);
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
                if (Countdown <= 0f) { Countdown = 0f; State = Phase.Playing; Elapsed = 0f; Sfx.UI("go", .9f); Big("¡A CORRER!", new Color(1f, .85f, .4f)); }
                break;
            case Phase.Playing:
                Elapsed += Time.deltaTime;
                Rules();
                if (TimeLeft <= 0f || FinishOrder.Count >= Players.Count) Finish();
                break;
        }
        AnimateObstacles();
        if (Time.time > bigUntil) BigText = "";
    }

    void AnimateObstacles()
    {
        float t = State == Phase.Playing || State == Phase.Finished ? Elapsed : 0f;
        foreach (var m in movers)
        {
            var p = Vector3.Lerp(m.A, m.B, .5f + .5f * Mathf.Sin(t * m.Speed * Mathf.PI + m.Phase));
            m.Last = m.T.position; m.T.position = p;
        }
        foreach (var s in spinners) s.T.rotation = Quaternion.Euler(0, t * s.Speed, 0);
        foreach (var pe in pendulums) pe.Pivot.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * pe.Speed + pe.Phase) * pe.Amp);
        if (State != Phase.Playing) return;
        foreach (var p in Players)
        {
            if (p.Out || Finished(p)) continue;
            var pos = p.transform.position;
            // Carried by the moving platforms.
            foreach (var m in movers)
                if (p.Grounded && Physics.Raycast(pos + Vector3.up * .3f, Vector3.down, out var hit, .7f) && hit.collider == m.Col) p.Nudge(m.T.position - m.Last);
            // Jump pads.
            if (p.Grounded && Physics.Raycast(pos + Vector3.up * .3f, Vector3.down, out var h2, .6f) && pads.Contains(h2.collider))
            { p.Knock(new Vector3(0, 15.5f, 4.2f), .05f); Sfx.UI("flip", p.IsHuman ? .8f : .25f); }
            if (hitCooldown.TryGetValue(p, out var until) && Time.time < until) continue;
            // Spinning bar.
            foreach (var s in spinners)
            {
                Vector3 local = pos - s.T.position; if (local.y > s.Height + .8f || local.y < -.6f) continue;
                Vector3 arm = s.T.right; float along = Vector3.Dot(new Vector3(local.x, 0, local.z), arm);
                if (Mathf.Abs(along) > s.Reach) continue;
                Vector3 perp = new Vector3(local.x, 0, local.z) - arm * along;
                if (perp.magnitude < .6f)
                {
                    Vector3 tang = Vector3.Cross(Vector3.up, arm) * Mathf.Sign(along); if (Vector3.Dot(tang, perp) < 0) tang = -tang;
                    Hit(p, tang.normalized * 11f + Vector3.up * 5f);
                }
            }
            // Pendulums.
            foreach (var pe in pendulums)
            {
                Vector3 bp = pe.Ball.position; if (Vector3.Distance(bp, pos + Vector3.up * .8f) < 1.35f)
                {
                    Vector3 side = new Vector3(pos.x - bp.x, 0, 0); if (side.sqrMagnitude < .01f) side = Vector3.right * Mathf.Sign(Mathf.Sin(Elapsed));
                    Hit(p, side.normalized * 12f + Vector3.up * 5f);
                }
            }
        }
    }

    void Hit(PartyMover p, Vector3 push)
    {
        hitCooldown[p] = Time.time + .8f; p.Knock(push, .55f);
        Sfx.UI("spike", p.IsHuman ? 1f : .3f); SurvivalKit.Puff(p.transform.position + Vector3.up, Color.white, 5, .3f);
        if (p.IsHuman) trauma = Mathf.Max(trauma, .4f);
    }

    void Rules()
    {
        foreach (var p in Players)
        {
            if (p.Out || Finished(p)) continue;
            var pos = p.transform.position;
            for (int c = lastCheckpoint[p.Slot] + 1; c < Checkpoints.Count; c++)
                if (pos.z > Checkpoints[c].z - 1.5f && Mathf.Abs(pos.y - Checkpoints[c].y) < 2.5f)
                {
                    lastCheckpoint[p.Slot] = c;
                    if (p.IsHuman) { Sfx.UI("beep", .6f); Big("¡PUNTO DE CONTROL!", new Color(.5f, 1f, .6f), 1f); }
                }
            if (pos.y < FallY || pos.y < Checkpoints[lastCheckpoint[p.Slot]].y - 14f)
            {
                var cp = Checkpoints[lastCheckpoint[p.Slot]] + new Vector3((p.Slot - 2.5f) * .5f, .2f, 0);
                p.Teleport(cp); p.ShowStun(.4f); Sfx.UI("fall", p.IsHuman ? 1f : .25f);
                if (p.IsHuman) Big("¡AL VACÍO! vuelves al último punto de control", new Color(.6f, .85f, 1f), 1.4f);
            }
            if (pos.z > FinishZ && pos.y > Checkpoints[Checkpoints.Count - 1].y - 2f)
            {
                FinishOrder.Add(p.Slot); p.Celebrating = true;
                if (firstAt < 0f) firstAt = Elapsed;
                FeedLine(p.DisplayName + " llega " + FinishOrder.Count + "º");
                Sfx.UI(FinishOrder.Count == 1 ? "finish" : "beep", p.IsHuman ? 1f : .5f);
                MultiverseFX.Rainbow(p.transform.position + Vector3.up * 2f, 30, 7);
                if (p.IsHuman) Big("¡LLEGASTE " + FinishOrder.Count + "º!", new Color(1f, .85f, .3f), 2.5f);
                else if (FinishOrder.Count == 1) Big("¡" + p.DisplayName.ToUpperInvariant() + " LLEGA PRIMERO! quedan " + Mathf.CeilToInt(AfterFirst) + " s", new Color(1f, .8f, .4f), 2.2f);
            }
        }
    }

    void Finish()
    {
        if (State == Phase.Finished) return;
        State = Phase.Finished;
        var rank = Ranking(); WinnerSlot = rank.Count > 0 ? rank[0].Slot : -1;
        Result = WinnerSlot >= 0 ? "¡" + Players[WinnerSlot].DisplayName.ToUpperInvariant() + " GANA LA CARRERA!" : "SIN GANADOR";
        if (WinnerSlot >= 0) Players[WinnerSlot].Celebrating = true;
        Sfx.UI(WinnerSlot == 0 ? "win" : "lose", .9f); Sfx.FadeMusic(.15f);
        PartyRank.Report(rank, p => p.Slot, (a, b) => !Finished(a) && !Finished(b) && Mathf.Abs(a.transform.position.z - b.transform.position.z) < .5f, Players.Count);
        PartyLink.Finish(WinnerSlot);
    }

    public List<PartyMover> Ranking() => Players.OrderByDescending(p => Finished(p) ? 1000 - FinishOrder.IndexOf(p.Slot) : p.transform.position.z).ToList();
    public int Place(PartyMover p) => Ranking().IndexOf(p) + 1;
    void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    void FeedLine(string t) { Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }

    void LateUpdate()
    {
        if (cam == null) return;
        var h = Human;
        Vector3 target = h != null ? h.transform.position : Vector3.zero;
        if (State == Phase.Finished && WinnerSlot >= 0) target = Players[WinnerSlot].transform.position;
        if (State == Phase.Countdown || State == Phase.Waiting) target = new Vector3(0, 0, 4f);
        Vector3 want = target + new Vector3(0, 6.5f, -10.5f);
        camPos = snap ? want : Vector3.Lerp(camPos, want, Time.deltaTime * 4f); snap = false;
        Vector3 pos = camPos;
        if (trauma > 0f) { pos += Random.insideUnitSphere * trauma * trauma * .4f; trauma = Mathf.Max(0, trauma - Time.deltaTime * 2f); }
        cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(target + new Vector3(0, 1.2f, 4f) - camPos);
    }

    public void Quit()
    {
        Paused = false;
        if (MultiverseParty.InMatch) MultiverseParty.Instance.LeaveToMenu();
        else if (Application.CanStreamedLevelBeLoaded("MundoDeInicio")) SceneManager.LoadScene("MundoDeInicio");
    }
}

/// <summary>Bot de Parkour Loco: sigue el camino del circuito y salta en los puntos marcados (con más o menos acierto).</summary>
public sealed class ParkourBot : MonoBehaviour
{
    ParkourDirector d; PartyMover me; float skill, nextJump, hesitateUntil; int idx; Vector3 lastPos; float stuckSince;

    public void Init(ParkourDirector director, PartyMover mover) { d = director; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (d == null || me == null) return;
        if (!d.CanMove || d.Finished(me)) { me.InMove = Vector3.zero; return; }
        var pos = me.transform.position;
        // Re-sync the path index after a respawn (the closest point ahead).
        while (idx > 0 && d.Path[idx - 1].at.z > pos.z + 1.5f) idx--;
        if (me.Grounded) while (idx < d.Path.Count - 1 && pos.z > d.Path[idx].at.z + .3f && Mathf.Abs(pos.y - d.Path[idx].at.y) < 1.6f) idx++;   // solo al tocar suelo
        var (target, jump) = d.Path[idx];
        Vector3 to = target - pos; to.y = 0;
        if (me.Grounded && to.magnitude < .8f && idx < d.Path.Count - 1) { idx++; (target, jump) = d.Path[idx]; to = target - pos; to.y = 0; }
        if (Time.time < hesitateUntil) { me.InMove = Vector3.zero; return; }
        // En el aire: frena para caer encima del punto (antes se pasaban de largo las piedras).
        if (!me.Grounded) { me.InMove = to.magnitude > .15f ? to.normalized * Mathf.Clamp01(to.magnitude / 2.2f) : Vector3.zero; return; }
        // En tierra, antes de un salto: acércate al borde sin correr del todo.
        float speed = jump && to.magnitude < 5f ? Mathf.Lerp(.55f, .8f, skill) : 1f;
        me.InMove = to.magnitude > .1f ? to.normalized * speed : Vector3.zero;
        // Jump: when the next point needs it and there is no ground just ahead, or it is higher.
        if (jump && me.Grounded && Time.time > nextJump)
        {
            bool edge = !Physics.Raycast(pos + to.normalized * .7f + Vector3.up * .5f, Vector3.down, 1.6f);
            bool higher = target.y > pos.y + .4f && to.magnitude < 3.2f;
            if (edge || higher)
            {
                if (Random.value > skill * .25f + .75f) hesitateUntil = Time.time + Random.Range(.1f, .35f);   // weaker bots sometimes mistime it
                else { me.InJump = true; nextJump = Time.time + .4f; }
            }
        }
        if ((pos - lastPos).sqrMagnitude > .04f) { lastPos = pos; stuckSince = Time.time; }
        else if (Time.time - stuckSince > 1.2f && me.Grounded) { me.InJump = true; stuckSince = Time.time; }
        if (me.DashReady >= 1f && to.magnitude > 6f && Random.value < skill * .02f) me.InDash = true;
    }
}
