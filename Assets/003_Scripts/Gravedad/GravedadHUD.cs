using System.Linq;
using UnityEngine;

/// <summary>Screen UI for Gravedad Loca: clock, distance bar with everybody, the flip hint and the results.</summary>
public sealed class GravedadHUD : MonoBehaviour
{
    public GravedadDirector Director;
    static readonly Color Title = new Color(.55f, .9f, 1f);

    void OnGUI()
    {
        if (MultiversePartyOverlay.CardShown) return;   // 2026-11-25: la tarjeta de puntos de la fiesta va encima
        var d = Director; if (d == null) return;
        PartyHud.Begin(new Color(.08f, .06f, .2f, .86f), new Color(.5f, .85f, 1f, .9f));
        var me = d.Human;
        string sub = d.State == GravedadDirector.Phase.Finished ? "¡fin!" : "quedan " + d.AliveCount + "/" + d.Players.Count + "   ·   " + Mathf.FloorToInt(d.Players.Count > 0 && me != null ? me.X : 0) + " / " + (int)GravedadDirector.FinishX + " m";
        PartyHud.Header("GRAVEDAD LOCA", sub, Title);
        var rank = d.Ranking();
        // 2026-12-10: en carrera la lista de la derecha tapaba a los que corren por el techo (y lo que viene por delante):
        // se dibuja como una fila compacta abajo, debajo del suelo. Fuera de la carrera, la lista normal.
        bool racing = d.State == GravedadDirector.Phase.Playing || d.State == GravedadDirector.Phase.Countdown;
        if (!racing) PartyHud.Players(rank.Select(p => (p.DisplayName, p.Color, d.FinishOrder.Contains(p.Slot) ? "<color=#FFE066>meta " + (d.FinishOrder.IndexOf(p.Slot) + 1) + "º</color>" : p.Out ? "<color=#FF8866>fuera</color>" : Mathf.FloorToInt(p.X) + " m", p.Out, p.IsHuman)).ToList());
        else
        {
            float cw = Mathf.Min(200f, (PartyHud.W - 40f) / Mathf.Max(1, rank.Count)), cx = PartyHud.W * .5f - cw * rank.Count * .5f;
            for (int i = 0; i < rank.Count; i++)
            {
                var p = rank[i];
                string v = d.FinishOrder.Contains(p.Slot) ? "<color=#FFE066>meta</color>" : p.Out ? "<color=#FF8866>fuera</color>" : Mathf.FloorToInt(p.X) + " m";
                var c = p.Out ? new Color(p.Color.r, p.Color.g, p.Color.b, .5f) : p.Color;
                PartyHud.Label(new Rect(cx + i * cw, PartyHud.H - 21, cw, 20), (i + 1) + "º " + (p.IsHuman ? "▶" : "") + p.DisplayName + " <color=#FFFFFF>" + v + "</color>", PartyHud.Tiny, c);
            }
        }
        if (!racing || d.Feed.Count == 0) PartyHud.Feed(d.Feed);
        else PartyHud.Feed(d.Feed.GetRange(0, Mathf.Min(2, d.Feed.Count)));   // en carrera, solo los dos últimos avisos
        if (d.State == GravedadDirector.Phase.Waiting) PartyHud.Waiting(d.WaitingText);
        if (d.State == GravedadDirector.Phase.Countdown) PartyHud.Countdown(d.Countdown, Title,
            "Corres solo hacia la derecha. Pulsa para invertir la gravedad: del suelo al techo y del techo al suelo.",
            "Esquiva bloques, pinchos y agujeros · si te frenan y la pantalla te deja atrás, quedas fuera · cada vez más rápido",
            "ESPACIO, clic, W/S o A del mando · solo puedes cambiar tocando el suelo o el techo · ¡llega a la meta!");
        if (d.State != GravedadDirector.Phase.Finished) PartyHud.BigText(d.BigText, d.BigColor);
        if (me != null && (me.Out || me.Finished) && d.State == GravedadDirector.Phase.Playing && string.IsNullOrEmpty(d.BigText))
            PartyHud.Spectating(d.Watching != null ? d.Watching.DisplayName : null, me.Finished ? "¡En la meta!" : "Estás fuera");
        // Distance bar.
        if (d.State == GravedadDirector.Phase.Playing || d.State == GravedadDirector.Phase.Countdown)
        {
            bool watching = me != null && (me.Out || me.Finished) && d.State == GravedadDirector.Phase.Playing;
            var bar = new Rect(PartyHud.W * .5f - 360, PartyHud.H - (watching ? 122 : 52), 720, 16);   // 2026-11-25: sube si estás mirando (no pisa el texto de espectador)
            MultiverseUI.DrawMeter(bar, Mathf.Clamp01(d.Scroll / GravedadDirector.FinishX), new Color(0, 0, 0, .5f), new Color(1, 1, 1, .18f));
            foreach (var p in d.Players)
            {
                if (p.Out) continue;
                float x = bar.x + bar.width * d.Progress(p);
                MultiverseUI.DrawPanel(new Rect(x - 7, bar.y - 4, 14, 26), p.Color, p.IsHuman ? Color.white : new Color(0, 0, 0, .6f));
            }
            PartyHud.Label(new Rect(bar.xMax + 8, bar.y - 6, 80, 30), "META", PartyHud.Tiny, new Color(1f, .9f, .4f));
            if (me != null && !me.Out && !me.Finished && d.State == GravedadDirector.Phase.Playing)
                PartyHud.Label(new Rect(0, PartyHud.H - 84, PartyHud.W, 28), (me.Up ? "▲ techo" : "▼ suelo") + "  ·  velocidad " + GravedadDirector.Speed(d.Elapsed).ToString("0") + " m/s", PartyHud.Small, new Color(1, 1, 1, .85f));
        }
        if (d.State == GravedadDirector.Phase.Finished)
            PartyHud.Results(d.Result, Title, rank.Select(p => (p.DisplayName, p.Color, d.FinishOrder.Contains(p.Slot) ? "meta " + (d.FinishOrder.IndexOf(p.Slot) + 1) + "º" : p.Out ? "fuera a los " + Mathf.FloorToInt(p.X) + " m" : Mathf.FloorToInt(p.X) + " m", p.IsHuman)).ToList());
    }
}
