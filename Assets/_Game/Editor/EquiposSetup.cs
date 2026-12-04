#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 2026-11-25 · Crea las escenas de los minijuegos POR EQUIPOS en Assets/001_Scenes/Equipos/ ("2" + nombre).
/// NO se añaden a Build Settings ni a la fiesta: se abren y se juegan aparte (Play en la escena). Menú: Multiverse → Equipos.
/// </summary>
[InitializeOnLoad]
public static class EquiposSetup
{
    const string Character = "Assets/_Game/ToyStyle/Fiestero_Juguete.prefab";
    const string Folder = "Assets/001_Scenes/Equipos";
    public static readonly (string scene, string title, Type director)[] Games =
    {
        ("2FutbolLoco", "Fútbol Loco", typeof(FutbolLoco)),
        ("2CapturaBandera", "Captura la Bandera", typeof(CapturaBandera)),
        ("2Dominacion", "Dominación", typeof(Dominacion)),
        ("2Quemados", "Quemados", typeof(Quemados)),
        ("2TiraYAfloja", "Tira y Afloja", typeof(TiraYAfloja)),
        // 2026-11-27 · 10 más
        ("2RelevosLocos", "Relevos Locos", typeof(RelevosLocos)),
        ("2Congelados", "Congelados", typeof(Congelados)),
        ("2VoleiPlaya", "Volei Playa", typeof(VoleiPlaya)),
        ("2SumoEquipos", "Sumo en Equipo", typeof(SumoEquipos)),
        ("2EmpujaElCarro", "Empuja el Carro", typeof(EmpujaElCarro)),
        ("2LadronesDeOro", "Ladrones de Oro", typeof(LadronesDeOro)),
        ("2RemoLoco", "Remo Loco", typeof(RemoLoco)),
        ("2BaldosasColores", "Baldosas de Colores", typeof(BaldosasColores)),
        ("2PistolasAgua", "Pistolas de Agua", typeof(PistolasAgua)),
        ("2CombaGigante", "Comba Gigante", typeof(CombaGigante)),
    };

    // Pruebas: el auto-arranque sobrevive a la recarga de dominio al entrar en Play.
    static EquiposSetup() { TeamGame.AutoStart = EditorPrefs.GetInt("Equipos.AutoStart", 0); TeamGame.AutoHuman = EditorPrefs.GetBool("Equipos.AutoHuman", false); }
    public static string Arm() { EditorPrefs.SetInt("Equipos.AutoStart", 8); EditorPrefs.SetBool("Equipos.AutoHuman", true); TeamGame.AutoStart = 8; TeamGame.AutoHuman = true; return "OK armado 8 bots"; }
    public static string Arm6() { EditorPrefs.SetInt("Equipos.AutoStart", 5); EditorPrefs.SetBool("Equipos.AutoHuman", true); TeamGame.AutoStart = 5; TeamGame.AutoHuman = true; return "OK armado 5 bots"; }
    public static string Disarm() { EditorPrefs.DeleteKey("Equipos.AutoStart"); EditorPrefs.DeleteKey("Equipos.AutoHuman"); TeamGame.AutoStart = 0; TeamGame.AutoHuman = false; return "OK desarmado"; }

    [MenuItem("Multiverse/Equipos (2026-11-25)/Crear escenas")]
    static void Menu() => Debug.Log(Build());

