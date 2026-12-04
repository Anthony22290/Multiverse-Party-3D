using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 2026-11-21 · Perfil guardado en este equipo (PlayerPrefs): nivel, experiencia, monedas, estadísticas por minijuego
/// y las prendas compradas. Se actualiza solo al acabar cada minijuego y cada partida (MultiverseParty.TrackProfile).
/// </summary>
[Serializable]
public sealed class ProfileData
{
    public int Xp, Coins = 150, Minigames, RoundWins, Matches, MatchWins, Podiums, Streak, BestStreak, Messages, Reactions, DailyDays;
    public int[] GamePlays = new int[64], GameWins = new int[64];   // 2026-11-27: 64 (ya hay más de 32 juegos)
    public List<string> Owned = new List<string>();
    public string Outfit = "";
    // 2026-11-21 · logros conseguidos, baile y entrada de campeón elegidos.
    public List<string> Achievements = new List<string>();
    public int Dance, Entrance, Pushes, Dances;
    public string LastDaily = "";
    // 2026-11-29 · juegos en equipo, trajes favoritos (por nombres, 4 huecos) y lo nuevo ya visto en el vestuario.
    public int TeamGames, TeamWins, TeamMvp;
    public List<string> Favorites = new List<string>();
    public List<string> SeenItems = new List<string>();
}

public static class PartyProfile
{
    const string Key = "Multiverse_Perfil";
    static ProfileData data;
    public static ProfileData Data { get { if (data == null) Load(); return data; } }
    /// <summary>Texto de la última recompensa (la tarjeta de resultados lo muestra).</summary>
    public static string LastReward = "";
    public static event Action Changed;

