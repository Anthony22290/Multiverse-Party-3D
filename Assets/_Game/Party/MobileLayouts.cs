using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Which touch controls each scene shows (2026-11-21). Every button presses the same key / mouse button the PC
/// version uses (see PartyGames.Controls), so the minigames need no changes.
/// Positions are in 1280×720 units from the anchor corner (x to the left is negative for Right-anchored buttons).
/// </summary>
public static class MobileLayouts
{
    public enum Look { None, Drag, RightDrag }
    public enum Anchor { Right, Left, Center, TopLeft }

    public struct Button
    {
        public string Label; public Key Key, Key2; public int Mouse; public Color Color;
        public Vector2 Position; public float Radius; public Anchor Anchor;
    }

    public sealed class Layout
    {
        public bool Stick = true;          // floating joystick on the left: WASD + gamepad left stick
        public bool Triggers;              // joystick up/down also drive the gamepad triggers (karts)
        public Look Look = Look.None;      // drag on the right half: mouse delta (RightDrag also holds the right button)
        public float LookSpeed = 1f;
        public Button[] Buttons = new Button[0];
        public Func<bool> Pad;             // when true, the code pad replaces the controls
        public bool Empty => !Stick && Look == Look.None && Buttons.Length == 0;
    }

    public static readonly Layout Empty = new Layout { Stick = false };

    // Colours of the main actions.
    static readonly Color Jump = new Color(.35f, .75f, 1f), Act = new Color(1f, .72f, .25f), Shove = new Color(1f, .45f, .4f),
        Other = new Color(.65f, .6f, 1f), Grey = new Color(.7f, .72f, .78f), Good = new Color(.45f, .9f, .5f);

    // Slots around the bottom-right corner: 0 = main (big), then a ring around it.
    static readonly Vector2[] Slots =
    {
        new Vector2(-135, 135), new Vector2(-300, 100), new Vector2(-255, 255), new Vector2(-110, 300),
        new Vector2(-440, 85), new Vector2(-400, 225), new Vector2(-280, 395), new Vector2(-130, 450),
    };

    static Button B(int slot, string label, Key key, Color color, int mouse = 0, Key key2 = Key.None) =>
        new Button { Label = label, Key = key, Key2 = key2, Mouse = mouse, Color = color, Position = Slots[slot], Radius = slot == 0 ? 82 : 58, Anchor = Anchor.Right };

    static Button At(Anchor a, Vector2 pos, float radius, string label, Key key, Color color, int mouse = 0) =>
        new Button { Label = label, Key = key, Mouse = mouse, Color = color, Position = pos, Radius = radius, Anchor = a };

    // 2026-11-21: la pausa es el botón ☰ común de PartyPauseMenu (arriba a la izquierda), ya no un botón «II» por juego.

