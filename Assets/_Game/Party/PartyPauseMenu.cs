using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menú de pausa común de TODOS los minijuegos (2026-11-21). Botón ☰ arriba a la izquierda (PC y móvil), Escape o
/// Start del mando. Opciones: CONTINUAR · CONFIGURACIÓN (volumen, música, sensibilidad de cámara con ratón y táctil,
/// pantalla, bots) · VOLVER AL MENÚ · SALIR DEL JUEGO (estas dos piden confirmación).
/// Sin conexión congela el juego (Time.timeScale = 0); en línea la partida sigue para los demás, pero tu jugador deja
/// de recibir órdenes (se pone el Paused del director del minijuego, que ya bloqueaba su entrada).
/// Sustituye a los menús de pausa propios de cada minijuego (su Escape ya no los abre).
/// </summary>
public sealed class PartyPauseMenu : MonoBehaviour
{
    public static PartyPauseMenu Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.open;

    Canvas canvas; GameObject menuButton, panel; Text title, note, menuText, quitText; bool open, confirmMenu, confirmQuit;
    float savedScale = 1f; bool frozeTime; CursorLockMode savedLock; bool savedVisible;
    Component target; string scene = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (Instance != null) return;
        var go = new GameObject("Menú de pausa"); DontDestroyOnLoad(go);
        Instance = go.AddComponent<PartyPauseMenu>();
    }

    /// <summary>Solo en los minijuegos (no en el menú principal ni en la plaza, que tienen el suyo).</summary>
    public static bool InGame(string s) => PartyGames.FromScene(s) >= 0;
    static bool Online => PartyLink.Active || (MultiverseParty.Instance != null && MultiverseParty.Instance.Online);

    void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5000;
        var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();
        BuildButton(); BuildPanel();
        SceneManager.sceneLoaded += (s, m) => OnScene(s.name);
        OnScene(SceneManager.GetActiveScene().name);
    }

    void OnScene(string s)
    {
        if (open) Close(false);
        scene = s; target = null;
        menuButton.SetActive(InGame(s));
        // 2026-11-25: en los juegos con panel arriba a la izquierda el botón ☰ va debajo del panel (antes lo tapaba).
        buttonY = s == "InvasionZombi" ? -140 : s == "CarrerasLocas" ? -180 : s == "SalaDeEscape" ? -244 : s == "ArenaDelCaos" ? -110 : -18;
        PlaceButton();
    }

    float buttonY = -18; Rect placedFor;
    /// <summary>2026-11-25: dentro de la zona segura de la pantalla (muesca / bordes curvos del celular) y más grande al tocar.</summary>
    void PlaceButton()
    {
        if (menuButton == null || canvas == null) return;
        var safe = Screen.safeArea; placedFor = safe;
        float k = Mathf.Max(.01f, canvas.scaleFactor);
        bool touch = Application.isMobilePlatform || UnityEngine.InputSystem.Touchscreen.current != null;
        float left = safe.xMin / k + (touch ? 26f : 0f), top = (Screen.height - safe.yMax) / k + (touch ? 6f : 0f);
        var r = (RectTransform)menuButton.transform;
        r.sizeDelta = touch ? new Vector2(78, 78) : new Vector2(58, 58);
        r.localScale = Vector3.one;
        r.anchoredPosition = new Vector2(18 + left, buttonY - top);
    }

    void LateUpdate() { if (menuButton != null && menuButton.activeSelf && Screen.safeArea != placedFor) PlaceButton(); }

    // ------------------------------------------------------------------ construcción

    void BuildButton()
    {
        var b = Rect("Botón ☰", transform, new Vector2(0, 1), new Vector2(18, -18), new Vector2(58, 58), new Vector2(0, 1));
        var img = b.gameObject.AddComponent<Image>(); img.sprite = MultiverseUI.Rounded; img.type = Image.Type.Sliced; img.color = new Color(.1f, .08f, .18f, .82f);
        var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = img; btn.onClick.AddListener(() => { if (!open) Open(); else Close(); });
        for (int i = 0; i < 3; i++)
        {
            var bar = Rect("Raya", b, new Vector2(.5f, .5f), new Vector2(0, 12 - i * 12), new Vector2(32, 6), new Vector2(.5f, .5f));
            var bi = bar.gameObject.AddComponent<Image>(); bi.sprite = MultiverseUI.Pill; bi.type = Image.Type.Sliced; bi.color = Color.white; bi.raycastTarget = false;
        }
        menuButton = b.gameObject;
    }

    void BuildPanel()
    {
        var dim = Rect("Pausa", transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);
        panel = dim.gameObject;
        var card = Rect("Tarjeta", dim, new Vector2(.5f, .5f), Vector2.zero, new Vector2(470, 520), new Vector2(.5f, .5f));
        card.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .3f, .97f);
        Label("PAUSA", card, new Vector2(0, 212), new Vector2(430, 54), 40, new Color(1f, .8f, .3f));
        title = Label("", card, new Vector2(0, 170), new Vector2(430, 30), 18, new Color(1f, .97f, .9f));
        Btn(card, "CONTINUAR", new Vector2(0, 100), new Color(.5f, 1f, .55f), () => Close());
        Btn(card, "CONFIGURACIÓN", new Vector2(0, 28), new Color(.35f, .9f, 1f), () => MultiverseSettingsPanel.Toggle(transform));
        menuText = Btn(card, "VOLVER AL MENÚ", new Vector2(0, -44), new Color(1f, .74f, .22f), () =>
        {
            if (!confirmMenu) { confirmMenu = true; confirmQuit = false; Refresh(); return; }
            GoToMenu();
        });
        quitText = Btn(card, "SALIR DEL JUEGO", new Vector2(0, -116), new Color(1f, .45f, .4f), () =>
        {
            if (!confirmQuit) { confirmQuit = true; confirmMenu = false; Refresh(); return; }
            QuitGame();
        });
        note = Label("", card, new Vector2(0, -196), new Vector2(430, 60), 14, new Color(.85f, .9f, 1f));
        note.font = MultiverseUI.BodyFont;
        MultiverseUI.Skin(panel, MultiverseUI.Mode.Hub);
        panel.SetActive(false);
    }

    Text Btn(Transform parent, string text, Vector2 pos, Color color, Action click)
    {
        var r = Rect(text, parent, new Vector2(.5f, .5f), pos, new Vector2(330, 58), new Vector2(.5f, .5f));
        var img = r.gameObject.AddComponent<Image>(); img.color = color;
        var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => click());
        var t = Label(text, r, Vector2.zero, new Vector2(320, 52), 22, new Color(.1f, .08f, .05f));
        return t;
    }

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }

    static Text Label(string value, Transform parent, Vector2 pos, Vector2 size, int pt, Color color)
    {
        var t = Rect("Texto", parent, new Vector2(.5f, .5f), pos, size, new Vector2(.5f, .5f)).gameObject.AddComponent<Text>();
        t.font = MultiverseUI.DisplayFont; t.text = value; t.fontSize = pt; t.color = color; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(9, pt / 2); t.resizeTextMaxSize = pt;
        return t;
    }

    // ------------------------------------------------------------------ abrir / cerrar

    void Update()
    {
        bool game = InGame(SceneManager.GetActiveScene().name);
        var p = MultiverseParty.Instance;
        bool hidden = !game || (p != null && p.Loading) || PartyGameIntro.Holding;
        canvas.enabled = !hidden || open;
        if (hidden) { if (open) Close(false); return; }
        var k = Keyboard.current; var g = Gamepad.current;
        bool esc = MobileControls.BackPressed();   // 2026-11-27: también la flecha de atrás del móvil
        bool start = g != null && g.startButton.wasPressedThisFrame;
        if (esc || start)
        {
            if (MultiverseSettingsPanel.IsOpen) { MultiverseSettingsPanel.Toggle(transform); }
            else if (open) Close();
            else if (!Blocked())
            {
                Open();
                // 2026-11-27 · en el móvil, la flecha de atrás abre directamente la configuración (atrás otra vez la cierra).
                if (esc && MobileControls.Enabled) MultiverseSettingsPanel.Toggle(transform);
            }
        }
        if (open)
        {
            // Mientras el menú está abierto el ratón se ve (algunas cámaras lo bloquean cada fotograma).
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (frozeTime && Time.timeScale != 0f) Time.timeScale = 0f;
        }
    }

    /// <summary>Escape ya tiene otro uso en ese momento (chat, terminal, teclado de la sala, golpe de golf cargando…).</summary>
    bool Blocked()
    {
        if (PartyChat.IsOpen) return true;
        var mortal = FindAnyObjectByType<MortalCodeHUD>(); if (mortal != null && mortal.TerminalOpen) return true;
        var esc = FindAnyObjectByType<EscapeHUD>(); if (esc != null && esc.KeypadOpen) return true;
        var golf = FindAnyObjectByType<GolfDirector>(); if (golf != null && golf.Human != null && golf.Human.State == GolfPlayer.Phase.Charging) return true;
        if (PirateSession.Instance != null && !MultiverseParty.InMatch) return true;   // Arena abierta sola: su propio menú de conexión
        return false;
    }

    public void Open()
    {
        if (open) return;
        open = true; confirmMenu = confirmQuit = false;
        savedLock = Cursor.lockState; savedVisible = Cursor.visible;
        bool online = Online;
        target = FindTarget();
        SetGamePaused(true, online);
        frozeTime = !online;
        if (frozeTime) { savedScale = Time.timeScale; Time.timeScale = 0f; AudioListener.pause = true; }
        int game = PartyGames.FromScene(SceneManager.GetActiveScene().name);
        title.text = game >= 0 ? PartyGames.All[game].Title : "";
        panel.SetActive(true); Refresh();
        if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        MultiverseUI.PlayClick(false);
    }

    public void Close(bool restore = true)
    {
        if (!open) return;
        open = false; confirmMenu = confirmQuit = false;
        if (MultiverseSettingsPanel.IsOpen) MultiverseSettingsPanel.Toggle(transform);
        panel.SetActive(false);
        SetGamePaused(false, !frozeTime);
        if (frozeTime) { Time.timeScale = savedScale <= 0f ? 1f : savedScale; AudioListener.pause = false; frozeTime = false; }
        if (restore) { Cursor.lockState = savedLock; Cursor.visible = savedVisible; }
    }

    void Refresh()
    {
        bool match = MultiverseParty.InMatch;
        menuText.text = confirmMenu ? "¿SEGURO? PULSA OTRA VEZ" : "VOLVER AL MENÚ";
        quitText.text = confirmQuit ? "¿SEGURO? PULSA OTRA VEZ" : "SALIR DEL JUEGO";
        note.text = confirmMenu && match ? "Saldrás de la fiesta" + (Online ? " (tu sitio lo ocupará un bot; puedes volver con UNIRSE)." : ".")
            : confirmQuit ? "Se cerrará el juego."
            : Online ? "En línea la partida sigue para los demás mientras estás aquí."
            : "El juego está en pausa.  Esc o ☰ para continuar.";
    }

    // ------------------------------------------------------------------ el minijuego

    /// <summary>El director del minijuego: el que tiene Paused (los de juguete) o SetPaused (Carreras Locas).</summary>
    static Component FindTarget()
    {
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (mb == null || mb is PartyPauseMenu) continue;
            var t = mb.GetType();
            if (t.GetMethod("SetPaused", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(bool) }, null) != null) return mb;
            var p = t.GetProperty("Paused", BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.PropertyType == typeof(bool) && p.CanWrite && p.GetSetMethod() != null && t.Name.EndsWith("Director")) return mb;
        }
        return null;
    }

    void SetGamePaused(bool paused, bool online)
    {
        if (target == null) return;
        try
        {
            var t = target.GetType();
            var m = t.GetMethod("SetPaused", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(bool) }, null);
            if (m != null) { if (!online) m.Invoke(target, new object[] { paused }); return; }
            var p = t.GetProperty("Paused", BindingFlags.Public | BindingFlags.Instance);
            p?.SetValue(target, paused);
        }
        catch (Exception e) { Debug.LogWarning("Pausa: " + e.Message); }
    }

    void GoToMenu()
    {
        Close(false);
        Time.timeScale = 1f; AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        if (MultiverseParty.Instance != null) MultiverseParty.Instance.LeaveToMenu();
        else if (Application.CanStreamedLevelBeLoaded(MultiverseParty.MenuScene)) SceneManager.LoadScene(MultiverseParty.MenuScene);
    }

    void QuitGame()
    {
        Close(false);
        Time.timeScale = 1f; AudioListener.pause = false;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