    // ------------------------------------------------------------ guardar
    static void Load()
    {
        try { data = JsonUtility.FromJson<ProfileData>(PlayerPrefs.GetString(Key, "")); } catch (Exception) { data = null; }
        if (data == null) data = new ProfileData();
        if (data.GamePlays == null || data.GamePlays.Length < 64) data.GamePlays = Grow(data.GamePlays);
        if (data.GameWins == null || data.GameWins.Length < 64) data.GameWins = Grow(data.GameWins);
        if (data.Owned == null) data.Owned = new List<string>();
        if (data.Achievements == null) data.Achievements = new List<string>();
        if (data.Favorites == null) data.Favorites = new List<string>();
        while (data.Favorites.Count < 4) data.Favorites.Add("");
        if (data.SeenItems == null) data.SeenItems = new List<string>();
    }
    static int[] Grow(int[] a) { var b = new int[64]; if (a != null) Array.Copy(a, b, Mathf.Min(a.Length, 64)); return b; }
    public static void Save()
    {
        PartyAchievements.Check();
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data)); PlayerPrefs.Save(); Changed?.Invoke();
    }

    // ------------------------------------------------------------ nivel
    public static int XpFor(int level) => 100 + 40 * (level - 1);   // experiencia para pasar de este nivel al siguiente
    public static int Level { get { int l = 1, xp = Data.Xp; while (xp >= XpFor(l)) { xp -= XpFor(l); l++; } return l; } }
    public static float LevelProgress(out int into, out int need)
    {
        int l = 1, xp = Data.Xp; while (xp >= XpFor(l)) { xp -= XpFor(l); l++; }
        into = xp; need = XpFor(l); return xp / (float)need;
    }

    // ------------------------------------------------------------ tienda de prendas
    // Precio en monedas y nivel mínimo. Lo que no está aquí es gratis (pelos, camiseta, pantalones, zapatillas, colores).
    static readonly Dictionary<string, (int price, int level)> Shop = new Dictionary<string, (int, int)>
    {
        ["Cabeza_Fiesta"] = (40, 1), ["Cabeza_Gorra"] = (50, 1), ["Cabeza_Cono"] = (60, 1), ["Cabeza_Gorro"] = (60, 1), ["Cabeza_Vaquero"] = (90, 2),
        ["Cabeza_Chef"] = (90, 2), ["Cabeza_Copa"] = (120, 3), ["Cabeza_Conejo"] = (120, 3), ["Cabeza_Auriculares"] = (140, 4), ["Cabeza_Pirata"] = (150, 4),
        ["Cabeza_Casco"] = (160, 5), ["Cabeza_Mago"] = (180, 6), ["Cabeza_Vikingo"] = (200, 7), ["Cabeza_Dino"] = (220, 8), ["Cabeza_Pollo"] = (220, 8),
        ["Cabeza_Corona"] = (400, 12),
        ["Cara_Bigote"] = (40, 1), ["Cara_Payaso"] = (50, 1), ["Cara_GafasSol"] = (60, 1), ["Cara_Antifaz"] = (80, 2), ["Cara_Barba"] = (80, 3),
        ["Cara_Broma"] = (100, 4), ["Cara_Buceo"] = (120, 5),
        ["Torso_Hawaiana"] = (80, 1), ["Torso_Sudadera"] = (80, 1), ["Torso_Marinero"] = (90, 2), ["Torso_Chaleco"] = (90, 2), ["Torso_Peto"] = (100, 3),
        ["Torso_Traje"] = (150, 4), ["Torso_Piloto"] = (150, 5), ["Torso_Heroe"] = (250, 7),
        ["Cintura_Rinonera"] = (60, 1), ["Cintura_Flotador"] = (120, 3), ["Cintura_Tutu"] = (120, 3), ["Cintura_Campeon"] = (300, 9),
        ["Pies_Chanclas"] = (40, 1), ["Pies_Botas"] = (50, 1), ["Pies_Patines"] = (160, 5), ["Pies_Pato"] = (180, 6),
        ["Espalda_Mochila"] = (80, 2), ["Espalda_Capa"] = (150, 4), ["Espalda_Guitarra"] = (180, 5), ["Espalda_Caparazon"] = (200, 6),
        ["Espalda_Alas"] = (300, 8), ["Espalda_Cohete"] = (400, 10),
        ["Mano_Globo"] = (60, 1), ["Mano_Baguette"] = (70, 1), ["Mano_Helado"] = (70, 2), ["Mano_Pescado"] = (80, 2), ["Mano_Microfono"] = (100, 3),
        ["Mano_PolloGoma"] = (120, 4), ["Mano_Varita"] = (160, 6), ["Mano_Martillo"] = (180, 7),
        // 2026-11-27 · 24 prendas nuevas de tienda (los pelos y el chándal son gratis)
        ["Cabeza_Boina"] = (60, 1), ["Cabeza_Navidad"] = (90, 2), ["Cabeza_Bombero"] = (140, 4), ["Cabeza_Cuernos"] = (150, 4), ["Cabeza_Seta"] = (180, 6), ["Cabeza_Halo"] = (250, 7),
        ["Cara_Redondas"] = (50, 1), ["Cara_Corazones"] = (80, 2), ["Cara_Monoculo"] = (120, 4),
        ["Torso_Futbol"] = (90, 2), ["Torso_Bata"] = (120, 3), ["Torso_Ninja"] = (180, 6), ["Torso_Armadura"] = (300, 9),
        ["Cintura_Falda"] = (90, 2), ["Cintura_Herramientas"] = (100, 3),
        ["Pies_BotasAgua"] = (60, 1), ["Pies_Pantuflas"] = (90, 3),
        ["Espalda_Tabla"] = (160, 5), ["Espalda_Escudo"] = (200, 6), ["Espalda_Mariposa"] = (250, 7),
        ["Mano_Pizza"] = (60, 1), ["Mano_Raqueta"] = (90, 2), ["Mano_Espada"] = (150, 5),
    };

    public static string Id(string slot, string option) => slot + "_" + option;
    public static int Price(string slot, string option) => Shop.TryGetValue(Id(slot, option), out var p) ? p.price : 0;
    public static int LevelNeeded(string slot, string option) => Shop.TryGetValue(Id(slot, option), out var p) ? p.level : 1;
    public static bool Owns(string slot, string option) => option == "Ninguno" || !Shop.ContainsKey(Id(slot, option)) || Data.Owned.Contains(Id(slot, option));
    public static int OwnedCount => Shop.Keys.Count(k => Data.Owned.Contains(k));
    public static int ShopCount => Shop.Count;
    /// <summary>2026-11-29 · Prendas añadidas el 2026-11-27: llevan «¡NUEVO!» en el vestuario hasta que las ves.</summary>
    public static readonly HashSet<string> NewItems = new HashSet<string>
    {
        "Pelo_Pinchos", "Pelo_Trenzas", "Pelo_Rizos", "Cabeza_Halo", "Cabeza_Cuernos", "Cabeza_Bombero", "Cabeza_Seta", "Cabeza_Boina", "Cabeza_Navidad",
        "Cara_Corazones", "Cara_Monoculo", "Cara_Redondas", "Torso_Futbol", "Torso_Armadura", "Torso_Bata", "Torso_Ninja", "Cintura_Herramientas", "Cintura_Falda",
        "Piernas_Chandal", "Pies_Pantuflas", "Pies_BotasAgua", "Espalda_Escudo", "Espalda_Mariposa", "Espalda_Tabla", "Mano_Pizza", "Mano_Raqueta", "Mano_Espada",
    };
    public static bool IsNew(string slot, string option) => NewItems.Contains(Id(slot, option)) && !Data.SeenItems.Contains(Id(slot, option));
    public static int NewCount => NewItems.Count(i => !Data.SeenItems.Contains(i));

    /// <summary>Compra una prenda. Devuelve un texto de error o null si se compró.</summary>
    public static string Buy(string slot, string option)
    {
        if (Owns(slot, option)) return null;
        int need = LevelNeeded(slot, option), price = Price(slot, option);
        if (Level < need) return "Necesitas nivel " + need + " (tienes el " + Level + ").";
        if (Data.Coins < price) return "Te faltan " + (price - Data.Coins) + " monedas. ¡Juega minijuegos para ganar más!";
        Data.Coins -= price; Data.Owned.Add(Id(slot, option)); Save();
        return null;
    }

    /// <summary>Prendas que se desbloquean (por nivel) al llegar a <paramref name="level"/>.</summary>
    public static List<string> UnlocksAt(int level) => Shop.Where(kv => kv.Value.level == level).Select(kv => CharacterLook.Pretty(kv.Key.Substring(kv.Key.IndexOf('_') + 1))).ToList();

    /// <summary>La siguiente prenda que el nivel aún no deja comprar (para el perfil: «Nivel 6: Sombrero de mago»).</summary>
    public static string NextUnlock()
    {
        int lv = Level;
        var next = Shop.Where(kv => kv.Value.level > lv).OrderBy(kv => kv.Value.level).FirstOrDefault();
        return next.Key == null ? "¡Lo tienes todo desbloqueado!" : "Nivel " + next.Value.level + ": " + CharacterLook.Pretty(next.Key.Substring(next.Key.IndexOf('_') + 1));
    }

    /// <summary>2026-11-29 · Un juego en equipo terminado: <paramref name="won"/> = ganó tu equipo; <paramref name="mvp"/> = fuiste el mejor de tu equipo.</summary>
    public static void OnTeamGame(bool won, bool mvp)
    {
        Data.TeamGames++; if (won) Data.TeamWins++; if (mvp) Data.TeamMvp++;
        if (mvp) LastReward += (LastReward.Length > 0 ? "\n" : "") + "<color=#FFD54A>★ ¡El mejor de tu equipo!</color>";
        Save();
    }

    /// <summary>Precio de las prendas de un conjunto que aún no tienes, con el descuento del conjunto (25 %).</summary>
    public static int SetPrice(PartyOutfitSets.Set set)
    {
        int sum = set.Items.Where(i => !Owns(i.slot, i.option)).Sum(i => Price(i.slot, i.option));
        return Mathf.RoundToInt(sum * .75f / 5f) * 5;
    }
    public static int SetLevel(PartyOutfitSets.Set set) => set.Items.Where(i => !Owns(i.slot, i.option)).Select(i => LevelNeeded(i.slot, i.option)).DefaultIfEmpty(1).Max();
    public static bool OwnsSet(PartyOutfitSets.Set set) => set.Items.All(i => Owns(i.slot, i.option));
    public static int SetsOwned => PartyOutfitSets.All.Count(OwnsSet);

    /// <summary>Compra lo que falta de un conjunto con descuento. Devuelve un texto de error o null.</summary>
    public static string BuySet(PartyOutfitSets.Set set)
    {
        if (OwnsSet(set)) return null;
        int need = SetLevel(set), price = SetPrice(set);
        if (Level < need) return "Necesitas nivel " + need + " para este conjunto (tienes el " + Level + ").";
        if (Data.Coins < price) return "Te faltan " + (price - Data.Coins) + " monedas para el conjunto.";
        Data.Coins -= price;
        foreach (var i in set.Items) if (!Owns(i.slot, i.option)) Data.Owned.Add(Id(i.slot, i.option));
        Save(); return null;
    }

    // ------------------------------------------------------------ recompensas
    static string Reward(int xp, int coins, string why)
    {
        int before = Level;
        Data.Xp += xp; Data.Coins += coins;
        int after = Level;
        var sb = new System.Text.StringBuilder("+" + xp + " XP · +" + coins + " monedas" + (why.Length > 0 ? " (" + why + ")" : ""));
        if (after > before)
        {
            int bonus = 50 * (after - before); Data.Coins += bonus;
            sb.Append("\n<color=#FFD54A>¡SUBES AL NIVEL ").Append(after).Append("! +").Append(bonus).Append(" monedas</color>");
            var news = Enumerable.Range(before + 1, after - before).SelectMany(UnlocksAt).ToList();
            if (news.Count > 0) sb.Append("\nNuevo en el vestuario: ").Append(string.Join(", ", news.Take(3)));
            MultiverseParty.Toast("¡Nivel " + after + "! Mira el vestuario: hay prendas nuevas");
        }
        return sb.ToString();
    }

    /// <summary>Acabó un minijuego en el que jugabas.</summary>
    public static void OnMinigame(int game, bool won)
    {
        var d = Data;
        d.Minigames++;
        if (game >= 0 && game < d.GamePlays.Length && game < d.GameWins.Length) { d.GamePlays[game]++; if (won) d.GameWins[game]++; }
        int xp = 20, coins = 8; string why = "";
        if (won) { d.RoundWins++; d.Streak++; d.BestStreak = Mathf.Max(d.BestStreak, d.Streak); xp += 40; coins += 20; why = "¡ganaste!"; }
        else d.Streak = 0;
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (d.LastDaily != today) { d.LastDaily = today; d.DailyDays++; coins += 50; why = why.Length > 0 ? why + " + bono diario" : "bono diario"; }
        LastReward = Reward(xp, coins, why);
        Save();
    }

    /// <summary>Acabó la partida (alguien llegó a los puntos). <paramref name="rank"/>: 0 = campeón.</summary>
    public static void OnMatch(int rank, int players)
    {
        var d = Data; d.Matches++;
        int xp = 50, coins = 25; string why = "partida completa";
        if (rank == 0) { d.MatchWins++; xp += 150; coins += 80; why = "¡CAMPEÓN!"; }
        else if (rank <= 2 && players > 3) { d.Podiums++; xp += 60; coins += 30; why = "podio"; }
        LastReward = Reward(xp, coins, why);
        Save();
    }

    public static void CountMessage() { Data.Messages++; Save(); }
    public static void CountReaction() { Data.Reactions++; Save(); }
    public static void CountPush() { Data.Pushes++; if (Data.Pushes % 5 == 0) Save(); }
    public static void CountDance() { Data.Dances++; Save(); }

    // ------------------------------------------------------------ bailes y entradas de campeón (2026-11-21)
    /// <summary>Clip del Fiestero, nombre y logro que lo desbloquea ("" = gratis).</summary>
    public static readonly (string clip, string name, string achievement)[] DanceList =
    {
        ("Dance", "Baile loco", ""), ("Dance_Robot", "El robot", "racha3"), ("Dance_Floss", "Hilo dental", "explorador"),
        ("Dance_Disco", "Fiebre disco", "campeon"), ("Dance_Pollo", "Baile del pollo", "reacciones"),
    };
    public static readonly (string name, string achievement)[] EntranceList =
    {
        ("Confeti", ""), ("Fuegos artificiales", "tricampeon"), ("Arcoíris", "fashion"), ("Lluvia de estrellas", "fiel"), ("Lluvia de oro", "nivel10"),
    };
    public static bool DanceUnlocked(int i) => i >= 0 && i < DanceList.Length && (DanceList[i].achievement == "" || Data.Achievements.Contains(DanceList[i].achievement));
    public static bool EntranceUnlocked(int i) => i >= 0 && i < EntranceList.Length && (EntranceList[i].achievement == "" || Data.Achievements.Contains(EntranceList[i].achievement));
    public static string DanceClip(int i) => DanceList[Mathf.Clamp(i, 0, DanceList.Length - 1)].clip;
}

