using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>First screen of the game: pick a name, then create a room, join one with a code or play offline.</summary>
public sealed class MultiverseMainMenu : MonoBehaviour
{
    public Material atlas;
    public GameObject palm, rock, ship, barrel, chest;
    public Material wood, darkWood, water, brass;

    InputField nameField, codeField;
    GameObject logoPanel;
    Text status, sizeLabel, logoSub, rulesText, mapsLabel, orderText, goalText;
    GameObject mapsPanel;
    Button[] sizeButtons = new Button[3];
    Button createButton, joinButton, offlineButton, roomsButton, publicButton;
    GameObject roomsPanel; RectTransform roomsList; Text roomsStatus; PartyRoomBrowser browser;
    int size = 4;
    bool busy;
    Transform cameraPivot;
    readonly System.Collections.Generic.List<Animator> dancers = new System.Collections.Generic.List<Animator>();
    readonly System.Collections.Generic.List<Transform> stage = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Renderer> rings = new System.Collections.Generic.List<Renderer>();
    readonly Button[] colorButtons = new Button[6];
    Text characterLabel;
    int character, color;
    float nextWave;

    static readonly Color Ink = new Color(.05f, .07f, .14f), Cream = new Color(1f, .97f, .9f), Gold = new Color(1f, .78f, .25f);

    void Start()
    {
        Time.timeScale = 1f; AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        Application.targetFrameRate = 60; Application.runInBackground = true;
        if (MultiverseParty.Instance != null) Destroy(MultiverseParty.Instance.gameObject);
        size = Mathf.Clamp(PlayerPrefs.GetInt("Multiverse_Tamano", 4), 4, 6);
        BuildBackdrop();
        BuildUI();
        if (!PlayerPrefs.HasKey(MultiverseParty.NameKey)) OpenWelcome();   // 2026-11-29 · la primera vez: ¿cómo te llamas?
        status.text = string.IsNullOrEmpty(MultiverseParty.LastStatus) ? "Partidas de 4 a 6 jugadores · las plazas libres las ocupan bots." : MultiverseParty.LastStatus;
        MultiverseParty.LastStatus = "";
    }

    // ------------------------------------------------------------------ backdrop
    void BuildBackdrop()
    {
        RenderSettings.fog = true; RenderSettings.fogColor = new Color(.45f, .72f, .86f);
        RenderSettings.fogStartDistance = 30; RenderSettings.fogEndDistance = 110;
        RenderSettings.ambientLight = new Color(.75f, .78f, .8f);
        var sun = new GameObject("Sol").AddComponent<Light>(); sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(42, -30, 0); sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
        sun.color = new Color(1f, .95f, .86f);

        var world = new GameObject("Fondo del menú").transform;
        Prim(PrimitiveType.Cube, world, "Mar", new Vector3(0, -1.2f, 0), new Vector3(260, .2f, 260), water, new Color(.2f, .55f, .75f));
        Prim(PrimitiveType.Cylinder, world, "Isla", new Vector3(0, -.6f, 0), new Vector3(22, 1f, 22), null, new Color(.96f, .85f, .55f));
        Prim(PrimitiveType.Cylinder, world, "Escenario", new Vector3(0, .1f, 0), new Vector3(11, .35f, 11), wood, new Color(.6f, .4f, .25f));
        Prim(PrimitiveType.Cylinder, world, "Escenario centro", new Vector3(0, .32f, 0), new Vector3(6.5f, .12f, 6.5f), brass, new Color(1f, .75f, .3f));
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.PI * 2 / 10f;
            var pos = new Vector3(Mathf.Sin(a) * 7.6f, 1.6f, Mathf.Cos(a) * 7.6f);
            Prim(PrimitiveType.Cylinder, world, "Poste", pos, new Vector3(.25f, 1.6f, .25f), darkWood, new Color(.35f, .22f, .14f));
            var bulb = Prim(PrimitiveType.Sphere, world, "Farol", pos + Vector3.up * 1.75f, Vector3.one * .55f, null, MultiverseParty.Colors[i % 6]);
            MakeGlow(bulb, MultiverseParty.Colors[i % 6]);
        }
        Decor(palm, world, new Vector3(-9, 0, 6), 6f, 20); Decor(palm, world, new Vector3(9.5f, 0, 5), 5.4f, -40);
        Decor(palm, world, new Vector3(-6, 0, -9), 5f, 80); Decor(rock, world, new Vector3(8, 0, -7), 2f, 10);
        Decor(barrel, world, new Vector3(-4.6f, .3f, 4.8f), 1.1f, 0); Decor(chest, world, new Vector3(4.5f, .3f, 4.6f), 1.2f, 200);
        Decor(ship, world, new Vector3(-28, -1f, 30), 12f, 130);

        // 2026-11-21 · Tus personajes de juguete (Fiesteros): tú en el centro con tu traje y 4 amigos bailando detrás.
        for (int i = 0; i < 5; i++)
        {
            Vector3 at = i == 0 ? new Vector3(0, .4f, -2.2f) : new Vector3(new[] { -3.4f, -1.3f, 1.3f, 3.4f }[i - 1], .4f, i == 2 || i == 3 ? .4f : -.4f);
            var root = new GameObject(i == 0 ? "Tu Fiestero" : "Amigo " + i).transform; root.SetParent(world, false);
            root.position = at;
            root.rotation = Quaternion.LookRotation(new Vector3(-1.5f, 0, -12) - root.position);
            var visual = PartyOutfit.Spawn(root, i == 0 ? 1.75f : 1.45f, -1, 4242 + i * 97 + System.DateTime.Now.DayOfYear);
            var ring = Prim(PrimitiveType.Cylinder, root, "Aro", root.position + Vector3.up * .05f, new Vector3(1.3f, .03f, 1.3f), null, Color.gray);
            rings.Add(ring.GetComponent<Renderer>()); stage.Add(root);
            var anim = visual != null ? visual.GetComponentInChildren<Animator>() : null;
            if (anim != null) anim.CrossFadeInFixedTime(i == 0 ? "Idle" : "Dance", .1f, 0, Random.value);
            dancers.Add(anim);
            if (i == 0) { myLook = visual != null ? visual.GetComponent<CharacterLook>() : null; myRoot = root; }
        }
        LoadOutfit();

