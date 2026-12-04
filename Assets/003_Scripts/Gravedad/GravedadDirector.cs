using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// GRAVEDAD LOCA (2026-11-21) · carrera de lado para 2–6 jugadores. Todos corren solos hacia la derecha por un pasillo
/// con suelo y techo; con un botón inviertes la gravedad y pasas a correr por el techo (y al revés). Hay bloques,
/// pinchos y agujeros en el suelo y en el techo. La cámara avanza cada vez más rápido: si un bloque te frena y te
/// quedas atrás, fuera; si caes por un agujero o tocas los pinchos, fuera. Dura un minuto hasta la meta.
/// Gana el primero en llegar a la meta (si no llega nadie, el último en pie).
/// La pista sale de la semilla y la cámara del reloj del anfitrión: cada ordenador mueve a sus jugadores y avisa de
/// caídas y llegadas; el anfitrión lleva el orden y el ganador.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class GravedadDirector : MonoBehaviour
{
    public const float CountdownSeconds = 4f, CeilY = 6f, FinishX = 590f, MaxSeconds = 75f, Gravity = 46f, HalfW = .3f, HalfH = .75f;
    public static readonly PartySfx Sfx = new PartySfx("GravedadAudio");

    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    public static bool AutoHuman;

    public enum Phase { Waiting, Countdown, Playing, Finished }
    public Phase State { get; private set; } = Phase.Waiting;
    public float Countdown { get; private set; } = CountdownSeconds;
    public float Elapsed { get; private set; }
    public readonly List<GravedadRunner> Players = new();
    public readonly List<int> OutOrder = new(), FinishOrder = new();
    public GravedadRunner Human { get; private set; }
    public GravedadNet Net { get; private set; }
    public bool IsClient => Net != null && PartyLink.IsClient;
    public int Seed { get; private set; }
    public string Result { get; private set; } = "";
    public int WinnerSlot { get; private set; } = -1;
    public string BigText { get; private set; } = ""; public Color BigColor { get; private set; } = Color.white; float bigUntil;
    public readonly List<string> Feed = new();
    public string WaitingText => Net != null ? PartyLink.WaitingText : "";
    bool paused;
    public bool Paused { get => paused; set { paused = value; if (Net == null) Time.timeScale = value ? 0f : 1f; } }
    public bool Running => State == Phase.Playing;
    public bool Dirty { get; set; }
    public int AliveCount => Players.Count(p => !p.Out && !p.Finished);
    public GravedadRunner Watching { get; private set; }

    /// <summary>Solid box of the course. Kind: 0 = floor/ceiling, 1 = block, 2 = spikes (deadly).</summary>
    public struct Box { public float x0, x1, y0, y1; public int kind; }
    public readonly List<Box> Surfaces = new(), Hazards = new();

    public static float Speed(float t) => 8f + 6.5f * Mathf.Clamp01(t / 50f);   // 2026-11-25: más difícil (antes 7 → 13 m/s en 60 s)
    public static float CamX(float t) => t <= 60f ? 7f * t + .05f * t * t : 600f + 13f * (t - 60f);
    public float Scroll => State == Phase.Playing || State == Phase.Finished ? CamX(Elapsed) : 0f;
    public float Progress(GravedadRunner p) => Mathf.Clamp01(p.X / FinishX);

    Camera cam; float camShownX; float finishAt = -1f; float trauma;

    void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        var roster = MultiverseParty.CurrentRoster();
        Seed = PartyLink.Active ? unchecked(PartyLink.Seed * 4423 + PartyLink.Round * 17) : Random.Range(1, 999999);
        RenderSettings.ambientLight = new Color(.45f, .42f, .6f); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.08f, .06f, .18f); RenderSettings.fogStartDistance = 30f; RenderSettings.fogEndDistance = 70f;
        BuildCourse();
        int count = Mathf.Clamp(roster.Count, 2, MultiverseParty.MaxSize);
        for (int i = 0; i < count; i++)
        {
            int member = PartyLink.Active ? PartyLink.MemberOfSlot(i) : (i < roster.Members.Length ? roster.Members[i] : i);
            string name = i < roster.Names.Length ? roster.Names[i] : "Jugador " + (i + 1);
            var p = new GameObject(name).AddComponent<GravedadRunner>();
            float z = (member - (count - 1) * .5f) * 1.25f;
            p.Init(this, i, member, name, i < roster.Colors.Length ? roster.Colors[i] : Color.white, i == 0, PartyLink.IsPuppet(i), characterPrefab, unchecked(Seed + member * 3301 + 5), z);
            p.IsBot = !p.Puppet && (i != 0 || AutoHuman) && !PartyLink.IsRemoteHuman(i);
            p.Skill = MultiverseSettings.BotSkill(.45f + (float)new System.Random(unchecked(Seed + i * 71)).NextDouble() * .5f);
            Players.Add(p); if (i == 0) Human = p;
        }
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.08f, .06f, .18f); cam.fieldOfView = 42f; cam.farClipPlane = 150f;
        gameObject.AddComponent<GravedadHUD>().Director = this;
        Sfx.Music(true);
        if (PartyLink.Active) { Net = gameObject.AddComponent<GravedadNet>(); Net.Init(this); }
    }

    void OnDestroy() { Time.timeScale = 1f; Sfx.Release(); }

    // ------------------------------------------------------------------ course

    void BuildCourse()
    {
        var rng = new System.Random(Seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        // Hazards: (x0, x1, side 0 = floor / 1 = ceiling, type 0 = block, 1 = spikes, 2 = hole).
        var hz = new List<(float x0, float x1, int side, int type)>();
        float x = 34f; int lastSide = -1;
        while (x < FinishX - 25f)
        {
            float k = x / FinishX;
            int side = rng.NextDouble() < (lastSide < 0 ? .5 : .62) ? 1 - Mathf.Max(0, lastSide) : Mathf.Max(0, lastSide);
            int type = k < .12f ? 0 : rng.NextDouble() < .4 ? 0 : rng.NextDouble() < .55 ? 2 : 1;
            float w = type == 0 ? R(1.8f, 3.2f) : type == 2 ? R(3.2f, 5f + k * 2.5f) : R(2.2f, 4f + k * 3f);   // 2026-11-25: obstáculos algo más largos
            hz.Add((x, x + w, side, type));
            // Later on, sometimes a second hazard right after on the other side (flip twice fast).
            float spacing = Mathf.Lerp(11.5f, 7.6f, k) + R(0f, 3.5f);   // 2026-11-25: más seguidos
            if (k > .22f && rng.NextDouble() < .45f)   // 2026-11-25: dobles antes y más a menudo
            {
                float x2 = x + w + Mathf.Lerp(10f, 8.5f, k);
                float w2 = R(1.8f, 3.2f);
                hz.Add((x2, x2 + w2, 1 - side, rng.NextDouble() < .5 ? 0 : 1));
                x = x2 + w2; side = 1 - side;
            }
            else x += w;
            lastSide = side; x += spacing;
        }
        // Floor and ceiling with the holes cut out.
        var root = new GameObject("Pasillo").transform;
        var floorMat = EscapeKit.Paint(new Color(.35f, .85f, 1f), .5f); var ceilMat = EscapeKit.Paint(new Color(1f, .5f, .85f), .5f);
        var blockMat = EscapeKit.Paint(new Color(1f, .75f, .25f), .4f); var spikeMat = EscapeKit.Paint(new Color(.95f, .25f, .3f), .6f);
        for (int side = 0; side < 2; side++)
        {
            var holes = hz.Where(h => h.side == side && h.type == 2).OrderBy(h => h.x0).ToList();
            float from = -30f;
            foreach (var h in holes) { AddSurface(root, side, from, h.x0, side == 0 ? floorMat : ceilMat); from = h.x1; }
            AddSurface(root, side, from, FinishX + 60f, side == 0 ? floorMat : ceilMat);
            foreach (var h in holes) EscapeKit.PointLight(root, new Vector3((h.x0 + h.x1) * .5f, side == 0 ? -2f : CeilY + 2f, 0), new Color(.6f, .2f, 1f), 6f, 2.5f);
        }
        foreach (var h in hz.Where(h => h.type != 2))
        {
            if (h.type == 0)
            {
                float tall = 2.1f + (float)rng.NextDouble() * .9f;
                float y0 = h.side == 0 ? 0f : CeilY - tall, y1 = h.side == 0 ? tall : CeilY;
                Hazards.Add(new Box { x0 = h.x0, x1 = h.x1, y0 = y0, y1 = y1, kind = 1 });
                EscapeKit.Block(root, "Bloque", new Vector3((h.x0 + h.x1) * .5f, (y0 + y1) * .5f, 0), new Vector3(h.x1 - h.x0, y1 - y0, 8f), blockMat, .12f, false);
                EscapeKit.Text(root, "!", new Vector3((h.x0 + h.x1) * .5f, (y0 + y1) * .5f, -4.05f), Vector3.zero, .12f, new Color(.4f, .2f, .05f));
            }
            else
            {
                float y0 = h.side == 0 ? 0f : CeilY - .55f, y1 = h.side == 0 ? .55f : CeilY;
                Hazards.Add(new Box { x0 = h.x0, x1 = h.x1, y0 = y0, y1 = y1, kind = 2 });
                int n = Mathf.Max(2, Mathf.RoundToInt((h.x1 - h.x0) / .5f));
                for (int i = 0; i < n; i++)
                    for (int z = -4; z <= 4; z++)
                        EscapeKit.Block(root, "Pincho", new Vector3(h.x0 + (i + .5f) * (h.x1 - h.x0) / n, h.side == 0 ? .2f : CeilY - .2f, z * .9f), new Vector3(.32f, .32f, .32f), spikeMat, .02f, false, new Vector3(0, 0, 45f));
            }
        }
        // Back wall with stripes, distance signs, the start and the finish.
        var wallA = EscapeKit.Paint(new Color(.16f, .13f, .32f), .3f); var wallB = EscapeKit.Paint(new Color(.2f, .16f, .4f), .3f);
        for (float wx = -30f; wx < FinishX + 60f; wx += 10f) EscapeKit.Block(root, "Fondo", new Vector3(wx + 5f, CeilY * .5f, 4.4f), new Vector3(10f, CeilY + 2f, .3f), ((int)(wx / 10f)) % 2 == 0 ? wallA : wallB, .02f, false);
        for (int m = 100; m < FinishX; m += 100) EscapeKit.Text(root, m + " m", new Vector3(m, CeilY * .5f, 4.2f), Vector3.zero, .1f, new Color(1, 1, 1, .5f));
        var white = EscapeKit.Paint(Color.white); var black = EscapeKit.Paint(new Color(.1f, .1f, .12f));
        for (int i = 0; i < 12; i++) for (int j = 0; j < 2; j++) EscapeKit.Block(root, "Meta", new Vector3(FinishX + j * .5f, i * .5f + .25f, 4.1f), new Vector3(.5f, .5f, .1f), (i + j) % 2 == 0 ? white : black, .01f, false);
        EscapeKit.Text(root, "META", new Vector3(FinishX, CeilY + 1.2f, 0), Vector3.zero, .14f, new Color(1f, .9f, .3f));
        EscapeKit.Text(root, "¡SALIDA!", new Vector3(4f, CeilY * .5f, 4.2f), Vector3.zero, .12f, new Color(.6f, 1f, .7f));
        var sun = new GameObject("Luz").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1f; sun.transform.rotation = Quaternion.Euler(35f, 20f, 0); sun.shadows = LightShadows.Soft;
        Hazards.Sort((a, b) => a.x0.CompareTo(b.x0));
    }

    void AddSurface(Transform root, int side, float x0, float x1, Material mat)
    {
        if (x1 - x0 < .2f) return;
        float y0 = side == 0 ? -1.2f : CeilY, y1 = side == 0 ? 0f : CeilY + 1.2f;
        Surfaces.Add(new Box { x0 = x0, x1 = x1, y0 = y0, y1 = y1, kind = 0 });
        for (float a = x0; a < x1; a += 20f)
        {
            float b = Mathf.Min(x1, a + 20f);
            EscapeKit.Block(root, side == 0 ? "Suelo" : "Techo", new Vector3((a + b) * .5f, (y0 + y1) * .5f, 0), new Vector3(b - a, y1 - y0, 8.4f), mat, .08f, false);
        }
    }

    /// <summary>Boxes overlapping the rectangle (x ± hw, y ± hh).</summary>
    public IEnumerable<Box> Overlaps(float x, float y, float hw, float hh)
    {
        foreach (var b in Surfaces) if (b.x1 > x - hw && b.x0 < x + hw && b.y1 > y - hh && b.y0 < y + hh) yield return b;
        int lo = 0, hi = Hazards.Count;
        while (lo < hi) { int mid = (lo + hi) / 2; if (Hazards[mid].x0 < x - 10f) lo = mid + 1; else hi = mid; }
        for (int i = lo; i < Hazards.Count; i++)
        {
            var b = Hazards[i];
            if (b.x0 > x + hw) break;
            if (b.x1 > x - hw && b.y1 > y - hh && b.y0 < y + hh) yield return b;
        }
    }

    public void Shake(float a) => trauma = Mathf.Clamp01(Mathf.Max(trauma, a));

    /// <summary>Is the side (0 floor / 1 ceiling) clear of blocks, spikes and holes between x0 and x1?</summary>
    public bool SideClear(int side, float x0, float x1)
    {
        float y = side == 0 ? HalfH + .05f : CeilY - HalfH - .05f;
        for (float x = x0; x <= x1; x += .4f)
        {
            foreach (var b in Overlaps(x, y, HalfW, HalfH - .1f)) if (b.kind != 0) return false;
            bool ground = false; float gy = side == 0 ? -.3f : CeilY + .3f;
            foreach (var b in Overlaps(x, gy, .05f, .1f)) if (b.kind == 0) { ground = true; break; }
            if (!ground) return false;
        }
        return true;
    }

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
                    if (finishAt < 0f && (AliveCount == 0 || Elapsed >= MaxSeconds || (FinishOrder.Count == 0 && AliveCount <= 1 && Players.Count > 1 && OutOrder.Count >= Players.Count - 1)))
                        finishAt = Elapsed + 1.2f;
                    if (finishAt >= 0f && Elapsed >= finishAt) Finish();
                    break;
            }
        }
        else if (State == Phase.Playing) Elapsed += Time.deltaTime;
        if (Time.time > bigUntil) BigText = "";
    }

    void GoFx() { Sfx.UI("go", .9f); Big("¡CORRE! · ESPACIO cambia la gravedad", new Color(.6f, 1f, .8f), 2f); }

    /// <summary>This computer's runner fell / was left behind / touched spikes.</summary>
    public void OwnerOut(GravedadRunner p, string why)
    {
        if (p.Out || p.Finished) return;
        p.SetOut(why);
        OutFx(p, why);
        if (IsClient) Net?.SendEvent(p.Member, false, why); else HostOut(p.Slot, why);
    }

    public void OwnerFinish(GravedadRunner p)
    {
        if (p.Out || p.Finished) return;
        p.Finished = true;
        if (IsClient) Net?.SendEvent(p.Member, true, ""); else HostFinish(p.Slot);
    }

    public void HostOut(int slot, string why)
    {
        if (OutOrder.Contains(slot) || FinishOrder.Contains(slot)) return;
        OutOrder.Add(slot); var p = Players[slot];
        if (!p.Out) { p.SetOut(why); OutFx(p, why); }
        Dirty = true;
    }

    public void HostFinish(int slot)
    {
        if (FinishOrder.Contains(slot) || OutOrder.Contains(slot)) return;
        FinishOrder.Add(slot); Players[slot].Finished = true; FinishFx(Players[slot], FinishOrder.Count);
        Dirty = true;
    }

    public void OutFx(GravedadRunner p, string why)
    {
        Sfx.UI(why == "pinchos" ? "spike" : why == "atrás" ? "lose_one" : "fall", p.IsHuman ? 1f : .45f);
        MultiverseFX.Burst(p.transform.position + Vector3.up * .5f, p.Color, 20, 6);
        string line = p.DisplayName + (why == "pinchos" ? " pisa los pinchos" : why == "atrás" ? " se queda atrás" : " cae al vacío");
        if (!Feed.Contains(line)) FeedLine(line);
        if (p.IsHuman) { Big(why == "pinchos" ? "¡PINCHOS! Estás fuera" : why == "atrás" ? "¡TE QUEDASTE ATRÁS!" : "¡AL VACÍO!", new Color(1f, .5f, .4f), 2.2f); trauma = .6f; }
    }

    public void FinishFx(GravedadRunner p, int place)
    {
        Sfx.UI("finish", p.IsHuman ? 1f : .5f);
        MultiverseFX.Rainbow(p.transform.position + Vector3.up, 30, 7);
        string line = place + "º en la meta: " + p.DisplayName;
        if (!Feed.Contains(line)) FeedLine(line);
        if (p.IsHuman) Big(place == 1 ? "¡PRIMERO EN LA META!" : "¡META! " + place + "º", new Color(1f, .9f, .35f), 2.4f);
    }

    void Finish()
    {
        if (State == Phase.Finished) return;
        var r = Ranking();
        WinnerSlot = r.Count > 0 && (FinishOrder.Count > 0 || OutOrder.Count > 0 || AliveCount > 0) ? r[0].Slot : -1;
        State = Phase.Finished;
        Result = WinnerSlot < 0 ? "SIN GANADOR" : FinishOrder.Count > 0 ? "¡" + Players[WinnerSlot].DisplayName.ToUpperInvariant() + " LLEGA PRIMERO A LA META!" : "¡" + Players[WinnerSlot].DisplayName.ToUpperInvariant() + " AGUANTA MÁS QUE NADIE!";
        Celebrate(); Dirty = true; Net?.SendWorld();
        PartyRank.Report(Ranking(), p => p.Slot, (a, b) => !a.Finished && !b.Finished && !a.Out && !b.Out, Players.Count);
        PartyLink.Finish(WinnerSlot);
    }

    void Celebrate()
    {
        if (WinnerSlot >= 0 && WinnerSlot < Players.Count) { Players[WinnerSlot].Celebrating = true; MultiverseFX.Rainbow(Players[WinnerSlot].transform.position + Vector3.up * 2f, 40, 8); }
        Sfx.UI(WinnerSlot == 0 ? "win" : "lose", .9f); Sfx.FadeMusic(.15f); Paused = false;
    }

    /// <summary>Finishers in order, then those still running (furthest first), then the eliminated (last out first).</summary>
    public List<GravedadRunner> Ranking()
    {
        var list = FinishOrder.Select(s => Players[s]).ToList();
        list.AddRange(Players.Where(p => !list.Contains(p) && !OutOrder.Contains(p.Slot) && !p.Out).OrderByDescending(p => p.X));
        for (int i = OutOrder.Count - 1; i >= 0; i--) if (!list.Contains(Players[OutOrder[i]])) list.Add(Players[OutOrder[i]]);
        foreach (var p in Players) if (!list.Contains(p)) list.Add(p);
        return list;
    }

    void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    void FeedLine(string t) { Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }

    void LateUpdate()
    {
        if (cam == null) return;
        float want = Scroll + 3.5f;
        if (Human != null && (Human.Out || Human.Finished) && State == Phase.Playing)
        {
            var alive = Players.FindAll(p => !p.Out && !p.Finished);
            Watching = alive.Count > 0 ? alive[PartySpectate.Pick(alive.Count)] : null;
            if (PartySpectate.Overview) Watching = null;
        }
        else Watching = null;
        if (State == Phase.Finished && WinnerSlot >= 0) want = Mathf.Lerp(camShownX, Players[WinnerSlot].X, Time.deltaTime * 2f);
        camShownX = State == Phase.Waiting || State == Phase.Countdown ? 3.5f : want;
        var pos = new Vector3(camShownX, CeilY * .5f + .2f, -17.5f);
        if (trauma > 0f) { pos += Random.insideUnitSphere * trauma * trauma * .4f; trauma = Mathf.Max(0f, trauma - Time.deltaTime * 2f); }
        cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(4f, 0, 0));
    }

    public float LeftEdge => Scroll + 3.5f - 9.6f;

    // ------------------------------------------------------------------ client

    public void ApplyWorld(Phase phase, float countdown, float elapsed, List<int> outs, List<int> finishers, int winner, string result)
    {
        if (State == Phase.Finished) return;
        if (phase == Phase.Countdown && Mathf.CeilToInt(Countdown) != Mathf.CeilToInt(countdown) && countdown > 0f && countdown <= 3f) Sfx.UI("beep", .7f);
        if (phase == Phase.Playing && State != Phase.Playing) { GoFx(); Elapsed = elapsed; }
        Countdown = countdown;
        if (phase == Phase.Playing) { float diff = elapsed - Elapsed; Elapsed = Mathf.Abs(diff) > .4f ? elapsed : Elapsed + diff * .25f; }
        foreach (var s in outs) if (!OutOrder.Contains(s)) { OutOrder.Add(s); if (!Players[s].Out) { Players[s].SetOut("vacío"); OutFx(Players[s], "vacío"); } }
        foreach (var s in finishers) if (!FinishOrder.Contains(s)) { FinishOrder.Add(s); Players[s].Finished = true; FinishFx(Players[s], FinishOrder.Count); }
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

/// <summary>One runner of Gravedad Loca: runs to the right on its own, flips gravity when asked (only touching floor or ceiling).</summary>
public sealed class GravedadRunner : MonoBehaviour
{
    public int Slot { get; private set; }
    public int Member { get; private set; }
    public string DisplayName { get; private set; }
    public Color Color { get; private set; }
    public bool IsHuman { get; private set; }
    public bool Puppet { get; private set; }
    public bool IsBot { get; set; }
    public float Skill = .7f;
    public bool Out { get; private set; }
    public bool Finished { get; set; }
    public bool Celebrating { get; set; }
    public float X, Y, Vy; public bool Up; public bool Grounded { get; private set; }
    public float Z { get; private set; }
    float Lane => Z * .5f;
    public readonly NetPose Net = new NetPose();

    GravedadDirector d; Animator anim; string animState = ""; Transform body; TextMesh nameTag; float flipAngle; float stuckFx, nextThink, lookUntil, lookRoll = 1f, ignoreUntil; bool noticed;

    public void Init(GravedadDirector director, int slot, int member, string name, Color color, bool human, bool puppet, GameObject prefab, int lookSeed, float z)
    {
        d = director; Slot = slot; Member = member; DisplayName = name; Color = color; IsHuman = human; Puppet = puppet; Z = z;
        X = 1.5f - Mathf.Abs(z) * .6f; Y = GravedadDirector.HalfH;
        transform.position = new Vector3(X, Y, Z);
        body = new GameObject("Cuerpo").transform; body.SetParent(transform, false); body.localPosition = Vector3.down * GravedadDirector.HalfH;
        var holder = new GameObject("Fiestero").transform; holder.SetParent(body, false);
        anim = PartyCharacter.Spawn(prefab, holder, 1.5f, member, color, lookSeed);
        body.localRotation = Quaternion.LookRotation(Vector3.right);
        nameTag = PartyCharacter.Tag(transform, "Nombre", 1.35f, .042f, color); nameTag.text = human ? name + " (tú)" : name;
    }

    public void SetOut(string why) { if (Out) return; Out = true; SurvivalKit.Puff(transform.position, new Color(.6f, .6f, .7f), 6, .4f); body.gameObject.SetActive(false); nameTag.gameObject.SetActive(false); }

    void Update()
    {
        if (d == null) return;
        if (Puppet)
        {
            if (Net.Get(out var pos, out _)) { X = pos.x; Y = pos.y; }
            transform.position = new Vector3(X, Y, Z);
            Present(Time.deltaTime); return;
        }
        float dt = Mathf.Min(Time.deltaTime, .04f);
        if (d.State == GravedadDirector.Phase.Playing && !Out && !Finished)
        {
            bool flip = false;
            if (IsBot) flip = Think();
            else if (IsHuman && !d.Paused) flip = ReadFlip();
            if (flip && Grounded) { Up = !Up; Grounded = false; Vy = Up ? 4f : -4f; d.Shake(.08f); if (IsHuman || !IsBot) GravedadDirector.Sfx.UI("flip", IsHuman ? .8f : .3f); }
            Step(dt);
        }
        else if (Finished && X < GravedadDirector.FinishX + 14f) { X += GravedadDirector.Speed(d.Elapsed) * .6f * dt; }
        transform.position = new Vector3(X, Y, Z);
        Present(dt);
    }

    bool ReadFlip()
    {
        var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
        return (k != null && (k.spaceKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame))
            || (m != null && m.leftButton.wasPressedThisFrame && !PartyPauseMenu.IsOpen)
            || (g != null && (g.buttonSouth.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame || g.leftTrigger.wasPressedThisFrame));
    }

    /// <summary>Bot: look ahead on the current side; flip when there is trouble and the other side is clear.</summary>
    bool Think()
    {
        if (!Grounded || Time.time < nextThink) return false;
        nextThink = Time.time + Mathf.Lerp(.16f, .05f, Skill) * MultiverseSettings.BotDelay;
        float v = GravedadDirector.Speed(d.Elapsed);
        if (Time.time > lookUntil) { lookUntil = Time.time + Random.Range(.5f, 1.1f); lookRoll = Random.Range(.6f, 1.2f); }
        float look = Mathf.Lerp(.17f, .5f, Skill) * v * lookRoll + .6f;
        int side = Up ? 1 : 0;
        bool danger = !d.SideClear(side, X + .4f, X + look);
        if (!danger) { noticed = false; return false; }
        // Once per hazard: sometimes the bot simply does not see it in time.
        if (!noticed) { noticed = true; if (Random.value < Mathf.Lerp(.3f, .05f, Skill)) ignoreUntil = Time.time + .7f; }
        if (Time.time < ignoreUntil) return false;
        bool otherOk = d.SideClear(1 - side, X + .2f, X + look + 1.5f);
        if (!otherOk && Random.value > .15f) return false;
        return true;
    }

    void Step(float dt)
    {
        float v = GravedadDirector.Speed(d.Elapsed);
        float vx = v + Mathf.Clamp((d.Scroll + 1.5f + Lane - X) * .5f, -1.5f, 1.9f);
        float hw = GravedadDirector.HalfW, hh = GravedadDirector.HalfH;
        // Horizontal.
        float nx = X + vx * dt; bool blocked = false;
        foreach (var b in d.Overlaps(nx, Y, hw, hh - .02f))
        {
            if (b.kind == 2) { d.OwnerOut(this, "pinchos"); return; }
            if (X + hw <= b.x0 + .05f) { nx = Mathf.Min(nx, b.x0 - hw - .001f); blocked = true; }
        }
        X = nx;
        if (blocked && Time.time > stuckFx) { stuckFx = Time.time + .4f; SurvivalKit.Puff(transform.position + Vector3.right * .3f, new Color(1f, .9f, .6f), 2, .2f); }
        // Vertical.
        float g = GravedadDirector.Gravity * (Up ? 1f : -1f);
        Vy = Mathf.Clamp(Vy + g * dt, -24f, 24f);
        float ny = Y + Vy * dt; Grounded = false;
        foreach (var b in d.Overlaps(X, ny, hw - .02f, hh))
        {
            if (b.kind == 2) { d.OwnerOut(this, "pinchos"); return; }
            if (Vy < 0f && Y - hh >= b.y1 - .3f) { ny = b.y1 + hh; Vy = 0f; Grounded = !Up; }
            else if (Vy > 0f && Y + hh <= b.y0 + .3f) { ny = b.y0 - hh; Vy = 0f; Grounded = Up; }
        }
        Y = ny;
        if (Y < -7f || Y > GravedadDirector.CeilY + 7f) { d.OwnerOut(this, "vacío"); return; }
        if (X < d.LeftEdge) { d.OwnerOut(this, "atrás"); return; }
        if (X >= GravedadDirector.FinishX) d.OwnerFinish(this);
    }

    void Present(float dt)
    {
        flipAngle = Mathf.MoveTowards(flipAngle, Up ? 180f : 0f, 900f * dt);
        transform.rotation = Quaternion.Euler(flipAngle, 0, 0);
        if (Camera.main != null) nameTag.transform.rotation = Camera.main.transform.rotation;
        nameTag.transform.localPosition = Vector3.up * 1.35f;
        string s = Celebrating ? "Victory" : d.State == GravedadDirector.Phase.Playing && !Finished || Finished ? (Grounded || Puppet ? "Run" : "Jump") : "Idle";
        if (Finished && !Celebrating) s = "Wave";
        PartyCharacter.Play(anim, ref animState, s, .08f);
    }
}