/// <summary>2026-11-21 · Tu traje (el del vestuario) y cómo se pone en cualquier Fiestero de la partida.</summary>
public static class PartyOutfit
{
    const string IndexKey = "Multiverse_TrajeIdx";
    /// <summary>Código por índices (CharacterLook.Encode) de este equipo: es lo que viaja por la red (cabe en 64 letras).</summary>
    public static string LocalCode
    {
        get => PlayerPrefs.GetString(IndexKey, "");
        set { PlayerPrefs.SetString(IndexKey, value ?? ""); PlayerPrefs.Save(); }
    }

    static GameObject prefab; static bool loaded;
    public static GameObject Prefab { get { if (!loaded) { prefab = Resources.Load<GameObject>("PartyCharacters/Fiestero"); loaded = true; } return prefab; } }

    /// <summary>Lo que viaja por la red: el traje (CharacterLook.Encode) + "|baile,entrada".</summary>
    public static string Compose(CharacterLook look) => look.Encode() + "|" + PartyProfile.Data.Dance + "," + PartyProfile.Data.Entrance;

    static int Extra(string code, int index)
    {
        if (string.IsNullOrEmpty(code)) return 0;
        var parts = code.Split('|'); if (parts.Length < 3) return 0;
        var e = parts[2].Split(','); return index < e.Length && int.TryParse(e[index], out int v) ? v : 0;
    }
    public static int DanceOf(int member) { var p = MultiverseParty.Instance; return p != null && member >= 0 && member < p.Members.Count ? Mathf.Clamp(Extra(p.Members[member].Outfit, 0), 0, PartyProfile.DanceList.Length - 1) : 0; }
    public static int EntranceOf(int member) { var p = MultiverseParty.Instance; return p != null && member >= 0 && member < p.Members.Count ? Mathf.Clamp(Extra(p.Members[member].Outfit, 1), 0, PartyProfile.EntranceList.Length - 1) : 0; }

