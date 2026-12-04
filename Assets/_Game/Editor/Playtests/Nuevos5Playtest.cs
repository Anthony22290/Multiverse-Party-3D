#if UNITY_EDITOR
using System; using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using Object = UnityEngine.Object;

/// <summary>
/// Pruebas de los 5 minijuegos del 2026-11-21. En Play dentro de la escena del juego:
///   run Nuevos5Playtest.Run    → partida completa con bots (también en tu hueco) y fotos; se lee con Report.
///   run Nuevos5Playtest.Report → resultado.
///   run Nuevos5Playtest.Card   → carta de la fiesta (PartyCards/&lt;escena&gt;.png) a mitad de partida.
///   run Nuevos5Playtest.Shot   → foto de la cámara ahora.
/// </summary>
public static class Nuevos5Playtest
{
    static string report = "";
    static async Task Until(Func<bool> c, float s) { var t = DateTime.UtcNow.AddSeconds(s); while (!c() && DateTime.UtcNow < t) await Task.Delay(30); }
    static string Scene => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
    static string Dir => "Docs/Claude_Capturas/" + Scene + "/";
    static void Snap(string name) { Directory.CreateDirectory(Dir); ClaudeBridge.CaptureCamera(Camera.main, Path.GetFullPath(Dir + name + ".png"), 1280, 720); }
    /// <summary>Menú de pausa común: abrir, abrir la configuración, cerrar (y comprobar que el juego se congela sin conexión).</summary>
    public static string PauseOpen() { PartyPauseMenu.Instance.Open(); return $"abierto={PartyPauseMenu.IsOpen} timeScale={Time.timeScale}"; }
    public static string PauseSettings() { MultiverseSettingsPanel.Toggle(PartyPauseMenu.Instance.transform); return "ajustes=" + MultiverseSettingsPanel.IsOpen; }
    public static string PauseClose() { PartyPauseMenu.Instance.Close(); return $"abierto={PartyPauseMenu.IsOpen} timeScale={Time.timeScale}"; }
    /// <summary>2026-11-21 · reparto de puntos por puesto (fiesta sin conexión de 4 y de 6).</summary>
    public static string Points()
    {
        var sb = new StringBuilder();
        foreach (var (size, places, expect) in new[] { (4, new[] { 1, 1, 3, 4 }, "3,3,1,0"), (4, new[] { 1, 2, 2, 4 }, "3,2,2,0"), (4, new[] { 1, 1, 1, 1 }, "3,3,3,3"), (6, new[] { 2, 1, 3, 4, 5, 6 }, "4,5,3,2,1,0"), (5, new[] { 1, 2, 3, 3, 5 }, "4,3,2,2,0") })
        {
            var old = MultiverseParty.Instance; if (old != null) Object.DestroyImmediate(old.gameObject);
            var p = MultiverseParty.StartOffline(size, false);
            p.Phase = PartyPhase.Playing; p.Round = 1; p.Selected = 0;
            MultiverseParty.SetPlaces(places);
            p.HostResolve(0);
            string got = string.Join(",", p.Members.Select(m => m.LastPoints));
            sb.AppendLine((got == expect ? "PASS" : "FAIL") + $" {size} jugadores, puestos {string.Join(",", places)} → {got} (esperado {expect}) · {p.ResultText.Replace("\n", " / ")}");
            Object.DestroyImmediate(p.gameObject);
        }
        return sb.ToString();
    }
    public static string Shot() { Snap("Ahora_" + DateTime.Now.ToString("HHmmss")); return "OK " + Dir; }

    public static string Run() { report = "en marcha"; _ = RunAll().ContinueWith(t => report = t.IsFaulted ? "ERROR " + t.Exception.GetBaseException() : t.Result); return "iniciado"; }
    public static string Report() => report + " · ahora " + Now();

