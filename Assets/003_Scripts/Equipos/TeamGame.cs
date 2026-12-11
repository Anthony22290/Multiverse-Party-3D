using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 2026-11-25 · Base de los minijuegos POR EQUIPOS (escenas "2…", aparte de la fiesta: todavía no están integrados).
/// Dos equipos (ROJO y AZUL), de 5 a 8 jugadores en total (tú + bots). Al abrir la escena sale una tarjeta para
/// elegir cuántos; luego cuenta atrás, partida, resultados. Esc pausa (continuar / salir al menú).
/// Cada juego hereda de aquí y pone su mundo, sus reglas, sus bots y su parte de la interfaz.
/// </summary>
[DefaultExecutionOrder(-50)]
public abstract class TeamGame : MonoBehaviour, IMoverHost
{
    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    /// <summary>Pruebas: empezar sola con este número de jugadores (0 = enseñar la tarjeta).</summary>
    public static int AutoStart;
    public static bool AutoHuman;

    public enum Phase { Menu, Countdown, Playing, Finished }
    public Phase State { get; protected set; } = Phase.Menu;
    public float Countdown { get; protected set; } = 4f;
    public float Elapsed { get; protected set; }
    public float TimeLeft => Mathf.Max(0f, RoundSeconds - Elapsed);
    public readonly List<PartyMover> Players = new();
    readonly List<GameObject> rings = new();
    public int[] Team { get; private set; }
    public float[] Score = new float[2];
    public PartyMover Human { get; private set; }
    public int WinnerTeam { get; protected set; } = -1;
    public string Result { get; protected set; } = "";
    public string BigText { get; private set; } = ""; public Color BigColor { get; private set; } = Color.white; float bigUntil;
    public readonly List<string> Feed = new();
    public bool CanMove => State == Phase.Playing && !paused;
    protected bool paused;
    public bool InputFree => CanMove && Human != null && !Human.Out;
    public virtual float CameraYaw => 0f;
    public int Count => Players.Count;
    /// <summary>2026-11-27 · Aportación de cada jugador (goles, capturas, tiempo en zona…): elige al mejor de cada equipo.</summary>
    public readonly float[] Contrib = new float[8];
    public void Credit(PartyMover p, float v) { if (p != null && p.Slot >= 0 && p.Slot < Contrib.Length && State == Phase.Playing) Contrib[p.Slot] += v; }
    /// <summary>Jugando dentro de la fiesta (jugadores, equipos y puntos los pone la fiesta).</summary>
    public static bool InParty => MultiverseParty.InMatch;
    PartyRoster roster; bool partyReported; readonly int[] mvpSlot = { -1, -1 };

    public static readonly string[] TeamNames = { "ROJO", "AZUL" };
    public static readonly Color[] TeamColors = { new Color(1f, .35f, .35f), new Color(.35f, .6f, 1f) };
    static readonly Color[][] Shades =
    {
        new[] { new Color(1f, .35f, .35f), new Color(1f, .55f, .3f), new Color(1f, .4f, .6f), new Color(.9f, .3f, .25f) },
        new[] { new Color(.35f, .6f, 1f), new Color(.3f, .85f, 1f), new Color(.5f, .5f, 1f), new Color(.3f, .7f, .85f) },
    };
    static readonly string[] BotNames = { "Coral", "Menta", "Rayo", "Lila", "Ámbar", "Nube", "Kiwi", "Pimienta" };

    // ---- what each game fills in
    public abstract string Title { get; }
    public abstract string Rules { get; }
    public abstract string Controls { get; }
    public virtual float RoundSeconds => 180f;
    public abstract Color Accent { get; }
    protected abstract void BuildWorld();
    protected abstract Vector3 SpawnPoint(int team, int index, int teamSize);
    protected abstract void AddBot(PartyMover p);
    protected abstract void Tick(float dt);
    protected virtual void OnBegin() { }
    protected virtual void SetupMover(PartyMover p) { }
    protected virtual string ScoreText(int team) => Mathf.FloorToInt(Score[team]).ToString();
    protected virtual void HudExtra() { }
    protected virtual void Present() { }
    protected virtual Vector3 CameraFocus => Human != null && !Human.Out ? Vector3.Lerp(Vector3.zero, Human.transform.position, .35f) : Vector3.zero;
    protected virtual float CameraDistance => 26f;
    protected virtual float CameraPitch => 55f;

