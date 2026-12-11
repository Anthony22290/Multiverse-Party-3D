using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared OnGUI pieces for the 2026-11-19 minigames (1280×720 virtual screen, never narrower or shorter): styles,
/// shadowed labels, header with clock, player list, feed, countdown with help, results and pause menu.
/// </summary>
public static class PartyHud
{
    public static GUIStyle Big, Mid, Small, Tiny, Left;
    public static float W, H;
    public static Color Panel = new Color(.1f, .08f, .16f, .86f), Edge = new Color(1f, .78f, .35f, .9f);

    public static void Begin(Color panel, Color edge)
    {
        Panel = panel; Edge = edge;
        Ensure();
        GUI.color = PartyPauseMenu.IsOpen ? Color.clear : Color.white;   // 2026-11-21: el menú de pausa común tapa el HUD
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
    }

    /// <summary>2026-12-10: estilos y tamaño virtual (W, H) listos, también para los HUD que no usan <see cref="Begin"/>.</summary>
    public static void Ensure()
    {
        float sc = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        W = Screen.width / sc; H = Screen.height / sc;
        if (Big == null)
        {
            GUIStyle S(Font f, int size, TextAnchor a) { var s = new GUIStyle(GUI.skin.label) { font = f, fontSize = size, alignment = a, fontStyle = FontStyle.Bold, wordWrap = true, richText = true }; s.normal.textColor = Color.white; return s; }
            Big = S(MultiverseUI.DisplayFont, 96, TextAnchor.MiddleCenter); Mid = S(MultiverseUI.DisplayFont, 34, TextAnchor.MiddleCenter);
            Small = S(MultiverseUI.BodyFont, 19, TextAnchor.MiddleCenter); Tiny = S(MultiverseUI.BodyFont, 15, TextAnchor.MiddleCenter);
            Left = S(MultiverseUI.BodyFont, 17, TextAnchor.MiddleLeft); Left.wordWrap = false; Left.clipping = TextClipping.Clip;
        }
    }

