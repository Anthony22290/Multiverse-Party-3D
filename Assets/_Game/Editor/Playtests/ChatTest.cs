#if UNITY_EDITOR
using System; using System.Linq; using System.Threading.Tasks; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.SceneManagement; using Object = UnityEngine.Object;

/// <summary>
/// 2026-11-21 · Chat, reacciones, trajes y perfil (en Play dentro de MenuPrincipal):
///   run ChatTest.Hub     → fiesta sin conexión de 4 y espera a la plaza (comprueba que tu Fiestero lleva tu traje).
///   run ChatTest.Chat    → abre el chat (teclado apagado), envía texto y reacciones, y deja el panel abierto para capturar.
///   run ChatTest.Close   → cierra el chat y comprueba que el teclado vuelve.
///   run ChatTest.Players → abre la lista de jugadores.
///   run ChatTest.Game    → juega Patata Caliente (lista) y comprueba el traje del jugador y la recompensa.
/// </summary>
public static class ChatTest
{
    static async Task Until(Func<bool> c, float s) { var t = DateTime.UtcNow.AddSeconds(s); while (!c() && DateTime.UtcNow < t) await Task.Delay(30); }

    public static async Task<string> Hub()
    {
        MultiverseParty.ChosenPlaylist.Clear();
        string code = PartyOutfit.LocalCode;
        MultiverseParty.StartOffline(4);
        await Until(() => SceneManager.GetActiveScene().name == MultiverseParty.HubScene && Object.FindAnyObjectByType<HubAvatar>() != null && !MultiverseParty.Instance.Loading, 30);
        await Task.Delay(1500);
        var looks = Object.FindObjectsByType<CharacterLook>(FindObjectsSortMode.None);
        bool mine = looks.Any(l => code.StartsWith(l.Encode()));
        return (mine && code.Length > 0 ? "PASS" : "FAIL") + $" plaza con {looks.Length} Fiesteros · tu traje {(mine ? "puesto" : "NO encontrado")} ({code})";
    }

    public static string Chat()
    {
        var c = PartyChat.Instance; var p = MultiverseParty.Instance;
        if (c == null || p == null) return "FAIL sin chat";
        c.Open();
        bool kbOff = Keyboard.current == null || !Keyboard.current.enabled;
        p.Say("¡Hola a todos! Probando el chat <b>sin etiquetas</b>");
        p.React(0); p.HostReact(1, 6); p.HostReact(2, 1);
        p.HostSay(3, "¡A por ellos!");
        return (kbOff && PartyChat.IsOpen ? "PASS" : "FAIL") + $" chat abierto={PartyChat.IsOpen} · teclado apagado={kbOff} · chats={p.Members[0].Chats}";
    }

    public static string Close()
    {
        PartyChat.Instance?.Close();
        bool kbOn = Keyboard.current != null && Keyboard.current.enabled;
        return (kbOn && !PartyChat.IsOpen ? "PASS" : "FAIL") + $" teclado encendido={kbOn}";
    }

    /// <summary>Deja el perfil del editor como nuevo (las pruebas suman XP y monedas).</summary>
    public static string ResetProfile() { PlayerPrefs.DeleteKey("Multiverse_Perfil"); PlayerPrefs.DeleteKey("Multiverse_TrajeIdx"); PlayerPrefs.Save(); return "perfil del editor borrado"; }