    protected Camera cam; Vector3 focus; bool snap = true; protected float trauma;
    // 2026-11-29 · música y efectos (Tools/generate_equipos_audio.py → Resources/EquiposAudio)
    public static readonly PartySfx Sfx = new PartySfx("EquiposAudio");
    /// <summary>Qué música suena (music_0 deporte, 1 estrategia, 2 playa, 3 tensión, 4 caos).</summary>
    protected virtual int MusicTrack => 0;
    /// <summary>Efecto de sonido; más flojo si no te afecta a ti (<paramref name="mine"/> = false).</summary>
    public static void Play(string clip, float volume = .8f) => Sfx.UI(clip, volume);
    protected void PlayFor(PartyMover p, string clip, float volume = .8f) => Sfx.UI(clip, p != null && p.IsHuman ? volume : volume * .45f);
    int lastBeep = -1;
    /// <summary>Texto de una tecla según el dispositivo (en el móvil, el nombre del botón táctil).</summary>
    protected static string Key(string pc, string touch) => MobileControls.Enabled ? touch : pc;
    int chosen = 8;

    protected virtual void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        BuildWorld();
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = 50f; cam.farClipPlane = 220f;
        chosen = Mathf.Clamp(PlayerPrefs.GetInt("EquiposJugadores", 8), 4, 8);
        Sfx.Music(true, "music_" + Mathf.Clamp(MusicTrack, 0, 4));
        if (InParty) { roster = MultiverseParty.CurrentRoster(); Begin(Mathf.Clamp(roster.Count, 2, 8)); }
        else if (AutoStart >= 4) Begin(AutoStart);
    }

    /// <summary>Crea a todos (tú en el equipo ROJO, alternando) y empieza la cuenta atrás.</summary>
    public void Begin(int count)
    {
        if (State != Phase.Menu) return;
        bool party = roster != null;
        count = party ? Mathf.Clamp(count, 2, Mathf.Min(8, roster.Count)) : Mathf.Clamp(count, 4, 8);
        if (!party) PlayerPrefs.SetInt("EquiposJugadores", count);
        Team = new int[count];
        // En la fiesta los equipos los reparte MultiverseParty (zigzag por puntos); suelto, alternando.
        for (int i = 0; i < count; i++) { int t = party ? MultiverseParty.TeamOfMember(roster.Members[i]) : -1; Team[i] = t == 0 || t == 1 ? t : i % 2; }
        if (Team.All(t => t == 0) || Team.All(t => t == 1)) for (int i = 0; i < count; i++) Team[i] = i % 2;
        int[] size = { Team.Count(t => t == 0), Team.Count(t => t == 1) }; int[] idx = new int[2];
        for (int i = 0; i < count; i++)
        {
            int team = Team[i];
            string name = party ? roster.Names[i] : i == 0 ? MultiverseParty.SavedName : BotNames[(i - 1) % BotNames.Length];
            var color = Shades[team][idx[team] % 4];
            var go = new GameObject(name, typeof(CharacterController));
            var at = SpawnPoint(team, idx[team], size[team]); idx[team]++;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(-at.x, 0, 0).sqrMagnitude > .01f ? new Vector3(-at.x, 0, 0) : Vector3.forward));
            var p = go.AddComponent<PartyMover>();
            SetupMover(p);
            p.Init(this, i, party ? roster.Members[i] : -1, name, color, i == 0, false, characterPrefab, 1000 + i * 77);
            if (i == 0 && !party) { var look = go.GetComponentInChildren<CharacterLook>(); if (look != null && !string.IsNullOrEmpty(PartyOutfit.LocalCode)) { look.Init(); look.Decode(PartyOutfit.LocalCode); } }
            // Team ring under the feet, so the teams read at a glance.
            var ring = EscapeKit.Shape(PrimitiveType.Cylinder, go.transform, "Aro de equipo", new Vector3(0, .04f, 0), new Vector3(1.1f, .01f, 1.1f), EscapeKit.Glow(TeamColors[team], 1.1f), false);
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rings.Add(ring);
            Players.Add(p); if (i == 0) Human = p;
            if (i != 0 || AutoHuman) { AddBot(p); p.BotControlled = true; }
        }
        OnBegin();
        State = Phase.Countdown; Countdown = 4f;
    }

    protected virtual void Update()
    {
        var k = Keyboard.current;
        // 2026-11-27 · las escenas de equipo están en la fiesta: la pausa es la común (PartyPauseMenu, ☰ / Esc / atrás del móvil).
        if (State != Phase.Menu && !PartyPauseMenu.InGame(SceneManager.GetActiveScene().name) && MobileControls.BackPressed()) SetPaused(!paused);
        if (paused) return;
        switch (State)
        {
            case Phase.Countdown:
                Countdown -= Time.deltaTime;
                { int n = Mathf.CeilToInt(Countdown); if (n != lastBeep && n >= 1 && n <= 3) { lastBeep = n; Play("beep", .7f); } }
                if (Countdown <= 0f) { Countdown = 0f; State = Phase.Playing; Elapsed = 0f; Big("¡A JUGAR!", Accent); Play("whistle", .8f); }
                break;
            case Phase.Playing:
                Elapsed += Time.deltaTime;
                Tick(Time.deltaTime);
                if (State == Phase.Playing && TimeLeft <= 5f && TimeLeft > 0f) { int s = Mathf.CeilToInt(TimeLeft); if (s != lastBeep) { lastBeep = s; Play("tick", .6f); } }
                if (State == Phase.Playing && Elapsed >= RoundSeconds) EndByTime();
                break;
        }
        for (int i = 0; i < rings.Count; i++) if (rings[i] != null && rings[i].activeSelf == Players[i].Out) rings[i].SetActive(!Players[i].Out);
        Present();
        if (Time.time > bigUntil) BigText = "";
    }

    /// <summary>La usa el menú de pausa común (sin conexión congela el juego).</summary>
    public void SetPaused(bool on) { paused = on; Time.timeScale = on ? 0f : 1f; }
    void OnDestroy() { Time.timeScale = 1f; Sfx.Music(false); Sfx.Release(); }

    protected virtual void EndByTime() => Finish(Score[0] > Score[1] ? 0 : Score[1] > Score[0] ? 1 : -1);

    /// <summary>Ends the match: <paramref name="winner"/> 0 = ROJO, 1 = AZUL, −1 = draw.</summary>
    protected void Finish(int winner)
    {
        if (State == Phase.Finished) return;
        State = Phase.Finished; WinnerTeam = winner;
        Play("whistle", .7f); Play(winner < 0 ? "ding" : Human != null && Team != null && Team[0] == winner ? "win" : "lose", .9f); Sfx.FadeMusic(.15f);
        Result = winner < 0 ? "¡EMPATE!" : "¡GANA EL EQUIPO " + TeamNames[winner] + "!";
        foreach (var p in Players) if (winner >= 0 && Team[p.Slot] == winner) p.Celebrating = true;
        if (winner >= 0) foreach (var p in Players) if (Team[p.Slot] == winner) MultiverseFX.Rainbow(p.transform.position + Vector3.up * 2f, 14, 6);
        // Mejor jugador de cada equipo (el que más aportó).
        for (int t = 0; t < 2; t++) { var best = Of(t).OrderByDescending(p => Contrib[p.Slot]).FirstOrDefault(); mvpSlot[t] = best != null && Contrib[best.Slot] > 0f ? best.Slot : -1; }
        ReportToParty(winner);
    }

    /// <summary>2026-11-27 · Dentro de la fiesta: puntos de equipo (y +1 al mejor del que pierde) y vuelta a la plaza.</summary>
    void ReportToParty(int winner)
    {
        if (!InParty || partyReported || roster == null) return;
        partyReported = true;
        int Member(int slot) => slot >= 0 && slot < roster.Members.Length ? roster.Members[slot] : -1;
        MultiverseParty.SetTeamResult(winner, Member(mvpSlot[0]), Member(mvpSlot[1]), Title);
        int ws = winner < 0 ? -1 : mvpSlot[winner] >= 0 ? mvpSlot[winner] : Of(winner).Select(p => p.Slot).DefaultIfEmpty(-1).First();
        PartyLink.Finish(ws);
    }

    public void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    public void FeedLine(string t) { Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }
    public bool Mate(PartyMover a, PartyMover b) => Team[a.Slot] == Team[b.Slot];
    public IEnumerable<PartyMover> Of(int team) => Players.Where(p => Team[p.Slot] == team);
    public int TeamOf(PartyMover p) => Team[p.Slot];
    public string Tag(PartyMover p) => "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(TeamColors[Team[p.Slot]], Color.white, .25f)) + ">" + p.DisplayName + "</color>";

    // ------------------------------------------------------------------ camera

    protected virtual void LateUpdate()
    {
        if (cam == null) return;
        var want = CameraFocus;
        focus = snap ? want : Vector3.Lerp(focus, want, Time.unscaledDeltaTime * 3f); snap = false;
        var rot = Quaternion.Euler(CameraPitch, 0, 0);
        Vector3 pos = focus - rot * Vector3.forward * CameraDistance;
        if (trauma > 0f) { pos += Random.insideUnitSphere * trauma * trauma * .5f; trauma = Mathf.Max(0, trauma - Time.deltaTime * 2f); }
        cam.transform.SetPositionAndRotation(pos, rot);
    }

    // ------------------------------------------------------------------ interface

    void OnGUI()
    {
        PartyHud.Begin(new Color(.08f, .08f, .16f, .9f), new Color(Accent.r, Accent.g, Accent.b, .9f));
        float W = PartyHud.W, H = PartyHud.H;
        if (State == Phase.Menu) { MenuCard(W, H); return; }
        // Header: score of both teams and the clock.
        var box = new Rect(W * .5f - 260, 10, 520, 70);
        PartyHud.BeginFade(0x4EAD, box);   // 2026-12-10: transparente si tapa a alguien
        MultiverseUI.DrawPanel(box, PartyHud.Panel, PartyHud.Edge);
        PartyHud.Label(new Rect(box.x, box.y + 4, box.width, 26), Title, PartyHud.Small, Accent);
        PartyHud.Label(new Rect(box.x + 10, box.y + 30, 180, 36), TeamNames[0] + "  " + ScoreText(0), PartyHud.Mid, TeamColors[0]);
        PartyHud.Label(new Rect(box.xMax - 190, box.y + 30, 180, 36), ScoreText(1) + "  " + TeamNames[1], PartyHud.Mid, TeamColors[1]);
        PartyHud.Label(new Rect(box.x + 190, box.y + 34, 140, 30), State == Phase.Finished ? "¡fin!" : PartyHud.Clock(TimeLeft), PartyHud.Small, State == Phase.Playing && TimeLeft < 10f ? new Color(1f, .5f, .4f) : Color.white);
        PartyHud.EndFade();
        PartyHud.Feed(Feed);
        if (Human != null && State != Phase.Finished)
            PartyHud.Label(new Rect(W - 300, 14, 284, 26), "tu equipo: " + TeamNames[Team[0]], PartyHud.Small, TeamColors[Team[0]]);
        if (State == Phase.Countdown)
        {
            int n = Mathf.CeilToInt(Countdown);
            PartyHud.Label(new Rect(0, H * .3f - 60, W, 120), n > 3 ? "¡PREPARADOS!" : n.ToString(), n > 3 ? PartyHud.Mid : PartyHud.Big, Accent);
            TeamsCard(W, H);
        }
        if (State == Phase.Playing || State == Phase.Countdown) HudExtra();
        if (State != Phase.Finished) PartyHud.BigText(BigText, BigColor);
        if (State == Phase.Finished)
        {
            var rows = Players.OrderBy(p => Team[p.Slot] == WinnerTeam ? 0 : 1).ThenBy(p => Team[p.Slot]).ThenBy(p => mvpSlot[Team[p.Slot]] == p.Slot ? 0 : 1)
                .Select(p => (p.DisplayName, p.Color, "equipo " + TeamNames[Team[p.Slot]] + (mvpSlot[Team[p.Slot]] == p.Slot ? "  ★ el mejor" : ""), p.IsHuman)).ToList();
            PartyHud.Results(Result, WinnerTeam >= 0 ? TeamColors[WinnerTeam] : Color.white, rows);
            var again = new Rect(W * .5f - 230, H * .5f + 150 + rows.Count * 17, 220, 46); var exit = new Rect(W * .5f + 10, again.y, 220, 46);
            if (InParty) PartyHud.Label(new Rect(0, again.y, W, 30), "volviendo a la plaza…", PartyHud.Small, new Color(1, 1, 1, .8f));
            else
            {
                MultiverseUI.DrawPanel(again, new Color(.35f, .55f, .2f, .95f), PartyHud.Edge); MultiverseUI.DrawPanel(exit, new Color(.55f, .18f, .14f, .95f), PartyHud.Edge);
                if (GUI.Button(again, "Otra partida", PartyHud.Small)) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                if (GUI.Button(exit, "Salir al menú", PartyHud.Small)) Exit();
            }
        }
        if (paused && !PartyPauseMenu.IsOpen)
        {
            var b = new Rect(W * .5f - 220, H * .5f - 120, 440, 240);
            MultiverseUI.DrawPanel(b, PartyHud.Panel, PartyHud.Edge);
            PartyHud.Label(new Rect(b.x, b.y + 14, b.width, 50), "PAUSA", PartyHud.Mid, Color.white);
            var b1 = new Rect(b.x + 70, b.y + 80, 300, 50); var b2 = new Rect(b.x + 70, b.y + 150, 300, 50);
            MultiverseUI.DrawPanel(b1, new Color(.35f, .55f, .2f, .95f), PartyHud.Edge); MultiverseUI.DrawPanel(b2, new Color(.55f, .18f, .14f, .95f), PartyHud.Edge);
            if (GUI.Button(b1, "Continuar", PartyHud.Small)) SetPaused(false);
            if (GUI.Button(b2, "Salir al menú", PartyHud.Small)) Exit();
        }
    }

    /// <summary>2026-11-27 · Durante la cuenta atrás: quién va en cada equipo.</summary>
    void TeamsCard(float W, float H)
    {
        var b = new Rect(W * .5f - 330, H * .5f - 10, 660, 70 + 26 * Mathf.Max(Of(0).Count(), Of(1).Count()));
        MultiverseUI.DrawPanel(b, PartyHud.Panel, PartyHud.Edge);
        for (int t = 0; t < 2; t++)
        {
            float x = b.x + (t == 0 ? 20 : b.width * .5f + 10);
            PartyHud.Label(new Rect(x, b.y + 10, b.width * .5f - 30, 32), "EQUIPO " + TeamNames[t], PartyHud.Small, TeamColors[t]);
            int k = 0;
            foreach (var p in Of(t)) PartyHud.Label(new Rect(x, b.y + 46 + k++ * 26, b.width * .5f - 30, 26), p.DisplayName + (p.IsHuman ? " (tú)" : ""), PartyHud.Tiny, p.IsHuman ? Color.white : new Color(1, 1, 1, .8f));
        }
    }

    void MenuCard(float W, float H)
    {
        var b = new Rect(W * .5f - 330, H * .5f - 230, 660, 460);
        MultiverseUI.DrawPanel(b, PartyHud.Panel, PartyHud.Edge);
        PartyHud.Label(new Rect(b.x, b.y + 16, b.width, 50), Title, PartyHud.Mid, Accent);
        PartyHud.Label(new Rect(b.x, b.y + 62, b.width, 24), "por equipos · ROJO contra AZUL", PartyHud.Small, new Color(1, 1, 1, .8f));
        PartyHud.Label(new Rect(b.x + 40, b.y + 96, b.width - 80, 110), Rules, PartyHud.Small, Color.white);
        PartyHud.Label(new Rect(b.x + 40, b.y + 206, b.width - 80, 40), Controls, PartyHud.Tiny, new Color(1, 1, 1, .75f));
        PartyHud.Label(new Rect(b.x, b.y + 254, b.width, 28), "JUGADORES (tú + bots)", PartyHud.Small, Accent);
        for (int n = 4; n <= 8; n++)
        {
            var r = new Rect(b.x + 80 + (n - 4) * 105, b.y + 290, 90, 52);
            MultiverseUI.DrawPanel(r, n == chosen ? new Color(Accent.r, Accent.g, Accent.b, .95f) : new Color(.25f, .25f, .35f, .95f), PartyHud.Edge);
            if (GUI.Button(r, n.ToString(), PartyHud.Mid)) chosen = n;
        }
        var go = new Rect(b.x + 180, b.y + 360, 300, 56);
        MultiverseUI.DrawPanel(go, new Color(.35f, .7f, .3f, .95f), PartyHud.Edge);
        if (GUI.Button(go, "¡JUGAR!", PartyHud.Mid)) Begin(chosen);
        var back = new Rect(b.x + 20, b.y + 420, 140, 30);
        if (GUI.Button(back, "← menú", PartyHud.Tiny)) Exit();
    }

    protected void Exit()
    {
        Time.timeScale = 1f;
        if (InParty) { MultiverseParty.Instance.LeaveToMenu(); return; }
        if (Application.CanStreamedLevelBeLoaded("MenuPrincipal")) SceneManager.LoadScene("MenuPrincipal");
    }

    // ------------------------------------------------------------------ shared helpers

    /// <summary>Dash hits: a dashing player knocks back the enemies it touches. Returns who hit whom.</summary>
    protected List<(PartyMover by, PartyMover hit)> DashHits(float range = 1.3f, float force = 10f, float stun = .8f)
    {
        var list = new List<(PartyMover, PartyMover)>();
        foreach (var a in Players)
        {
            if (!a.Dashing || a.Out) continue;
            foreach (var b in Players)
            {
                if (a == b || b.Out || b.Stunned || Mate(a, b)) continue;
                Vector3 d = b.transform.position - a.transform.position; d.y = 0;
                if (d.magnitude > range) continue;
                b.Knock(d.normalized * force + Vector3.up * 4f, stun);
                SurvivalKit.Puff(b.transform.position + Vector3.up, a.Color, 5, .3f);
                list.Add((a, b));
            }
        }
        return list;
    }

    protected static Material Mat(Color c, float s = .2f) => EscapeKit.Paint(c, s);
    protected static void Sun(float intensity = 1.1f) { var sun = new GameObject("Sol").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = intensity; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(52f, 30f, 0); }
}

/// <summary>Movimiento común de los bots de equipo: ir a un punto (con desvío si están atascados).</summary>
public static class TeamBot
{
    public static void Go(PartyMover me, Vector3 target, float slowRadius = .6f)
    {
        Vector3 to = target - me.transform.position; to.y = 0;
        float m = to.magnitude;
        me.InMove = m > .15f ? to / m * Mathf.Clamp01(m / slowRadius) : Vector3.zero;
    }
    public static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }
}
