using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// CARTAS LOCAS (2026-11-21) · 2–6 jugadores sentados a una mesa, todos a la vez. Hay dos barajas (azul a la izquierda
/// y roja a la derecha); cada jugador recibe 10 cartas y en el centro hay 4 montones boca arriba. Puedes poner una
/// carta en un montón si es UNO MÁS o UNO MENOS que la de arriba (después del 13 va el 1 y antes del 1 va el 13).
/// Si nadie puede jugar, las barajas ponen cartas nuevas en los montones. Gana el primero que se quede sin cartas.
/// El anfitrión es el dueño de la mesa: reparte con la semilla, comprueba cada jugada y manda el estado a todos.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class CartasDirector : MonoBehaviour
{
    public const float CountdownSeconds = 4f, StuckSeconds = 2.2f, MaxSeconds = 240f, PlayCooldown = .3f;
    public const int HandSize = 10, Piles = 4;
    public static readonly string[] Suits = { "♠", "♥", "♦", "♣" };
    public static readonly PartySfx Sfx = new PartySfx("CartasAudio");

    [Tooltip("Personaje (Fiestero de juguete con CharacterLook y Animator).")] public GameObject characterPrefab;
    public static bool AutoHuman;

    public enum Phase { Waiting, Countdown, Playing, Finished }
    public Phase State { get; private set; } = Phase.Waiting;
    public float Countdown { get; private set; } = CountdownSeconds;
    public float Elapsed { get; private set; }
    public float TimeLeft => Mathf.Max(0f, MaxSeconds - Elapsed);
    public readonly List<CartasPlayer> Players = new();
    public CartasPlayer Human { get; private set; }
    public CartasNet Net { get; private set; }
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

    // Table (host is the owner; clients copy it).
    public List<int>[] Hands { get; private set; }
    public readonly List<int>[] PileCards = { new(), new(), new(), new() };
    public readonly List<int> Blue = new(), Red = new();
    public int RefillCount { get; private set; }
    public int PlaySeq { get; private set; }
    public (int slot, int pile, int card) LastPlay { get; private set; } = (-1, -1, -1);
    public float StuckFor { get; private set; }
    /// <summary>2026-11-21: who emptied their hand, in order (the game goes on until only one has cards).</summary>
    public readonly List<int> FinishOrder = new();
    float[] nextPlay; float[] botNext;

    public static int Value(int card) => card % 13 + 1;
    public static int Suit(int card) => (card / 13) % 4;
    public static bool RedSuit(int card) => Suit(card) == 1 || Suit(card) == 2;
    public static string Name(int card) => Value(card).ToString();
    public static bool Fits(int card, int top)
    {
        if (top < 0) return true;
        int a = Value(card), b = Value(top);
        return a == b % 13 + 1 || b == a % 13 + 1;   // ±1 with 13 ↔ 1
    }
    public int Top(int pile) => PileCards[pile].Count > 0 ? PileCards[pile][PileCards[pile].Count - 1] : -1;
    public bool CanPlay(int card) { for (int p = 0; p < Piles; p++) if (Fits(card, Top(p))) return true; return false; }
    public bool AnyMove(int slot) => Hands[slot].Any(CanPlay);

    Camera cam; Transform table; readonly Transform[] pileT = new Transform[Piles]; readonly TextMesh[] pileText = new TextMesh[Piles], pileSuit = new TextMesh[Piles];
    readonly Material[] pileMat = new Material[Piles]; Transform blueStack, redStack; TextMesh blueCount, redCount;
    int shownSeq = 0, shownRefill = 0; float trauma; Vector3 camHome;

    void Start()
    {
        Application.runInBackground = true; Time.timeScale = 1f;
        var roster = MultiverseParty.CurrentRoster();
        Seed = PartyLink.Active ? unchecked(PartyLink.Seed * 5309 + PartyLink.Round * 41) : Random.Range(1, 999999);
        RenderSettings.ambientLight = new Color(.5f, .42f, .38f); RenderSettings.fog = false;
        int count = Mathf.Clamp(roster.Count, 2, MultiverseParty.MaxSize);
        Hands = new List<int>[count]; nextPlay = new float[count]; botNext = new float[count];
        for (int i = 0; i < count; i++) Hands[i] = new List<int>();
        BuildRoom();
        // Seats: this computer's player always sits in front of the camera.
        for (int i = 0; i < count; i++)
        {
            int member = PartyLink.Active ? PartyLink.MemberOfSlot(i) : (i < roster.Members.Length ? roster.Members[i] : i);
            string name = i < roster.Names.Length ? roster.Names[i] : "Jugador " + (i + 1);
            float a = (-90f + i * 360f / count) * Mathf.Deg2Rad;
            var seat = new Vector3(Mathf.Cos(a) * 4.1f, 0, Mathf.Sin(a) * 4.1f);
            var p = new GameObject(name).AddComponent<CartasPlayer>();
            p.Init(i, member, name, i < roster.Colors.Length ? roster.Colors[i] : Color.white, i == 0, PartyLink.IsPuppet(i), characterPrefab, unchecked(Seed + member * 3301 + 5), seat);
            p.IsBot = !p.Puppet && (i != 0 || AutoHuman) && !PartyLink.IsRemoteHuman(i);
            p.Skill = MultiverseSettings.BotSkill(.35f + (float)new System.Random(unchecked(Seed + i * 61)).NextDouble() * .55f);
            Players.Add(p); if (i == 0) Human = p;
        }
        if (!IsClientAtStart()) Deal();
        cam = Camera.main;
        if (cam == null) { var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); c.tag = "MainCamera"; cam = c.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.16f, .1f, .08f); cam.fieldOfView = 50f;
        camHome = new Vector3(0, 7.6f, -7.4f);
        cam.transform.SetPositionAndRotation(camHome, Quaternion.LookRotation(new Vector3(0, .6f, .3f) - camHome));
        gameObject.AddComponent<CartasHUD>().Director = this;
        Sfx.Music(true);
        if (PartyLink.Active) { Net = gameObject.AddComponent<CartasNet>(); Net.Init(this); }
        PresentTable();
    }
    static bool IsClientAtStart() => PartyLink.IsClient;

    void OnDestroy() { Time.timeScale = 1f; Sfx.Release(); }

    void Deal()
    {
        var rng = new System.Random(Seed);
        List<int> Shuffled(int deck) { var l = Enumerable.Range(0, 52).Select(c => c + deck * 52).ToList(); for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } return l; }
        Blue.Clear(); Blue.AddRange(Shuffled(0)); Red.Clear(); Red.AddRange(Shuffled(1));
        for (int k = 0; k < HandSize; k++) for (int s = 0; s < Hands.Length; s++) { var from = (k + s) % 2 == 0 ? Blue : Red; Hands[s].Add(Draw(from)); }
        foreach (var h in Hands) h.Sort((a, b) => Value(a).CompareTo(Value(b)));
        for (int p = 0; p < Piles; p++) { PileCards[p].Clear(); PileCards[p].Add(Draw(p < 2 ? Blue : Red)); }
        Dirty = true;
    }
    int Draw(List<int> deck) { int c = deck[deck.Count - 1]; deck.RemoveAt(deck.Count - 1); return c; }

    // ------------------------------------------------------------------ room

    void BuildRoom()
    {
        var root = new GameObject("Salón de juego").transform;
        EscapeKit.Block(root, "Suelo", new Vector3(0, -.1f, 0), new Vector3(26f, .2f, 26f), EscapeKit.Paint(new Color(.42f, .26f, .18f), .3f), .05f, false);
        for (int i = -6; i <= 6; i++) EscapeKit.Block(root, "Tabla", new Vector3(i * 2f, .005f, 0), new Vector3(.05f, .01f, 26f), EscapeKit.Paint(new Color(.32f, .2f, .14f)), .005f, false);
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Alfombra", new Vector3(0, .02f, 0), new Vector3(12f, .01f, 12f), EscapeKit.Paint(new Color(.55f, .15f, .2f), .2f), false);
        table = new GameObject("Mesa").transform; table.SetParent(root, false);
        EscapeKit.Shape(PrimitiveType.Cylinder, table, "Tablero", new Vector3(0, 1.05f, 0), new Vector3(6.6f, .08f, 6.6f), EscapeKit.Paint(new Color(.15f, .5f, .28f), .3f), false);
        EscapeKit.Shape(PrimitiveType.Cylinder, table, "Borde", new Vector3(0, 1.0f, 0), new Vector3(7f, .1f, 7f), EscapeKit.Paint(new Color(.45f, .28f, .16f), .5f), false);
        EscapeKit.Shape(PrimitiveType.Cylinder, table, "Pie", new Vector3(0, .5f, 0), new Vector3(.8f, .5f, .8f), EscapeKit.Paint(new Color(.35f, .22f, .14f), .4f), false);
        for (int p = 0; p < Piles; p++)
        {
            var at = new Vector3(-1.65f + p * 1.1f, 1.15f, .15f);
            EscapeKit.Block(table, "Hueco", at + Vector3.down * .03f, new Vector3(.95f, .01f, 1.3f), EscapeKit.Paint(new Color(.1f, .38f, .2f)), .01f, false);
            var t = new GameObject("Montón " + (p + 1)).transform; t.SetParent(table, false); t.localPosition = at; pileT[p] = t;
            pileMat[p] = new Material(EscapeKit.Paint(new Color(.98f, .97f, .93f), .3f));
            EscapeKit.Block(t, "Carta", Vector3.zero, new Vector3(.8f, .04f, 1.12f), pileMat[p], .04f, false);
            pileText[p] = EscapeKit.Text(t, "", new Vector3(0, .03f, .05f), new Vector3(90f, 0, 0), .1f, Color.black); pileText[p].fontSize = 80; pileText[p].characterSize = .06f;
            pileSuit[p] = EscapeKit.Text(t, "", new Vector3(0, .03f, -.35f), new Vector3(90f, 0, 0), .06f, Color.black);
            EscapeKit.Text(table, (p + 1).ToString(), at + new Vector3(0, -.02f, -.82f), new Vector3(90f, 0, 0), .05f, new Color(1, 1, 1, .6f));
        }
        blueStack = DeckStack(root, new Vector3(-2.85f, 1.12f, .15f), new Color(.2f, .4f, 1f), out blueCount);
        redStack = DeckStack(root, new Vector3(2.85f, 1.12f, .15f), new Color(1f, .25f, .25f), out redCount);
        var lamp = EscapeKit.PointLight(root, new Vector3(0, 5f, 0), new Color(1f, .85f, .6f), 14f, 2.6f);
        foreach (var go in new[] { EscapeKit.Shape(PrimitiveType.Cylinder, root, "Lámpara", new Vector3(0, 5.3f, 0), new Vector3(1.6f, .25f, 1.6f), EscapeKit.Glow(new Color(1f, .8f, .45f), .9f), false),
                                   EscapeKit.Shape(PrimitiveType.Cylinder, root, "Cable", new Vector3(0, 8f, 0), new Vector3(.05f, 2.6f, .05f), EscapeKit.Paint(Color.black), false) })
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var sun = new GameObject("Luz").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = .55f; sun.transform.rotation = Quaternion.Euler(60f, 20f, 0); sun.shadows = LightShadows.Soft;
        foreach (var x in new[] { -11f, 11f }) EscapeKit.Block(root, "Pared", new Vector3(x, 3f, 0), new Vector3(.3f, 6f, 26f), EscapeKit.Paint(new Color(.55f, .4f, .3f), .2f), .05f, false);
        EscapeKit.Block(root, "Pared fondo", new Vector3(0, 3f, 11f), new Vector3(22f, 6f, .3f), EscapeKit.Paint(new Color(.6f, .45f, .33f), .2f), .05f, false);
        EscapeKit.Text(root, "CARTAS LOCAS", new Vector3(0, 4.4f, 10.8f), Vector3.zero, .16f, new Color(1f, .85f, .4f));
    }

    Transform DeckStack(Transform root, Vector3 at, Color back, out TextMesh count)
    {
        var t = new GameObject("Baraja").transform; t.SetParent(root, false); t.localPosition = at;
        var m = EscapeKit.Paint(back, .4f);
        for (int i = 0; i < 12; i++) EscapeKit.Block(t, "Carta", new Vector3(0, i * .025f, 0), new Vector3(.8f, .02f, 1.12f), m, .02f, false);
        count = EscapeKit.Text(t.parent, "", at + new Vector3(0, -.06f, -.95f), new Vector3(90f, 0, 0), .035f, Color.white);
        return t;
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
                    BotsPlay();
                    bool any = false; for (int s = 0; s < Hands.Length; s++) if (AnyMove(s)) { any = true; break; }
                    StuckFor = any ? 0f : StuckFor + Time.deltaTime;
                    if (StuckFor >= StuckSeconds) Refill();
                    if (Elapsed >= MaxSeconds) Finish();
                    break;
            }
        }
        else if (State == Phase.Playing) Elapsed += Time.deltaTime;
        PresentTable();
        if (Time.time > bigUntil) BigText = "";
    }

    void GoFx() { Sfx.UI("go", .9f); Big("¡A JUGAR! · una más o una menos", new Color(1f, .9f, .45f), 1.8f); }

    void BotsPlay()
    {
        foreach (var p in Players)
        {
            if (!p.IsBot) continue;
            int s = p.Slot;
            if (Elapsed < botNext[s]) continue;
            var moves = new List<(int card, int pile)>();
            foreach (var c in Hands[s]) for (int q = 0; q < Piles; q++) if (Fits(c, Top(q))) moves.Add((c, q));
            float delay = Mathf.Lerp(4.4f, 2.1f, p.Skill) * MultiverseSettings.BotDelay;
            if (moves.Count == 0) { botNext[s] = Elapsed + .35f; continue; }
            var mv = moves[Random.Range(0, moves.Count)];
            HostPlay(s, mv.card, mv.pile);
            botNext[s] = Elapsed + delay * Random.Range(.7f, 1.35f);
        }
    }

    /// <summary>Host: checks and applies a play. Returns false (and nothing happens) if the card no longer fits.</summary>
    public bool HostPlay(int slot, int card, int pile)
    {
        if (State != Phase.Playing || slot < 0 || slot >= Hands.Length || pile < 0 || pile >= Piles) return false;
        if (!Hands[slot].Contains(card) || !Fits(card, Top(pile)) || Elapsed < nextPlay[slot]) return false;
        Hands[slot].Remove(card); PileCards[pile].Add(card); nextPlay[slot] = Elapsed + PlayCooldown;
        PlaySeq++; LastPlay = (slot, pile, card); StuckFor = 0f; Dirty = true;
        // Bots that were waiting notice the new card after a moment.
        for (int s = 0; s < botNext.Length; s++) if (s != slot) botNext[s] = Mathf.Max(botNext[s], Elapsed + Random.Range(.5f, 1.2f) * MultiverseSettings.BotDelay);
        if (Hands[slot].Count == 0 && !FinishOrder.Contains(slot))
        {
            FinishOrder.Add(slot);
            FeedLine(Players[slot].DisplayName + " termina " + FinishOrder.Count + "º");
            if (Players[slot] == Human) Big(FinishOrder.Count == 1 ? "¡PRIMERO SIN CARTAS!" : "¡TERMINASTE " + FinishOrder.Count + "º!", new Color(1f, .9f, .4f), 2.2f);
            if (Hands.Count(h => h.Count > 0) <= 1) Finish();
        }
        Net?.SendWorld();
        return true;
    }

    void Refill()
    {
        StuckFor = 0f;
        for (int p = 0; p < Piles; p++)
        {
            var deck = p < 2 ? Blue : Red;
            if (deck.Count == 0) Recycle(deck, p < 2 ? new[] { 0, 1 } : new[] { 2, 3 });
            if (deck.Count == 0) Recycle(deck, new[] { 0, 1, 2, 3 });
            if (deck.Count > 0) PileCards[p].Add(Draw(deck));
        }
        RefillCount++; Dirty = true; Net?.SendWorld();
    }

    void Recycle(List<int> deck, int[] piles)
    {
        foreach (int p in piles) { var l = PileCards[p]; if (l.Count > 1) { deck.AddRange(l.Take(l.Count - 1)); l.RemoveRange(0, l.Count - 1); } }
        for (int i = deck.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (deck[i], deck[j]) = (deck[j], deck[i]); }
    }

    void Finish()
    {
        if (State == Phase.Finished) return;
        var best = Ranking().FirstOrDefault();
        State = Phase.Finished; WinnerSlot = best != null ? best.Slot : -1;
        Result = best == null ? "SIN GANADOR" : FinishOrder.Count > 0 ? "¡" + best.DisplayName.ToUpperInvariant() + " SE QUEDA SIN CARTAS!" : "¡TIEMPO! GANA " + best.DisplayName.ToUpperInvariant();
        Celebrate(); Dirty = true; Net?.SendWorld();
        PartyRank.Report(Ranking(), p => p.Slot, (a, b) => !FinishOrder.Contains(a.Slot) && !FinishOrder.Contains(b.Slot) && Hands[a.Slot].Count == Hands[b.Slot].Count, Players.Count);   // 2026-11-21
        PartyLink.Finish(WinnerSlot);
    }

    void Celebrate()
    {
        if (WinnerSlot >= 0 && WinnerSlot < Players.Count) { Players[WinnerSlot].Act("Victory", 999f); MultiverseFX.Rainbow(Players[WinnerSlot].transform.position + Vector3.up * 2.5f, 50, 8); }
        foreach (var p in Players) if (p.Slot != WinnerSlot) p.Act("Clap", 999f);
        Sfx.UI(WinnerSlot == 0 ? "win" : "lose", .9f); Sfx.FadeMusic(.15f); Paused = false;
    }

    public List<CartasPlayer> Ranking() => Players.OrderBy(p => FinishOrder.Contains(p.Slot) ? FinishOrder.IndexOf(p.Slot) : 100 + Hands[p.Slot].Count).ThenBy(p => p.Slot == WinnerSlot ? 0 : 1).ToList();

    // ------------------------------------------------------------------ this computer's player

    public int Selected { get; set; } = -1;   // card code
    float pendingUntil;
    public bool Pending => Time.time < pendingUntil;

    /// <summary>Asks to play one of my cards on a pile (−1 = the first pile it fits).</summary>
    public void Play(int card, int pile)
    {
        if (Paused || Human == null || Human.IsBot || State != Phase.Playing || Pending) return;
        if (!Hands[Human.Slot].Contains(card)) return;
        if (pile < 0) { for (int q = 0; q < Piles; q++) if (Fits(card, Top(q))) { pile = q; break; } }
        if (pile < 0 || !Fits(card, Top(pile))) { Sfx.UI("no", .7f); Human.Act("Hit", .5f); return; }
        Selected = -1;
        if (IsClient) { Net?.SendPlay(Human.Member, card, pile); pendingUntil = Time.time + .6f; }
        else if (!HostPlay(Human.Slot, card, pile)) Sfx.UI("no", .7f);
    }

    public int[] ValidPiles(int card) => Enumerable.Range(0, Piles).Where(q => Fits(card, Top(q))).ToArray();

    /// <summary>Screen rect (PartyHud coordinates) of a pile on the table, for clicks.</summary>
    public Rect PileRect(int pile)
    {
        if (cam == null) return default;
        var c = pileT[pile].position; float s = PartyPointer.Scale;
        var corners = new[] { c + new Vector3(-.45f, 0, -.62f), c + new Vector3(.45f, 0, -.62f), c + new Vector3(-.45f, 0, .62f), c + new Vector3(.45f, 0, .62f) }
            .Select(w => cam.WorldToScreenPoint(w)).Select(v => new Vector2(v.x / s, (Screen.height - v.y) / s)).ToArray();
        float x0 = corners.Min(v => v.x), x1 = corners.Max(v => v.x), y0 = corners.Min(v => v.y), y1 = corners.Max(v => v.y);
        return new Rect(x0, y0, x1 - x0, y1 - y0);
    }

    // ------------------------------------------------------------------ presentation

    void PresentTable()
    {
        for (int p = 0; p < Piles; p++)
        {
            int top = Top(p);
            pileText[p].text = top < 0 ? "" : Name(top); pileSuit[p].text = top < 0 ? "" : Suits[Suit(top)];
            var ink = top >= 0 && RedSuit(top) ? new Color(.85f, .1f, .15f) : new Color(.08f, .08f, .12f);
            pileText[p].color = ink; pileSuit[p].color = ink;
            bool mine = Selected >= 0 && Fits(Selected, top);
            pileMat[p].color = mine ? new Color(1f, .95f, .6f) : new Color(.98f, .97f, .93f);
            pileT[p].localPosition = new Vector3(-1.65f + p * 1.1f, 1.15f + Mathf.Min(PileCards[p].Count, 30) * .004f, .15f);
        }
        blueStack.localScale = new Vector3(1, Mathf.Clamp01(Blue.Count / 40f) + .05f, 1); redStack.localScale = new Vector3(1, Mathf.Clamp01(Red.Count / 40f) + .05f, 1);
        blueCount.text = Blue.Count.ToString(); redCount.text = Red.Count.ToString();
        for (int s = 0; s < Players.Count; s++) Players[s].ShowCards(Hands[s].Count);
        if (PlaySeq != shownSeq)
        {
            shownSeq = PlaySeq; var lp = LastPlay;
            if (lp.slot >= 0 && lp.slot < Players.Count)
            {
                var who = Players[lp.slot]; who.Act("Punch", .45f);
                FlyCard(who.transform.position + Vector3.up * 1.6f, pileT[lp.pile].position, lp.card);
                Sfx.UI("card", lp.slot == Human?.Slot ? 1f : .55f);
                if (Hands[lp.slot].Count <= 2 && Hands[lp.slot].Count > 0) FeedLine(who.DisplayName + " solo tiene " + Hands[lp.slot].Count + (Hands[lp.slot].Count == 1 ? " carta" : " cartas"));
            }
            if (Selected >= 0 && Human != null && !Hands[Human.Slot].Contains(Selected)) Selected = -1;
        }
        if (RefillCount != shownRefill)
        {
            shownRefill = RefillCount; Big("¡NADIE PUEDE! · CARTAS NUEVAS", new Color(.6f, .85f, 1f), 1.6f); Sfx.UI("refill", .9f); FeedLine("Las barajas ponen cartas nuevas");
            for (int p = 0; p < Piles; p++) FlyCard((p < 2 ? blueStack : redStack).position + Vector3.up * .3f, pileT[p].position, Top(p));
        }
        if (cam != null && trauma > 0f) { cam.transform.position = camHome + Random.insideUnitSphere * trauma * trauma * .2f; trauma = Mathf.Max(0f, trauma - Time.deltaTime * 2f); }
    }

    void FlyCard(Vector3 from, Vector3 to, int card)
    {
        var go = new GameObject("Carta volando"); var fly = go.AddComponent<CartasFly>();
        EscapeKit.Block(go.transform, "Carta", Vector3.zero, new Vector3(.8f, .04f, 1.12f), EscapeKit.Paint(new Color(.98f, .97f, .93f), .3f), .04f, false);
        if (card >= 0) { var t = EscapeKit.Text(go.transform, Name(card), new Vector3(0, .03f, .05f), new Vector3(90f, 0, 0), .1f, RedSuit(card) ? new Color(.85f, .1f, .15f) : Color.black); t.fontSize = 80; t.characterSize = .06f; }
        fly.Go(from, to);
    }

    void Big(string text, Color c, float seconds = 1.6f) { BigText = text; BigColor = c; bigUntil = Time.time + seconds; }
    void FeedLine(string t) { if (Feed.Count > 0 && Feed[0] == t) return; Feed.Insert(0, t); if (Feed.Count > 5) Feed.RemoveAt(5); }

    // ------------------------------------------------------------------ client

    public void ApplyWorld(Phase phase, float countdown, float elapsed, List<int>[] piles, int blue, int red, List<int>[] hands, int seq, (int, int, int) last, int refills, List<int> finishers, int winner, string result)
    {
        if (State == Phase.Finished) return;
        foreach (var f in finishers) if (!FinishOrder.Contains(f)) { FinishOrder.Add(f); FeedLine(Players[f].DisplayName + " termina " + FinishOrder.Count + "º"); }
        if (phase == Phase.Countdown && Mathf.CeilToInt(Countdown) != Mathf.CeilToInt(countdown) && countdown > 0f && countdown <= 3f) Sfx.UI("beep", .7f);
        if (phase == Phase.Playing && State != Phase.Playing) { GoFx(); Elapsed = elapsed; }
        Countdown = countdown;
        if (phase == Phase.Playing) { float diff = elapsed - Elapsed; Elapsed = Mathf.Abs(diff) > .5f ? elapsed : Elapsed + diff * .25f; }
        for (int p = 0; p < Piles; p++) { PileCards[p].Clear(); PileCards[p].AddRange(piles[p]); }
        Blue.Clear(); for (int i = 0; i < blue; i++) Blue.Add(0); Red.Clear(); for (int i = 0; i < red; i++) Red.Add(52);
        for (int s = 0; s < Hands.Length && s < hands.Length; s++) if (hands[s] != null) { Hands[s].Clear(); Hands[s].AddRange(hands[s]); }
        if (seq != PlaySeq) { PlaySeq = seq; LastPlay = last; pendingUntil = 0f; }
        RefillCount = refills;
        if (shownSeq == 0 && seq > 0 && State == Phase.Waiting) shownSeq = seq;
        if (phase == Phase.Finished) { State = Phase.Finished; WinnerSlot = winner; Result = result; Celebrate(); PartyLink.Finish(-1); return; }
        State = phase;
    }

    public void Rejected() { pendingUntil = 0f; Sfx.UI("no", .7f); }

    public void Quit()
    {
        Paused = false;
        if (MultiverseParty.InMatch) MultiverseParty.Instance.LeaveToMenu();
        else if (Application.CanStreamedLevelBeLoaded("MundoDeInicio")) SceneManager.LoadScene("MundoDeInicio");
    }
}

