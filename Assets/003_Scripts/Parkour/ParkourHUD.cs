using System.Linq;
using UnityEngine;

/// <summary>Interfaz de Parkour Loco: reloj, puestos, barra de recorrido con todos y resultados.</summary>
public sealed class ParkourHUD : MonoBehaviour
{
    public ParkourDirector Director;
    static readonly Color Title = new Color(.55f, .95f, .7f);

    void OnGUI()
    {
        if (MultiversePartyOverlay.CardShown) return;
        var d = Director; if (d == null) return;
        PartyHud.Begin(new Color(.06f, .14f, .16f, .86f), new Color(.5f, .95f, .7f, .9f));
        var me = d.Human;
        PartyHud.Header("PARKOUR LOCO", d.State == ParkourDirector.Phase.Finished ? "¡fin!" : PartyHud.Clock(d.TimeLeft) + (me != null ? "   ·   vas " + d.Place(me) + "º" : ""), Title, d.State == ParkourDirector.Phase.Playing && d.TimeLeft < 10f);
        PartyHud.Players(d.Ranking().Select(p => (p.DisplayName, p.Color, d.Finished(p) ? "<color=#FFE066>meta " + (d.FinishOrder.IndexOf(p.Slot) + 1) + "º</color>" : Mathf.RoundToInt(Mathf.Clamp01(p.transform.position.z / d.FinishZ) * 100f) + "%", false, p.IsHuman)).ToList());
        PartyHud.Feed(d.Feed);
        if (d.State == ParkourDirector.Phase.Countdown) PartyHud.Countdown(d.Countdown, Title, "", "", "");
        if (d.State != ParkourDirector.Phase.Finished) PartyHud.BigText(d.BigText, d.BigColor);
        if (d.State == ParkourDirector.Phase.Playing || d.State == ParkourDirector.Phase.Countdown)
        {
            var bar = new Rect(PartyHud.W * .5f - 360, PartyHud.H - 46, 720, 18);
            MultiverseUI.DrawMeter(bar, 0f, new Color(0, 0, 0, .5f), new Color(1, 1, 1, .18f));
            foreach (var p in d.Players)
            {
                float x = bar.x + bar.width * Mathf.Clamp01(p.transform.position.z / d.FinishZ);
                MultiverseUI.DrawPanel(new Rect(x - 7, bar.y - 4, 14, 26), p.Color, p.IsHuman ? Color.white : new Color(0, 0, 0, .6f));
            }
            PartyHud.Label(new Rect(bar.xMax + 8, bar.y - 6, 80, 30), "META", PartyHud.Tiny, new Color(1f, .9f, .4f));
        }
        if (d.State == ParkourDirector.Phase.Finished)
            PartyHud.Results(d.Result, Title, d.Ranking().Select(p => (p.DisplayName, p.Color, d.Finished(p) ? "meta " + (d.FinishOrder.IndexOf(p.Slot) + 1) + "º" : Mathf.RoundToInt(Mathf.Clamp01(p.transform.position.z / d.FinishZ) * 100f) + "% del recorrido", p.IsHuman)).ToList());
        if (d.Paused && !PartyPauseMenu.IsOpen) PartyHud.Pause(() => d.Paused = false, d.Quit);
    }
}
