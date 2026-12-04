using System.Linq;
using UnityEngine;

/// <summary>Interfaz del Botón del Caos: turno y segundos, evento en curso, vidas (♥) y escudos, resultados.</summary>
public sealed class BotonHUD : MonoBehaviour
{
    public BotonDirector Director;
    static readonly Color Title = new Color(1f, .5f, .4f);

    static string Hearts(BotonDirector d, PartyMover p) => p.Out ? "<color=#FF8866>fuera</color>" : "<color=#FF6677>" + new string('♥', Mathf.Max(0, d.Lives[p.Slot])) + "</color>" + (d.Shielded(p.Slot) ? " <color=#FFE066>◆</color>" : "");

    void OnGUI()
    {
        if (MultiversePartyOverlay.CardShown) return;
        var d = Director; if (d == null || d.Lives == null) return;
        PartyHud.Begin(new Color(.14f, .08f, .2f, .88f), new Color(1f, .5f, .4f, .9f));
        var me = d.Human;
        string sub = d.State switch
        {
            BotonDirector.Phase.Turn => (d.Presser >= 0 ? (d.Players[d.Presser] == me ? "¡TE TOCA!" : "turno de " + d.Players[d.Presser].DisplayName) : "") + " · " + Mathf.CeilToInt(d.PhaseLeft) + " s",
            BotonDirector.Phase.Warn or BotonDirector.Phase.Event => d.CurrentEvent >= 0 ? BotonDirector.EventNames[d.CurrentEvent] : "",
            BotonDirector.Phase.Finished => "¡fin!",
            _ => "quedan " + d.AliveCount,
        };
        bool myTurn = d.State == BotonDirector.Phase.Turn && d.Presser >= 0 && d.Players[d.Presser] == me;
        PartyHud.Header("BOTÓN DEL CAOS", sub, Title, myTurn && d.PhaseLeft < 3f);
        PartyHud.Players(d.Ranking().Select(p => (p.DisplayName, p.Color, Hearts(d, p), p.Out, p.IsHuman)).ToList());
        PartyHud.Feed(d.Feed);
        if (d.State == BotonDirector.Phase.Countdown) PartyHud.Countdown(d.Countdown, Title, "", "", "");
        if (d.State != BotonDirector.Phase.Finished) PartyHud.BigText(d.BigText, d.BigColor);
        if (me != null && !me.Out && d.State != BotonDirector.Phase.Finished && d.State != BotonDirector.Phase.Countdown)
        {
            var r = new Rect(PartyHud.W * .5f - 260, PartyHud.H - 78, 520, 62);
            MultiverseUI.DrawPanel(r, PartyHud.Panel, myTurn ? new Color(1f, .85f, .3f) : PartyHud.Edge);
            string top = myTurn ? "¡corre al botón del centro!" : (d.State == BotonDirector.Phase.Warn || d.State == BotonDirector.Phase.Event) && d.CurrentEvent >= 0 ? BotonDirector.EventHints[d.CurrentEvent] : "espera tu turno · no te caigas";
            PartyHud.Label(new Rect(r.x, r.y + 4, r.width, 28), top, PartyHud.Small, myTurn ? new Color(1f, .85f, .3f) : Color.white);
            PartyHud.Label(new Rect(r.x, r.y + 33, r.width, 24), "tus vidas: " + Hearts(d, me) + (d.Shielded(me.Slot) ? "  escudo " + Mathf.CeilToInt(d.ShieldUntil[me.Slot] - Time.time) + " s" : ""), PartyHud.Small, Color.white);
        }
        if (me != null && me.Out && d.State != BotonDirector.Phase.Finished && string.IsNullOrEmpty(d.BigText))
            PartyHud.Label(new Rect(0, PartyHud.H - 60, PartyHud.W, 30), "Estás fuera · mira cómo acaba", PartyHud.Small, new Color(1, 1, 1, .85f));
        if (d.State == BotonDirector.Phase.Finished)
            PartyHud.Results(d.Result, Title, d.Ranking().Select(p => (p.DisplayName, p.Color, p.Out ? "fuera" : d.Lives[p.Slot] + " vidas", p.IsHuman)).ToList());
        if (d.Paused && !PartyPauseMenu.IsOpen) PartyHud.Pause(() => d.Paused = false, d.Quit);
    }
}
