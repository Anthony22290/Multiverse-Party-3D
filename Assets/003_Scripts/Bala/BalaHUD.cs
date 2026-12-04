using System.Linq;
using UnityEngine;

/// <summary>Interfaz de Una Bala: fase y segundos, vivos, aviso de invisibilidad y resultados.</summary>
public sealed class BalaHUD : MonoBehaviour
{
    public BalaDirector Director;
    static readonly Color Title = new Color(1f, .5f, .55f);

    void OnGUI()
    {
        if (MultiversePartyOverlay.CardShown) return;
        var d = Director; if (d == null) return;
        PartyHud.Begin(new Color(.12f, .06f, .14f, .88f), new Color(1f, .45f, .5f, .9f));
        var me = d.Human;
        string sub = d.State switch
        {
            BalaDirector.Phase.Place => "ronda " + d.Round + " · disparo en " + Mathf.CeilToInt(d.PhaseLeft) + " s",
            BalaDirector.Phase.Reveal => "ronda " + d.Round + " · ¡DISPARO!",
            BalaDirector.Phase.Shrink => "la sala se encoge…",
            BalaDirector.Phase.Finished => "¡fin!",
            _ => "quedan " + d.AliveCount,
        };
        PartyHud.Header("UNA BALA", sub, Title, d.State == BalaDirector.Phase.Place && d.PhaseLeft < 3f);
        PartyHud.Players(d.Ranking().Select(p => (p.DisplayName, p.Color, p.Out ? "<color=#FF8866>fuera</color>" : "vivo", p.Out, p.IsHuman)).ToList());
        PartyHud.Feed(d.Feed);
        if (d.State == BalaDirector.Phase.Countdown) PartyHud.Countdown(d.Countdown, Title, "", "", "");
        if (d.State != BalaDirector.Phase.Finished) PartyHud.BigText(d.BigText, d.BigColor);
        if (me != null && !me.Out && d.State == BalaDirector.Phase.Place)
        {
            var r = new Rect(PartyHud.W * .5f - 270, PartyHud.H - 78, 540, 62);
            MultiverseUI.DrawPanel(r, PartyHud.Panel, PartyHud.Edge);
            PartyHud.Label(new Rect(r.x, r.y + 4, r.width, 28), "eres invisible · colócate y apunta", PartyHud.Small, Color.white);
            PartyHud.Label(new Rect(r.x, r.y + 32, r.width, 24), "la mira se para en columnas, cajas y paredes · los jugadores no se ven", PartyHud.Tiny, new Color(1, 1, 1, .75f));
        }
        if (me != null && me.Out && d.State != BalaDirector.Phase.Finished && string.IsNullOrEmpty(d.BigText))
            PartyHud.Label(new Rect(0, PartyHud.H - 60, PartyHud.W, 30), "Estás fuera · mira cómo acaba", PartyHud.Small, new Color(1, 1, 1, .85f));
        if (d.State == BalaDirector.Phase.Finished)
            PartyHud.Results(d.Result, Title, d.Ranking().Select(p => (p.DisplayName, p.Color, p.Out ? "fuera en la ronda " + d.OutRound[p.Slot] : "¡en pie!", p.IsHuman)).ToList());
        if (d.Paused && !PartyPauseMenu.IsOpen) PartyHud.Pause(() => d.Paused = false, d.Quit);
    }
}