    /// <summary>
    /// Viste a <paramref name="look"/> como el miembro de la partida: su traje del vestuario, o (bots) uno al azar que es
    /// el mismo en la plaza y en todos los minijuegos, con la ropa del color del bot.
    /// </summary>
    public static bool Apply(CharacterLook look, int member)
    {
        var p = MultiverseParty.Instance;
        if (look == null || p == null || member < 0 || member >= p.Members.Count) return false;
        var m = p.Members[member];
        look.Init();
        if (!string.IsNullOrEmpty(m.Outfit)) { look.Decode(m.Outfit); return true; }
        var saved = UnityEngine.Random.state; UnityEngine.Random.InitState(BotSeed(member, m.Name)); look.Randomize(); UnityEngine.Random.state = saved;
        int ropa = System.Array.IndexOf(CharacterLook.ColorSlots, "Ropa");
        var color = p.ColorOf(member); var opts = CharacterLook.ColorOptions[ropa]; int best = 0; float bd = 9f;
        for (int i = 0; i < opts.Length; i++) { float d = Mathf.Abs(opts[i].r - color.r) + Mathf.Abs(opts[i].g - color.g) + Mathf.Abs(opts[i].b - color.b); if (d < bd) { bd = d; best = i; } }
        look.colorSel[ropa] = best; look.Apply();
        return true;
    }

