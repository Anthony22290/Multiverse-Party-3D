using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 2026-11-21 · Chat de la fiesta, en la plaza y dentro de cualquier minijuego:
///   H (o T en la plaza, o el botón CHAT) abre el panel: escribir un mensaje (Enter), 12 reacciones con dibujo,
///   frases rápidas y la lista de JUGADORES (donde el anfitrión puede expulsar).
/// Mientras escribes, el teclado del juego se desactiva para que el personaje no se mueva.
/// Los mensajes pasan por el anfitrión (MultiverseParty.Say / React) y él los reparte a todos.
/// </summary>
public sealed class PartyChat : MonoBehaviour
{
    public static PartyChat Instance { get; private set; }
    public const int ReactionCount = 12;
    public static readonly string[] ReactionNames = { "Risa", "Amor", "¡Wow!", "Llorar", "Enfado", "Genial", "Fuego", "Estrella", "GG", "Calavera", "Fiesta", "Zzz" };
    /// <summary>La plaza escucha para poner burbujas y dibujos encima de cada personaje.</summary>
    public static event Action<int, string> OnText;
    public static event Action<int, int> OnReaction;
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;

    static Texture2D[] icons;
    public static Texture2D Icon(int id)
    {
        if (icons == null) { icons = new Texture2D[ReactionCount]; for (int i = 0; i < ReactionCount; i++) icons[i] = Resources.Load<Texture2D>("PartyReactions/r" + i); }
        return id >= 0 && id < ReactionCount ? icons[id] : null;
    }

    MultiverseParty party;
    Canvas canvas;
    GameObject panel, playersPanel, feedBack, chatButton;
    InputField field;
    Text feedText, playersHint;
    RectTransform popups, playersList;
    readonly List<(string text, float at, bool bot)> feed = new List<(string, float, bool)>();   // 2026-11-25: bot = frase de un bot (no pasa de la plaza a los minijuegos)
    string feedScene;
    readonly int[] seenChat = Enumerable.Repeat(int.MinValue, MultiverseParty.MaxSize).ToArray();
    Keyboard disabledKeyboard;
    CursorLockMode savedLock; bool savedVisible;
    int focusFrames;
    float nextPlayers; int confirmKick = -1; float confirmUntil;
    static readonly Color Cream = new Color(1f, .97f, .9f), Gold = new Color(1f, .8f, .3f);

    void Awake() { Instance = this; party = GetComponent<MultiverseParty>(); }
    void OnDestroy() { if (Instance == this) Instance = null; RestoreKeyboard(); }

    public static string CleanText(string text)
    {
        text = (text ?? "").Replace('\n', ' ').Replace('\r', ' ').Replace("<", "‹").Replace(">", "›").Trim();
        text = new string(text.Where(c => !char.IsControl(c)).ToArray());
        return text.Length > 100 ? text.Substring(0, 100) : text;
    }

    // ------------------------------------------------------------------ recibir
    public static void Receive(int member, string text)
    {
        var c = Instance; if (c == null || c.party == null || member < 0 || member >= c.party.Members.Count) return;
        c.AddFeed(c.NameTag(member) + ": " + CleanText(text));
        OnText?.Invoke(member, text);
    }

    public static void ReceiveReaction(int member, int id)
    {
        var c = Instance; if (c == null || c.party == null || member < 0 || member >= c.party.Members.Count) return;
        id = Mathf.Clamp(id, 0, ReactionCount - 1);
        bool hub = SceneManager.GetActiveScene().name == MultiverseParty.HubScene;
        if (!hub) c.Popup(member, id);
        if (OnReaction != null) OnReaction(member, id);
    }

    string NameTag(int member)
    {
        var m = party.Members[member];
        return "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(party.ColorOf(member), Color.white, .2f)) + ">" + m.Name + (member == party.LocalIndex ? " (tú)" : "") + "</color>";
    }

