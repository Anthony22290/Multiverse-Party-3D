#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>2026-11-25 · Revisión de textos: entra en cada minijuego DESDE la plaza (partida sin conexión con orden fijo)
/// y hace 3 capturas de la vista de juego (con la interfaz). Cada llamada a Next() prueba el siguiente minijuego.</summary>
public static class HubFlowQA
{
    const string Key = "HubFlowQA.Index";
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "Claude_Capturas", "TextosQA_Plaza"));

    public static string Reset() { SessionState.SetInt(Key, 0); return "índice 0 de " + PartyGames.Count; }
    public static string Size4() { SessionState.SetInt(Key, 0); SessionState.SetInt("HubFlowQA.Size", 4); return "4 jugadores"; }
    public static string Muro4() { SessionState.SetInt(Key, PartyGames.Count - 1); SessionState.SetInt("HubFlowQA.Size", 4); return "Muro con 4"; }
    public static string AtGravedad() { SessionState.SetInt(Key, PartyGames.FromScene("CarreraGravedad")); return "ok"; }
    public static string AtMuro() { SessionState.SetInt(Key, PartyGames.FromScene("MuroLoco")); return "ok"; }
    public static string AtReloj() { SessionState.SetInt(Key, PartyGames.FromScene("TiempoExacto")); SessionState.SetInt("HubFlowQA.Size", 4); return "ok"; }
    public static string AtSimon() { SessionState.SetInt(Key, PartyGames.FromScene("MemoriaMusical")); SessionState.SetInt("HubFlowQA.Size", 4); return "ok"; }
    public static string AtCartas() { SessionState.SetInt(Key, PartyGames.FromScene("CartasLocas")); SessionState.SetInt("HubFlowQA.Size", 4); return "ok"; }
    public static string AtNave() { SessionState.SetInt(Key, PartyGames.FromScene("ArmaTuNave")); SessionState.SetInt("HubFlowQA.Size", 4); return "ok"; }
    public static string AtPico() { SessionState.SetInt(Key, PartyGames.FromScene("PicoPalaTijera")); SessionState.SetInt("HubFlowQA.Size", 4); return "ok"; }
    /// <summary>Fuerza el final de ronda con 6 jugadores y textos largos (el peor caso) y captura la tarjeta de puntos.</summary>
    public static async Task<string> ResultsCard()
    {
        if (!Application.isPlaying) return "ERROR: entra en Play primero";
        int g = PartyGames.FromScene("GallinasLocas");
        MultiverseParty.ChosenPlaylist.Clear(); MultiverseParty.ChosenPlaylist.Add(g);
        var p = MultiverseParty.StartOffline(6);
        float t0 = Time.realtimeSinceStartup;
        while (SceneManager.GetActiveScene().name != MultiverseParty.HubScene && Time.realtimeSinceStartup - t0 < 20) await Task.Delay(200);
        while (SceneManager.GetActiveScene().name != "GallinasLocas" && Time.realtimeSinceStartup - t0 < 60) await Task.Delay(200);
        await Task.Delay(3000);
        int[] pts = { 3, 2, 1, 0, 0, 0 };
        for (int i = 0; i < p.Members.Count; i++) { p.Members[i].LastPoints = pts[i % 6]; p.Members[i].Score = 4 + pts[i % 6] * 2 - i; }
        p.LastWinner = 0;
        p.ResultText = p.Members[0].Name + " gana GALLINAS LOCAS · " + string.Join(" · ", System.Linq.Enumerable.Range(0, p.Members.Count).Select(i => p.Members[i].Name + " +" + pts[i % 6]));
        PartyProfile.LastReward = "+120 XP · +45 monedas · ganaste la ronda · racha de 3";
        typeof(MultiverseParty).GetField("phaseEnds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(p, Time.unscaledTime + 5.6f);
        p.Phase = PartyPhase.Results; p.Countdown = 5f;
        await Task.Delay(1500);
        await Shot("Resultado_tarjeta");
        await Task.Delay(1200);
        await Shot("Resultado_tarjeta2");
        return "ok";
    }
    public static string AtPintura() { SessionState.SetInt(Key, PartyGames.FromScene("PinturaLoca")); SessionState.SetInt("HubFlowQA.Size", 6); return "ok"; }
    public static string AtSuelo() { SessionState.SetInt(Key, PartyGames.FromScene("SueloQueCae")); SessionState.SetInt("HubFlowQA.Size", 6); return "ok"; }
    public static string AtAtrapa() { SessionState.SetInt(Key, PartyGames.FromScene("Atrapalo")); SessionState.SetInt("HubFlowQA.Size", 6); return "ok"; }
    public static string AtGallinas() { SessionState.SetInt(Key, PartyGames.FromScene("GallinasLocas")); SessionState.SetInt("HubFlowQA.Size", 6); return "ok"; }
    public static string AtRodillos() { SessionState.SetInt(Key, PartyGames.FromScene("RodillosDelCalabozo")); SessionState.SetInt("HubFlowQA.Size", 6); return "ok"; }
    public static string AtPatata() { SessionState.SetInt(Key, PartyGames.FromScene("PatataCaliente")); SessionState.SetInt("HubFlowQA.Size", 6); return "ok"; }
    public static string AtNave6() { SessionState.SetInt(Key, PartyGames.FromScene("ArmaTuNave")); SessionState.SetInt("HubFlowQA.Size", 6); return "ok"; }
    public static string AtSuelo6() { SessionState.SetInt(Key, PartyGames.FromScene("SueloQueCae")); SessionState.SetInt("HubFlowQA.Size", 6); return "ok"; }
    /// <summary>Entra en un juego desde la plaza y captura cada <paramref name="every"/> s durante <paramref name="total"/> s.</summary>
    public static async Task<string> Long(string scene, int size, float every, float total)
    {
        if (!Application.isPlaying) return "ERROR: entra en Play primero";
        int g = PartyGames.FromScene(scene); if (g < 0) return "no existe " + scene;
        MultiverseParty.ChosenPlaylist.Clear(); MultiverseParty.ChosenPlaylist.Add(g);
        MultiverseParty.StartOffline(size);
        float t0 = Time.realtimeSinceStartup;
        while (SceneManager.GetActiveScene().name != MultiverseParty.HubScene && Time.realtimeSinceStartup - t0 < 20) await Task.Delay(200);
        while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup - t0 < 60) await Task.Delay(200);
        if (SceneManager.GetActiveScene().name != scene) return scene + ": no cargó";
        int n = 0;
        for (float t = 0; t <= total; t += every) { await Task.Delay((int)(every * 1000)); await Shot($"L_{scene}_{n++:00}"); }
        return scene + " " + n + " capturas";
    }
    public static Task<string> LongParkour() => Long("ParkourLoco", 6, 8f, 64f);
    public static Task<string> LongBala() => Long("UnaBala", 6, 4f, 60f);
    public static Task<string> LongBoton() => Long("BotonCaos", 6, 5f, 90f);
    public static Task<string> LongColina() => Long("ReyColina", 6, 10f, 70f);
    public static Task<string> LongColinaAim() => Long("ReyColina", 4, 7f, 21f);
    public static string AimOn() { SessionState.SetBool("QA.ColinaAim", true); return "aim on"; }
    public static string AimOff() { SessionState.SetBool("QA.ColinaAim", false); return "aim off"; }
    public static string Probe()
    {
        var d = Object.FindAnyObjectByType<ParkourDirector>(); if (d == null) return "sin parkour";
        var h = d.Human; var comps = string.Join(",", System.Linq.Enumerable.Select(h.GetComponents<Component>(), c => c.GetType().Name));
        return h.name + " pos=" + h.transform.position + " bot=" + h.BotControlled + " move=" + h.InMove + " comps=" + comps;
    }
    /// <summary>Imagen de la tarjeta (sin interfaz) de un minijuego: entra desde la plaza y fotografía la cámara.</summary>
    public static async Task<string> Card(string scene, float after)
    {
        int g = PartyGames.FromScene(scene); if (g < 0) return "no existe " + scene;
        MultiverseParty.ChosenPlaylist.Clear(); MultiverseParty.ChosenPlaylist.Add(g);
        MultiverseParty.StartOffline(6);
        float t0 = Time.realtimeSinceStartup;
        while (SceneManager.GetActiveScene().name != MultiverseParty.HubScene && Time.realtimeSinceStartup - t0 < 20) await Task.Delay(200);
        while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup - t0 < 60) await Task.Delay(200);
        await Task.Delay((int)(after * 1000));
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "_Game", "Party", "Resources", "PartyCards", PartyGames.All[g].Image + ".png"));
        ClaudeBridge.CaptureCamera(Camera.main, path, 1600, 900);
        return "tarjeta " + path;
    }
    public static Task<string> CardParkour() => Card("ParkourLoco", 9f);
    public static Task<string> CardBala() => Card("UnaBala", 12.9f);
    public static Task<string> CardBoton() => Card("BotonCaos", 16f);
    public static string ConfigureCards()
    {
        foreach (var n in new[] { "ParkourLoco", "UnaBala", "BotonCaos" }) PartyBuilder.ConfigureCard("Assets/_Game/Party/Resources/PartyCards/" + n + ".png");
        return "ok";
    }
    public static string Size5() { SessionState.SetInt(Key, 0); SessionState.SetInt("HubFlowQA.Size", 5); return "5 jugadores"; }

    /// <summary>Solo la salida (cuenta atrás) con el tamaño de partida elegido: para revisar dónde aparece cada uno.</summary>
    public static async Task<string> NextSpawn()
    {
        if (!Application.isPlaying) return "ERROR: entra en Play primero";
        int i = SessionState.GetInt(Key, 0), size = SessionState.GetInt("HubFlowQA.Size", 4);
        if (i >= PartyGames.Count) return "FIN";
        SessionState.SetInt(Key, i + 1);
        var info = PartyGames.All[i];
        MultiverseParty.ChosenPlaylist.Clear(); MultiverseParty.ChosenPlaylist.Add(i);
        MultiverseParty.StartOffline(size);
        float t0 = Time.realtimeSinceStartup;
        while (SceneManager.GetActiveScene().name != info.Scene && Time.realtimeSinceStartup - t0 < 60) await Task.Delay(200);
        if (SceneManager.GetActiveScene().name != info.Scene) return info.Scene + ": no cargó";
        await Task.Delay(4200);
        await Shot($"J{size}_{i:00}_{info.Scene}");
        return info.Scene + " " + size + " OK";
    }

    static async Task Shot(string name)
    {
        var gv = System.Type.GetType("UnityEditor.GameView,UnityEditor");
        if (gv != null) EditorWindow.FocusWindowIfItsOpen(gv);
        Directory.CreateDirectory(Dir);
        ScreenCapture.CaptureScreenshot(Path.Combine(Dir, name + ".png"), 1);
        await Task.Delay(400);
    }

    public static async Task<string> Next()
    {
        if (!Application.isPlaying) return "ERROR: entra en Play primero";
        int i = SessionState.GetInt(Key, 0);
        if (i >= PartyGames.Count) return "FIN";
        SessionState.SetInt(Key, i + 1);
        var info = PartyGames.All[i];
        MultiverseParty.ChosenPlaylist.Clear(); MultiverseParty.ChosenPlaylist.Add(i);
        MultiverseParty.StartOffline(6);
        await Task.Delay(2500);
        await Shot($"{i:00}_{info.Scene}_0plaza");
        float t0 = Time.realtimeSinceStartup;
        while (SceneManager.GetActiveScene().name != info.Scene && Time.realtimeSinceStartup - t0 < 60) await Task.Delay(200);
        if (SceneManager.GetActiveScene().name != info.Scene) return info.Scene + ": no cargó (escena " + SceneManager.GetActiveScene().name + ")";
        await Task.Delay(1200);
        await Shot($"{i:00}_{info.Scene}_1carga");
        await Task.Delay(3500);
        await Shot($"{i:00}_{info.Scene}_2inicio");
        await Task.Delay(7000);
        await Shot($"{i:00}_{info.Scene}_3juego");
        await Task.Delay(12000);
        await Shot($"{i:00}_{info.Scene}_4juego");
        await Task.Delay(20000);
        await Shot($"{i:00}_{info.Scene}_5juego");
        return info.Scene + " OK";
    }
}
#endif
// 2026-11-26
