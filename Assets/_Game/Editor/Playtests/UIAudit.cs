#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// 2026-11-21 · Busca textos de uGUI que no caben en su caja (Unity los corta: "se come las letras").
///   run UIAudit.Run          → lista los textos activos cortados en la escena abierta (en Play).
///   run UIAudit.MenuPanels   → en MenuPrincipal abre cada panel, lo audita y lo cierra.
/// Un texto está cortado si con su caja real se ven menos caracteres que sin límite de alto.
/// </summary>
public static class UIAudit
{
    public static string Run() => Audit("escena");

    public static string Audit(string label)
    {
        Canvas.ForceUpdateCanvases();
        var sb = new StringBuilder(); int bad = 0, total = 0;
        foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
        {
            if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.canvas == null) continue;
            total++;
            string why = Problem(t);
            if (why == null) continue;
            bad++;
            sb.Append("\n  ✗ ").Append(PathOf(t.transform)).Append(" «").Append(Short(t.text)).Append("» ").Append(why);
        }
        return $"{label}: {bad} cortados de {total} textos" + sb;
    }

    public static string Problem(Text t)
    {
        var rect = t.rectTransform.rect;
        if (rect.width < 1 || rect.height < 1) return null;
        var gen = new TextGenerator();
        var real = t.GetGenerationSettings(rect.size);
        gen.Populate(t.text, real);
        int visible = gen.characterCountVisible;
        int used = real.resizeTextForBestFit ? gen.fontSizeUsedForBestFit : real.fontSize;
        var free = real; free.verticalOverflow = VerticalWrapMode.Overflow; free.resizeTextForBestFit = false; free.fontSize = used;
        var gen2 = new TextGenerator(); gen2.Populate(t.text, free);
        int all = gen2.characterCountVisible;
        if (visible < all) return $"[ve {visible}/{all} car. · caja {rect.width:0}×{rect.height:0} · letra {used}]";
        if (real.horizontalOverflow == HorizontalWrapMode.Overflow)
        {
            float w = gen2.GetPreferredWidth(t.text, free) / Mathf.Max(.01f, t.pixelsPerUnit);
            if (w > rect.width + 4) return $"[se sale por los lados: {w:0} > {rect.width:0}]";
        }
        return null;
    }

    static string Short(string s) { s = System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "").Replace("\n", " / "); return s.Length > 70 ? s.Substring(0, 70) + "…" : s; }
    static string PathOf(Transform t) { var p = t.name; int n = 0; while (t.parent != null && n++ < 4) { t = t.parent; p = t.name + "/" + p; } return p; }

    static void Call(object o, string method) => o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(o, null);

    static MultiverseMainMenu M => Object.FindAnyObjectByType<MultiverseMainMenu>();
    public static string ShowMaps() { Call(M, "OpenMaps"); return Audit("mapas"); }
    public static string ShowRooms() { Call(M, "OpenRooms"); return Audit("salas"); }
    public static string ShowWardrobe() { Call(M, "OpenWardrobe"); return Audit("vestuario"); }
    public static string ShowProfile() { Call(M, "OpenProfile"); return Audit("perfil"); }
    public static string ShowSettings() { var c = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).OrderByDescending(x => x.sortingOrder).First(); MultiverseSettingsPanel.Toggle(c.transform); return Audit("ajustes"); }
    public static string HideAll()
    {
        var m = M; if (m != null) foreach (var c in new[] { "CloseMaps", "CloseRooms", "CloseWardrobe", "CloseProfile" }) if (m.GetType().GetMethod(c, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) != null) Call(m, c);
        if (MultiverseSettingsPanel.IsOpen) ShowSettings();
        return "ok";
    }

    public static async Task<string> MenuPanels()
    {
        var menu = Object.FindAnyObjectByType<MultiverseMainMenu>();
        if (menu == null) return "FAIL sin menú";
        var sb = new StringBuilder();
        await Task.Delay(400);
        sb.AppendLine(Audit("menú"));
        foreach (var (open, close) in new[] { ("OpenMaps", "CloseMaps"), ("OpenRooms", "CloseRooms"), ("OpenWardrobe", "CloseWardrobe"), ("OpenProfile", "CloseProfile") })
        {
            if (menu.GetType().GetMethod(open, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) == null) continue;
            Call(menu, open); await Task.Delay(600);
            sb.AppendLine(Audit(open));
            Call(menu, close); await Task.Delay(200);
        }
        var canvas = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).OrderByDescending(c => c.sortingOrder).First();
        MultiverseSettingsPanel.Toggle(canvas.transform); await Task.Delay(600);
        sb.AppendLine(Audit("ajustes"));
        MultiverseSettingsPanel.Toggle(canvas.transform);
        return sb.ToString();
    }
}
#endif
