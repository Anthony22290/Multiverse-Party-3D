using System.Linq;
using UnityEngine;

/// <summary>Screen UI for Tiempo Exacto: round, target, your button, the round table and the results.</summary>
public sealed class RelojHUD : MonoBehaviour
{
    public RelojDirector Director;
    static readonly Color Title = new Color(1f, .82f, .35f);

    void OnGUI()
    {
        if (MultiversePartyOverlay.CardShown) return;   // 2026-11-25: la tarjeta de puntos de la fiesta va encima
        var d = Director; if (d == null || d.Stopped == null) return;
        PartyHud.Begin(new Color(.08f, .1f, .2f, .86f), new Color(1f, .8f, .35f, .9f));
        string sub = d.State == RelojDirector.Phase.Finished ? "¡fin!" : d.State <= RelojDirector.Phase.Countdown ? "5 rondas" : "ronda " + d.Round + "/" + RelojDirector.Rounds + " · objetivo " + d.Target.ToString("0.0") + " s";
        PartyHud.InfoBar(sub, Title);   // 2026-11-25: el nombre ya está en el escenario
        PartyHud.Players(d.Ranking().Select(p => (p.DisplayName, p.Color, d.Points[p.Slot] + " pts", false, p.IsHuman)).ToList());
        PartyHud.Feed(d.Feed);
        if (d.State == RelojDirector.Phase.Waiting) PartyHud.Waiting(d.WaitingText);
        if (d.State == RelojDirector.Phase.Countdown) PartyHud.Countdown(d.Countdown, Title,
            "Aparece un tiempo objetivo. El cronómetro arranca… y enseguida se tapa: ¡cuenta en tu cabeza!",
            "Pulsa cuando creas que ha pasado justo ese tiempo · el más cercano gana la ronda (3·2·1 pts, clavarlo +1)",
            "ESPACIO, clic o A del mando · solo una pulsación por ronda · si te pasas 4 s, 0 puntos", .84f);   // 2026-11-25: debajo de los jugadores (en el centro tapaba el 0,00 del reloj)
        if (d.State != RelojDirector.Phase.Finished) PartyHud.BigText(d.BigText, d.BigColor);

        var me = d.Human;
        bool running = d.State == RelojDirector.Phase.Running || (d.State == RelojDirector.Phase.Show && d.Elapsed >= d.RunStart);
        if (me != null && (d.State == RelojDirector.Phase.Show || running))
        {
            var r = new Rect(PartyHud.W * .5f - 300, PartyHud.H - 96, 600, 80);
            MultiverseUI.DrawPanel(r, PartyHud.Panel, PartyHud.Edge);
            string line; Color c;
            if (!running) { line = "Objetivo: " + d.Target.ToString("0.0") + " segundos · ¡prepárate!"; c = new Color(.7f, .85f, 1f); }
            else if (d.MyStop >= 0f || me.IsBot) { line = "¡Parado! espera a los demás…"; c = new Color(1f, .85f, .4f); }
            else { line = "¡PULSA A LOS " + d.Target.ToString("0.0") + " s!"; c = Color.Lerp(Color.white, Title, .5f + .5f * Mathf.Sin(Time.time * 6f)); }
            PartyHud.Label(new Rect(r.x, r.y + 8, r.width, 36), line, PartyHud.Mid, c);
            PartyHud.Label(new Rect(r.x, r.y + 46, r.width, 26), running && d.Clock > d.Visible ? "el reloj está tapado: cuenta tú" : "mira el reloj y empieza a contar", PartyHud.Tiny, new Color(1, 1, 1, .75f));
        }
        if (d.State == RelojDirector.Phase.Reveal)
        {
            var rows = d.Players.OrderBy(p => d.Error(p.Slot)).ToList();
            var box = new Rect(PartyHud.W * .5f - 280, PartyHud.H - 70 - rows.Count * 30, 560, 26 + rows.Count * 30);
            MultiverseUI.DrawPanel(box, PartyHud.Panel, PartyHud.Edge);
            for (int i = 0; i < rows.Count; i++)
            {
                var p = rows[i]; float st = d.Stopped[p.Slot]; bool late = st >= d.Cutoff;
                PartyHud.Label(new Rect(box.x + 24, box.y + 12 + i * 30, 240, 28), (i + 1) + ". " + p.DisplayName + (p.IsHuman ? " (tú)" : ""), PartyHud.Left, p.Color);
                PartyHud.Label(new Rect(box.x + 270, box.y + 12 + i * 30, 170, 28), late ? "se pasó" : st.ToString("0.00") + " s  (" + (st >= d.Target ? "+" : "−") + d.Error(p.Slot).ToString("0.00") + ")", PartyHud.Left, Color.white);
                PartyHud.Label(new Rect(box.x + 460, box.y + 12 + i * 30, 90, 28), "+" + d.RoundPoints[p.Slot], PartyHud.Left, d.RoundPoints[p.Slot] > 0 ? new Color(.5f, 1f, .55f) : new Color(1, 1, 1, .5f));
            }
        }
        if (d.State == RelojDirector.Phase.Finished)
            PartyHud.Results(d.Result, Title, d.Ranking().Select(p => (p.DisplayName, p.Color, d.Points[p.Slot] + " pts · error " + d.TotalError[p.Slot].ToString("0.00") + " s", p.IsHuman)).ToList());
    }
}