        var cam = Camera.main;
        if (cam == null) { var cg = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); cg.tag = "MainCamera"; cam = cg.GetComponent<Camera>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.45f, .74f, .9f); cam.fieldOfView = 45;
        cameraPivot = new GameObject("Pivote cámara").transform;
        cam.transform.SetParent(cameraPivot, false);
        cam.transform.localPosition = new Vector3(-3.2f, 3.6f, -13.5f);
        cam.transform.localRotation = Quaternion.Euler(11, 12, 0);
        if (PartyMusic.Play(gameObject, "menu", .45f) == null && FindAnyObjectByType<MultiverseMusicStub>() == null) gameObject.AddComponent<MultiverseMusicStub>();
    }

    GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Color tint)
    {
        var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent, false);
        go.transform.position = pos; go.transform.localScale = scale;
        Destroy(go.GetComponent<Collider>());
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        else { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.color = tint; m.SetFloat("_Smoothness", .25f); r.sharedMaterial = m; }
        return go;
    }

    static void MakeGlow(GameObject go, Color c)
    {
        var r = go.GetComponent<Renderer>();
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.color = c;
        m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * .55f); r.sharedMaterial = m;
    }

    void Decor(GameObject prefab, Transform parent, Vector3 at, float height, float yaw)
    {
        if (prefab == null) return;
        var root = new GameObject("Decorado " + prefab.name).transform; root.SetParent(parent, false);
        root.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        PirateArenaVisuals.AddModel(prefab, root, height, atlas, false);
    }

    void Update()
    {
        // 2026-11-21 · en el vestuario la cámara se acerca a tu Fiestero (que queda a la izquierda del panel).
        zoom = Mathf.MoveTowards(zoom, wardrobePanel != null ? 1f : 0f, Time.deltaTime * 2.2f);
        float z = Mathf.SmoothStep(0, 1, zoom);
        if (cameraPivot != null)
        {
            cameraPivot.rotation = Quaternion.Euler(0, Mathf.Sin(Time.time * .12f) * 9f * (1 - z), 0);
            var cam = cameraPivot.GetComponentInChildren<Camera>().transform;
            cam.localPosition = Vector3.Lerp(new Vector3(-3.2f, 3.6f, -13.5f), new Vector3(1.25f, 1.75f, -7.4f), z);
            cam.localRotation = Quaternion.Slerp(Quaternion.Euler(11, 12, 0), Quaternion.Euler(6, -1, 0), z);
        }
        if (myRoot != null)
        {
            var mouse = Mouse.current;
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            // 2026-11-29 · girar al Fiestero en el vestuario: arrastrando (ratón o dedo) o con los botones ◄ ► (90° por toque).
            var touch = Touchscreen.current;
            bool touching = touch != null && touch.primaryTouch.press.isPressed;
            bool touchOverUI = touching && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.primaryTouch.touchId.ReadValue());
            if (spinPending != 0f) { float step = Mathf.Sign(spinPending) * Mathf.Min(Mathf.Abs(spinPending), Time.deltaTime * 300f); spin += step; spinPending -= step; }
            if (wardrobePanel != null && touching && !touchOverUI) spin -= touch.primaryTouch.delta.ReadValue().x * .35f;
            else if (wardrobePanel != null && mouse != null && mouse.leftButton.isPressed && !overUI) spin -= mouse.delta.ReadValue().x * .4f;
            else if (wardrobePanel == null) { spinPending = 0f; spin = Mathf.MoveTowardsAngle(spin, 0, Time.deltaTime * 90f); }
            myRoot.rotation = Quaternion.LookRotation(new Vector3(-1.5f, 0, -12) - myRoot.position) * Quaternion.Euler(0, spin, 0);
        }
        if (Time.time > nextWave && dancers.Count > 0)
        {
            nextWave = Time.time + 2.6f;
            var a = dancers[Random.Range(1, dancers.Count)];
            if (a != null) a.CrossFadeInFixedTime(new[] { "Wave", "Jump", "Dance", "Victory" }[Random.Range(0, 4)], .15f);
            if (dancers[0] != null && wardrobePanel == null) dancers[0].CrossFadeInFixedTime(Random.value < .5f ? "Wave" : "Idle", .2f);
        }
        bool back = MobileControls.BackPressed();
        if (back && welcomePanel != null) { }
        else if (back && rulesPopup != null) OpenRules();
        else if (back && wardrobePanel != null) CloseWardrobe();
        else if (back && profilePanel != null) CloseProfile();
        else if (back && roomsPanel != null) CloseRooms();
        else if (back && mapsPanel != null) CloseMaps();
        // 2026-11-27 · atrás del móvil / Esc: si no hay nada abierto, abre la configuración (y la cierra si ya está).
        else if (back && !busy) MultiverseSettingsPanel.Toggle(menuRoot);
        if (status != null && !busy && !string.IsNullOrEmpty(MultiverseParty.LastStatus)) { status.text = MultiverseParty.LastStatus; }
    }

    // ------------------------------------------------------------------ UI
    void BuildUI()
    {
        if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var root = new GameObject("Menú principal", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 20;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = .5f; scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;

        var logo = Rect("Logo", root.transform, new Vector2(0, 1), new Vector2(330, -110), new Vector2(560, 150));
        logoPanel = logo.gameObject;   // 2026-12-10: se oculta en el vestuario (tapaba los sombreros)
        var logoImg = logo.gameObject.AddComponent<Image>(); logoImg.color = new Color(Ink.r, Ink.g, Ink.b, .9f);
        Label("MULTIVERSE\nPARTY 3D", logo, new Vector2(0, 14), new Vector2(520, 110), 50, Gold);
        logoSub = Label("", logo, new Vector2(0, -54), new Vector2(520, 30), 17, Cream);

        menuRoot = root.transform;
        // 2026-11-21 · tu Fiestero: nivel, monedas, vestuario, perfil y color de jugador.
        var pick = Rect("Tu personaje", root.transform, new Vector2(0, .5f), new Vector2(250, 4), new Vector2(400, 232));
        pick.gameObject.AddComponent<Image>().color = new Color(Ink.r, Ink.g, Ink.b, .86f);
        Label("TU FIESTERO", pick, new Vector2(0, 92), new Vector2(360, 30), 22, Gold);
        characterLabel = Label("", pick, new Vector2(0, 58), new Vector2(370, 28), 17, Cream);
        characterLabel.font = MultiverseUI.BodyFont;
        var wardrobeButton = Btn(pick, "VESTUARIO", new Vector2(-92, 14), new Vector2(170, 46), OpenWardrobe);
        wardrobeButton.GetComponent<Image>().color = new Color(1f, .55f, .75f);
        var profileButton = Btn(pick, "PERFIL", new Vector2(92, 14), new Vector2(170, 46), OpenProfile);
        profileButton.GetComponent<Image>().color = new Color(.45f, .85f, 1f);
        Label("COLOR DE JUGADOR", pick, new Vector2(0, -34), new Vector2(360, 24), 15, Gold);
        for (int i = 0; i < 6; i++)
        {
            int c = i;
            colorButtons[i] = Btn(pick, "", new Vector2(-150 + i * 60, -76), new Vector2(46, 46), () => SetColor(c));
        }

        pickPanel = pick.gameObject;
        var rules = Rect("Reglas", root.transform, new Vector2(0, 0), new Vector2(330, 100), new Vector2(560, 104));
        rulesPanel = rules.gameObject;
        rules.gameObject.AddComponent<Image>().color = new Color(Ink.r, Ink.g, Ink.b, .86f);
        // 2026-11-29 · resumen de la partida con tus opciones + botón «CÓMO SE JUEGA» (reglas completas en un popup).
        rulesText = Label("", rules, new Vector2(-62, 0), new Vector2(400, 84), 15, Cream);
        rulesText.font = MultiverseUI.BodyFont;
        var rb = Btn(rules, "CÓMO SE JUEGA", new Vector2(196, 0), new Vector2(140, 56), OpenRules);
        rb.GetComponent<Image>().color = new Color(.45f, .85f, 1f);
        var rbt = rb.GetComponentInChildren<Text>(); rbt.resizeTextForBestFit = true; rbt.resizeTextMinSize = 10; rbt.resizeTextMaxSize = 17;

        var panel = Rect("Panel", root.transform, new Vector2(1, .5f), new Vector2(-290, 0), new Vector2(490, 590));
        panel.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .32f, .95f);
        mainPanel = panel.gameObject;
        Label("TU NOMBRE", panel, new Vector2(0, 262), new Vector2(440, 30), 20, Gold);
        nameField = Field(panel, new Vector2(0, 222), "Escribe tu nombre", MultiverseParty.SavedName, 14);
        nameField.onEndEdit.AddListener(v => MultiverseParty.SavedName = v);

        Label("CREAR SALA · JUGADORES", panel, new Vector2(0, 172), new Vector2(440, 30), 18, Gold);
        for (int i = 0; i < 3; i++)
        {
            int s = 4 + i;
            sizeButtons[i] = Btn(panel, s.ToString(), new Vector2(-110 + i * 110, 132), new Vector2(92, 44), () => SetSize(s));
        }
        sizeLabel = Label("", panel, new Vector2(-92, 96), new Vector2(240, 28), 15, Cream);
        publicButton = Btn(panel, "", new Vector2(132, 96), new Vector2(170, 30), () => { MultiverseParty.PublicRooms = !MultiverseParty.PublicRooms; RefreshPublic(); });
        publicButton.GetComponentInChildren<Text>().fontSize = 16;
        createButton = Btn(panel, "CREAR SALA EN LÍNEA", new Vector2(0, 58), new Vector2(380, 52), () => Create());

        Label("UNIRSE CON CÓDIGO", panel, new Vector2(0, 8), new Vector2(440, 30), 18, Gold);
        codeField = Field(panel, new Vector2(-122, -34), "CÓDIGO", "", 12);
        codeField.characterValidation = InputField.CharacterValidation.Alphanumeric;
        codeField.onValueChanged.AddListener(v => { var up = v.ToUpperInvariant(); if (up != v) codeField.text = up; });
        ((RectTransform)codeField.transform).sizeDelta = new Vector2(176, 48);
        joinButton = Btn(panel, "UNIRSE", new Vector2(30, -34), new Vector2(108, 48), () => Join());
        roomsButton = Btn(panel, "SALAS", new Vector2(150, -34), new Vector2(108, 48), () => OpenRooms());
        roomsButton.GetComponent<Image>().color = new Color(.45f, .85f, 1f);
        // 2026-11-21 · after a lost connection the code is already there: one click on UNIRSE to get back in.
        codeField.text = !string.IsNullOrEmpty(MultiverseParty.RejoinCode) ? MultiverseParty.RejoinCode : MultiverseParty.LastRoom;

        offlineButton = Btn(panel, "JUGAR SIN CONEXIÓN", new Vector2(0, -94), new Vector2(380, 48), () => Offline());
        var maps = Btn(panel, "SELECCIONAR MAPAS", new Vector2(-95, -148), new Vector2(190, 42), () => OpenMaps());
        // 2026-11-27 · juegos en equipo: NO / SÍ (1 de cada 3 rondas) / SOLO. Solo sin conexión.
        teamsButton = Btn(panel, "", new Vector2(98, -148), new Vector2(186, 42), () => { MultiverseParty.ChosenTeamMode = (MultiverseParty.ChosenTeamMode + 1) % 3; RefreshTeams(); RefreshMode(); if (status != null && !busy) status.text = TeamsText(); });
        teamsButton.GetComponent<Image>().color = new Color(1f, .6f, .45f); teamsButton.GetComponentInChildren<Text>().fontSize = 17;
        maps.GetComponent<Image>().color = new Color(.45f, .85f, 1f);
        mapsLabel = maps.GetComponentInChildren<Text>(); mapsLabel.fontSize = 15; mapsLabel.resizeTextForBestFit = true; mapsLabel.resizeTextMinSize = 10; mapsLabel.resizeTextMaxSize = 17;
        RefreshTeams();
        Btn(panel, "AJUSTES", new Vector2(-100, -198), new Vector2(180, 38), () => MultiverseSettingsPanel.Toggle(menuRoot));
        Btn(panel, "SALIR", new Vector2(100, -198), new Vector2(180, 38), Quit);
        status = Label("", panel, new Vector2(0, -250), new Vector2(460, 56), 15, Cream);

        MultiverseUI.Skin(root, MultiverseUI.Mode.Hub);
        RefreshPublic();
        RefreshMode();
        SetSize(size);
        SetCharacter(MultiverseParty.SavedCharacter);
        SetColor(MultiverseParty.SavedColor);
    }

    Transform menuRoot;

    // ------------------------------------------------------------------ 2026-11-21 · vestuario y perfil
    CharacterLook myLook; Transform myRoot;
    float zoom, spin, spinPending;
    GameObject spinButtons;
    GameObject wardrobePanel, profilePanel, mainPanel, pickPanel, rulesPanel;
    Text wardrobeInfo, wardrobeStatus, buyLabel; Button buyButton;
    readonly Text[] slotValues = new Text[9]; readonly Image[] colorSwatches = new Image[6];
    GameObject clothesTab, colorsTab; Button clothesTabButton, colorsTabButton;
    string wardrobeStart = "";
    static readonly string[] WardrobeSlots = { "Pelo", "Sombrero", "Cara", "Ropa", "Cintura", "Piernas", "Calzado", "Espalda", "En la mano" };

    /// <summary>Pone tu traje guardado (o el básico la primera vez) y deja listo el código que viaja por la red.</summary>
    void LoadOutfit()
    {
        if (myLook == null) return;
        myLook.Init();
        var d = PartyProfile.Data;
        if (string.IsNullOrEmpty(d.Outfit))
        {
            var pelo = new[] { "Corto", "Coleta", "Afro", "Largo", "Mono" }[Random.Range(0, 5)];
            myLook.Set("Pelo", pelo);
            for (int c = 0; c < CharacterLook.ColorSlots.Length; c++) myLook.colorSel[c] = Random.Range(0, CharacterLook.ColorOptions[c].Length);
            myLook.colorSel[0] = Random.Range(0, 5);   // piel natural la primera vez (verde y azul quedan para el vestuario)
            myLook.Apply();
            d.Outfit = myLook.EncodeNames(); PartyProfile.Save();
        }
        else myLook.DecodeNames(d.Outfit);
        // Por si una prenda guardada ya no está comprada (perfil antiguo): vuelve a la básica.
        for (int s = 0; s < 9; s++) if (!PartyProfile.Owns(CharacterLook.Slots[s], myLook.Current(s))) myLook.sel[s] = BasicIndex(s);
        myLook.Apply();
        PartyOutfit.LocalCode = PartyOutfit.Compose(myLook);
    }

    int BasicIndex(int slot)
    {
        var o = myLook.Options(slot);
        foreach (var want in new[] { "Ninguno", "Camiseta", "Pantalon", "Zapatillas", "Corto" }) { int i = o.IndexOf(want); if (i >= 0) return i; }
        return 0;
    }

    static string Pretty(int slot, string option) => slot == 5 && option == "Corto" ? "Pantalón corto" : CharacterLook.Pretty(option);

    void ShowMainPanels(bool show)
    {
        if (mainPanel != null) mainPanel.SetActive(show);
        if (pickPanel != null) pickPanel.SetActive(show);
        if (rulesPanel != null) rulesPanel.SetActive(show);
        if (logoPanel != null) logoPanel.SetActive(show);   // 2026-12-10: el letrero tapaba la cabeza del Fiestero en el vestuario
    }

    void OpenWardrobe()
    {
        if (busy || wardrobePanel != null || myLook == null) return;
        if (MultiverseSettingsPanel.IsOpen) MultiverseSettingsPanel.Toggle(menuRoot);
        if (mapsPanel != null) CloseMaps(); if (roomsPanel != null) CloseRooms(); CloseProfile();
        ShowMainPanels(false);
        wardrobeStart = myLook.EncodeNames();
        var card = Rect("Vestuario", menuRoot, new Vector2(1, .5f), new Vector2(-280, 0), new Vector2(520, 660));
        card.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .32f, .96f);
        wardrobePanel = card.gameObject;
        Label("VESTUARIO", card, new Vector2(0, 290), new Vector2(480, 44), 34, Gold);
        wardrobeInfo = Label("", card, new Vector2(0, 254), new Vector2(480, 26), 17, Cream); wardrobeInfo.font = MultiverseUI.BodyFont;
        clothesTabButton = Btn(card, "PRENDAS", new Vector2(-183, 214), new Vector2(116, 40), () => ShowTab(0));
        colorsTabButton = Btn(card, "COLORES", new Vector2(-61, 214), new Vector2(116, 40), () => ShowTab(1));
        danceTabButton = Btn(card, "BAILE", new Vector2(61, 214), new Vector2(116, 40), () => ShowTab(2));
        setsTabButton = Btn(card, "CONJUNTOS", new Vector2(183, 214), new Vector2(116, 40), () => ShowTab(3));
        foreach (var tb in new[] { clothesTabButton, colorsTabButton, danceTabButton, setsTabButton }) { var tt = tb.GetComponentInChildren<Text>(); tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 10; tt.resizeTextMaxSize = 17; }
        BuildSetsTab(card);
        danceSel = PartyProfile.Data.Dance; entranceSel = PartyProfile.Data.Entrance;

        // 2026-11-21 · baile (gesto B y podio) y entrada de campeón, que se desbloquean con logros.
        danceTab = Rect("Baile", card, new Vector2(.5f, .5f), Vector2.zero, new Vector2(500, 400)).gameObject;
        Label("BAILE (B en la plaza y en el podio)", danceTab.transform, new Vector2(0, 160), new Vector2(460, 30), 17, Gold);
        Btn(danceTab.transform, "◄", new Vector2(-190, 116), new Vector2(44, 40), () => { danceSel = (danceSel + PartyProfile.DanceList.Length - 1) % PartyProfile.DanceList.Length; Anim(PartyProfile.DanceClip(danceSel)); RefreshWardrobe(); });
        danceValue = Label("", danceTab.transform, new Vector2(0, 116), new Vector2(320, 48), 18, Cream); danceValue.font = MultiverseUI.BodyFont;
        Btn(danceTab.transform, "►", new Vector2(190, 116), new Vector2(44, 40), () => { danceSel = (danceSel + 1) % PartyProfile.DanceList.Length; Anim(PartyProfile.DanceClip(danceSel)); RefreshWardrobe(); });
        Btn(danceTab.transform, "PROBAR BAILE", new Vector2(0, 66), new Vector2(240, 38), () => Anim(PartyProfile.DanceClip(danceSel))).GetComponent<Image>().color = new Color(.45f, .85f, 1f);
        Label("ENTRADA DE CAMPEÓN (al ganar la partida)", danceTab.transform, new Vector2(0, 4), new Vector2(460, 30), 17, Gold);
        Btn(danceTab.transform, "◄", new Vector2(-190, -40), new Vector2(44, 40), () => { entranceSel = (entranceSel + PartyProfile.EntranceList.Length - 1) % PartyProfile.EntranceList.Length; RefreshWardrobe(); });
        entranceValue = Label("", danceTab.transform, new Vector2(0, -40), new Vector2(320, 48), 18, Cream); entranceValue.font = MultiverseUI.BodyFont;
        Btn(danceTab.transform, "►", new Vector2(190, -40), new Vector2(44, 40), () => { entranceSel = (entranceSel + 1) % PartyProfile.EntranceList.Length; RefreshWardrobe(); });
        Btn(danceTab.transform, "PROBAR ENTRADA", new Vector2(0, -90), new Vector2(240, 38), PreviewEntrance).GetComponent<Image>().color = new Color(.45f, .85f, 1f);
        var tip = Label("Los bailes y las entradas con candado se consiguen con LOGROS (botón PERFIL).", danceTab.transform, new Vector2(0, -150), new Vector2(460, 44), 14, Cream);
        tip.font = MultiverseUI.BodyFont;

        clothesTab = Rect("Prendas", card, new Vector2(.5f, .5f), Vector2.zero, new Vector2(500, 400)).gameObject;
        for (int i = 0; i < 9; i++)
        {
            int slot = i; float y = 168 - i * 41;
            var l = Label(WardrobeSlots[i].ToUpperInvariant(), clothesTab.transform, new Vector2(-172, y), new Vector2(132, 36), 15, Gold); l.alignment = TextAnchor.MiddleLeft;
            Btn(clothesTab.transform, "◄", new Vector2(-82, y), new Vector2(40, 34), () => StepSlot(slot, -1));
            slotValues[i] = Label("", clothesTab.transform, new Vector2(52, y), new Vector2(200, 38), 16, Cream); slotValues[i].font = MultiverseUI.BodyFont;
            Btn(clothesTab.transform, "►", new Vector2(190, y), new Vector2(40, 34), () => StepSlot(slot, 1));
        }
        colorsTab = Rect("Colores", card, new Vector2(.5f, .5f), Vector2.zero, new Vector2(500, 400)).gameObject;
        for (int i = 0; i < CharacterLook.ColorSlots.Length; i++)
        {
            int c = i; float y = 150 - i * 52;
            var l = Label(CharacterLook.ColorSlots[i].ToUpperInvariant(), colorsTab.transform, new Vector2(-160, y), new Vector2(150, 40), 17, Gold); l.alignment = TextAnchor.MiddleLeft;
            Btn(colorsTab.transform, "◄", new Vector2(-50, y), new Vector2(44, 38), () => { myLook.StepColor(c, -1); RefreshWardrobe(); });
            var sw = Rect("Muestra", colorsTab.transform, new Vector2(.5f, .5f), new Vector2(70, y), new Vector2(150, 34));
            colorSwatches[i] = sw.gameObject.AddComponent<Image>(); colorSwatches[i].sprite = MultiverseUI.Pill; colorSwatches[i].type = Image.Type.Sliced;
            Btn(colorsTab.transform, "►", new Vector2(190, y), new Vector2(44, 38), () => { myLook.StepColor(c, 1); RefreshWardrobe(); });
        }

        BuildSpinButtons();
        wardrobeStatus = Label(MobileControls.Enabled ? "Arrastra a tu Fiestero con el dedo (o usa ◄ ►) para verlo por todos lados." : "Arrastra a tu Fiestero con el ratón (o usa ◄ ►) para verlo por todos lados.", card, new Vector2(0, -212), new Vector2(480, 40), 15, Cream);
        wardrobeStatus.font = MultiverseUI.BodyFont;
        Btn(card, "AL AZAR", new Vector2(-150, -254), new Vector2(170, 40), () =>
        {
            myLook.RandomizeWhere((sl, o) => PartyProfile.Owns(CharacterLook.Slots[sl], o)); Anim("Jump"); RefreshWardrobe();
        }).GetComponent<Image>().color = new Color(.45f, .85f, 1f);
        buyButton = Btn(card, "COMPRAR", new Vector2(80, -254), new Vector2(260, 40), BuySelected);
        buyLabel = buyButton.GetComponentInChildren<Text>();
        Btn(card, "DESHACER", new Vector2(-150, -300), new Vector2(170, 42), () => { myLook.DecodeNames(wardrobeStart); RefreshWardrobe(); })
            .GetComponent<Image>().color = new Color(.55f, .62f, .8f);
        Btn(card, "LISTO", new Vector2(80, -300), new Vector2(260, 46), CloseWardrobe).GetComponent<Image>().color = new Color(.5f, 1f, .55f);
        MultiverseUI.Skin(wardrobePanel, MultiverseUI.Mode.Hub);
        ShowTab(0);
        Anim("Wave");
    }

    GameObject danceTab; Button danceTabButton; Text danceValue, entranceValue; int danceSel, entranceSel;

    // ------------------------------------------------------------------ 2026-11-29 · trajes favoritos y conjuntos temáticos
    GameObject setsTab; Button setsTabButton, setBuyButton; Text setValue, setBuyLabel; readonly Text[] favValues = new Text[4]; int setSel;
    readonly System.Collections.Generic.HashSet<string> seenNow = new System.Collections.Generic.HashSet<string>();

    void BuildSetsTab(RectTransform card)
    {
        setsTab = Rect("Conjuntos", card, new Vector2(.5f, .5f), Vector2.zero, new Vector2(500, 400)).gameObject;
        Label("MIS TRAJES FAVORITOS", setsTab.transform, new Vector2(0, 168), new Vector2(460, 28), 17, Gold);
        for (int i = 0; i < 4; i++)
        {
            int k = i; float y = 128 - i * 42;
            favValues[i] = Label("", setsTab.transform, new Vector2(-118, y), new Vector2(236, 38), 14, Cream); favValues[i].font = MultiverseUI.BodyFont; favValues[i].alignment = TextAnchor.MiddleLeft;
            Btn(setsTab.transform, "PONER", new Vector2(56, y), new Vector2(100, 36), () => WearFavorite(k)).GetComponent<Image>().color = new Color(.45f, .85f, 1f);
            Btn(setsTab.transform, "GUARDAR", new Vector2(172, y), new Vector2(118, 36), () => SaveFavorite(k)).GetComponent<Image>().color = new Color(.5f, 1f, .55f);
        }
        Label("CONJUNTOS TEMÁTICOS (−25 % comprando juntos)", setsTab.transform, new Vector2(0, -44), new Vector2(480, 28), 16, Gold);
        Btn(setsTab.transform, "◄", new Vector2(-210, -92), new Vector2(44, 40), () => { setSel = (setSel + PartyOutfitSets.All.Length - 1) % PartyOutfitSets.All.Length; TrySet(); });
        setValue = Label("", setsTab.transform, new Vector2(0, -92), new Vector2(360, 56), 15, Cream); setValue.font = MultiverseUI.BodyFont;
        Btn(setsTab.transform, "►", new Vector2(210, -92), new Vector2(44, 40), () => { setSel = (setSel + 1) % PartyOutfitSets.All.Length; TrySet(); });
        Btn(setsTab.transform, "PROBAR", new Vector2(-110, -146), new Vector2(170, 38), TrySet).GetComponent<Image>().color = new Color(.45f, .85f, 1f);
        setBuyButton = Btn(setsTab.transform, "", new Vector2(100, -146), new Vector2(230, 38), BuySet);
        setBuyLabel = setBuyButton.GetComponentInChildren<Text>(); setBuyLabel.resizeTextForBestFit = true; setBuyLabel.resizeTextMinSize = 10; setBuyLabel.resizeTextMaxSize = 17;
    }

    string OutfitSummary(string code)
    {
        if (string.IsNullOrEmpty(code)) return "<color=#AEB8D6>vacío</color>";
        foreach (var set in PartyOutfitSets.All)
            if (set.Items.All(it => code.Contains(it.slot + ":" + it.option + ";") || code.Contains(it.slot + ":" + it.option + "|"))) return "Conjunto " + set.Name;
        string Get(string slot) { int a = code.IndexOf(slot + ":"); if (a < 0) return null; a += slot.Length + 1; int b = code.IndexOfAny(new[] { ';', '|' }, a); return b < 0 ? code[a..] : code[a..b]; }
        var parts = new[] { "Torso", "Cabeza", "Espalda" }.Select(Get).Where(o => o != null && o != "Ninguno").Select(CharacterLook.Pretty).Take(2);
        return string.Join(" + ", parts);
    }

    void SaveFavorite(int i)
    {
        if (FirstLocked() >= 0) { wardrobeStatus.text = "Solo puedes guardar prendas que ya tienes (quita o compra las del candado)."; return; }
        PartyProfile.Data.Favorites[i] = myLook.EncodeNames(); PartyProfile.Save();
        wardrobeStatus.text = "Guardado en el hueco " + (i + 1) + "."; Anim("Victory"); RefreshWardrobe();
    }

    void WearFavorite(int i)
    {
        string code = PartyProfile.Data.Favorites[i];
        if (string.IsNullOrEmpty(code)) { wardrobeStatus.text = "Ese hueco está vacío: ponte algo y pulsa GUARDAR."; return; }
        myLook.DecodeNames(code); Anim("Wave");
        wardrobeStatus.text = "Traje " + (i + 1) + " puesto. Pulsa LISTO para quedártelo."; RefreshWardrobe();
    }

    void TrySet()
    {
        var set = PartyOutfitSets.All[setSel];
        PartyOutfitSets.Wear(myLook, set); Anim("Victory");
        wardrobeStatus.text = PartyProfile.OwnsSet(set) ? "Conjunto " + set.Name + " puesto." : "Probando el conjunto " + set.Name + " (lo que tiene candado no se guarda si no lo compras).";
        RefreshWardrobe();
    }

    void BuySet()
    {
        var set = PartyOutfitSets.All[setSel];
        string error = PartyProfile.BuySet(set);
        if (error == null) { PartyOutfitSets.Wear(myLook, set); Anim("Victory"); MultiverseUI.PlayClick(false); wardrobeStatus.text = "¡Conjunto " + set.Name + " comprado!"; }
        else wardrobeStatus.text = error;
        RefreshWardrobe();
    }

    void RefreshSets()
    {
        if (setsTab == null) return;
        for (int i = 0; i < 4; i++) favValues[i].text = (i + 1) + " · " + OutfitSummary(PartyProfile.Data.Favorites[i]);
        var set = PartyOutfitSets.All[setSel];
        bool owned = PartyProfile.OwnsSet(set); int missing = set.Items.Count(it => !PartyProfile.Owns(it.slot, it.option));
        setValue.text = "<b>" + set.Name.ToUpperInvariant() + "</b>  <size=12>(" + (setSel + 1) + "/" + PartyOutfitSets.All.Length + ")</size>\n<size=12><color=#AEB8D6>" +
            string.Join(", ", set.Items.Select(it => Pretty(System.Array.IndexOf(CharacterLook.Slots, it.slot), it.option))) + "</color></size>";
        if (owned) { setBuyLabel.text = "¡COMPLETO! ✓"; setBuyButton.interactable = false; }
        else
        {
            int need = PartyProfile.SetLevel(set), price = PartyProfile.SetPrice(set);
            setBuyLabel.text = PartyProfile.Level < need ? "NIVEL " + need + " NECESARIO" : "COMPRAR " + missing + " · " + price;
            setBuyButton.interactable = PartyProfile.Level >= need && PartyProfile.Data.Coins >= price;
        }
    }

    void ShowTab(int tab)
    {
        clothesTab.SetActive(tab == 0); colorsTab.SetActive(tab == 1); danceTab.SetActive(tab == 2); setsTab.SetActive(tab == 3);
        var off = new Color(.55f, .62f, .8f);
        clothesTabButton.GetComponent<Image>().color = tab == 0 ? Gold : off;
        colorsTabButton.GetComponent<Image>().color = tab == 1 ? Gold : off;
        danceTabButton.GetComponent<Image>().color = tab == 2 ? Gold : off;
        setsTabButton.GetComponent<Image>().color = tab == 3 ? Gold : off;
        RefreshWardrobe();
    }

    static string AchievementTitle(string id) => PartyAchievements.All.FirstOrDefault(a => a.Id == id)?.Title ?? id;

    void PreviewEntrance()
    {
        if (myRoot == null) return;
        Vector3 top = myRoot.position + Vector3.up * 1.4f;
        switch (entranceSel)
        {
            case 1: for (int i = 0; i < 4; i++) MultiverseFX.Burst(top + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(2f, 3.5f), 0), MultiverseParty.Colors[Random.Range(0, 6)], 40, 7f); break;
            case 2: for (int j = 0; j < 7; j++) MultiverseFX.Rainbow(myRoot.position + Quaternion.Euler(0, 0, -90 + j * 30) * Vector3.up * 2.2f + Vector3.up * .4f, 10, 2.5f); break;
            case 3: for (int j = 0; j < 5; j++) MultiverseFX.FloatText(top + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(.5f, 2f), 0), "★", new Color(1f, .9f, .35f), 1.6f, 1.6f); break;
            case 4: for (int j = 0; j < 4; j++) MultiverseFX.Burst(top + new Vector3(Random.Range(-1f, 1f), 2.5f, 0), new Color(1f, .78f, .2f), 30, 3f); break;
            default: MultiverseFX.Rainbow(top + Vector3.up, 45, 6f); break;
        }
        Anim("Victory");
    }

    void Anim(string clip) { if (dancers.Count > 0 && dancers[0] != null) dancers[0].CrossFadeInFixedTime(clip, .12f); }

    void StepSlot(int slot, int dir)
    {
        myLook.Step(slot, dir);
        RefreshWardrobe();
    }

    /// <summary>La primera prenda puesta que aún no tienes (o -1).</summary>
    int FirstLocked()
    {
        for (int s = 0; s < 9; s++) if (!PartyProfile.Owns(CharacterLook.Slots[s], myLook.Current(s))) return s;
        return -1;
    }

    void RefreshWardrobe()
    {
        if (wardrobePanel == null) return;
        int lv = PartyProfile.Level;
        int nuevas = PartyProfile.NewCount;
        wardrobeInfo.text = "Nivel " + lv + "  ·  <color=#FFD54A>" + PartyProfile.Data.Coins + " monedas</color>  ·  " + PartyProfile.OwnedCount + "/" + PartyProfile.ShopCount + " prendas" + (nuevas > 0 ? "  ·  <color=#7CFC7C>" + nuevas + " nuevas</color>" : "");
        RefreshSets();
        for (int s = 0; s < 9; s++)
        {
            string opt = myLook.Current(s), slot = CharacterLook.Slots[s];
            int count = myLook.Options(s).Count, idx = myLook.Options(s).IndexOf(opt) + 1;
            string sub;
            if (PartyProfile.IsNew(slot, opt)) seenNow.Add(PartyProfile.Id(slot, opt));
            string nuevo = PartyProfile.IsNew(slot, opt) ? "<size=12><color=#7CFC7C>¡NUEVO!</color></size> " : "";
            if (PartyProfile.Owns(slot, opt)) sub = nuevo + "<size=12><color=#AEB8D6>" + idx + " de " + count + "</color></size>";
            else if (lv < PartyProfile.LevelNeeded(slot, opt)) sub = nuevo + "<size=12><color=#FF8A80>BLOQUEADO · nivel " + PartyProfile.LevelNeeded(slot, opt) + "</color></size>";
            else sub = nuevo + "<size=12><color=#FFD54A>EN VENTA · " + PartyProfile.Price(slot, opt) + " monedas</color></size>";
            slotValues[s].text = Pretty(s, opt) + "\n" + sub;
        }
        for (int c = 0; c < colorSwatches.Length; c++) colorSwatches[c].color = myLook.CurrentColor(c);
        if (danceValue != null)
        {
            var dn = PartyProfile.DanceList[danceSel]; var en = PartyProfile.EntranceList[entranceSel];
            danceValue.text = dn.name + "\n" + (PartyProfile.DanceUnlocked(danceSel) ? "<size=12><color=#7CFC7C>DESBLOQUEADO</color></size>" : "<size=12><color=#FF8A80>Logro: " + AchievementTitle(dn.achievement) + "</color></size>");
            entranceValue.text = en.name + "\n" + (PartyProfile.EntranceUnlocked(entranceSel) ? "<size=12><color=#7CFC7C>DESBLOQUEADA</color></size>" : "<size=12><color=#FF8A80>Logro: " + AchievementTitle(en.achievement) + "</color></size>");
        }
        int locked = FirstLocked();
        if (locked < 0) { buyLabel.text = "TODO ES TUYO ✓"; buyButton.interactable = false; }
        else
        {
            string slot = CharacterLook.Slots[locked], opt = myLook.Current(locked);
            int need = PartyProfile.LevelNeeded(slot, opt), price = PartyProfile.Price(slot, opt);
            buyLabel.text = lv < need ? "NIVEL " + need + " NECESARIO" : "COMPRAR · " + price;
            buyButton.interactable = lv >= need && PartyProfile.Data.Coins >= price;
        }
        RefreshProfileLine();
    }

    void BuySelected()
    {
        int s = FirstLocked(); if (s < 0) return;
        string slot = CharacterLook.Slots[s], opt = myLook.Current(s);
        string error = PartyProfile.Buy(slot, opt);
        wardrobeStatus.text = error ?? "¡Comprado: " + Pretty(s, opt) + "!";
        if (error == null) { Anim("Victory"); MultiverseUI.PlayClick(false); }
        RefreshWardrobe();
    }

    /// <summary>2026-11-29 · Botones de giro bajo el Fiestero (izquierda del vestuario): ver la mochila, la espalda…</summary>
    void BuildSpinButtons()
    {
        if (spinButtons != null) Destroy(spinButtons);
        var bar = Rect("Girar", menuRoot, new Vector2(.36f, 0), new Vector2(0, 70), new Vector2(330, 64));
        spinButtons = bar.gameObject;
        var l = Btn(bar, "◄", new Vector2(-120, 0), new Vector2(70, 58), () => spinPending += 90f);
        var b = Btn(bar, "ESPALDA / FRENTE", new Vector2(0, 0), new Vector2(150, 50), () => spinPending = Mathf.DeltaAngle(spin, Mathf.Abs(Mathf.DeltaAngle(spin, 180f)) < 45f ? 0f : 180f));
        var r = Btn(bar, "►", new Vector2(120, 0), new Vector2(70, 58), () => spinPending -= 90f);
        foreach (var x in new[] { l, r }) { x.GetComponent<Image>().color = new Color(.45f, .85f, 1f); x.GetComponentInChildren<Text>().fontSize = 28; }
        b.GetComponent<Image>().color = new Color(1f, .55f, .75f);
        var bt = b.GetComponentInChildren<Text>(); bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 10; bt.resizeTextMaxSize = 17;
        MultiverseUI.Skin(spinButtons, MultiverseUI.Mode.Hub);
    }

    void CloseWardrobe()
    {
        if (wardrobePanel == null) return;
        // Lo que no está comprado vuelve a lo que llevabas al abrir (o a lo básico).
        bool reverted = false;
        for (int s = 0; s < 9; s++)
            if (!PartyProfile.Owns(CharacterLook.Slots[s], myLook.Current(s))) { myLook.sel[s] = BasicIndex(s); reverted = true; }
        myLook.Apply();
        if (!PartyProfile.DanceUnlocked(danceSel)) { danceSel = PartyProfile.Data.Dance; reverted = true; }
        if (!PartyProfile.EntranceUnlocked(entranceSel)) { entranceSel = PartyProfile.Data.Entrance; reverted = true; }
        PartyProfile.Data.Dance = danceSel; PartyProfile.Data.Entrance = entranceSel;
        foreach (var id in seenNow) if (!PartyProfile.Data.SeenItems.Contains(id)) PartyProfile.Data.SeenItems.Add(id);
        seenNow.Clear();
        PartyProfile.Data.Outfit = myLook.EncodeNames(); PartyProfile.Save();
        PartyOutfit.LocalCode = PartyOutfit.Compose(myLook);
        Destroy(wardrobePanel); wardrobePanel = null;
        if (spinButtons != null) Destroy(spinButtons); spinButtons = null;
        ShowMainPanels(true);
        RefreshProfileLine();
        if (status != null && !busy) status.text = reverted ? "Guardado. Lo que no tienes (candado) se quitó." : "¡Traje guardado! Así te verán todos en la fiesta.";
        Anim("Wave");
    }

    void OpenProfile()
    {
        if (busy || profilePanel != null) return;
        if (MultiverseSettingsPanel.IsOpen) MultiverseSettingsPanel.Toggle(menuRoot);
        if (mapsPanel != null) CloseMaps(); if (roomsPanel != null) CloseRooms();
        var d = PartyProfile.Data;
        var dim = Rect("Perfil", menuRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(4000, 3000));
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);
        profilePanel = dim.gameObject;
        var card = Rect("Tarjeta", dim, new Vector2(.5f, .5f), Vector2.zero, new Vector2(880, 600));
        card.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .32f, .98f);
        Label("PERFIL DE " + MultiverseParty.SavedName.ToUpperInvariant(), card, new Vector2(0, 260), new Vector2(820, 46), 32, Gold);
        int lv = PartyProfile.Level; float prog = PartyProfile.LevelProgress(out int into, out int need);
        Label("NIVEL " + lv, card, new Vector2(-300, 206), new Vector2(200, 40), 30, Cream);
        var bar = Rect("Barra", card, new Vector2(.5f, .5f), new Vector2(90, 212), new Vector2(560, 22));
        var bi = bar.gameObject.AddComponent<Image>(); bi.sprite = MultiverseUI.Pill; bi.type = Image.Type.Sliced; bi.color = new Color(1, 1, 1, .15f);
        var fill = Rect("Relleno", bar, new Vector2(0, .5f), Vector2.zero, new Vector2(Mathf.Max(22, 560 * prog), 22));
        fill.pivot = new Vector2(0, .5f); fill.anchoredPosition = Vector2.zero;
        var fi = fill.gameObject.AddComponent<Image>(); fi.sprite = MultiverseUI.Pill; fi.type = Image.Type.Sliced; fi.color = Gold;
        var xp = Label(into + " / " + need + " XP para el nivel " + (lv + 1) + "   ·   " + d.Coins + " monedas", card, new Vector2(90, 182), new Vector2(560, 24), 15, Cream);
        xp.font = MultiverseUI.BodyFont;

        int pct = d.Minigames > 0 ? Mathf.RoundToInt(100f * d.RoundWins / d.Minigames) : 0;
        Label("ESTADÍSTICAS", card, new Vector2(-215, 136), new Vector2(380, 30), 20, Gold);
        var stats = Label(
            "Partidas completas: <b>" + d.Matches + "</b>\n" +
            "Campeonatos: <b>" + d.MatchWins + "</b>   ·   Podios: <b>" + d.Podiums + "</b>\n" +
            "Minijuegos jugados: <b>" + d.Minigames + "</b>\n" +
            "Rondas ganadas: <b>" + d.RoundWins + "</b> (" + pct + " %)\n" +
            "Mejor racha de victorias: <b>" + d.BestStreak + "</b>\n" +
            "Días jugados: <b>" + d.DailyDays + "</b>\n" +
            "Mensajes: <b>" + d.Messages + "</b>   ·   Reacciones: <b>" + d.Reactions + "</b>\n" +
            "Prendas: <b>" + PartyProfile.OwnedCount + "/" + PartyProfile.ShopCount + "</b>",
            card, new Vector2(-215, -4), new Vector2(390, 250), 17, Cream);
        stats.alignment = TextAnchor.UpperLeft; stats.font = MultiverseUI.BodyFont; stats.supportRichText = true;

        Label("TUS MINIJUEGOS", card, new Vector2(215, 136), new Vector2(380, 30), 20, Gold);
        var games = Enumerable.Range(0, Mathf.Min(PartyGames.Count, Mathf.Min(d.GamePlays.Length, d.GameWins.Length))).Where(g => d.GamePlays[g] > 0).OrderByDescending(g => d.GameWins[g]).ThenByDescending(g => d.GamePlays[g]).Take(8).ToList();
        var gl = Label(games.Count == 0 ? "Aún no has jugado ninguno.\n¡Crea una sala o juega sin conexión!"
            : string.Join("\n", games.Select(g => PartyGames.All[g].Title + "   <color=#FFD54A>" + d.GameWins[g] + "</color><color=#AEB8D6>/" + d.GamePlays[g] + " ganados</color>")),
            card, new Vector2(215, -4), new Vector2(390, 250), 17, Cream);
        gl.alignment = TextAnchor.UpperLeft; gl.font = MultiverseUI.BodyFont; gl.supportRichText = true;

        var next = Label("<color=#7FE7FF>PRÓXIMO PREMIO</color>  " + PartyProfile.NextUnlock() + "\nGanas XP y monedas en cada minijuego (más si ganas), al acabar la partida y con el bono diario.",
            card, new Vector2(0, -186), new Vector2(820, 56), 15, Cream);
        next.font = MultiverseUI.BodyFont; next.supportRichText = true;
        Btn(card, "LOGROS  " + PartyAchievements.DoneCount + "/" + PartyAchievements.All.Length, new Vector2(-140, -258), new Vector2(260, 46), OpenAchievements)
            .GetComponent<Image>().color = new Color(.5f, 1f, .55f);
        Btn(card, "CERRAR", new Vector2(140, -258), new Vector2(240, 46), CloseProfile);
        MultiverseUI.Skin(profilePanel, MultiverseUI.Mode.Hub);
    }

    void CloseProfile()
    {
        if (profilePanel != null) Destroy(profilePanel);
        profilePanel = null;
    }

    /// <summary>2026-11-21 · Lista de logros con su progreso y su premio.</summary>
    void OpenAchievements()
    {
        CloseProfile();
        var dim = Rect("Logros", menuRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(4000, 3000));
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);
        profilePanel = dim.gameObject;
        var card = Rect("Tarjeta", dim, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1180, 680));
        card.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .32f, .98f);
        Label("LOGROS  ·  " + PartyAchievements.DoneCount + " de " + PartyAchievements.All.Length, card, new Vector2(0, 306), new Vector2(1000, 44), 30, Gold);
        var list = PartyAchievements.All;
        int perCol = (list.Length + 1) / 2;
        for (int i = 0; i < list.Length; i++)
        {
            var a = list[i]; bool done = PartyProfile.Data.Achievements.Contains(a.Id); int prog = PartyAchievements.Progress(a);
            float x = i < perCol ? -292 : 292, y = 258 - (i % perCol) * 40;
            var row = Rect("Logro " + a.Id, card, new Vector2(.5f, .5f), new Vector2(x, y), new Vector2(570, 36));
            var rowImg = row.gameObject.AddComponent<Image>(); rowImg.sprite = MultiverseUI.Rounded; rowImg.type = Image.Type.Sliced;   // con sprite: el skin no le pone borde
            rowImg.color = done ? new Color(.3f, .75f, .4f, .35f) : new Color(1, 1, 1, .07f);
            var t = Label((done ? "✓ " : "") + "<b>" + a.Title + "</b>  <color=#AEB8D6>" + a.Description + "</color>", row, new Vector2(-70, 0), new Vector2(420, 34), 15, done ? new Color(.75f, 1f, .75f) : Cream);
            t.alignment = TextAnchor.MiddleLeft; t.font = MultiverseUI.BodyFont; t.supportRichText = true;
            var r = Label((done ? "" : prog + "/" + a.Target + "  ") + "<color=#FFD54A>+" + a.Coins + "</color>" + (a.Reward != null ? " <color=#7FE7FF>★</color>" : ""), row, new Vector2(212, 0), new Vector2(136, 34), 15, Cream);
            r.alignment = TextAnchor.MiddleRight; r.font = MultiverseUI.BodyFont; r.supportRichText = true;
            var bar = Rect("Progreso", row, new Vector2(0, 0), new Vector2(285, 3), new Vector2(560, 4));
            var bi = bar.gameObject.AddComponent<Image>(); bi.color = new Color(1, 1, 1, .1f);
            var fill = Rect("Relleno", bar, new Vector2(0, .5f), Vector2.zero, new Vector2(560f * prog / Mathf.Max(1, a.Target), 4)); fill.pivot = new Vector2(0, .5f);
            fill.gameObject.AddComponent<Image>().color = done ? new Color(.5f, 1f, .55f) : Gold;
        }
        var note = Label("<color=#7FE7FF>★</color> = además desbloquea un baile o una entrada de campeón para el vestuario (pestaña BAILE).", card, new Vector2(0, -270), new Vector2(1100, 26), 15, Cream);
        note.font = MultiverseUI.BodyFont; note.supportRichText = true;
        Btn(card, "VOLVER AL PERFIL", new Vector2(-140, -312), new Vector2(260, 44), () => { CloseProfile(); OpenProfile(); });
        Btn(card, "CERRAR", new Vector2(140, -312), new Vector2(240, 44), CloseProfile);
        MultiverseUI.Skin(profilePanel, MultiverseUI.Mode.Hub);
    }

    void SetCharacter(int c)
    {
        int n = PartyGames.Characters.Length;
        character = ((c % n) + n) % n;   // modelo pirata de los minijuegos antiguos (Arena, Zombis, Escape, Código)
        MultiverseParty.SavedCharacter = character;
        RefreshProfileLine();
        RefreshRings();
    }

    void RefreshProfileLine()
    {
        if (characterLabel == null) return;
        PartyProfile.LevelProgress(out int into, out int need);
        characterLabel.text = "Nivel " + PartyProfile.Level + "  ·  " + into + "/" + need + " XP  ·  <color=#FFD54A>" + PartyProfile.Data.Coins + " monedas</color>";
    }

    void SetColor(int c)
    {
        color = Mathf.Clamp(c, 0, MultiverseParty.Colors.Length - 1);
        MultiverseParty.SavedColor = color;
        for (int i = 0; i < colorButtons.Length; i++)
        {
            colorButtons[i].GetComponent<Image>().color = MultiverseParty.Colors[i];
            colorButtons[i].transform.localScale = Vector3.one * (i == color ? 1.2f : .85f);
            colorButtons[i].GetComponentInChildren<Text>().text = i == color ? "✓" : "";
        }
        RefreshRings();
    }

    void RefreshRings()
    {
        for (int i = 0; i < rings.Count; i++)
        {
            var c = i == 0 ? MultiverseParty.Colors[color] : new Color(.45f, .45f, .5f);
            MakeGlow(rings[i].gameObject, c);
            if (i != 0) rings[i].sharedMaterial.SetColor("_EmissionColor", Color.black);
        }
    }

    void SetSize(int s)
    {
        size = s; PlayerPrefs.SetInt("Multiverse_Tamano", s);
        for (int i = 0; i < 3; i++)
        {
            var img = sizeButtons[i].GetComponent<Image>();
            img.color = 4 + i == s ? Gold : new Color(.55f, .62f, .8f);
            sizeButtons[i].transform.localScale = Vector3.one * (4 + i == s ? 1.08f : 1f);
        }
        sizeLabel.text = "Partida de " + s + " · faltan → bots";
        RefreshMode();
    }

    void SaveName() => MultiverseParty.SavedName = nameField.text;

    // ------------------------------------------------------------------ 2026-11-29 · bienvenida y reglas
    GameObject welcomePanel, rulesPopup;

    void OpenWelcome()
    {
        var dim = Rect("Bienvenida", menuRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(4000, 3000));
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .65f);
        welcomePanel = dim.gameObject;
        var card = Rect("Tarjeta", dim, new Vector2(.5f, .5f), Vector2.zero, new Vector2(620, 380));
        card.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .32f, .98f);
        Label("¡BIENVENIDO A LA FIESTA!", card, new Vector2(0, 140), new Vector2(580, 48), 32, Gold);
        var t = Label("¿Cómo te llamas? Así te verán los demás encima de tu Fiestero.", card, new Vector2(0, 86), new Vector2(560, 40), 17, Cream); t.font = MultiverseUI.BodyFont;
        var field = Field(card, new Vector2(0, 22), "Escribe tu nombre", "", 14);
        var ok = Btn(card, "¡A JUGAR!", new Vector2(0, -60), new Vector2(300, 60), () =>
        {
            string n = MultiverseParty.Clean(field.text);
            if (string.IsNullOrWhiteSpace(n)) n = "Jugador" + Random.Range(10, 99);
            MultiverseParty.SavedName = n; if (nameField != null) nameField.text = MultiverseParty.SavedName;
            Destroy(welcomePanel); welcomePanel = null;
            if (status != null) status.text = "¡Hola, " + MultiverseParty.SavedName + "! Pulsa JUGAR SIN CONEXIÓN o crea una sala, y pásate por el VESTUARIO.";
        });
        ok.GetComponent<Image>().color = new Color(.4f, .9f, .45f);
        var tip = Label("Puedes cambiarlo cuando quieras en «TU NOMBRE».", card, new Vector2(0, -130), new Vector2(560, 30), 14, Cream); tip.font = MultiverseUI.BodyFont;
        MultiverseUI.Skin(welcomePanel, MultiverseUI.Mode.Hub);
        field.Select(); field.ActivateInputField();
    }

    void OpenRules()
    {
        if (rulesPopup != null) { Destroy(rulesPopup); rulesPopup = null; return; }
        var dim = Rect("Cómo se juega", menuRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(4000, 3000));
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);
        rulesPopup = dim.gameObject;
        var card = Rect("Tarjeta", dim, new Vector2(.5f, .5f), Vector2.zero, new Vector2(760, 520));
        card.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .32f, .98f);
        Label("CÓMO SE JUEGA", card, new Vector2(0, 220), new Vector2(700, 44), 32, Gold);
        int goal = MultiverseParty.ChosenGoal;
        var body = Label(
            "1. <b>JUGAR SIN CONEXIÓN</b> empieza una fiesta con bots. También puedes <b>crear una sala</b> y pasar el código a tus amigos, o unirte a una.\n" +
            "2. En la plaza se vota uno de 3 minijuegos (o se juega la lista de «Seleccionar mapas»). Hay " + PartyGames.Count + " minijuegos.\n" +
            "3. <b>Puntos por puesto:</b> con 6 jugadores el 1.º gana 5, el 2.º 4… y el último 0. Los empatados comparten puesto.\n" +
            "4. <b>Juegos en equipo</b> (ROJO contra AZUL, sin conexión): los equipos se hacen solos según los puntos; cada ganador +3 (+2 si sois 4), empate +1 y el mejor del equipo que pierde +1.\n" +
            "5. El primero en llegar a <b>" + goal + " puntos</b> es el campeón.\n" +
            "6. Ganas XP y monedas al jugar: gástalas en el VESTUARIO (prendas y conjuntos) y completa LOGROS en el PERFIL.",
            card, new Vector2(0, 10), new Vector2(700, 360), 17, Cream);
        body.font = MultiverseUI.BodyFont; body.alignment = TextAnchor.UpperLeft; body.supportRichText = true;
        Btn(card, "ENTENDIDO", new Vector2(0, -210), new Vector2(260, 52), OpenRules).GetComponent<Image>().color = new Color(.5f, 1f, .55f);
        MultiverseUI.Skin(rulesPopup, MultiverseUI.Mode.Hub);
    }

    async void Create()
    {
        if (busy) return; SaveName(); SetBusy(true, "Creando sala en línea…");
        bool ok = await MultiverseParty.StartOnline(true, "", size);
        if (!ok) SetBusy(false, MultiverseParty.LastStatus + "\nPuedes jugar sin conexión mientras tanto.");
    }

    void RefreshPublic()
    {
        bool pub = MultiverseParty.PublicRooms;
        publicButton.GetComponentInChildren<Text>().text = pub ? "SALA VISIBLE" : "SALA PRIVADA";
        publicButton.GetComponent<Image>().color = pub ? new Color(.5f, .9f, .55f) : new Color(.75f, .75f, .8f);
    }

    // ------------------------------------------------------------------ open rooms (2026-11-21)

    void OpenRooms()
    {
        if (busy || roomsPanel != null) return;
        if (MultiverseSettingsPanel.IsOpen) MultiverseSettingsPanel.Toggle(menuRoot);
        var dim = Rect("Salas abiertas", menuRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(4000, 3000));
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);
        roomsPanel = dim.gameObject;
        var card = Rect("Tarjeta", dim, new Vector2(.5f, .5f), Vector2.zero, new Vector2(720, 560));
        card.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .32f, .98f);
        Label("SALAS ABIERTAS", card, new Vector2(0, 240), new Vector2(660, 44), 32, Gold);
        roomsStatus = Label("Conectando…", card, new Vector2(0, 202), new Vector2(660, 26), 15, Cream);
        roomsList = Rect("Lista", card, new Vector2(.5f, .5f), new Vector2(0, -10), new Vector2(660, 380));
        Btn(card, "CERRAR", new Vector2(0, -235), new Vector2(220, 46), CloseRooms);

        browser = PartyRoomBrowser.Open();
        browser.Changed += FillRooms;
        FillRooms();
    }

    void FillRooms()
    {
        if (roomsPanel == null || browser == null) return;
        for (int i = roomsList.childCount - 1; i >= 0; i--) Destroy(roomsList.GetChild(i).gameObject);
        roomsStatus.text = browser.Status;
        int row = 0;
        foreach (var room in browser.Rooms)
        {
            if (row >= 6) break;
            var r = room;
            var line = Rect("Sala " + r.Code, roomsList, new Vector2(.5f, 1), new Vector2(0, -32 - row * 62), new Vector2(650, 56));
            line.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, .07f);
            bool full = r.Players >= r.Size;
            string state = r.Playing ? "<color=#FFB060>jugando</color>" : "<color=#7CFC7C>en la sala de espera</color>";
            var t = Label("<color=#FFD54A>" + r.Code + "</color>  ·  sala de <b>" + r.Host + "</b>\n<size=13>" + r.Players + "/" + r.Size + " personas · " + state + "</size>",
                line, new Vector2(-80, 0), new Vector2(470, 52), 18, Cream);
            t.alignment = TextAnchor.MiddleLeft; t.supportRichText = true;
            var b = Btn(line, full ? "LLENA" : r.Playing ? "ENTRAR" : "UNIRSE", new Vector2(245, 0), new Vector2(140, 42), () => JoinRoom(r.Code));
            b.interactable = !full && r.Open;
            row++;
        }
        if (browser.Rooms.Count > 6) roomsStatus.text += " · se muestran las 6 primeras";
    }

    async void JoinRoom(string code)
    {
        if (busy) return;
        codeField.text = code;
        var b = browser; browser = null;
        CloseRooms();
        if (b != null) await b.Close();
        Join();
    }

    void CloseRooms()
    {
        if (browser != null) { var b = browser; browser = null; _ = b.Close(); }
        if (roomsPanel != null) Destroy(roomsPanel);
        roomsPanel = null; roomsList = null; roomsStatus = null;
    }

    void OnDestroy() { if (browser != null) { var b = browser; browser = null; _ = b.Close(); } }

    async void Join()
    {
        if (busy) return; SaveName();
        string code = codeField.text.Trim().ToUpperInvariant();
        if (code.Length < 4) { status.text = "Escribe el código que te pasó el anfitrión (4 a 12 caracteres)."; return; }
        SetBusy(true, "Entrando a la sala " + code + "…");
        bool ok = await MultiverseParty.StartOnline(false, code, size);
        if (!ok) SetBusy(false, MultiverseParty.LastStatus);
    }

    Button teamsButton;
    void RefreshTeams() { if (teamsButton != null) teamsButton.GetComponentInChildren<Text>().text = "EQUIPOS: " + MultiverseParty.TeamModeNames[MultiverseParty.ChosenTeamMode]; }
    static string TeamsText() => MultiverseParty.ChosenTeamMode == 0 ? "Juegos en equipo: NO. Todos contra todos."
        : MultiverseParty.ChosenTeamMode == 1 ? "Juegos en equipo: SÍ. 1 de cada 3 rondas es ROJO contra AZUL (equipos automáticos). Solo sin conexión."
        : "Juegos en equipo: SOLO. Toda la fiesta por equipos (equipos automáticos). Solo sin conexión.";

    void Offline()
    {
        if (busy) return; SaveName();
        MultiverseParty.StartOffline(size);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void SetBusy(bool value, string message)
    {
        busy = value; if (status != null) status.text = message;
        if (createButton != null) createButton.interactable = !value;
        if (joinButton != null) joinButton.interactable = !value;
        if (offlineButton != null) offlineButton.interactable = !value;
    }

    // ------------------------------------------------------------------ map selection (2026-11-18)

    string ModeText()
    {
        var list = MultiverseParty.ChosenPlaylist; int goal = MultiverseParty.ChosenGoal;
        string pts = goal + (goal == 1 ? " punto" : " puntos");
        return list.Count > 0 ? "Mapas elegidos: " + list.Count + " en orden (sin votación) · gana quien llegue a " + pts + "."
                              : goal != MultiverseParty.DefaultWinScore ? "Votación normal · gana quien llegue a " + pts + "."
                              : "Modo normal: votación en la plaza · primero a " + pts + ".";
    }

    void RefreshMode()
    {
        int goal = MultiverseParty.ChosenGoal; var list = MultiverseParty.ChosenPlaylist;
        if (logoSub != null) logoSub.text = "Fiesta de minijuegos · primero a " + goal + (goal == 1 ? " punto" : " puntos") + " gana";
        if (rulesText != null) rulesText.text = "Sin conexión con bots · " + size + " jugadores · primero a " + goal + " · "
            + (list.Count > 0 ? list.Count + " mapas en tu orden" : "votación") + " · equipos: " + MultiverseParty.TeamModeNames[MultiverseParty.ChosenTeamMode];
        if (mapsLabel != null) mapsLabel.text = list.Count > 0 ? "MAPAS: " + list.Count + " ELEGIDOS · " + goal + " PTS" : goal != MultiverseParty.DefaultWinScore ? "MAPAS: VOTACIÓN · " + goal + " PTS" : "SELECCIONAR MAPAS";
    }

    void OpenMaps()
    {
        if (busy || mapsPanel != null) return;
        if (MultiverseSettingsPanel.IsOpen) MultiverseSettingsPanel.Toggle(menuRoot);
        var dim = Rect("Seleccionar mapas", menuRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(4000, 3000));
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);
        mapsPanel = dim.gameObject;
        var card = Rect("Tarjeta", dim, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1000, 620));
        card.gameObject.AddComponent<Image>().color = new Color(.1f, .16f, .32f, .98f);
        Label("SELECCIONAR MAPAS", card, new Vector2(0, 275), new Vector2(900, 44), 32, Gold);
        Label("Haz clic en los minijuegos en el orden en que queréis jugarlos (se pueden repetir). Si la lista se acaba y nadie ha ganado, vuelve a empezar.",
            card, new Vector2(0, 238), new Vector2(940, 26), 14, Cream);

        // Games (left).
        Label("MINIJUEGOS", card, new Vector2(-250, 205), new Vector2(480, 28), 18, Gold);
        for (int i = 0, slot = 0; i < PartyGames.Count; i++)
        {
            if (PartyGames.Hidden(i)) continue;   // 2026-12-03 · Zombi, Código Mortal y Escape ocultos en el selector
            int g = i, s = slot++; var info = PartyGames.All[g];
            var b = Btn(card, info.Title, new Vector2(-454 + (s % 7) * 68, 170 - (s / 7) * 52), new Vector2(65, 46), () => AddMap(g));   // 2026-11-27: 7 columnas × 6 filas: hasta 42 juegos
            b.GetComponent<Image>().color = Color.Lerp(info.Color, Color.white, .25f);
            var t = b.GetComponentInChildren<Text>(); t.fontSize = 14; t.resizeTextForBestFit = true; t.resizeTextMinSize = 9; t.resizeTextMaxSize = 14;
        }
        // Points (left, bottom).
        Label("PUNTOS PARA GANAR", card, new Vector2(-250, -150), new Vector2(480, 28), 18, Gold);
        Btn(card, "−", new Vector2(-370, -195), new Vector2(70, 50), () => SetGoal(MultiverseParty.ChosenGoal - GoalStep(MultiverseParty.ChosenGoal - 1)));   // 2026-11-25: pasos de 5 a partir de 10
        goalText = Label("", card, new Vector2(-250, -195), new Vector2(160, 46), 28, Cream);
        Btn(card, "+", new Vector2(-130, -195), new Vector2(70, 50), () => SetGoal(MultiverseParty.ChosenGoal + GoalStep(MultiverseParty.ChosenGoal)));

        // Order (right).
        Label("ORDEN DE JUEGO", card, new Vector2(255, 205), new Vector2(440, 28), 18, Gold);
        var box = Rect("Lista", card, new Vector2(.5f, .5f), new Vector2(255, 30), new Vector2(440, 320));
        box.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .3f);
        orderText = Label("", box, Vector2.zero, new Vector2(420, 304), 14, Cream);
        orderText.alignment = TextAnchor.UpperLeft; orderText.font = MultiverseUI.BodyFont;
        orderText.resizeTextForBestFit = true; orderText.resizeTextMinSize = 9; orderText.resizeTextMaxSize = 16;
        Btn(card, "QUITAR ÚLTIMO", new Vector2(145, -150), new Vector2(210, 38), () => { var l = MultiverseParty.ChosenPlaylist; if (l.Count > 0) l.RemoveAt(l.Count - 1); RefreshMaps(); }).GetComponentInChildren<Text>().fontSize = 17;
        Btn(card, "BORRAR LISTA", new Vector2(365, -150), new Vector2(210, 38), () => { MultiverseParty.ChosenPlaylist.Clear(); RefreshMaps(); }).GetComponentInChildren<Text>().fontSize = 17;
        Btn(card, "TODOS EN ORDEN", new Vector2(145, -195), new Vector2(210, 38), () => { var l = MultiverseParty.ChosenPlaylist; l.Clear(); for (int g = 0; g < PartyGames.Count; g++) if (!PartyGames.Hidden(g)) l.Add(g); RefreshMaps(); }).GetComponentInChildren<Text>().fontSize = 17;
        Btn(card, "MEZCLAR", new Vector2(365, -195), new Vector2(210, 38), () => { var l = MultiverseParty.ChosenPlaylist; for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (l[i], l[j]) = (l[j], l[i]); } RefreshMaps(); }).GetComponentInChildren<Text>().fontSize = 17;

        // Bottom.
        var normal = Btn(card, "MODO NORMAL", new Vector2(-150, -265), new Vector2(260, 50), () => { MultiverseParty.ChosenPlaylist.Clear(); MultiverseParty.ChosenGoal = MultiverseParty.DefaultWinScore; CloseMaps(); });
        normal.GetComponent<Image>().color = new Color(.55f, .62f, .8f);
        Btn(card, "LISTO", new Vector2(150, -265), new Vector2(260, 50), CloseMaps).GetComponent<Image>().color = new Color(.5f, 1f, .55f);
        MultiverseUI.Skin(mapsPanel, MultiverseUI.Mode.Hub);
        RefreshMaps();
    }

    void AddMap(int game)
    {
        var l = MultiverseParty.ChosenPlaylist;
        if (l.Count >= MultiverseParty.MaxPlaylist) { status.text = "Como mucho " + MultiverseParty.MaxPlaylist + " mapas en la lista."; return; }
        l.Add(game); RefreshMaps();
    }

    static int GoalStep(int goal) => goal < 10 ? 1 : 5;
    void SetGoal(int goal) { MultiverseParty.ChosenGoal = Mathf.Clamp(goal, MultiverseParty.MinGoal, MultiverseParty.MaxGoal); RefreshMaps(); }

    void RefreshMaps()
    {
        var l = MultiverseParty.ChosenPlaylist;
        if (orderText != null)
        {
            if (l.Count == 0) orderText.text = "\n  (vacía)\n\n  Sin lista se juega normal: en la plaza\n  se vota uno de 3 minijuegos al azar.";
            else
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < l.Count; i++)
                {
                    sb.Append(i + 1).Append(". ").Append(PartyGames.All[l[i]].Title).Append('\n');
                }
                orderText.text = sb.ToString();
            }
        }
        if (goalText != null) goalText.text = MultiverseParty.ChosenGoal.ToString();
        RefreshMode();
    }

    void CloseMaps()
    {
        if (mapsPanel != null) Destroy(mapsPanel);
        mapsPanel = null; orderText = null; goalText = null;
        RefreshMode();
        if (status != null && !busy) status.text = ModeText();
    }

    // ------------------------------------------------------------------ helpers
    RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }

    Text Label(string value, Transform parent, Vector2 pos, Vector2 size, int pt, Color color)
    {
        var t = Rect("Texto", parent, new Vector2(.5f, .5f), pos, size).gameObject.AddComponent<Text>();
        t.font = MultiverseUI.DisplayFont; t.text = value; t.fontSize = pt; t.color = color; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        return t;
    }

    Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction action)
    {
        var r = Rect(label, parent, new Vector2(.5f, .5f), pos, size);
        r.gameObject.AddComponent<Image>().color = Gold;
        var b = r.gameObject.AddComponent<Button>(); b.onClick.AddListener(action);
        Label(label, r, Vector2.zero, size - new Vector2(16, 6), 22, Ink);
        return b;
    }

    InputField Field(Transform parent, Vector2 pos, string placeholder, string value, int limit)
    {
        var r = Rect("Campo", parent, new Vector2(.5f, .5f), pos, new Vector2(380, 52));
        r.gameObject.AddComponent<Image>().color = Color.white;
        var field = r.gameObject.AddComponent<InputField>();
        var text = Label("", r, Vector2.zero, new Vector2(350, 44), 22, Ink); text.supportRichText = false;
        var ph = Label(placeholder, r, Vector2.zero, new Vector2(350, 44), 20, new Color(.4f, .42f, .5f)); ph.fontStyle = FontStyle.Italic;
        field.textComponent = text; field.placeholder = ph; field.characterLimit = limit; field.text = value;
        return field;
    }
}

/// <summary>Plays the party menu music if any of the existing generated tracks is available.</summary>
public sealed class MultiverseMusicStub : MonoBehaviour
{
    void Start()
    {
        var clip = Resources.Load<AudioClip>("PirateAudio/v2/music_menu") ?? Resources.Load<AudioClip>("PirateAudio/v2/music") ?? Resources.Load<AudioClip>("PirateAudio/music");
        if (clip == null) return;
        var src = gameObject.AddComponent<AudioSource>(); src.clip = clip; src.loop = true; src.volume = .35f; src.spatialBlend = 0; src.Play();
    }
}