    static MonoBehaviour Director() => Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).FirstOrDefault(m => m.GetType().Name is "RelojDirector" or "GravedadDirector" or "FrancoDirector" or "CartasDirector" or "MuroDirector");
    static string State(MonoBehaviour d) => d == null ? "-" : d.GetType().GetProperty("State").GetValue(d).ToString();

    static string Now()
    {
        var d = Director(); if (d == null) return "sin director";
        switch (d)
        {
            case RelojDirector r: return $"{r.State} ronda {r.Round} objetivo {r.Target:0.0} · " + string.Join(" · ", r.Ranking().Select(p => p.DisplayName + " " + r.Points[p.Slot] + "p err " + r.TotalError[p.Slot].ToString("0.00")));
            case GravedadDirector g: return $"{g.State} t={g.Elapsed:0} scroll={g.Scroll:0} · " + string.Join(" · ", g.Ranking().Select(p => p.DisplayName + (p.Out ? " fuera" : p.Finished ? " meta" : "") + " x=" + p.X.ToString("0")));
            case FrancoDirector f: return $"{f.State} ronda {f.Round}/{f.Rounds} tira {f.SniperSlot} · " + string.Join(" · ", f.Ranking().Select(p => p.DisplayName + " " + f.Points[p.Slot] + "p k" + f.Kills[p.Slot] + " b" + f.Booms[p.Slot]));
            case CartasDirector c: return $"{c.State} t={c.Elapsed:0} montones {string.Join(",", Enumerable.Range(0, 4).Select(q => CartasDirector.Name(c.Top(q))))} recargas {c.RefillCount} · " + string.Join(" · ", c.Ranking().Select(p => p.DisplayName + " " + c.Hands[p.Slot].Count));
            case MuroDirector m: return $"{m.State} t={m.Elapsed:0} paredes {m.WallsPassed} vivos {m.AliveCount} · " + string.Join(" · ", m.Ranking().Select(p => p.DisplayName + (p.Out ? " fuera" : "")));
        }
        return "?";
    }

    static async Task<string> RunAll()
    {
        foreach (var t in new[] { typeof(RelojDirector), typeof(GravedadDirector), typeof(FrancoDirector), typeof(CartasDirector), typeof(MuroDirector) }) t.GetField("AutoHuman").SetValue(null, true);
        MonoBehaviour d = null;
        // Reload so that slot 0 is a bot from the start (AutoHuman is read in Start).
        var old = Director(); UnityEngine.SceneManagement.SceneManager.LoadScene(Scene);
        await Until(() => (d = Director()) != null && d != old, 15);
        if (d == null) return "FAIL sin director";
        await Task.Delay(300);
        // Slot 0 → bot as well.
        switch (d)
        {
            case RelojDirector r: r.Human.IsBot = true; break;
            case GravedadDirector g: g.Human.IsBot = true; break;
            case CartasDirector c: c.Human.IsBot = true; break;
        }
        var start = DateTime.UtcNow; int shots = 0; var sb = new StringBuilder();
        await Until(() => State(d) != "Waiting" && State(d) != "Countdown", 20);
        while (State(d) != "Finished" && (DateTime.UtcNow - start).TotalSeconds < 280)
        {
            if (shots < 4 && (DateTime.UtcNow - start).TotalSeconds > 4 + shots * 12) { shots++; Snap("Partida_" + shots); }
            await Task.Delay(50);
        }
        bool done = State(d) == "Finished";
        string result = (string)d.GetType().GetProperty("Result").GetValue(d);
        sb.AppendLine($"{(done ? "PASS" : "FAIL")} {Scene}: {(done ? result : "no terminó")} · {(DateTime.UtcNow - start).TotalSeconds:0} s");
        sb.AppendLine("  " + Now());
        await Task.Delay(1500); Snap("Final");
        foreach (var t in new[] { typeof(RelojDirector), typeof(GravedadDirector), typeof(FrancoDirector), typeof(CartasDirector), typeof(MuroDirector) }) t.GetField("AutoHuman").SetValue(null, false);
        Directory.CreateDirectory("Docs/Claude_Pruebas"); File.AppendAllText("Docs/Claude_Pruebas/Nuevos5.txt", DateTime.Now.ToString("HH:mm ") + sb);
        return sb.ToString();
    }

    public static async Task<string> Card()
    {
        var d = Director(); if (d == null) return "FAIL sin director";
        await Until(() => State(d) == "Playing" || State(d) == "Running" || State(d) == "Show", 40);
        await Task.Delay(d is GravedadDirector ? 6000 : d is MuroDirector ? 5500 : d is FrancoDirector ? 6000 : 3000);
        string path = "Assets/_Game/Party/Resources/PartyCards/" + Scene + ".png";
        ClaudeBridge.CaptureCamera(Camera.main, Path.GetFullPath(path), 1600, 900);
        Directory.CreateDirectory(Dir); File.Copy(Path.GetFullPath(path), Path.GetFullPath(Dir + "Carta.png"), true);
        return "OK " + path;
    }
}
#endif
