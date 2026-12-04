using System.Linq;
using UnityEngine;

/// <summary>Screen UI for Francotirador: round and roles, the scope (when you are the sniper), hints and results.</summary>
public sealed class FrancoHUD : MonoBehaviour
{
    public FrancoDirector Director;
    static readonly Color Title = new Color(1f, .55f, .45f);
    static Texture2D scope, white;

    static Texture2D Scope()
    {
        if (scope != null) return scope;
        const int n = 256; scope = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float dx = (x + .5f) / n * 2f - 1f, dy = (y + .5f) / n * 2f - 1f; float r = Mathf.Sqrt(dx * dx + dy * dy);
            byte a = (byte)(Mathf.Clamp01((r - .9f) / .03f) * 255f);
            if (r > .87f && r < .9f) a = 200;
            px[y * n + x] = new Color32(0, 0, 0, a);
        }
        scope.SetPixels32(px); scope.Apply(); return scope;
    }
    static Texture2D White() { if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); } return white; }
    static void Box(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, White()); GUI.color = o; }

    void OnGUI()
    {
        if (MultiversePartyOverlay.CardShown) return;   // 2026-11-25: la tarjeta de puntos de la fiesta va encima
        var d = Director; if (d == null || d.Status == null) return;
        PartyHud.Begin(new Color(.14f, .1f, .08f, .86f), new Color(1f, .55f, .4f, .9f));
        bool sniping = d.IAmSniper && (d.State == FrancoDirector.Phase.Playing || d.State == FrancoDirector.Phase.Intro);
        if (sniping) DrawScope(d);
        var sn = d.SniperSlot >= 0 ? d.Players[d.SniperSlot] : null;
        string sub = d.State == FrancoDirector.Phase.Finished ? "¡fin!" : d.Round < 1 ? d.Players.Count + " rondas · todos disparan una vez" :
            "ronda " + d.Round + "/" + d.Rounds + " · 🎯 " + (sn != null ? sn.DisplayName : "") + (d.State == FrancoDirector.Phase.Playing ? "   ·   " + PartyHud.Clock(d.RoundLeft) : "");
        sub = sub.Replace("🎯 ", "tira ");
        PartyHud.Header("FRANCOTIRADOR", sub, Title, d.State == FrancoDirector.Phase.Playing && d.RoundLeft < 6f);
        PartyHud.Players(d.Ranking().Select(p => (p.DisplayName, p.Color,
            d.Points[p.Slot] + " pts" + (d.Round >= 1 && d.State != FrancoDirector.Phase.Finished ? d.Status[p.Slot] == 3 ? " <color=#FF9080>◎</color>" : d.Status[p.Slot] == 1 ? " <color=#FF7060>✕</color>" : d.Status[p.Slot] == 2 ? " <color=#FFD060>★</color>" : "" : ""),
            d.Round >= 1 && d.State != FrancoDirector.Phase.Finished && d.Status[p.Slot] == 1, p.IsHuman)).ToList());
        PartyHud.Feed(d.Feed);
        if (d.State == FrancoDirector.Phase.Waiting) PartyHud.Waiting(d.WaitingText);
        if (d.State == FrancoDirector.Phase.Countdown) PartyHud.Countdown(d.Countdown, Title,
            "Cada ronda uno es el FRANCOTIRADOR en la torre; los demás corren hasta el círculo rojo de abajo para hacerla estallar.",
            "Llegar = +" + FrancoDirector.BoomPoints + " pts · cada corredor abatido = +" + FrancoDirector.KillPoints + " pts al francotirador · escóndete tras cajas y muros · todos disparan una vez",
            "Corredor: WASD, Espacio saltar, Shift acelerón · Francotirador: ratón apuntar, clic der. zoom, clic izq. disparar");
        if (d.State != FrancoDirector.Phase.Finished) PartyHud.BigText(d.BigText, d.BigColor);
        var me = d.Human;
        if (me != null && d.Round >= 1 && d.State != FrancoDirector.Phase.Finished)
        {
            string hint = null;
            if (sniping) hint = (d.Elapsed < d.NextShot ? "recargando…" : "¡listo para disparar!") + "   ·   clic izq. disparar · clic der. (o Shift) zoom";
            else if (d.Status[me.Slot] == 0 && d.State == FrancoDirector.Phase.Playing) hint = "Llega al círculo rojo bajo la torre · el punto rojo es donde apunta " + (sn != null ? sn.DisplayName : "el francotirador");
            else if (d.Status[me.Slot] == 2) hint = "¡BOOM! +3 · espera a la siguiente ronda";
            if (hint != null) PartyHud.Label(new Rect(0, PartyHud.H - 50, PartyHud.W, 30), hint, PartyHud.Small, new Color(1, 1, 1, .9f));
            if (d.Status[me.Slot] == 1 && d.State == FrancoDirector.Phase.Playing && string.IsNullOrEmpty(d.BigText))
                PartyHud.Spectating(d.Watching != null ? d.Watching.DisplayName : null, "Te han dado");
        }
        if (d.State == FrancoDirector.Phase.Finished)
            PartyHud.Results(d.Result, Title, d.Ranking().Select(p => (p.DisplayName, p.Color, d.Points[p.Slot] + " pts · " + d.Booms[p.Slot] + " boom · " + d.Kills[p.Slot] + " abatidos", p.IsHuman)).ToList());
    }

    void DrawScope(FrancoDirector d)
    {
        float W = PartyHud.W, H = PartyHud.H; var c = new Vector2(W * .5f, H * .5f);
        if (d.Zoom)
        {
            float s = H * 1.02f; var r = new Rect(c.x - s * .5f, c.y - s * .5f, s, s);
            GUI.DrawTexture(r, Scope());
            Box(new Rect(0, 0, r.x + 1, H), Color.black); Box(new Rect(r.xMax - 1, 0, W - r.xMax + 1, H), Color.black);
            Box(new Rect(c.x - s * .45f, c.y - 1, s * .9f, 2), new Color(0, 0, 0, .85f)); Box(new Rect(c.x - 1, c.y - s * .45f, 2, s * .9f), new Color(0, 0, 0, .85f));
            for (int i = 1; i <= 4; i++) { Box(new Rect(c.x - 8, c.y + i * 34, 16, 2), new Color(0, 0, 0, .8f)); }
        }
        else
        {
            Color k = new Color(1f, .3f, .25f, .95f);
            Box(new Rect(c.x - 18, c.y - 1.5f, 12, 3), k); Box(new Rect(c.x + 6, c.y - 1.5f, 12, 3), k);
            Box(new Rect(c.x - 1.5f, c.y - 18, 3, 12), k); Box(new Rect(c.x - 1.5f, c.y + 6, 3, 12), k);
        }
        Box(new Rect(c.x - 2, c.y - 2, 4, 4), new Color(1f, .2f, .15f));
        float ready = Mathf.Clamp01(1f - (d.NextShot - d.Elapsed) / FrancoDirector.Cooldown);
        MultiverseUI.DrawMeter(new Rect(c.x - 60, c.y + 46, 120, 10), ready, new Color(0, 0, 0, .55f), ready >= 1f ? new Color(.5f, 1f, .5f) : new Color(1f, .7f, .3f));
    }
}
