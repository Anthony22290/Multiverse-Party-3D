using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Piezas comunes de los 5 minijuegos del 2026-11-21 (Tiempo Exacto, Gravedad Loca, Francotirador, Cartas Locas y
/// Muro Loco): el personaje de la fiesta con su traje, los sonidos de cada juego y los toques/clics en la pantalla
/// virtual de 1280×720 de PartyHud.
/// </summary>
public static class PartyCharacter
{
    /// <summary>The toy character (or a capsule) under <paramref name="parent"/>, <paramref name="height"/> tall, standing on parent's origin, dressed like the member.</summary>
    public static Animator Spawn(GameObject prefab, Transform parent, float height, int member, Color color, int lookSeed)
    {
        if (prefab == null)
        {
            EscapeKit.Shape(PrimitiveType.Capsule, parent, "Cápsula", Vector3.up * height * .5f, new Vector3(height * .38f, height * .5f, height * .38f), EscapeKit.Paint(color), false);
            return null;
        }
        var go = Object.Instantiate(prefab, parent, false); go.name = "Fiestero";
        var b = PirateArenaVisuals.BoundsOf(go); go.transform.localScale *= height / Mathf.Max(.1f, b.size.y);
        b = PirateArenaVisuals.BoundsOf(go); go.transform.position += new Vector3(0, parent.position.y - b.min.y, 0);   // spawn with the parent upright, rotate it afterwards
        var anim = go.GetComponentInChildren<Animator>(); if (anim != null) anim.applyRootMotion = false;
        var look = go.GetComponent<CharacterLook>();
        if (look != null)
        {
            var saved = Random.state; Random.InitState(lookSeed); look.Init(); look.Randomize();
            int ropa = System.Array.IndexOf(CharacterLook.ColorSlots, "Ropa");
            if (ropa >= 0)
            {
                var opts = CharacterLook.ColorOptions[ropa]; int best = 0; float bd = 9f;
                for (int i = 0; i < opts.Length; i++) { float dd = Mathf.Abs(opts[i].r - color.r) + Mathf.Abs(opts[i].g - color.g) + Mathf.Abs(opts[i].b - color.b); if (dd < bd) { bd = dd; best = i; } }
                look.colorSel[ropa] = best; look.Apply();
            }
            Random.state = saved;
            PartyOutfit.Apply(look, member);
        }
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        return anim;
    }

    public static TextMesh Tag(Transform parent, string name, float y, float size, Color color)
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var t = new GameObject(name).AddComponent<TextMesh>(); t.transform.SetParent(parent, false); t.transform.localPosition = Vector3.up * y;
        t.font = font; t.GetComponent<MeshRenderer>().sharedMaterial = font.material; t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center;
        t.fontSize = 48; t.characterSize = size; t.fontStyle = FontStyle.Bold; t.color = color; return t;
    }

    /// <summary>Plays an Animator state once per change (cross-fade).</summary>
    public static void Play(Animator anim, ref string current, string state, float fade = .12f)
    {
        if (anim == null || state == current) return;
        current = state; anim.CrossFadeInFixedTime(state, fade);
    }
}

/// <summary>Sounds of one minigame: Resources/&lt;folder&gt;/*.wav (Tools/generate_nuevos5_audio.py) and its music loop.</summary>
public sealed class PartySfx
{
    readonly string folder; readonly Dictionary<string, AudioClip> clips = new();
    AudioSource ui, music; float musicLevel = .4f;
    public PartySfx(string folder) { this.folder = folder; }