    static int BotSeed(int member, string name) { int h = 17; foreach (char c in name ?? "") h = h * 31 + c; return 7919 * (member + 3) + h; }

    /// <summary>Miembro de la partida que juega en el hueco <paramref name="slot"/> del minijuego (-1 si no hay partida).</summary>
    public static int MemberForSlot(int slot)
    {
        var p = MultiverseParty.Instance; if (p == null) return -1;
        var r = p.Roster(); return slot >= 0 && slot < r.Count ? r.Members[slot] : -1;
    }

    /// <summary>Fiestero para el hueco de un minijuego (Arena, Zombis, Escape, Código Mortal, Carreras). Null si no hay modelo.</summary>
    public static GameObject SpawnForSlot(Transform parent, float height, int slot, bool centered = false)
    {
        var go = Spawn(parent, height, MemberForSlot(slot), 5003 * (slot + 1));
        if (go != null && centered) { var b = PirateArenaVisuals.BoundsOf(go); go.transform.position += parent.position - b.center; }
        return go;
    }

    public static bool IsToy(GameObject visual) => visual != null && visual.GetComponent<CharacterLook>() != null;

    /// <summary>Crea un Fiestero de juguete con el traje de un miembro (o uno al azar repetible si es un bot).</summary>
    public static GameObject Spawn(Transform parent, float height, int member, int seed)
    {
        if (Prefab == null) return null;
        var go = UnityEngine.Object.Instantiate(Prefab, parent, false); go.name = "Fiestero";
        var b = PirateArenaVisuals.BoundsOf(go); go.transform.localScale *= height / Mathf.Max(.1f, b.size.y);
        b = PirateArenaVisuals.BoundsOf(go); go.transform.position += new Vector3(0, parent.position.y - b.min.y, 0);
        foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
        var anim = go.GetComponentInChildren<Animator>(); if (anim != null) { anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        var look = go.GetComponent<CharacterLook>();
        if (look != null && !Apply(look, member))
        {
            var saved = UnityEngine.Random.state; UnityEngine.Random.InitState(seed); look.Init(); look.Randomize(); UnityEngine.Random.state = saved;
        }
        return go;
    }
}


/// <summary>2026-11-21 · Logros: se comprueban cada vez que se guarda el perfil y dan monedas (y bailes o entradas).</summary>
public static class PartyAchievements
{
    public sealed class Def
    {
        public string Id, Title, Description, Reward; public int Coins, Target; public Func<ProfileData, int> Progress;
    }