    void AddFeed(string line, bool bot = false)
    {
        Build();
        feed.Add((line, Time.unscaledTime, bot));
        if (feed.Count > 30) feed.RemoveAt(0);
        RefreshFeed();
    }

    // ------------------------------------------------------------------ construir
    void Build()
    {
        if (canvas != null) return;
        var root = new GameObject("Chat de la fiesta", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 290;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = .5f; scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // Historial (abajo a la izquierda, encima de los botones táctiles del móvil).
        feedBack = Box("Historial", root.transform, new Vector2(0, 0), new Vector2(16, 168), new Vector2(400, 176), new Color(.05f, .08f, .18f, .78f));
        feedText = Label(feedBack.transform, "", 16, Vector2.zero, new Vector2(380, 166), Cream, TextAnchor.LowerLeft);
        feedText.horizontalOverflow = HorizontalWrapMode.Wrap; feedText.verticalOverflow = VerticalWrapMode.Truncate;

        chatButton = Btn(root.transform, "CHAT · H", new Vector2(16, 126), new Vector2(132, 36), () => Toggle(), 16).gameObject;
        var cbr = (RectTransform)chatButton.transform; cbr.anchorMin = cbr.anchorMax = Vector2.zero; cbr.pivot = Vector2.zero; cbr.anchoredPosition = new Vector2(16, 126);

        popups = new GameObject("Reacciones", typeof(RectTransform)).GetComponent<RectTransform>();
        popups.SetParent(root.transform, false); popups.anchorMin = popups.anchorMax = Vector2.zero; popups.anchoredPosition = new Vector2(450, 190);

        // Panel (encima del historial).
        panel = Box("Panel del chat", root.transform, new Vector2(0, 0), new Vector2(16, 352), new Vector2(560, 266), new Color(.1f, .16f, .32f, .96f));
        var pr = panel.transform;
        Label(pr, "CHAT  ·  Enter envía  ·  Esc cierra", 15, new Vector2(0, 116), new Vector2(520, 24), Gold, TextAnchor.MiddleCenter);
        field = Field(pr, new Vector2(-62, 80), new Vector2(410, 42));
        field.onSubmit.AddListener(v => { SendText(v); });
        field.onEndEdit.AddListener(_ => { if (field.wasCanceled) Close(); });
        Btn(pr, "ENVIAR", new Vector2(212, 80), new Vector2(110, 42), () => SendText(field.text), 17);
        for (int i = 0; i < ReactionCount; i++)
        {
            int id = i;
            var b = Btn(pr, "", new Vector2(-238 + i * 43.3f, 30), new Vector2(40, 40), () => SendReaction(id), 10);
            var img = new GameObject("Dibujo", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            img.rectTransform.SetParent(b.transform, false); img.rectTransform.sizeDelta = new Vector2(34, 34); img.texture = Icon(id); img.raycastTarget = false;
            b.GetComponent<Image>().color = new Color(1, 1, 1, .12f);
        }
        for (int i = 0; i < MultiverseParty.ChatPhrases.Length; i++)
        {
            int id = i;
            Btn(pr, MultiverseParty.ChatPhrases[i], new Vector2(-198 + (i % 4) * 132, -22 - (i / 4) * 38), new Vector2(126, 32), () => SendPhrase(id), 14);
        }
        Btn(pr, "JUGADORES", new Vector2(-120, -104), new Vector2(200, 36), TogglePlayers, 16);
        Btn(pr, "CERRAR", new Vector2(120, -104), new Vector2(200, 36), Close, 16);
        panel.SetActive(false);

        // Jugadores (centro).
        playersPanel = Box("Jugadores", root.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 470), new Color(.1f, .16f, .32f, .98f));
        ((RectTransform)playersPanel.transform).pivot = new Vector2(.5f, .5f);
        Label(playersPanel.transform, "JUGADORES", 28, new Vector2(0, 200), new Vector2(560, 40), Gold, TextAnchor.MiddleCenter);
        playersHint = Label(playersPanel.transform, "", 15, new Vector2(0, 168), new Vector2(560, 26), Cream, TextAnchor.MiddleCenter);
        playersList = new GameObject("Lista", typeof(RectTransform)).GetComponent<RectTransform>();
        playersList.SetParent(playersPanel.transform, false); playersList.sizeDelta = new Vector2(560, 330); playersList.anchoredPosition = new Vector2(0, -8);
        Btn(playersPanel.transform, "CERRAR", new Vector2(0, -200), new Vector2(220, 42), TogglePlayers, 18);
        playersPanel.SetActive(false);

        MultiverseUI.Skin(root, MultiverseUI.Mode.Hub, false);
        foreach (var o in feedBack.GetComponents<Shadow>()) Destroy(o);   // el borde dorado se transparentaba (se veía marrón)
        feedBack.GetComponent<Image>().color = new Color(.05f, .08f, .18f, .78f);
        var pr2 = (RectTransform)panel.transform; pr2.anchorMin = pr2.anchorMax = pr2.pivot = new Vector2(.5f, .5f); pr2.anchoredPosition = new Vector2(0, 40);
        RefreshFeed();
    }

    GameObject Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var r = go.GetComponent<RectTransform>(); r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor; r.pivot = Vector2.zero; r.anchoredPosition = pos; r.sizeDelta = size;
        go.GetComponent<Image>().color = color;
        return go;
    }