    public AudioClip Clip(string name)
    {
        if (!clips.TryGetValue(name, out var c) || c == null) clips[name] = c = Resources.Load<AudioClip>(folder + "/" + name);
        return c;
    }
    void Ensure()
    {
        if (ui != null) return;
        var go = new GameObject("Audio " + folder);
        ui = go.AddComponent<AudioSource>(); ui.spatialBlend = 0f; ui.playOnAwake = false;
        music = go.AddComponent<AudioSource>(); music.spatialBlend = 0f; music.loop = true; music.playOnAwake = false;
        MultiverseSettings.Changed += Refresh;
    }
    void Refresh() { if (music != null) music.volume = musicLevel * MultiverseSettings.MusicVolume; }
    public void UI(string name, float volume = 1f) { Ensure(); var c = Clip(name); if (c != null) ui.PlayOneShot(c, volume); }
    public void Music(bool on, string clip = "music")
    {
        if (!on && music == null) return;   // 2026-11-29 · parar no crea el objeto de audio (evita «objects not cleaned up» al cerrar escena)
        Ensure();
        if (on) { if (music.clip == null || music.clip.name != clip) { music.Stop(); music.clip = Clip(clip); } musicLevel = .4f; Refresh(); if (music.clip != null && !music.isPlaying) music.Play(); }
        else music.Stop();
    }
    public void FadeMusic(float level) { musicLevel = level; Refresh(); }
    public void Release() { MultiverseSettings.Changed -= Refresh; ui = null; music = null; }
}

/// <summary>Taps and clicks in PartyHud's virtual 1280×720 screen (mouse or the first finger; never the fake touch mouse).</summary>
public static class PartyPointer
{
    public static float Scale => Mathf.Min(Screen.width / 1280f, Screen.height / 720f);

    /// <summary>A press started this frame, at <paramref name="at"/> in OnGUI virtual coordinates (y down).</summary>
    public static bool Tapped(out Vector2 at)
    {
        at = default;
        var ts = Touchscreen.current;
        if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) { at = ToVirtual(ts.primaryTouch.position.ReadValue()); return true; }
        var m = Mouse.current;
        if (m != null && m.leftButton.wasPressedThisFrame && !(MobileControls.Instance != null && MobileControls.Instance.Showing)) { at = ToVirtual(m.position.ReadValue()); return true; }
        return false;
    }

    public static Vector2 Hover()
    {
        var m = Mouse.current; return m != null ? ToVirtual(m.position.ReadValue()) : new Vector2(-1, -1);
    }

    public static Vector2 ToVirtual(Vector2 screen) { float s = Scale; return new Vector2(screen.x / s, (Screen.height - screen.y) / s); }
}

/// <summary>
/// Puestos de un minijuego para el reparto de puntos (2026-11-21): 1 = primero; los que empatan comparten puesto y el
/// siguiente salta (1, 1, 3, 4). La fiesta da (jugadores − puesto) puntos. Llamar ANTES de PartyLink.Finish.
/// </summary>
public static class PartyRank
{
    /// <summary>Places by slot from a best-first list; <paramref name="same"/> says when two neighbours tied.</summary>
    public static int[] From<T>(IList<T> bestFirst, System.Func<T, int> slot, System.Func<T, T, bool> same, int count)
    {
        var r = new int[count]; for (int i = 0; i < count; i++) r[i] = count;
        for (int i = 0; i < bestFirst.Count; i++)
        {
            int s = slot(bestFirst[i]); if (s < 0 || s >= count) continue;
            r[s] = i > 0 && same(bestFirst[i - 1], bestFirst[i]) ? r[slot(bestFirst[i - 1])] : i + 1;
        }
        return r;
    }

    /// <summary>Sends the places to the party (offline or as host); clients' calls are ignored by the party.</summary>
    public static void Report<T>(IList<T> bestFirst, System.Func<T, int> slot, System.Func<T, T, bool> same, int count) => MultiverseParty.SetPlaces(From(bestFirst, slot, same, count));
    /// <summary>Everybody ties last: no points (a co-op team that lost).</summary>
    public static void Nobody(int count) { var r = new int[count]; for (int i = 0; i < count; i++) r[i] = count; MultiverseParty.SetPlaces(r); }
    public static bool Eq(float a, float b) => Mathf.Abs(a - b) < .0005f;
}