    public static string ShowDance() { var m = Object.FindAnyObjectByType<MultiverseMainMenu>(); var t = m.GetType(); t.GetMethod("OpenWardrobe", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(m, null); t.GetMethod("ShowTab", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(m, new object[] { 2 }); return UIAudit.Audit("baile"); }
    public static string ShowAchievements() { var m = Object.FindAnyObjectByType<MultiverseMainMenu>(); m.GetType().GetMethod("OpenAchievements", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(m, null); return UIAudit.Audit("logros") + " · logros " + PartyAchievements.DoneCount; }

    /// <summary>Fuerza el final de la partida en la plaza para ver la ceremonia del podio.</summary>
    public static string Ceremony()
    {
        var p = MultiverseParty.Instance; if (p == null) return "FAIL sin partida";
        p.Members[0].Score = p.Goal; p.Members[1].Score = p.Goal - 1; p.Members[2].Score = p.Goal - 2;
        p.Phase = PartyPhase.Champion;
        return "ok campeón " + p.Members[0].Name;
    }

    /// <summary>Carga un minijuego concreto (índice de PartyGames) desde la plaza.</summary>
    static async Task<string> Load(int game, float settle)
    {
        var p = MultiverseParty.Instance;
        p.Playlist.Clear(); p.Playlist.Add(game); p.PlayIndex = 0;
        p.GetType().GetMethod("BeginVoting", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(p, null);
        await Until(() => SceneManager.GetActiveScene().name == PartyGames.All[game].Scene && !p.Loading, 60);
        await Task.Delay((int)(settle * 1000));
        var looks = Object.FindObjectsByType<CharacterLook>(FindObjectsSortMode.None);
        bool mine = looks.Any(l => l.Encode() + "|" + PartyProfile.Data.Dance + "," + PartyProfile.Data.Entrance == PartyOutfit.LocalCode || PartyOutfit.LocalCode.StartsWith(l.Encode()));
        return (looks.Length > 0 && mine ? "PASS" : "FAIL") + $" {PartyGames.All[game].Title}: {looks.Length} Fiesteros · tu traje {(mine ? "sí" : "NO")}";
    }
    public static Task<string> Arena() => Load(PartyGames.Arena, 6);
    public static Task<string> Zombie() => Load(PartyGames.Zombie, 6);
    public static Task<string> Escape() => Load(PartyGames.Escape, 6);
    public static Task<string> Mortal() => Load(PartyGames.Mortal, 6);
    public static Task<string> Race() => Load(PartyGames.Race, 6);
    public static string Back() { var p = MultiverseParty.Instance; p.HostResolve(-1); return "ok"; }

    public static string Players() { PartyChat.Instance?.TogglePlayers(); return "ok"; }

    static bool shots;
    static void ClaudeShot(string rel) { var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", rel)); ScreenCapture.CaptureScreenshot(path, 1); }
    public static Task<string> GameShots() { shots = true; return Game(); }

    public static async Task<string> Game()
    {
        if (PartyChat.Instance != null && PartyChat.IsOpen) Close();
        var p = MultiverseParty.Instance;
        int xp0 = PartyProfile.Data.Xp, mg0 = PartyProfile.Data.Minigames;
        p.Playlist.Clear(); p.Playlist.Add(PartyGames.Potato); p.PlayIndex = 0;
        p.GetType().GetMethod("BeginVoting", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(p, null);
        await Until(() => SceneManager.GetActiveScene().name == "PatataCaliente" && !p.Loading, 40);
        await Task.Delay(2500);
        var d = Object.FindAnyObjectByType<PatataDirector>();
        var look = d != null && d.Human != null ? d.Human.GetComponentInChildren<CharacterLook>() : null;
        bool dressed = look != null && look.Encode() == PartyOutfit.LocalCode;
        await Task.Delay(1500);
        if (shots) { ClaudeShot("Docs/Claude_Capturas/Perfil/patata_ayuda.png"); await Task.Delay(1200); PartyChat.Instance.Open(); p.Say("¡Esta patata quema!"); p.HostReact(1, 0); p.HostReact(2, 6); await Task.Delay(500); ClaudeShot("Docs/Claude_Capturas/Perfil/patata_chat.png"); await Task.Delay(1200); PartyChat.Instance.Close(); }
        p.HostResolve(p.LocalIndex);
        await Until(() => PartyProfile.Data.Minigames > mg0, 10);
        return (dressed && PartyProfile.Data.Xp > xp0 ? "PASS" : "FAIL") + $" traje en el minijuego={dressed} · XP {xp0}→{PartyProfile.Data.Xp} · {PartyProfile.LastReward.Replace("\n", " / ")}";
    }
}
#endif