/// <summary>A card flying from a hand (or a deck) to a pile.</summary>
public sealed class CartasFly : MonoBehaviour
{
    Vector3 a, b; float t;
    public void Go(Vector3 from, Vector3 to) { a = from; b = to; transform.position = from; }
    void Update()
    {
        t += Time.deltaTime / .28f;
        transform.position = Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * .8f;
        transform.rotation = Quaternion.Euler(0, (1f - t) * 200f, 0);
        if (t >= 1f) Destroy(gameObject);
    }
}

/// <summary>A player at the card table: seated character with a fan of card backs and the count over the head.</summary>
public sealed class CartasPlayer : MonoBehaviour
{
    public int Slot { get; private set; }
    public int Member { get; private set; }
    public string DisplayName { get; private set; }
    public Color Color { get; private set; }
    public bool IsHuman { get; private set; }
    public bool Puppet { get; private set; }
    public bool IsBot { get; set; }
    public float Skill = .6f;

    Animator anim; string animState = ""; float actionUntil; string action = "";
    TextMesh nameTag, count; Transform fan; readonly List<GameObject> backs = new(); int shown = -1;

    public void Init(int slot, int member, string name, Color color, bool human, bool puppet, GameObject prefab, int lookSeed, Vector3 seat)
    {
        Slot = slot; Member = member; DisplayName = name; Color = color; IsHuman = human; Puppet = puppet;
        var toTable = new Vector3(-seat.x, 0, -seat.z).normalized;
        transform.SetPositionAndRotation(seat, Quaternion.LookRotation(toTable));
        var wood = EscapeKit.Paint(Color.Lerp(color, new Color(.4f, .25f, .15f), .55f), .3f);
        EscapeKit.Block(transform, "Asiento", new Vector3(0, .55f, -.1f), new Vector3(1f, .12f, 1f), wood, .04f, false);
        EscapeKit.Block(transform, "Respaldo", new Vector3(0, 1.15f, -.58f), new Vector3(1f, 1.1f, .12f), wood, .04f, false);
        foreach (var dx in new[] { -.42f, .42f }) foreach (var dz in new[] { -.52f, .32f }) EscapeKit.Block(transform, "Pata", new Vector3(dx, .27f, dz), new Vector3(.08f, .54f, .08f), wood, .01f, false);
        var stand = new GameObject("Personaje").transform; stand.SetParent(transform, false); stand.localPosition = new Vector3(0, .25f, -.05f);
        anim = PartyCharacter.Spawn(prefab, stand, 1.5f, member, color, lookSeed);
        stand.localRotation = Quaternion.identity;
        fan = new GameObject("Abanico").transform; fan.SetParent(transform, false); fan.localPosition = new Vector3(0, 1.3f, .55f); fan.localRotation = Quaternion.Euler(-25f, 0, 0);
        nameTag = PartyCharacter.Tag(transform, "Nombre", 2.55f, .033f, color); nameTag.text = human ? name + " (tú)" : name;
        count = PartyCharacter.Tag(transform, "Cartas", 2.95f, .04f, Color.white);
        PartyCharacter.Play(anim, ref animState, "Kart_Idle");
        if (human) { nameTag.gameObject.SetActive(false); count.gameObject.SetActive(false); }   // your hand and count are on the screen
    }