    Text Label(Transform parent, string value, int size, Vector2 pos, Vector2 box, Color color, TextAnchor align)
    {
        var go = new GameObject("Texto", typeof(RectTransform), typeof(Text));
        var r = go.GetComponent<RectTransform>(); r.SetParent(parent, false); r.anchoredPosition = pos; r.sizeDelta = box;
        var t = go.GetComponent<Text>(); t.font = MultiverseUI.BodyFont; t.text = value; t.fontSize = size; t.color = color; t.alignment = align;
        t.raycastTarget = false; t.supportRichText = true;
        return t;
    }

    Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction action, int pt)
    {
        var go = new GameObject(label.Length > 0 ? label : "Reacción", typeof(RectTransform), typeof(Image), typeof(Button));
        var r = go.GetComponent<RectTransform>(); r.SetParent(parent, false); r.anchoredPosition = pos; r.sizeDelta = size;
        go.GetComponent<Image>().color = Gold;
        var b = go.GetComponent<Button>(); b.onClick.AddListener(action);
        if (label.Length > 0) { var t = Label(r, label, pt, Vector2.zero, size - new Vector2(12, 4), new Color(.16f, .1f, .04f), TextAnchor.MiddleCenter); t.font = MultiverseUI.DisplayFont; }
        return b;
    }

    InputField Field(Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Escribe", typeof(RectTransform), typeof(Image), typeof(InputField));
        var r = go.GetComponent<RectTransform>(); r.SetParent(parent, false); r.anchoredPosition = pos; r.sizeDelta = size;
        var f = go.GetComponent<InputField>();
        var text = Label(r, "", 18, Vector2.zero, size - new Vector2(28, 6), new Color(.05f, .07f, .14f), TextAnchor.MiddleLeft); text.supportRichText = false;
        var ph = Label(r, "Escribe un mensaje…", 17, Vector2.zero, size - new Vector2(28, 6), new Color(.4f, .42f, .5f), TextAnchor.MiddleLeft); ph.fontStyle = FontStyle.Italic;
        f.textComponent = text; f.placeholder = ph; f.characterLimit = 100; f.lineType = InputField.LineType.SingleLine;
        return f;
    }

    // ------------------------------------------------------------------ abrir / cerrar
    public void Toggle() { if (IsOpen) Close(); else Open(); }

    public void Open()
    {
        Build();
        if (panel.activeSelf) return;
        panel.SetActive(true);
        savedLock = Cursor.lockState; savedVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        var kb = Keyboard.current;
        if (kb != null && kb.enabled) { InputSystem.DisableDevice(kb); disabledKeyboard = kb; }
        field.text = ""; focusFrames = 2;
        RefreshFeed();
    }

    public void Close()
    {
        if (panel == null || !panel.activeSelf) return;
        panel.SetActive(false);
        if (playersPanel.activeSelf) playersPanel.SetActive(false);
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == field.gameObject) EventSystem.current.SetSelectedGameObject(null);
        RestoreKeyboard();
        Cursor.lockState = savedLock; Cursor.visible = savedVisible;
        RefreshFeed();
    }

    void RestoreKeyboard()
    {
        if (disabledKeyboard == null) return;
        var kb = disabledKeyboard; disabledKeyboard = null;
        try { InputSystem.EnableDevice(kb); InputSystem.ResetDevice(kb); } catch (Exception) { }
    }

    public void TogglePlayers()
    {
        Build();
        playersPanel.SetActive(!playersPanel.activeSelf);
        confirmKick = -1; nextPlayers = 0;
        if (playersPanel.activeSelf && !panel.activeSelf) { savedLock = Cursor.lockState; savedVisible = Cursor.visible; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }

    // ------------------------------------------------------------------ enviar
    void SendText(string text)
    {
        text = CleanText(text);
        if (text.Length > 0 && party != null) { party.Say(text); PartyProfile.CountMessage(); }
        field.text = "";
        Close();
    }

    void SendReaction(int id)
    {
        if (party == null) return;
        party.React(id); PartyProfile.CountReaction();
        focusFrames = 1;
    }

    void SendPhrase(int id) { if (party != null) party.Chat(id); Close(); }

    // ------------------------------------------------------------------ bucle
    bool Blocked()
    {
        if (party == null || SceneManager.GetActiveScene().name == MultiverseParty.MenuScene || party.Loading) return true;
        if (MultiverseSettingsPanel.IsOpen) return true;
        var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (sel != null && sel.GetComponent<InputField>() != null) return true;
        var esc = FindEscapeHud();
        return esc != null && esc.KeypadOpen;
    }

    EscapeHUD escHud; string escScene;
    EscapeHUD FindEscapeHud()
    {
        string s = SceneManager.GetActiveScene().name;
        if (s != escScene) { escScene = s; escHud = FindAnyObjectByType<EscapeHUD>(); }
        return escHud;
    }

    string layoutScene;
    /// <summary>En la plaza el historial va a la derecha (a la izquierda están el marcador y las cartas); en los minijuegos, a la izquierda.
    /// 2026-11-25: Invasión Zombi y Código Mortal tienen paneles a la izquierda → derecha; Carreras Locas → encima del panel del objeto.</summary>
    void Layout(string scene)
    {
        if (layoutScene == scene) return; layoutScene = scene;
        bool hub = scene == MultiverseParty.HubScene;
        bool right = hub || scene == "InvasionZombi" || scene == "CodigoMortal";
        float buttonY = hub ? 260 : scene == "CarrerasLocas" ? 262 : 126;
        void Place(RectTransform r, Vector2 pos)
        {
            var a = right ? new Vector2(1, 0) : Vector2.zero;
            r.anchorMin = r.anchorMax = r.pivot = a; r.anchoredPosition = right ? new Vector2(-pos.x, pos.y) : pos;
        }
        Place((RectTransform)feedBack.transform, new Vector2(16, buttonY + 42));
        Place((RectTransform)chatButton.transform, new Vector2(16, buttonY));
        feedText.alignment = right ? TextAnchor.LowerRight : TextAnchor.LowerLeft;
    }

    void Update()
    {
        if (party == null) return;
        Build();
        Layout(SceneManager.GetActiveScene().name);
        bool menu = SceneManager.GetActiveScene().name == MultiverseParty.MenuScene;
        canvas.enabled = !menu && !party.Loading;
        if (menu) { if (IsOpen) Close(); return; }

        var kb = Keyboard.current;
        if (!IsOpen && kb != null && kb.enabled && kb.hKey.wasPressedThisFrame && !Blocked()) Open();
        if (IsOpen && focusFrames > 0 && --focusFrames == 0) { field.Select(); field.ActivateInputField(); }

        // Frases rápidas (también las de los bots en la plaza) al historial, en cualquier escena.
        for (int i = 0; i < party.Members.Count && i < MultiverseParty.MaxSize; i++)
        {
            var m = party.Members[i];
            if (m.ChatSeq == seenChat[i]) continue;
            bool first = seenChat[i] == int.MinValue; seenChat[i] = m.ChatSeq;
            if (!first) AddFeed(NameTag(i) + ": " + MultiverseParty.ChatPhrases[Mathf.Clamp(m.ChatId, 0, MultiverseParty.ChatPhrases.Length - 1)], m.Bot);
        }
        // 2026-11-25: al cambiar de escena se olvidan las frases de los bots (antes los minijuegos empezaban con "¡Hola!" de la plaza).
        string sceneNow = SceneManager.GetActiveScene().name;
        if (sceneNow != feedScene) { feedScene = sceneNow; if (feed.RemoveAll(f => f.bot) > 0) RefreshFeed();
        }

        if (Time.unscaledTime > nextFade) { nextFade = Time.unscaledTime + .5f; RefreshFeed(); }
        if (playersPanel.activeSelf && Time.unscaledTime > nextPlayers) { nextPlayers = Time.unscaledTime + .5f; FillPlayers(); }
        chatButton.SetActive(!IsOpen);
        if (party.Online && !party.Seated && IsOpen) Close();
    }

    float nextFade;

    void OnGUI()
    {
        // El teclado del Input System está apagado mientras escribes: Esc y Enter llegan por aquí.
        if (!IsOpen) return;
        var e = Event.current;
        if (e.type != EventType.KeyDown) return;
        if (e.keyCode == KeyCode.Escape) { Close(); e.Use(); }
        else if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && !field.isFocused) { field.Select(); field.ActivateInputField(); e.Use(); }
    }

    void RefreshFeed()
    {
        if (feedText == null) return;
        float now = Time.unscaledTime;
        var lines = IsOpen ? feed.Skip(Mathf.Max(0, feed.Count - 8)).Select(f => f.text).ToList()
                           : feed.Where(f => now - f.at < 7f).Select(f => f.text).ToList();
        if (!IsOpen && lines.Count > 4) lines = lines.Skip(lines.Count - 4).ToList();
        feedText.text = string.Join("\n", lines);
        bool show = IsOpen || lines.Count > 0;
        if (feedBack.activeSelf != show) feedBack.SetActive(show);
        // 2026-11-25: el cuadro se ajusta a lo escrito (antes era siempre un rectángulo grande, aunque hubiera una línea).
        if (show)
        {
            float w = IsOpen ? 400f : Mathf.Clamp(feedText.preferredWidth + 24f, 120f, 400f);
            feedText.rectTransform.sizeDelta = new Vector2(w - 20f, 400f);
            float h = IsOpen ? 176f : Mathf.Clamp(feedText.preferredHeight + 12f, 30f, 176f);
            ((RectTransform)feedBack.transform).sizeDelta = new Vector2(w, h);
            feedText.rectTransform.sizeDelta = new Vector2(w - 20f, h - 10f);
        }
        feedBack.GetComponent<Image>().color = new Color(.05f, .08f, .18f, IsOpen ? .88f : .55f);
    }

    // ------------------------------------------------------------------ reacciones fuera de la plaza
    void Popup(int member, int id)
    {
        Build();
        var go = new GameObject("Reacción", typeof(RectTransform), typeof(CanvasGroup));
        var r = go.GetComponent<RectTransform>(); r.SetParent(popups, false);
        r.anchoredPosition = new Vector2(UnityEngine.Random.Range(-20f, 220f), 0);
        var img = new GameObject("Dibujo", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        img.rectTransform.SetParent(r, false); img.rectTransform.sizeDelta = new Vector2(76, 76); img.texture = Icon(id); img.raycastTarget = false;
        var t = Label(r, NameTag(member), 16, new Vector2(0, -50), new Vector2(200, 24), Cream, TextAnchor.MiddleCenter);
        t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .8f);
        go.AddComponent<PartyReactionFloat>();
    }

    // ------------------------------------------------------------------ jugadores y expulsar
    void FillPlayers()
    {
        for (int i = playersList.childCount - 1; i >= 0; i--) Destroy(playersList.GetChild(i).gameObject);
        bool host = party.Online && party.IsHost;
        playersHint.text = !party.Online ? "Partida sin conexión: el resto son bots."
                         : host ? "Eres el anfitrión: puedes expulsar a quien moleste (no podrá volver a entrar)."
                         : "Sala " + party.RoomCode + " · solo el anfitrión puede expulsar.";
        for (int i = 0; i < party.Members.Count; i++)
        {
            int member = i; var m = party.Members[i];
            var row = new GameObject("Fila " + m.Name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            row.SetParent(playersList, false); row.anchoredPosition = new Vector2(0, 140 - i * 54); row.sizeDelta = new Vector2(540, 48);
            row.GetComponent<Image>().color = new Color(1, 1, 1, i == party.LocalIndex ? .14f : .06f);
            var sw = new GameObject("Color", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            sw.SetParent(row, false); sw.anchoredPosition = new Vector2(-250, 0); sw.sizeDelta = new Vector2(18, 30); sw.GetComponent<Image>().color = party.ColorOf(i);
            string role = i == party.LocalIndex ? "tú" : m.Bot ? "bot" : (party.Online && m.Ping == 0 ? "anfitrión" : "jugador");
            string ping = MultiverseParty.PingTag(m);
            var t = Label(row, "<b>" + m.Name + "</b>  <size=14><color=#AEB8D6>" + role + "</color>  " + ping + "</size>", 19, new Vector2(-80, 0), new Vector2(320, 44), Cream, TextAnchor.MiddleLeft);
            bool canKick = host && !m.Bot && i != party.LocalIndex;
            if (canKick)
            {
                bool confirming = confirmKick == i && Time.unscaledTime < confirmUntil;
                var b = Btn(row, confirming ? "¿SEGURO? SÍ" : "EXPULSAR", new Vector2(190, 0), new Vector2(150, 38), () =>
                {
                    if (confirmKick == member && Time.unscaledTime < confirmUntil) { party.HostKick(member); confirmKick = -1; }
                    else { confirmKick = member; confirmUntil = Time.unscaledTime + 4f; }
                    nextPlayers = 0;
                }, 15);
                b.GetComponent<Image>().color = confirming ? new Color(1f, .35f, .3f) : new Color(1f, .6f, .45f);
                MultiverseUI.StyleButton(b, MultiverseUI.For(MultiverseUI.Mode.Hub));
                b.GetComponent<Image>().color = confirming ? new Color(1f, .35f, .3f) : new Color(1f, .62f, .45f);
            }
        }
    }
}

/// <summary>Un dibujo de reacción que sube y se desvanece.</summary>
public sealed class PartyReactionFloat : MonoBehaviour
{
    float t; RectTransform r; CanvasGroup g; Vector2 start;
    void Start() { r = (RectTransform)transform; g = GetComponent<CanvasGroup>(); start = r.anchoredPosition; }
    void Update()
    {
        t += Time.unscaledDeltaTime / 2.4f;
        float pop = t < .12f ? Mathf.Lerp(.4f, 1.2f, t / .12f) : t < .2f ? Mathf.Lerp(1.2f, 1f, (t - .12f) / .08f) : 1f;
        r.localScale = Vector3.one * pop;
        r.anchoredPosition = start + new Vector2(Mathf.Sin(t * 9f) * 8f, t * 150f);
        g.alpha = t < .7f ? 1f : 1f - (t - .7f) / .3f;
        if (t >= 1f) Destroy(gameObject);
    }
}
