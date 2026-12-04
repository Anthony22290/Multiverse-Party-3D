using System.Linq;
using UnityEngine;

/// <summary>Screen UI for Muro Loco: survivors, the next wall (figure and seconds), spectator line and results.</summary>
public sealed class MuroHUD : MonoBehaviour
{
    public MuroDirector Director;
    static readonly Color Title = new Color(.75f, .65f, 1f);

    void OnGUI()
    {
        if (MultiversePartyOverlay.CardShown) return;   // 2026-11-25: la tarjeta de puntos de la fiesta va encima
        var d = Director; if (d == null) return;
        PartyHud.Begin(new Color(.12f, .08f, .24f, .86f), new Color(.7f, .6f, 1f, .9f));
        var me = d.Human;
        PartyHud.Header("MURO LOCO", d.State == MuroDirector.Phase.Finished ? "¡fin!" : "quedan " + d.AliveCount + "/" + d.Players.Count + "   ·   paredes " + d.WallsPassed, Title);
        PartyHud.Players(d.Ranking().Select(p => (p.DisplayName, p.Color, p.Out ? "<color=#FF8866>fuera</color>" : "en pie", p.Out, p.IsHuman)).ToList());
        PartyHud.Feed(d.Feed);
        if (d.State == MuroDirector.Phase.Waiting) PartyHud.Waiting(d.WaitingText);
        if (d.State == MuroDirector.Phase.Countdown) PartyHud.Countdown(d.Countdown, Title,
            "Llegan paredes con huecos con forma de figura. Colócate JUSTO en el hueco y quédate quieto.",
            "Si la pared te pilla te arrastra al vacío · las franjas de colores en el suelo marcan los huecos · cada vez más rápido",
            "WASD moverte · Espacio saltar · Shift acelerón · gana el último en pie");
        if (d.State != MuroDirector.Phase.Finished) PartyHud.BigText(d.BigText, d.BigColor);
        if (me != null && !me.Out && d.State == MuroDirector.Phase.Playing)
        {
            var w = d.Next(me.transform.position, out float eta);
            if (w != null && eta < 8f)
            {
                bool safe = MuroDirector.Safe(w, Vector3.Dot(me.transform.position, w.Lateral), MuroDirector.Radius * .8f);
                string from = w.Dir switch { 0 => "← izquierda", 1 => "derecha →", 2 => "↓ abajo", _ => "↑ arriba" };
                var r = new Rect(PartyHud.W * .5f - 260, PartyHud.H - 84, 520, 66);
                MultiverseUI.DrawPanel(r, PartyHud.Panel, safe ? new Color(.5f, 1f, .55f) : w.Color);
                PartyHud.Label(new Rect(r.x, r.y + 4, r.width, 30), "PARED: " + w.Name + "  ·  viene de " + from, PartyHud.Small, w.Color);
                PartyHud.Label(new Rect(r.x, r.y + 34, r.width, 28), safe ? "¡estás en el hueco! no te muevas" : "busca la franja de color · " + Mathf.Max(0f, eta).ToString("0.0") + " s", PartyHud.Tiny, safe ? new Color(.6f, 1f, .6f) : Color.white);
            }
        }
        if (me != null && me.Out && d.State == MuroDirector.Phase.Playing && string.IsNullOrEmpty(d.BigText)) PartyHud.Spectating(d.Watching != null ? d.Watching.DisplayName : null, "Estás fuera");
        if (d.State == MuroDirector.Phase.Finished)
            PartyHud.Results(d.Result, Title, d.Ranking().Select((p, i) => (p.DisplayName, p.Color, i == 0 ? "¡último en pie!" : p.Out ? "al vacío" : "aguantó", p.IsHuman)).ToList());
    }
}