    public static void Label(Rect r, string text, GUIStyle s, Color c)
    {
        text = MobileText.Fix(text);   // 2026-11-29: en el móvil, botones en vez de teclas
        var old = s.normal.textColor; int oldSize = s.fontSize; bool oldWrap = s.wordWrap; MultiverseUI.FitOnGUI(r, text, s);   // 2026-11-21: encoger en vez de cortar o pisar la línea siguiente
        s.normal.textColor = new Color(0, 0, 0, .6f * c.a * c.a); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), MultiverseUI.NoColorTags(text), s);   // 2026-11-25: sombra sin <color> (se veía doble)
        s.normal.textColor = c; GUI.Label(r, text, s); s.normal.textColor = old; s.fontSize = oldSize; s.wordWrap = oldWrap;
    }

    public static void Header(string title, string sub, Color titleColor, bool urgent = false)
    {
        BeginFade(0x4EAD, new Rect(W * .5f - 200, 10, 400, 64));   // 2026-12-10: transparente si tapa a alguien
        MultiverseUI.DrawPanel(new Rect(W * .5f - 200, 10, 400, 64), Panel, Edge);
        Label(new Rect(W * .5f - 200, 12, 400, 28), title, Small, titleColor);
        Color c = urgent ? Color.Lerp(Color.white, new Color(1f, .4f, .3f), .5f + .5f * Mathf.Sin(Time.time * 10f)) : Color.white;
        Label(new Rect(W * .5f - 200, 38, 400, 32), sub, Small, c);
        EndFade();
    }

    /// <summary>2026-11-25: cabecera de una sola línea, para los juegos cuyo escenario ya lleva el nombre del juego en grande.</summary>
    public static void InfoBar(string text, Color color, bool urgent = false)
    {
        BeginFade(0x4EAD, new Rect(W * .5f - 200, 10, 400, 40));
        MultiverseUI.DrawPanel(new Rect(W * .5f - 200, 10, 400, 40), Panel, Edge);
        Color c = urgent ? Color.Lerp(color, new Color(1f, .4f, .3f), .5f + .5f * Mathf.Sin(Time.time * 10f)) : color;
        Label(new Rect(W * .5f - 200, 13, 400, 32), text, Small, c);
        EndFade();
    }

    public static string Clock(float seconds) { int s = Mathf.CeilToInt(Mathf.Max(0f, seconds)); return (s / 60) + ":" + (s % 60).ToString("00"); }

    /// <summary>Right-hand list: (name, colour, value text, dimmed, is you).</summary>
    public static void Players(List<(string name, Color color, string value, bool dim, bool you)> rows)
    {
        BeginSide(new Rect(W - 272, 84, 254, 22 + rows.Count * 32));   // 2026-12-10: se esconde a la derecha y se desvanece
        MultiverseUI.DrawPanel(new Rect(W - 272, 84, 254, 22 + rows.Count * 32), Panel, Edge);
        float y = 94;
        foreach (var r in rows)
        {
            var c = r.dim ? new Color(r.color.r, r.color.g, r.color.b, .45f) : r.color;
            Label(new Rect(W - 260, y, 150, 28), (r.you ? "▶ " : "") + r.name, Left, c);
            Label(new Rect(W - 104, y, 84, 28), r.value, Left, Color.white);
            y += 32;
        }
        EndSide();
    }

    public static void Feed(List<string> feed) { if (feed.Count > 0) BeginFade(0xFEED, new Rect(18, 92, 540, feed.Count * 26)); for (int i = 0; i < feed.Count; i++) Label(new Rect(18, 92 + i * 26, 540, 24), feed[i], Left, new Color(1f, 1f, 1f, 1f - i * .18f)); if (feed.Count > 0) EndFade(); }

    public static void Countdown(float countdown, Color color, string line1, string line2, string line3, float y = .22f)
    {
        int n = Mathf.CeilToInt(countdown);
        Label(new Rect(0, H * y - 60, W, 120), n > 3 ? "¡PREPARADOS!" : n.ToString(), n > 3 ? Mid : Big, color);   // 2026-11-25: más abajo, no encima de los títulos del escenario
        // 2026-11-25: sin cartel de instrucciones; ya se explica en la pantalla de carga y en "Cómo jugar".
    }

    public static void Waiting(string text) { MultiverseUI.DrawPanel(new Rect(W * .5f - 260, H * .4f - 40, 520, 80), Panel, Edge); Label(new Rect(W * .5f - 260, H * .4f - 40, 520, 80), text, Mid, Color.white); }
    public static void BigText(string text, Color c) { if (!string.IsNullOrEmpty(text)) Label(new Rect(0, H * .3f - 50, W, 100), text, Mid, c); }
    public static void Spectating(string watching, string outText)
    {
        Label(new Rect(300, H - 76, W - 600, 30), watching != null ? outText + " · mirando a <b>" + watching + "</b>" : outText + " · vista general", Small, new Color(1, 1, 1, .9f));
        Label(new Rect(300, H - 46, W - 600, 26), PartySpectate.Hint, Tiny, new Color(1, 1, 1, .7f));
    }

    /// <summary>Final card: rows of (name, colour, detail, you).</summary>
    public static void Results(string result, Color color, List<(string name, Color color, string detail, bool you)> rows)
    {
        float h = 150 + rows.Count * 34;
        var box = new Rect(W * .5f - 310, H * .5f - h * .5f, 620, h);
        MultiverseUI.DrawPanel(box, Panel, Edge);
        Label(new Rect(box.x, box.y + 12, box.width, 56), result, Mid, color);
        for (int i = 0; i < rows.Count; i++)
        {
            Label(new Rect(box.x + 60, box.y + 78 + i * 34, 300, 30), (i + 1) + ".  " + rows[i].name + (rows[i].you ? "  (tú)" : ""), Left, rows[i].color);
            Label(new Rect(box.x + 370, box.y + 78 + i * 34, 230, 30), rows[i].detail, Left, Color.white);
        }
        if (!MultiverseParty.InMatch) Label(new Rect(box.x, box.yMax - 44, box.width, 30), "R: jugar otra vez", Tiny, new Color(1, 1, 1, .8f));
    }

    public static void Pause(Action resume, Action quit)
    {
        var box = new Rect(W * .5f - 220, H * .5f - 130, 440, 260);
        MultiverseUI.DrawPanel(box, Panel, Edge);
        Label(new Rect(box.x, box.y + 16, box.width, 50), "PAUSA", Mid, Color.white);
        var b1 = new Rect(box.x + 70, box.y + 90, 300, 52); var b2 = new Rect(box.x + 70, box.y + 160, 300, 52);
        MultiverseUI.DrawPanel(b1, new Color(.35f, .55f, .2f, .95f), Edge); MultiverseUI.DrawPanel(b2, new Color(.55f, .18f, .14f, .95f), Edge);
        if (GUI.Button(b1, "Continuar", Small)) resume();
        if (GUI.Button(b2, MultiverseParty.InMatch ? "Salir de la fiesta" : "Salir", Small)) quit();
    }

    // ------------------------------------------------------------------ 2026-12-10 · el HUD no tapa a nadie
    // Los paneles se vuelven casi transparentes cuando un personaje (cualquier CharacterLook) queda detrás, y la
    // lista de jugadores de la derecha se puede esconder deslizándola hacia el borde (pestaña « » o tecla L).

    static readonly List<Renderer> people = new List<Renderer>();
    static readonly List<Vector2> points = new List<Vector2>();
    static readonly Dictionary<int, float> fades = new Dictionary<int, float>();
    static float nextScan, slide = -1f; static int pointsFrame = -1, sideKeyFrame = -1;
    static Color fadeSaved = Color.white, sideColor = Color.white; static Matrix4x4 sideMatrix = Matrix4x4.identity;
    const string SideKey = "Multiverse_HudListaOculta";

    /// <summary>La lista de jugadores está escondida en el borde derecho (se recuerda entre partidas).</summary>
    public static bool SideHidden { get => PlayerPrefs.GetInt(SideKey, 0) == 1; set { PlayerPrefs.SetInt(SideKey, value ? 1 : 0); PlayerPrefs.Save(); } }

    /// <summary>Puntos de pantalla (coordenadas virtuales 1280×720 del HUD) de pies, cuerpo y cabeza de cada personaje visible.</summary>
    static void Points()
    {
        if (pointsFrame == Time.frameCount) return;
        pointsFrame = Time.frameCount; points.Clear();
        if (Time.unscaledTime >= nextScan || people.Exists(r => r == null))
        {
            nextScan = Time.unscaledTime + 1f; people.Clear();
            foreach (var look in UnityEngine.Object.FindObjectsByType<CharacterLook>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                Renderer best = null; float size = 0f;
                foreach (var r in look.GetComponentsInChildren<Renderer>()) { float v = r.bounds.size.sqrMagnitude; if (v > size) { size = v; best = r; } }
                if (best != null) people.Add(best);
            }
        }
        var cam = Camera.main; if (cam == null) return;
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f); if (scale <= 0f) return;
        foreach (var r in people)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            var b = r.bounds;
            for (int k = 0; k < 3; k++)
            {
                var sp = cam.WorldToScreenPoint(b.center + Vector3.up * b.extents.y * (k - 1));
                if (sp.z <= 0f) continue;
                points.Add(new Vector2(sp.x / scale, (Screen.height - sp.y) / scale));
            }
        }
    }

    /// <summary>¿Hay algún personaje detrás de este rectángulo (coordenadas virtuales)?</summary>
    public static bool Covers(Rect r)
    {
        Points();
        var big = new Rect(r.x - 14f, r.y - 14f, r.width + 28f, r.height + 28f);
        foreach (var p in points) if (big.Contains(p)) return true;
        return false;
    }

    /// <summary>Opacidad suavizada de un panel: baja a ~25 % mientras alguien está detrás.</summary>
    public static float Fade(int id, Rect r)
    {
        if (!fades.TryGetValue(id, out float a)) a = 1f;
        if (Event.current == null || Event.current.type == EventType.Repaint)
        {
            a = Mathf.MoveTowards(a, Covers(r) ? .24f : 1f, Time.unscaledDeltaTime * 5f);
            fades[id] = a;
        }
        return a;
    }

    /// <summary>Empieza un bloque que se desvanece si tapa a alguien. Cerrar con <see cref="EndFade"/>.</summary>
    public static void BeginFade(int id, Rect r)
    {
        fadeSaved = GUI.color;
        GUI.color = new Color(fadeSaved.r, fadeSaved.g, fadeSaved.b, fadeSaved.a * Fade(id, r));
    }
    public static void EndFade() => GUI.color = fadeSaved;

    /// <summary>
    /// Empieza la lista lateral derecha (rectángulo <paramref name="panel"/> en coordenadas virtuales): dibuja la pestaña
    /// para esconderla, la desliza fuera de la pantalla si está escondida y la desvanece si tapa a alguien.
    /// Todo lo que se dibuje hasta <see cref="EndSide"/> se mueve con ella. Hay que llamar antes a Begin (o fijar W y H).
    /// </summary>
    public static void BeginSide(Rect panel) => BeginSide(panel, Panel, Edge);
    public static void BeginSide(Rect panel, Color fill, Color edge)
    {
        Ensure();
        bool hidden = SideHidden;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.lKey.wasPressedThisFrame && sideKeyFrame != Time.frameCount && !PartyChat.IsOpen) { sideKeyFrame = Time.frameCount; hidden = !hidden; SideHidden = hidden; }
        if (slide < 0f) slide = hidden ? 1f : 0f;
        if (Event.current == null || Event.current.type == EventType.Repaint) slide = Mathf.MoveTowards(slide, hidden ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        float k = Mathf.SmoothStep(0f, 1f, slide), off = (W - panel.x + 6f) * k;

        sideColor = GUI.color; sideMatrix = GUI.matrix;
        // Pestaña: pegada al borde izquierdo de la lista; con la lista escondida queda sola en el borde derecho.
        var tab = new Rect(panel.x - 34f + off, panel.y + 4f, 28f, 46f);
        MultiverseUI.DrawPanel(tab, fill, edge);
        Label(tab, hidden ? "«" : "»", Mid, Color.white);
        if (GUI.Button(tab, GUIContent.none, GUIStyle.none)) { SideHidden = !hidden; MultiverseUI.PlayClick(false); }

        var moved = new Rect(panel.x + off, panel.y, panel.width, panel.height);
        GUI.color = new Color(sideColor.r, sideColor.g, sideColor.b, sideColor.a * Fade(0x51DE, moved) * (1f - k * .6f));
        GUI.matrix = sideMatrix * Matrix4x4.Translate(new Vector3(off, 0f, 0f));
    }
    public static void EndSide() { GUI.matrix = sideMatrix; GUI.color = sideColor; }
}