    static int Distinct(int[] a) => a.Count(v => v > 0);

    public static readonly Def[] All =
    {
        new Def { Id = "primer_paso", Title = "Primer paso", Description = "Juega tu primer minijuego", Target = 1, Coins = 25, Progress = d => d.Minigames },
        new Def { Id = "primera_victoria", Title = "¡Primera victoria!", Description = "Gana un minijuego", Target = 1, Coins = 50, Progress = d => d.RoundWins },
        new Def { Id = "veterano", Title = "Veterano", Description = "Juega 25 minijuegos", Target = 25, Coins = 100, Progress = d => d.Minigames },
        new Def { Id = "maraton", Title = "Maratón de fiesta", Description = "Juega 100 minijuegos", Target = 100, Coins = 300, Progress = d => d.Minigames },
        new Def { Id = "ganador10", Title = "Ganador nato", Description = "Gana 10 minijuegos", Target = 10, Coins = 150, Progress = d => d.RoundWins },
        new Def { Id = "ganador50", Title = "Leyenda", Description = "Gana 50 minijuegos", Target = 50, Coins = 400, Progress = d => d.RoundWins },
        new Def { Id = "racha3", Title = "En racha", Description = "Gana 3 minijuegos seguidos", Target = 3, Coins = 150, Reward = "baile «El robot»", Progress = d => d.BestStreak },
        new Def { Id = "racha5", Title = "Imparable", Description = "Gana 5 minijuegos seguidos", Target = 5, Coins = 300, Progress = d => d.BestStreak },
        new Def { Id = "especialista", Title = "Especialista", Description = "Gana 5 veces el mismo minijuego", Target = 5, Coins = 150, Progress = d => d.GameWins.Max() },
        new Def { Id = "explorador", Title = "Explorador", Description = "Juega los " + PartyGames.Count + " minijuegos (individuales y en equipo)", Target = PartyGames.Count, Coins = 300, Reward = "baile «Hilo dental»", Progress = d => Distinct(d.GamePlays) },
        new Def { Id = "todoterreno", Title = "Todoterreno", Description = "Gana en 10 minijuegos distintos", Target = 10, Coins = 400, Progress = d => Distinct(d.GameWins) },
        new Def { Id = "campeon", Title = "¡Campeón!", Description = "Gana una partida completa", Target = 1, Coins = 150, Reward = "baile «Fiebre disco»", Progress = d => d.MatchWins },
        new Def { Id = "tricampeon", Title = "Tricampeón", Description = "Gana 5 partidas completas", Target = 5, Coins = 400, Reward = "entrada «Fuegos artificiales»", Progress = d => d.MatchWins },
        new Def { Id = "podio", Title = "Habitual del podio", Description = "Sube al podio 3 veces", Target = 3, Coins = 100, Progress = d => d.Podiums + d.MatchWins },
        new Def { Id = "partidas10", Title = "Fiestero de verdad", Description = "Completa 10 partidas", Target = 10, Coins = 200, Progress = d => d.Matches },
        new Def { Id = "charlatan", Title = "Charlatán", Description = "Envía 20 mensajes en el chat", Target = 20, Coins = 50, Progress = d => d.Messages },
        new Def { Id = "reacciones", Title = "Expresivo", Description = "Envía 50 reacciones", Target = 50, Coins = 75, Reward = "baile «Baile del pollo»", Progress = d => d.Reactions },
        new Def { Id = "empujon", Title = "Empujón amistoso", Description = "Empuja 30 veces en la plaza", Target = 30, Coins = 50, Progress = d => d.Pushes },
        new Def { Id = "bailarin", Title = "Rey de la pista", Description = "Baila 25 veces en la plaza", Target = 25, Coins = 75, Progress = d => d.Dances },
        new Def { Id = "coleccionista", Title = "Coleccionista", Description = "Compra 10 prendas", Target = 10, Coins = 150, Progress = d => d.Owned.Count },
        new Def { Id = "fashion", Title = "Icono de la moda", Description = "Compra 25 prendas", Target = 25, Coins = 400, Reward = "entrada «Arcoíris»", Progress = d => d.Owned.Count },
        new Def { Id = "constante", Title = "Constante", Description = "Juega 3 días distintos", Target = 3, Coins = 100, Progress = d => d.DailyDays },
        new Def { Id = "fiel", Title = "Fiel a la fiesta", Description = "Juega 7 días distintos", Target = 7, Coins = 250, Reward = "entrada «Lluvia de estrellas»", Progress = d => d.DailyDays },
        new Def { Id = "nivel5", Title = "Nivel 5", Description = "Llega al nivel 5", Target = 5, Coins = 100, Progress = d => PartyProfile.Level },
        new Def { Id = "nivel10", Title = "Nivel 10", Description = "Llega al nivel 10", Target = 10, Coins = 300, Reward = "entrada «Lluvia de oro»", Progress = d => PartyProfile.Level },
        // 2026-11-29 · individuales, en equipo y vestuario (con los 41 minijuegos y los conjuntos)
        new Def { Id = "trotamundos", Title = "Trotamundos", Description = "Juega " + Mathf.Min(20, PartyGames.Count) + " minijuegos distintos", Target = Mathf.Min(20, PartyGames.Count), Coins = 150, Progress = d => Distinct(d.GamePlays) },
        new Def { Id = "todoterreno25", Title = "Todoterreno total", Description = "Gana en 25 minijuegos distintos", Target = 25, Coins = 600, Progress = d => Distinct(d.GameWins) },
        new Def { Id = "equipo1", Title = "Juego en equipo", Description = "Juega 5 minijuegos en equipo", Target = 5, Coins = 75, Progress = d => d.TeamGames },
        new Def { Id = "equipo10", Title = "Gran equipo", Description = "Gana 10 minijuegos en equipo", Target = 10, Coins = 250, Progress = d => d.TeamWins },
        new Def { Id = "equipo30", Title = "Capitán", Description = "Gana 30 minijuegos en equipo", Target = 30, Coins = 500, Progress = d => d.TeamWins },
        new Def { Id = "mvp5", Title = "Estrella del equipo", Description = "Sé el mejor de tu equipo 5 veces", Target = 5, Coins = 200, Progress = d => d.TeamMvp },
        new Def { Id = "conjunto1", Title = "Bien conjuntado", Description = "Completa un conjunto del vestuario", Target = 1, Coins = 150, Progress = d => PartyProfile.SetsOwned },
        new Def { Id = "conjunto5", Title = "Armario temático", Description = "Completa 5 conjuntos del vestuario", Target = 5, Coins = 500, Progress = d => PartyProfile.SetsOwned },
        new Def { Id = "coleccion50", Title = "Armario infinito", Description = "Compra 50 prendas", Target = 50, Coins = 700, Progress = d => d.Owned.Count },
    };