    public void Act(string state, float seconds) { action = state; actionUntil = Time.time + seconds; }

    public void ShowCards(int n)
    {
        count.text = n == 0 ? "¡SIN CARTAS!" : n + (n == 1 ? " carta" : " cartas");
        count.color = n <= 2 ? new Color(1f, .8f, .3f) : Color.white;
        if (n == shown) return; shown = n;
        foreach (var b in backs) Destroy(b); backs.Clear();
        if (IsHuman) return;   // your own cards are on the screen
        var m = EscapeKit.Paint(new Color(.25f, .35f, .85f), .3f);
        for (int i = 0; i < n; i++)
        {
            float a = (i - (n - 1) * .5f) * 7f;
            var c = EscapeKit.Block(fan, "Carta", Quaternion.Euler(0, 0, -a) * new Vector3(0, .25f, 0) + new Vector3(0, -.25f, -i * .004f), new Vector3(.32f, .45f, .01f), m, .01f, false, new Vector3(0, 0, -a));
            backs.Add(c);
        }
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null) { nameTag.transform.rotation = cam.transform.rotation; count.transform.rotation = cam.transform.rotation; }
        string s = Time.time < actionUntil ? action : "Kart_Idle";
        PartyCharacter.Play(anim, ref animState, s);
    }
}