    public static string Build()
    {
        if (EditorApplication.isPlaying) return "FAIL detén Play primero";
        if (EditorSceneManager.GetActiveScene().isDirty) return "FAIL la escena abierta tiene cambios sin guardar";
        var character = AssetDatabase.LoadAssetAtPath<GameObject>(Character);
        if (character == null) return "FAIL falta " + Character;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/001_Scenes", "Equipos");
        string current = EditorSceneManager.GetActiveScene().path;
        var log = new System.Text.StringBuilder();
        foreach (var (sceneName, title, type) in Games)
        {
            string path = Folder + "/" + sceneName + ".unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); cam.tag = "MainCamera";
            cam.transform.SetPositionAndRotation(new Vector3(0, 20, -15), Quaternion.Euler(55, 0, 0));
            var c = cam.GetComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.1f, .1f, .18f);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.6f, .62f, .7f);
            var dir = new GameObject(title);
            var d = (TeamGame)dir.AddComponent(type);
            d.characterPrefab = character;
            EditorSceneManager.SaveScene(scene, path);
            log.Append("OK ").Append(path).Append('\n');
            AddSceneToBuild(path);
        }
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(current) && File.Exists(current)) EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
        return log.ToString();
    }

    /// <summary>Posiciones de todos (para pruebas).</summary>
    public static string ProbePlayers()
    {
        var g = UnityEngine.Object.FindFirstObjectByType<TeamGame>();
        if (g == null) return "FAIL no hay TeamGame";
        var sb = new System.Text.StringBuilder();
        foreach (var p in g.Players) sb.Append(p.DisplayName).Append(p.Out ? "(fuera)" : "").Append(' ').Append(p.transform.position.ToString("0.0")).Append(" v=").Append(new Vector3(p.Velocity.x, 0, p.Velocity.z).magnitude.ToString("0.0")).Append(" sp=").Append(p.Speed.ToString("0.0")).Append(" in=").Append(p.InMove.magnitude.ToString("0.0")).Append(p.Stunned ? " ST" : "").Append(" | ");
        return sb.ToString();
    }

    // 2026-11-27 · ya forman parte de la fiesta: en Build Settings y en PartyGames.All (Team = true, solo sin conexión).
    static void AddSceneToBuild(string path)
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == path)) { list.Add(new EditorBuildSettingsScene(path, true)); EditorBuildSettings.scenes = list.ToArray(); }
    }

    public static string AddAllToBuild()
    {
        foreach (var g in Games) AddSceneToBuild(Folder + "/" + g.scene + ".unity");
        int missing = Games.Count(g => PartyGames.FromScene(g.scene) < 0);
        return "OK " + EditorBuildSettings.scenes.Length + " escenas en Build Settings · juegos de fiesta: " + PartyGames.Count + " · controles: " + PartyGames.Controls.Length + (missing > 0 ? " · FALTAN en PartyGames: " + missing : "");
    }

    // Tarjetas de los portales (Resources/PartyCards/Eq*.png): Play + run EquiposSetup.NextCard, una por sesión de Play.
    public static string CardReset() { SessionState.SetInt("Equipos.Card", 0); return "OK"; }
    public static System.Threading.Tasks.Task<string> NextCard()
    {
        int i = SessionState.GetInt("Equipos.Card", 0); SessionState.SetInt("Equipos.Card", i + 1);
        if (i >= Games.Length) return System.Threading.Tasks.Task.FromResult("FIN");
        return HubFlowQA.Card(Games[i].scene, 13f);
    }
    public static string ConfigureCards()
    {
        int n = 0;
        foreach (var g in Games) { int k = PartyGames.FromScene(g.scene); if (k < 0) continue; string path = "Assets/_Game/Party/Resources/PartyCards/" + PartyGames.All[k].Image + ".png"; if (File.Exists(path)) { PartyBuilder.ConfigureCard(path); n++; } }
        return "OK " + n + " tarjetas";
    }

    /// <summary>Prueba: fiesta sin conexión de 5 con Relevos Locos (y luego votación normal).</summary>
    public static string StartFlow()
    {
        MultiverseParty.ChosenPlaylist.Clear(); MultiverseParty.ChosenPlaylist.Add(PartyGames.FromScene("2RelevosLocos"));
        MultiverseParty.StartOffline(5); return "OK fiesta de 5";
    }
    /// <summary>Prueba: fiesta en modo SOLO EQUIPOS con votación.</summary>
    public static string StartSolo()
    {
        MultiverseParty.ChosenPlaylist.Clear(); MultiverseParty.ChosenTeamMode = 2;
        MultiverseParty.StartOffline(6); return "OK solo equipos";
    }
    public static string ModeYes() { MultiverseParty.ChosenTeamMode = 1; return "OK modo SÍ"; }

    /// <summary>2026-11-29 · QA del menú: abre vestuario (pestaña n) o el popup de bienvenida/reglas por reflexión.</summary>
    public static string MenuCall(string method, int tab = -1)
    {
        var m = UnityEngine.Object.FindFirstObjectByType<MultiverseMainMenu>(); if (m == null) return "FAIL sin menú";
        var f = typeof(MultiverseMainMenu).GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        if (f == null) return "FAIL sin método " + method;
        f.Invoke(m, f.GetParameters().Length == 1 ? new object[] { tab } : null); return "OK " + method;
    }
    public static string Wardrobe() { MenuCall("OpenWardrobe"); return MenuCall("ShowTab", 3); }
    public static string Welcome() => MenuCall("OpenWelcome");
    public static string SpinBack() { var g = GameObject.Find("Girar"); if (g == null) return "FAIL sin botones"; g.GetComponentsInChildren<UnityEngine.UI.Button>()[1].onClick.Invoke(); return "OK giro"; }
    public static string Rules() => MenuCall("OpenRules");
    /// <summary>Simula 30 votaciones: comprueba que no repite los 5 últimos y que los 3 tipos son distintos.</summary>
    public static string VoteSim()
    {
        var p = MultiverseParty.Instance; if (p == null) return "sin fiesta";
        var bv = typeof(MultiverseParty).GetMethod("BeginVotingPool", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        int repeats = 0, sameMode = 0; var sb = new System.Text.StringBuilder();
        for (int r = 0; r < 30; r++)
        {
            var recent = p.RecentGames.ToList();
            bv.Invoke(p, null);
            var c = p.Choices.ToArray();
            if (c.Any(recent.Contains)) repeats++;
            if (c.Select(g => PartyGames.All[g].Mode).Distinct().Count() < 3) sameMode++;
            int pick = c[UnityEngine.Random.Range(0, 3)];
            p.LastGame = pick; p.RecentGames.Remove(pick); p.RecentGames.Insert(0, pick); while (p.RecentGames.Count > 5) p.RecentGames.RemoveAt(5);
            if (r < 4) sb.Append(string.Join("/", c.Select(g => PartyGames.All[g].Title + "[" + PartyGames.All[g].Mode + "]"))).Append(" · ");
        }
        return "repetidos " + repeats + " tiposIguales " + sameMode + " | " + sb;
    }

    /// <summary>Estado de la fiesta (pruebas de integración).</summary>
    public static string PartyProbe()
    {
        var p = MultiverseParty.Instance; if (p == null) return "sin fiesta";
        var sb = new System.Text.StringBuilder();
        sb.Append(p.Phase).Append(" ronda ").Append(p.Round).Append(" juego ").Append(p.Selected >= 0 ? PartyGames.All[p.Selected].Title : "-").Append(" modo ").Append(p.TeamMode).Append(" opciones ").Append(string.Join("/", p.Choices.Select(c => c >= 0 ? PartyGames.All[c].Title : "-"))).Append(" | ");
        for (int i = 0; i < p.Members.Count; i++) sb.Append(p.Members[i].Name).Append(" eq").Append(i < p.Teams.Length ? p.Teams[i] : -1).Append(" ").Append(p.Members[i].Score).Append("(+").Append(p.Members[i].LastPoints).Append(") ");
        sb.Append("| ").Append(p.ResultText);
        return sb.ToString();
    }

    /// <summary>Estado de la partida en curso (para pruebas).</summary>
    public static string Probe()
    {
        var g = UnityEngine.Object.FindFirstObjectByType<TeamGame>();
        if (g == null) return "FAIL no hay TeamGame";
        return g.GetType().Name + " " + g.State + " t=" + g.Elapsed.ToString("0") + " score " + g.Score[0].ToString("0.#") + "-" + g.Score[1].ToString("0.#") + " players " + g.Players.Count + " out " + g.Players.FindAll(p => p.Out).Count + (g.State == TeamGame.Phase.Finished ? " → " + g.Result : "");
    }
}
#endif