    public static Layout For(string scene)
    {
        switch (scene)
        {
            case MultiverseParty.HubScene:
                return new Layout
                {
                    Look = Look.RightDrag,
                    Buttons = new[]
                    {
                        B(0, "SALTAR", Key.Space, Jump), B(1, "EMPUJAR", Key.F, Shove), B(2, "CHAT", Key.T, Other),
                        B(4, "HOLA", Key.Z, Grey), B(5, "¡YUJU!", Key.X, Grey), B(3, "BURLA", Key.C, Grey),
                    }
                };
            case "ArenaDelCaos":
                return new Layout
                {
                    Look = Look.Drag,
                    Buttons = new[]
                    {
                        B(0, "SALTAR", Key.Space, Jump), B(1, "GOLPE", Key.E, Shove), B(2, "MANO IZQ.", Key.None, Act, 1),
                        B(3, "MANO DER.", Key.None, Act, 2), B(4, "LEVANTAR", Key.LeftShift, Other), B(5, "LANZAR", Key.F, Other),
                    }
                };
            case "InvasionZombi":
                return new Layout
                {
                    Look = Look.RightDrag,
                    Buttons = new[] { B(0, "GOLPE", Key.J, Shove), B(1, "USAR", Key.E, Act), B(2, "SOLTAR", Key.Q, Grey) }
                };
            case "CarrerasLocas":
                return new Layout
                {
                    Triggers = true,
                    Buttons = new[] { B(0, "OBJETO", Key.Space, Act), B(1, "DERRAPE", Key.LeftShift, Jump), B(2, "PISTA", Key.R, Grey) }
                };
            case "CodigoMortal":
                return new Layout
                {
                    Look = Look.RightDrag,
                    Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "TERMINAL", Key.E, Act), B(2, "PROTEGER", Key.Q, Good) },
                    Pad = () => { var d = UnityEngine.Object.FindAnyObjectByType<MortalCodeDirector>(); return d != null && d.HUD != null && d.HUD.TerminalOpen; }
                };
            case "SalaDeEscape":
                return new Layout
                {
                    Look = Look.Drag,
                    Buttons = new[] { B(0, "USAR", Key.E, Act), B(1, "SOLTAR", Key.Q, Grey), B(2, "PISTA", Key.P, Other) },
                    Pad = () => { var h = UnityEngine.Object.FindAnyObjectByType<EscapeHUD>(); return h != null && h.KeypadOpen; }
                };
            case "RodillosDelCalabozo":
                return new Layout
                {
                    Buttons = new[]
                    {
                        B(0, "SALTAR", Key.Space, Jump), B(1, "AGACHAR", Key.LeftShift, Other),
                        At(Anchor.Right, new Vector2(-110, 560), 44, "◄ CÁM", Key.Q, Grey), At(Anchor.Right, new Vector2(-220, 560), 44, "CÁM ►", Key.E, Grey),
                    }
                };
            case "PicoPalaTijera":
                return new Layout
                {
                    Stick = false,
                    Buttons = new[]
                    {
                        At(Anchor.Right, new Vector2(-170, 170), 120, "CAVAR", Key.Space, Act),
                        At(Anchor.Left, new Vector2(110, 110), 72, "1\nPALA", Key.Digit1, new Color(.85f, .62f, .35f)),
                        At(Anchor.Left, new Vector2(270, 110), 72, "2\nPICO", Key.Digit2, Grey),
                        At(Anchor.Left, new Vector2(430, 110), 72, "3\nTIJERA", Key.Digit3, Good),
                    }
                };
            case "ArmaTuNave":
                return new Layout
                {
                    Look = Look.RightDrag,
                    Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "COGER", Key.E, Act), B(2, "SOLTAR", Key.Q, Grey), B(3, "EMPUJAR", Key.F, Shove) }
                };
            case "Propulsores":
                return new Layout { Stick = false, Buttons = new[] { At(Anchor.Right, new Vector2(-190, 190), 140, "¡PROPULSOR!", Key.Space, Jump) } };
            case "MinigolfLoco":
                return new Layout
                {
                    Look = Look.RightDrag,
                    Buttons = new[] { B(0, "GOLPE", Key.Space, Act), B(1, "FINO", Key.LeftShift, Other), B(2, "TARJETA", Key.Tab, Grey) }
                };
            case "PatataCaliente":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "ACELERÓN", Key.LeftShift, Shove) } };
            case "GallinasLocas":
                return new Layout { Buttons = new[] { B(0, "COGER", Key.E, Act), B(1, "EMPUJÓN", Key.LeftShift, Shove), B(2, "SALTAR", Key.Space, Jump) } };
            case "RepartoLoco":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "ACELERÓN", Key.LeftShift, Shove) } };
            case "Atrapalo":
                return new Layout { Stick = false, Buttons = new[] { At(Anchor.Right, new Vector2(-190, 190), 140, "¡ATRAPAR!", Key.Space, Act) } };
            case "SueloQueCae":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump) } };
            case "PinturaLoca":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "EMPUJÓN", Key.LeftShift, Shove) } };
            case "ReyColina":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "BOMBA", Key.E, Act), B(2, "EMPUJÓN", Key.LeftShift, Shove) } };
            case "MemoriaMusical":
                return new Layout
                {
                    Stick = false,
                    Buttons = new[]
                    {
                        At(Anchor.Center, new Vector2(0, 330), 82, "ROJO", Key.UpArrow, new Color(1f, .3f, .3f)),
                        At(Anchor.Center, new Vector2(170, 175), 82, "AZUL", Key.RightArrow, new Color(.3f, .55f, 1f)),
                        At(Anchor.Center, new Vector2(0, 100), 82, "VERDE", Key.DownArrow, new Color(.3f, .85f, .4f)),
                        At(Anchor.Center, new Vector2(-170, 175), 82, "AMARILLO", Key.LeftArrow, new Color(1f, .85f, .25f)),
                    }
                };
            // 2026-11-21
            case "TiempoExacto":
                return new Layout { Stick = false, Buttons = new[] { At(Anchor.Center, new Vector2(0, 150), 120, "¡PARAR!", Key.Space, Act) } };
            case "CarreraGravedad":
                return new Layout { Stick = false, Buttons = new[] { At(Anchor.Right, new Vector2(-190, 190), 140, "¡GRAVEDAD!", Key.Space, Jump) } };
            case "Francotirador":
                return new Layout
                {
                    Look = Look.Drag, LookSpeed = .8f,
                    // 2026-11-25: disparar a la derecha y mira (zoom) a la izquierda, uno en cada mano.
                    Buttons = new[] { B(0, "SALTAR\nDISPARAR", Key.Space, Shove), At(Anchor.Left, new Vector2(120, 330), 78, "ACELERÓN\nMIRA", Key.LeftShift, Other) }
                };
            case "CartasLocas":
                return Empty;   // the cards are tapped directly on the screen
            // 2026-11-25
            case "ParkourLoco":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "ACELERÓN", Key.LeftShift, Shove) } };
            case "UnaBala":
                return new Layout { Look = Look.Drag, LookSpeed = 1f, Buttons = new[] { B(0, "GIRAR\nMIRA ↻", Key.E, Act), B(1, "GIRAR\nMIRA ↺", Key.Q, Other) } };
            case "BotonCaos":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "ACELERÓN", Key.LeftShift, Shove) } };
            case "MuroLoco":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "ACELERÓN", Key.LeftShift, Shove) } };
            // 2026-11-27 · juegos por equipos
            case "2FutbolLoco":
                return new Layout { Buttons = new[] { B(0, "CHUTAR\nACELERÓN", Key.LeftShift, Shove), B(1, "SALTAR", Key.Space, Jump) } };
            case "2CapturaBandera": case "2Dominacion": case "2SumoEquipos": case "2EmpujaElCarro": case "2LadronesDeOro": case "2BaldosasColores":
                return new Layout { Buttons = new[] { B(0, "EMPUJÓN", Key.LeftShift, Shove), B(1, "SALTAR", Key.Space, Jump) } };
            case "2RelevosLocos": case "2CombaGigante":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "ACELERÓN", Key.LeftShift, Shove) } };
            case "2Congelados":
                return new Layout { Buttons = new[] { B(0, "ACELERÓN", Key.LeftShift, Shove), B(1, "SALTAR", Key.Space, Jump) } };
            case "2Quemados":
                return new Layout { Buttons = new[] { B(0, "LANZAR", Key.E, Act), B(1, "ESQUIVAR", Key.LeftShift, Shove), B(2, "SALTAR", Key.Space, Jump) } };
            case "2VoleiPlaya":
                return new Layout { Buttons = new[] { B(0, "SALTAR", Key.Space, Jump), B(1, "REMATE", Key.LeftShift, Shove) } };
            case "2PistolasAgua":
                return new Layout { Buttons = new[] { B(0, "DISPARAR", Key.E, Act), B(1, "ACELERÓN", Key.LeftShift, Shove), B(2, "SALTAR", Key.Space, Jump) } };
            case "2TiraYAfloja":
                return new Layout { Stick = false, Buttons = new[] { At(Anchor.Right, new Vector2(-190, 190), 140, "¡TIRAR!", Key.Space, Act) } };
            case "2RemoLoco":
                return new Layout { Stick = false, Buttons = new[] { At(Anchor.Right, new Vector2(-190, 190), 140, "¡REMAR!", Key.Space, Jump) } };
        }
        return Empty;   // main menu and anything else: only the game's own buttons
    }
}