    public static int DoneCount => All.Count(a => PartyProfile.Data.Achievements.Contains(a.Id));
    public static int Progress(Def a) { try { return Mathf.Min(a.Target, a.Progress(PartyProfile.Data)); } catch (Exception) { return 0; } }
    static bool checking;

    /// <summary>Da los logros recién cumplidos (monedas + aviso). Lo llama PartyProfile.Save.</summary>
    public static void Check()
    {
        if (checking) return; checking = true;
        try
        {
            var d = PartyProfile.Data;
            foreach (var a in All)
            {
                if (d.Achievements.Contains(a.Id) || Progress(a) < a.Target) continue;
                d.Achievements.Add(a.Id); d.Coins += a.Coins;
                string msg = "¡LOGRO: " + a.Title + "! +" + a.Coins + " monedas" + (a.Reward != null ? " · " + a.Reward : "");
                MultiverseParty.Toast(msg); Unlocked?.Invoke(a);
                PartyProfile.LastReward += (PartyProfile.LastReward.Length > 0 ? "\n" : "") + "<color=#7CFC7C>" + msg + "</color>";
            }
        }
        finally { checking = false; }
    }

    public static event Action<Def> Unlocked;
}


/// <summary>
/// 2026-11-29 · Conjuntos temáticos del vestuario: prendas que combinan (y un color de ropa). Se prueban de golpe y lo
/// que falta se compra junto con un 25 % de descuento (PartyProfile.BuySet).
/// </summary>
public static class PartyOutfitSets
{
    public sealed class Set { public string Name; public (string slot, string option)[] Items; public int Ropa = -1, Ropa2 = -1; }
    static Set S(string name, int ropa, int ropa2, params string[] ids) =>
        new Set { Name = name, Ropa = ropa, Ropa2 = ropa2, Items = ids.Select(id => (id.Substring(0, id.IndexOf('_')), id.Substring(id.IndexOf('_') + 1))).ToArray() };

