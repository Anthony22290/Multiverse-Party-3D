using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Screen UI for Cartas Locas: your hand at the bottom (click or tap a card; if it fits on two piles, then tap the
/// pile), the keyboard / gamepad cursor, counts and results.
/// </summary>
public sealed class CartasHUD : MonoBehaviour
{
    public CartasDirector Director;
    static readonly Color Title = new Color(1f, .85f, .4f);
    int cursor; float shakeUntil; int shakeCard = -1;

    List<int> Hand => Director != null && Director.Human != null ? Director.Hands[Director.Human.Slot] : new List<int>();

    Rect CardRect(int i, int n, int card)
    {
        float w = 86, h = 124, step = Mathf.Min(96f, 1060f / Mathf.Max(1, n));
        float x0 = PartyHud.W * .5f - (step * (n - 1) + w) * .5f;
        float lift = card == Director.Selected ? 30f : Director.CanPlay(card) ? 10f : 0f;
        if (card == shakeCard && Time.time < shakeUntil) x0 += Mathf.Sin(Time.time * 60f) * 5f;
        return new Rect(x0 + i * step, PartyHud.H - h - 22 - lift, w, h);
    }

    void Update()
    {
        var d = Director; if (d == null || d.Human == null || d.Human.IsBot || d.State != CartasDirector.Phase.Playing || d.Paused || PartyPauseMenu.IsOpen || PartyChat.IsOpen) return;
        var hand = Hand; int n = hand.Count; if (n == 0) return;
        cursor = Mathf.Clamp(cursor, 0, n - 1);
        // Taps / clicks: a pile (when a card is selected) or a card.
        if (PartyPointer.Tapped(out var at))
        {
            if (d.Selected >= 0)
                for (int p = 0; p < CartasDirector.Piles; p++)
                    if (Grow(d.PileRect(p), 14).Contains(at)) { d.Play(d.Selected, p); return; }
            for (int i = n - 1; i >= 0; i--)
                if (CardRect(i, n, hand[i]).Contains(at)) { cursor = i; Choose(hand[i]); return; }
            d.Selected = -1;
        }
        var k = Keyboard.current; var g = Gamepad.current;
        if (k != null)
        {
            if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) { cursor = (cursor - 1 + n) % n; d.Selected = -1; }
            if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) { cursor = (cursor + 1) % n; d.Selected = -1; }
            if (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) Choose(hand[cursor], true);
            Key[] piles = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
            for (int p = 0; p < piles.Length; p++) if (k[piles[p]].wasPressedThisFrame) d.Play(hand[cursor], p);
        }
        if (g != null)
        {
            if (g.dpad.left.wasPressedThisFrame || g.leftShoulder.wasPressedThisFrame) { cursor = (cursor - 1 + n) % n; d.Selected = -1; }
            if (g.dpad.right.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame) { cursor = (cursor + 1) % n; d.Selected = -1; }
            if (g.buttonSouth.wasPressedThisFrame) Choose(hand[cursor], true);
            if (g.buttonWest.wasPressedThisFrame) { var v = d.ValidPiles(hand[cursor]); if (v.Length > 1) d.Play(hand[cursor], v[1]); }
        }
    }

    static Rect Grow(Rect r, float m) => new Rect(r.x - m, r.y - m, r.width + m * 2, r.height + m * 2);

    void Choose(int card, bool auto = false)
    {
        var d = Director; var valid = d.ValidPiles(card);
        if (valid.Length == 0) { shakeCard = card; shakeUntil = Time.time + .35f; CartasDirector.Sfx.UI("no", .6f); d.Selected = -1; return; }
        if (valid.Length == 1 || auto || d.Selected == card) { d.Play(card, valid[0]); return; }
        d.Selected = card; CartasDirector.Sfx.UI("pick", .6f);
    }

    void OnGUI()
    {
        if (MultiversePartyOverlay.CardShown) return;   // 2026-11-25: la tarjeta de puntos de la fiesta va encima
        var d = Director; if (d == null || d.Hands == null) return;
        PartyHud.Begin(new Color(.16f, .08f, .06f, .86f), new Color(1f, .8f, .4f, .9f));
        var me = d.Human;
        string sub = d.State == CartasDirector.Phase.Finished ? "¡fin!" : d.State == CartasDirector.Phase.Playing ? "te quedan " + Hand.Count + " · " + PartyHud.Clock(d.TimeLeft) : "10 cartas cada uno";
        PartyHud.Header("CARTAS LOCAS", sub, Title, d.State == CartasDirector.Phase.Playing && d.TimeLeft < 15f);
        PartyHud.Players(d.Ranking().Select(p => (p.DisplayName, p.Color, d.FinishOrder.Contains(p.Slot) ? "<color=#FFE066>" + (d.FinishOrder.IndexOf(p.Slot) + 1) + "º ✓</color>" : d.Hands[p.Slot].Count + (d.Hands[p.Slot].Count == 1 ? " carta" : " cartas"), d.FinishOrder.Contains(p.Slot), p.IsHuman)).ToList());
        PartyHud.Feed(d.Feed);
        if (d.State == CartasDirector.Phase.Waiting) PartyHud.Waiting(d.WaitingText);
        if (d.State == CartasDirector.Phase.Countdown) PartyHud.Countdown(d.Countdown, Title,
            "Pon tus cartas en los 4 montones del centro: solo vale UNA MÁS o UNA MENOS que la de arriba (13 ↔ 1).",
            "Todos a la vez, ¡rápido! · si nadie puede, las barajas azul y roja ponen cartas nuevas · gana el primero sin cartas",
            "Clic / toque en una carta (si cabe en dos montones, toca luego el montón) · ←/→ y Espacio · 1-4 elige montón", .42f);
        if (d.State != CartasDirector.Phase.Finished) PartyHud.BigText(d.BigText, d.BigColor);
        if (me != null && !me.IsBot && (d.State == CartasDirector.Phase.Playing || d.State == CartasDirector.Phase.Countdown) && Hand.Count > 0) DrawHand(d);
        else if (me != null && d.State == CartasDirector.Phase.Playing && d.FinishOrder.Contains(me.Slot)) PartyHud.Label(new Rect(0, PartyHud.H - 70, PartyHud.W, 34), "¡Terminaste " + (d.FinishOrder.IndexOf(me.Slot) + 1) + "º! Mira cómo acaban los demás", PartyHud.Small, new Color(1f, .9f, .4f));
        if (d.State == CartasDirector.Phase.Playing && d.StuckFor > .6f) PartyHud.Label(new Rect(0, PartyHud.H * .42f, PartyHud.W, 30), "nadie puede jugar… cartas nuevas en " + Mathf.CeilToInt(CartasDirector.StuckSeconds - d.StuckFor), PartyHud.Small, new Color(.7f, .85f, 1f));
        if (d.State == CartasDirector.Phase.Finished)
            PartyHud.Results(d.Result, Title, d.Ranking().Select(p => (p.DisplayName, p.Color, d.FinishOrder.Contains(p.Slot) ? "terminó " + (d.FinishOrder.IndexOf(p.Slot) + 1) + "º" : d.Hands[p.Slot].Count + " cartas", p.IsHuman)).ToList());
    }

    static void Edge(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }

    void DrawHand(CartasDirector d)
    {
        var hand = Hand; int n = hand.Count;
        var hover = PartyPointer.Hover();
        bool keyboard = Keyboard.current != null && (Keyboard.current.leftArrowKey.isPressed || Keyboard.current.rightArrowKey.isPressed) || Gamepad.current != null;
        for (int i = 0; i < n; i++)
        {
            int card = hand[i]; var r = CardRect(i, n, card);
            bool can = d.CanPlay(card); bool sel = card == d.Selected; bool cur = i == cursor && (keyboard || sel);
            var edge = sel ? new Color(1f, .85f, .2f) : cur ? new Color(.5f, .85f, 1f) : can ? new Color(1f, .9f, .45f, .9f) : new Color(.25f, .25f, .3f, .9f);
            if (r.Contains(hover) && can) edge = Color.Lerp(edge, Color.white, .4f);
            MultiverseUI.DrawPanel(r, can || d.State != CartasDirector.Phase.Playing ? new Color(.99f, .98f, .94f) : new Color(.78f, .78f, .76f), edge);
            var ink = CartasDirector.RedSuit(card) ? new Color(.85f, .1f, .15f) : new Color(.1f, .1f, .14f);
            string suit = CartasDirector.Suits[CartasDirector.Suit(card)];
            PartyHud.Label(new Rect(r.x, r.y + 18, r.width, 60), CartasDirector.Name(card), PartyHud.Mid, ink);
            PartyHud.Label(new Rect(r.x + 6, r.y + 2, 30, 24), suit, PartyHud.Tiny, ink);
            PartyHud.Label(new Rect(r.x, r.y + 76, r.width, 34), suit, PartyHud.Small, ink);
        }
        string line = d.Selected >= 0 ? "Toca el montón donde quieres ponerla (o la carta otra vez)" : d.Pending ? "…" : Hand.Any(d.CanPlay) ? "Las cartas resaltadas se pueden jugar" : "No tienes jugada: espera una carta nueva";
        PartyHud.Label(new Rect(0, PartyHud.H - 196, PartyHud.W, 26), line, PartyHud.Tiny, new Color(1, 1, 1, .85f));
        if (d.Selected >= 0)
            foreach (int p in d.ValidPiles(d.Selected))
            {
                var pr = d.PileRect(p); float t = 4f + 2f * Mathf.Sin(Time.time * 8f); var c = new Color(1f, .85f, .2f, .95f);
                Edge(new Rect(pr.x - 6, pr.y - 6, pr.width + 12, t), c); Edge(new Rect(pr.x - 6, pr.yMax + 6 - t, pr.width + 12, t), c);
                Edge(new Rect(pr.x - 6, pr.y - 6, t, pr.height + 12), c); Edge(new Rect(pr.xMax + 6 - t, pr.y - 6, t, pr.height + 12), c);
            }
    }
}