/// <summary>
/// 2026-11-29 · En el móvil, los textos de ayuda de los HUD hablan de teclas de PC (WASD, Espacio, Shift, clic…).
/// Fix() las cambia por el joystick y el NOMBRE del botón táctil de ese juego (según MobileLayouts). En PC no toca nada.
/// </summary>
public static class MobileText
{
    static string scene; static readonly System.Collections.Generic.Dictionary<string, string> cache = new();
    static (System.Text.RegularExpressions.Regex rx, string rep)[] rules = new (System.Text.RegularExpressions.Regex, string)[0];
    static readonly System.Text.RegularExpressions.Regex Dup = new("«([^»]+)»\\s+\\1", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static string Fix(string text)
    {
        if (string.IsNullOrEmpty(text) || !MobileControls.Enabled) return text;
        string sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (sc != scene) { scene = sc; cache.Clear(); Build(sc); }
        if (cache.TryGetValue(text, out var r)) return r;
        r = text;
        foreach (var (rx, rep) in rules) r = rx.Replace(r, rep);
        r = Dup.Replace(r, "«$1»");
        if (cache.Count > 400) cache.Clear();
        cache[text] = r; return r;
    }

    static string Label(MobileLayouts.Layout l, Key k)
    {
        foreach (var b in l.Buttons) if (b.Key == k || b.Key2 == k) return "«" + b.Label.Replace("\n", " ") + "»";
        return null;
    }

    static void Build(string sc)
    {
        var l = MobileLayouts.For(sc);
        string space = Label(l, Key.Space) ?? "el botón", shift = Label(l, Key.LeftShift) ?? "el botón", e = Label(l, Key.E) ?? "el botón", f = Label(l, Key.F) ?? "el botón";
        System.Text.RegularExpressions.Regex R(string p) => new(p);
        rules = new[]
        {
            (R(@"WASD( o flechas)?"), "joystick"),
            (R(@"(ESPACIO|Espacio)(,? ?(/|o|\(o) ?clic( izq\.)?\)?)?"), space),
            (R(@"Shift( ?(/|o|\(o) ?clic( der\.| izq\.)?\)?)?"), shift),
            (R(@"\bE (o|/) clic( izq\.| derecho| der\.)?"), e),
            (R(@"\(E( / clic)?\)"), "(" + e + ")"),
            (R(@"\bF (o|/) clic( izq\.)?"), f),
            (R(@"[Cc]lic (izquierdo|derecho|izq\.|der\.)"), "toque"),
            (R(@"\b[Cc]lic\b"), "toque"),
            (R(@"Esc (ajustes|pausa)"), "atrás: $1"),
        };
        // Teclas de una letra seguidas de su acción («E usar», «Q soltar», «F empujar»…): el nombre del botón.
        var extra = new System.Collections.Generic.List<(System.Text.RegularExpressions.Regex, string)>(rules);
        foreach (var b in l.Buttons)
        {
            string kn = b.Key.ToString();
            if (kn.Length == 1 && char.IsLetter(kn[0])) extra.Add((R(@"\b" + kn + @"(?= [a-záéíóúñ])"), "«" + b.Label.Replace("\n", " ") + "»"));
        }
        rules = extra.ToArray();
    }

    /// <summary>Resumen de los controles táctiles de una escena («joystick: moverte · SALTAR · ACELERÓN»).</summary>
    public static string Controls(string sc)
    {
        var l = MobileLayouts.For(sc);
        var parts = new System.Collections.Generic.List<string>();
        if (l.Stick) parts.Add("joystick: moverte");
        if (l.Look != MobileLayouts.Look.None) parts.Add("arrastra a la derecha: mirar");
        foreach (var b in l.Buttons) parts.Add(b.Label.Replace("\n", " "));
        return parts.Count == 0 ? "Toca la pantalla" : string.Join(" · ", parts) + " · ☰ o atrás: pausa";
    }
}