    // Colores de «Ropa» (CharacterLook.ColorOptions[2]): 0 azul, 1 rojo, 2 verde, 3 morado, 4 naranja, 5 negro, 6 blanco, 7 turquesa.
    public static readonly Set[] All =
    {
        S("Bombero", 1, 5, "Cabeza_Bombero", "Torso_Peto", "Cintura_Herramientas", "Pies_BotasAgua", "Mano_Martillo"),
        S("Ninja", 5, 1, "Torso_Ninja", "Cara_Antifaz", "Piernas_Pantalon", "Pies_Zapatillas", "Mano_Espada"),
        S("Caballero", 0, 5, "Cabeza_Vikingo", "Torso_Armadura", "Espalda_Escudo", "Mano_Espada", "Pies_Botas"),
        S("Científico loco", 6, 2, "Pelo_Pinchos", "Cara_Redondas", "Torso_Bata", "Cintura_Herramientas", "Pies_Zapatillas"),
        S("Futbolista", 1, 0, "Pelo_Cresta", "Torso_Futbol", "Piernas_Corto", "Pies_Zapatillas"),
        S("Surfero", 7, 0, "Cara_GafasSol", "Torso_Hawaiana", "Piernas_Corto", "Pies_Chanclas", "Espalda_Tabla"),
        S("Pirata", 5, 3, "Cabeza_Pirata", "Cara_Barba", "Torso_Chaleco", "Pies_Botas", "Mano_Pescado"),
        S("Mago", 3, 0, "Cabeza_Mago", "Cara_Barba", "Torso_Traje", "Espalda_Capa", "Mano_Varita"),
        S("Hada", 7, 5, "Pelo_Trenzas", "Cabeza_Halo", "Cintura_Tutu", "Espalda_Mariposa", "Mano_Varita"),
        S("Diablillo", 1, 5, "Cabeza_Cuernos", "Cara_Antifaz", "Torso_Traje", "Espalda_Capa"),
        S("Navidad", 1, 5, "Cabeza_Navidad", "Cara_Barba", "Torso_Sudadera", "Pies_Botas", "Espalda_Mochila"),
        S("Rockero", 5, 1, "Pelo_Pinchos", "Cara_GafasSol", "Torso_Chaleco", "Espalda_Guitarra", "Mano_Microfono"),
        S("Deportista", 2, 6, "Cabeza_Gorra", "Torso_Sudadera", "Piernas_Chandal", "Pies_Zapatillas", "Mano_Raqueta"),
        S("Pijama", 0, 6, "Pelo_Rizos", "Cabeza_Gorro", "Torso_Sudadera", "Pies_Pantuflas", "Mano_Helado"),
        S("Chef", 6, 1, "Cabeza_Chef", "Cara_Bigote", "Torso_Peto", "Mano_Pizza", "Pies_Zapatillas"),
        S("Superhéroe", 1, 0, "Cara_Antifaz", "Torso_Heroe", "Espalda_Capa", "Pies_Botas"),
    };

    /// <summary>Pone el conjunto en el personaje (las prendas y, si tiene, los colores de ropa). No compra nada.</summary>
    public static void Wear(CharacterLook look, Set set)
    {
        foreach (var (slot, option) in set.Items) look.Set(slot, option);
        if (set.Ropa >= 0) look.colorSel[2] = Mathf.Clamp(set.Ropa, 0, CharacterLook.ColorOptions[2].Length - 1);
        if (set.Ropa2 >= 0) look.colorSel[3] = Mathf.Clamp(set.Ropa2, 0, CharacterLook.ColorOptions[3].Length - 1);
        look.Apply();
    }
}
