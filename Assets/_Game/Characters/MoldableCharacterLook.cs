using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Sistema modular de disfraces, moldeado 3D en vivo (BlendShapes + proporciones) y telas procedurales
/// para los nuevos personajes de prueba en ProbadorDeAssets.
/// Las piezas hijas siguen el formato Categoria_Opcion (p. ej. Torso_Tunica, Cabeza_Mago); Cuerpo_* siempre visible.
/// </summary>
public class MoldableCharacterLook : MonoBehaviour
{
    public static readonly string[] Slots =
    {
        "Cabeza", "Cara", "Torso", "Hombreras", "Cintura", "Piernas", "Calzado", "Espalda", "Mano"
    };
    public static readonly string[] SlotNames =
    {
        "Cabeza", "Cara", "Torso", "Hombreras", "Cintura", "Piernas", "Calzado", "Espalda", "En la mano"
    };
    static readonly bool[] Optional = { true, true, false, true, true, false, false, true, true };

    public static readonly string[] PatternNames =
    {
        "Liso", "Degradado", "Rayas H", "Rayas V", "Cuadros", "Lunares", "Escamas", "Galaxia"
    };

    public static readonly string[] ColorSlots =
    {
        "Base / Piel", "Pelo / Visor", "Ropa 1", "Ropa 2", "Detalle", "Calzado"
    };

    public static readonly Color[][] ColorOptions =
    {
        // Base / Piel
        new[]
        {
            C(.98f, .79f, .64f), C(.88f, .65f, .48f), C(.66f, .44f, .30f), C(.44f, .28f, .20f),
            C(.54f, .82f, .52f), C(.48f, .74f, .96f), C(.86f, .58f, .92f), C(.74f, .79f, .86f), C(.94f, .82f, .42f)
        },
        // Pelo / Visor
        new[]
        {
            C(.34f, .21f, .14f), C(.14f, .12f, .14f), C(.96f, .78f, .32f), C(.86f, .35f, .18f),
            C(.92f, .94f, .98f), C(.24f, .76f, .98f), C(.95f, .36f, .68f), C(.36f, .86f, .46f)
        },
        // Ropa 1
        new[]
        {
            C(.22f, .54f, .90f), C(.88f, .26f, .26f), C(.26f, .74f, .42f), C(.58f, .34f, .86f),
            C(.96f, .62f, .18f), C(.18f, .22f, .30f), C(.94f, .94f, .96f), C(.18f, .76f, .78f), C(.88f, .28f, .58f)
        },
        // Ropa 2
        new[]
        {
            C(.92f, .86f, .70f), C(.26f, .30f, .42f), C(.34f, .28f, .24f), C(.58f, .22f, .24f),
            C(.32f, .52f, .34f), C(.86f, .88f, .92f), C(.96f, .76f, .26f), C(.22f, .22f, .26f)
        },
        // Detalle
        new[]
        {
            C(.96f, .34f, .24f), C(.98f, .78f, .24f), C(.28f, .78f, .98f), C(.68f, .38f, .90f),
            C(.38f, .88f, .48f), C(.96f, .46f, .74f), C(.96f, .96f, .98f), C(.20f, .20f, .24f)
        },
        // Calzado
        new[]
        {
            C(.40f, .25f, .16f), C(.16f, .16f, .20f), C(.68f, .20f, .22f), C(.24f, .34f, .62f),
            C(.90f, .88f, .84f), C(.72f, .76f, .82f), C(.94f, .68f, .22f)
        },
    };

    static readonly string[] Cells =
    {
        "skin", "skin_shade", "dark", "white",
        "hair", "primary", "secondary", "accent",
        "leather", "metal", "metal_dark", "wood",
        "gold", "boots", "cheek", "magic"
    };

    static readonly Dictionary<string, Color> Fixed = new()
    {
        ["dark"] = C(.14f, .12f, .15f),
        ["white"] = C(.97f, .96f, .94f),
        ["leather"] = C(.54f, .33f, .19f),
        ["metal"] = C(.74f, .79f, .86f),
        ["metal_dark"] = C(.34f, .38f, .45f),
        ["wood"] = C(.60f, .40f, .24f),
        ["gold"] = C(.98f, .78f, .24f),
        ["cheek"] = C(.98f, .54f, .54f),
        ["magic"] = C(.36f, .94f, 1.0f),
    };

    [Serializable]
    public struct MoldState
    {
        [Range(0.75f, 1.30f)] public float estatura;
        [Range(0.75f, 1.45f)] public float tamanoCabeza;
        [Range(0f, 100f)] public float fornido;
        [Range(-60f, 120f)] public float holgura;     // negativo = ceñido, positivo = oversize
        [Range(0f, 120f)] public float largoPrenda;
        [Range(0f, 120f)] public float vuelo;
        [Range(0f, 120f)] public float hombreras;
        [Range(0f, 120f)] public float cuello;
        [Range(0f, 120f)] public float largoCapa;
        [Range(0f, 120f)] public float volumenAcc;
        [Range(0.70f, 1.45f)] public float escalaSombrero;

        public static MoldState Default => new()
        {
            estatura = 1f,
            tamanoCabeza = 1f,
            fornido = 0f,
            holgura = 0f,
            largoPrenda = 0f,
            vuelo = 0f,
            hombreras = 0f,
            cuello = 0f,
            largoCapa = 25f,
            volumenAcc = 0f,
            escalaSombrero = 1f
        };
    }

    public sealed class CostumePreset
    {
        public string Name;
        public Dictionary<string, string> Pieces;
        public MoldState Mold;
        public int Pattern;
        public float Smoothness;
        public float Metallic;
        public int[] Colors;
    }

    public static readonly CostumePreset[] Presets =
    {
        new CostumePreset
        {
            Name = "Casual",
            Pieces = new() { ["Cabeza"] = "Gorra", ["Cara"] = "Ninguno", ["Torso"] = "Sudadera", ["Hombreras"] = "Ninguno", ["Cintura"] = "Ninguno", ["Piernas"] = "Pantalon", ["Calzado"] = "Zapatillas", ["Espalda"] = "Mochila", ["Mano"] = "Ninguno" },
            Mold = new MoldState { estatura = 1f, tamanoCabeza = 1f, fornido = 0f, holgura = 20f, largoPrenda = 10f, vuelo = 0f, hombreras = 0f, cuello = 15f, largoCapa = 0f, volumenAcc = 10f, escalaSombrero = 1f },
            Pattern = 1, Smoothness = 0.16f, Metallic = 0f,
            Colors = new[] { 0, 0, 0, 1, 0, 4 }
        },
        new CostumePreset
        {
            Name = "Caballero",
            Pieces = new() { ["Cabeza"] = "Yelmo", ["Cara"] = "Ninguno", ["Torso"] = "Armadura", ["Hombreras"] = "Placas", ["Cintura"] = "CinturonHeroe", ["Piernas"] = "Grebas", ["Calzado"] = "BotasHierro", ["Espalda"] = "Capa", ["Mano"] = "Espada" },
            Mold = new MoldState { estatura = 1.05f, tamanoCabeza = 0.95f, fornido = 55f, holgura = 30f, largoPrenda = 15f, vuelo = 25f, hombreras = 90f, cuello = 35f, largoCapa = 85f, volumenAcc = 45f, escalaSombrero = 1.05f },
            Pattern = 6, Smoothness = 0.72f, Metallic = 0.65f,
            Colors = new[] { 0, 1, 5, 2, 1, 5 }
        },
        new CostumePreset
        {
            Name = "Mago Arcano",
            Pieces = new() { ["Cabeza"] = "Mago", ["Cara"] = "Barba", ["Torso"] = "Tunica", ["Hombreras"] = "Bufanda", ["Cintura"] = "Cinturon", ["Piernas"] = "Pantalon", ["Calzado"] = "Botas", ["Espalda"] = "Capa", ["Mano"] = "Varita" },
            Mold = new MoldState { estatura = 1f, tamanoCabeza = 1f, fornido = 0f, holgura = 45f, largoPrenda = 100f, vuelo = 95f, hombreras = 25f, cuello = 90f, largoCapa = 95f, volumenAcc = 25f, escalaSombrero = 1.22f },
            Pattern = 7, Smoothness = 0.25f, Metallic = 0.1f,
            Colors = new[] { 1, 4, 3, 1, 1, 0 }
        },
        new CostumePreset
        {
            Name = "Pirata",
            Pieces = new() { ["Cabeza"] = "Pirata", ["Cara"] = "Parche", ["Torso"] = "Chaqueta", ["Hombreras"] = "Charreteras", ["Cintura"] = "Cinturon", ["Piernas"] = "Bermudas", ["Calzado"] = "Botas", ["Espalda"] = "Ninguno", ["Mano"] = "Espada" },
            Mold = new MoldState { estatura = 1f, tamanoCabeza = 1f, fornido = 25f, holgura = 25f, largoPrenda = 85f, vuelo = 70f, hombreras = 70f, cuello = 65f, largoCapa = 20f, volumenAcc = 35f, escalaSombrero = 1.15f },
            Pattern = 2, Smoothness = 0.24f, Metallic = 0.08f,
            Colors = new[] { 1, 1, 1, 2, 1, 0 }
        },
        new CostumePreset
        {
            Name = "Astronauta",
            Pieces = new() { ["Cabeza"] = "Astronauta", ["Cara"] = "VisorCyber", ["Torso"] = "TrajeEspacial", ["Hombreras"] = "Acolchadas", ["Cintura"] = "CinturonHeroe", ["Piernas"] = "Pantalon", ["Calzado"] = "BotasHierro", ["Espalda"] = "Jetpack", ["Mano"] = "Laser" },
            Mold = new MoldState { estatura = 1f, tamanoCabeza = 1.05f, fornido = 35f, holgura = 75f, largoPrenda = 0f, vuelo = 10f, hombreras = 70f, cuello = 85f, largoCapa = 0f, volumenAcc = 60f, escalaSombrero = 1.12f },
            Pattern = 0, Smoothness = 0.55f, Metallic = 0.25f,
            Colors = new[] { 0, 5, 6, 1, 2, 4 }
        },
        new CostumePreset
        {
            Name = "Ninja",
            Pieces = new() { ["Cabeza"] = "Ninja", ["Cara"] = "Antifaz", ["Torso"] = "Heroe", ["Hombreras"] = "Bufanda", ["Cintura"] = "Cinturon", ["Piernas"] = "Mallas", ["Calzado"] = "Botas", ["Espalda"] = "Katana", ["Mano"] = "Ninguno" },
            Mold = new MoldState { estatura = 1.02f, tamanoCabeza = 0.96f, fornido = 15f, holgura = -45f, largoPrenda = 0f, vuelo = 0f, hombreras = 20f, cuello = 75f, largoCapa = 0f, volumenAcc = 0f, escalaSombrero = 1f },
            Pattern = 1, Smoothness = 0.2f, Metallic = 0.05f,
            Colors = new[] { 0, 1, 5, 7, 0, 1 }
        },
        new CostumePreset
        {
            Name = "Chef Estrella",
            Pieces = new() { ["Cabeza"] = "Chef", ["Cara"] = "Bigote", ["Torso"] = "ChalecoChef", ["Hombreras"] = "Ninguno", ["Cintura"] = "Delantal", ["Piernas"] = "Pantalon", ["Calzado"] = "Zapatillas", ["Espalda"] = "Ninguno", ["Mano"] = "Sarten" },
            Mold = new MoldState { estatura = 1f, tamanoCabeza = 1.04f, fornido = 30f, holgura = 20f, largoPrenda = 65f, vuelo = 30f, hombreras = 0f, cuello = 45f, largoCapa = 0f, volumenAcc = 20f, escalaSombrero = 1.15f },
            Pattern = 4, Smoothness = 0.14f, Metallic = 0f,
            Colors = new[] { 0, 0, 6, 7, 0, 1 }
        },
        new CostumePreset
        {
            Name = "Superhéroe",
            Pieces = new() { ["Cabeza"] = "Ninguno", ["Cara"] = "Antifaz", ["Torso"] = "Heroe", ["Hombreras"] = "Acolchadas", ["Cintura"] = "CinturonHeroe", ["Piernas"] = "Mallas", ["Calzado"] = "Botas", ["Espalda"] = "Capa", ["Mano"] = "Ninguno" },
            Mold = new MoldState { estatura = 1.06f, tamanoCabeza = 0.96f, fornido = 75f, holgura = -35f, largoPrenda = 0f, vuelo = 40f, hombreras = 80f, cuello = 60f, largoCapa = 100f, volumenAcc = 30f, escalaSombrero = 1f },
            Pattern = 1, Smoothness = 0.42f, Metallic = 0.15f,
            Colors = new[] { 0, 1, 1, 0, 1, 2 }
        },
        new CostumePreset
        {
            Name = "Bailarín Pop",
            Pieces = new() { ["Cabeza"] = "Orejas", ["Cara"] = "GafasSol", ["Torso"] = "Chaqueta", ["Hombreras"] = "Puas", ["Cintura"] = "Tutu", ["Piernas"] = "Mallas", ["Calzado"] = "Pantuflas", ["Espalda"] = "Alas", ["Mano"] = "Microfono" },
            Mold = new MoldState { estatura = 1f, tamanoCabeza = 1.05f, fornido = 0f, holgura = 35f, largoPrenda = 10f, vuelo = 100f, hombreras = 60f, cuello = 50f, largoCapa = 50f, volumenAcc = 55f, escalaSombrero = 1.18f },
            Pattern = 5, Smoothness = 0.38f, Metallic = 0.2f,
            Colors = new[] { 0, 6, 8, 5, 2, 6 }
        },
        new CostumePreset
        {
            Name = "Rey Fiesta",
            Pieces = new() { ["Cabeza"] = "Corona", ["Cara"] = "GafasRedondas", ["Torso"] = "TrajeElegante", ["Hombreras"] = "Charreteras", ["Cintura"] = "Flotador", ["Piernas"] = "Pantalon", ["Calzado"] = "Botas", ["Espalda"] = "Capa", ["Mano"] = "Martillo" },
            Mold = new MoldState { estatura = 1.04f, tamanoCabeza = 1.08f, fornido = 40f, holgura = 30f, largoPrenda = 40f, vuelo = 50f, hombreras = 85f, cuello = 70f, largoCapa = 95f, volumenAcc = 50f, escalaSombrero = 1.25f },
            Pattern = 3, Smoothness = 0.32f, Metallic = 0.25f,
            Colors = new[] { 1, 2, 3, 6, 1, 6 }
        },
    };

    public string archetype = "Estilizado";
    public int[] sel = new int[Slots.Length];
    public int[] colorSel = { 0, 0, 0, 0, 0, 0 };
    public int pattern;
    [Range(0f, 1f)] public float smoothness = 0.2f;
    [Range(0f, 1f)] public float metallic = 0f;
    public MoldState mold = MoldState.Default;
    public int presetIndex = 0;

    readonly Dictionary<string, List<GameObject>> options = new();
    readonly List<SkinnedMeshRenderer> bodyRenderers = new();
    readonly List<SkinnedMeshRenderer> clothRenderers = new();
    Transform headBone, hatHolder;
    Transform rootBone;
    Vector3 baseRootPos;
    Texture2D atlas;
    Material matBody, matCloth;
    bool ready;

    static Color C(float r, float g, float b) => new(r, g, b, 1f);

    void Awake() => Init();

    public void Init()
    {
        if (ready) return;
        ready = true;

        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string n = r.gameObject.name;
            int u = n.IndexOf('_');
            if (u < 0) continue;
            string slot = n[..u];
            if (!options.TryGetValue(slot, out var list)) options[slot] = list = new List<GameObject>();
            list.Add(r.gameObject);
            if (slot == "Cuerpo") bodyRenderers.Add(r);
            else clothRenderers.Add(r);
        }
        foreach (var l in options.Values) l.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        rootBone = FindBone("Armature") ?? transform;
        headBone = FindBone("Head");
        baseRootPos = rootBone.localPosition;

        atlas = new Texture2D(512, 512, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "MoldableAtlas"
        };

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        matBody = new Material(shader) { name = "MoldBody" };
        matBody.SetFloat("_Smoothness", 0.16f);
        matBody.SetFloat("_Metallic", 0f);

        matCloth = new Material(shader) { name = "MoldCloth" };
        matCloth.SetFloat("_Smoothness", smoothness);
        matCloth.SetFloat("_Metallic", metallic);

        foreach (var r in bodyRenderers) r.sharedMaterial = matBody;
        foreach (var r in clothRenderers) r.sharedMaterial = matCloth;

        // Selección inicial limpia si todavía no se ha asignado ninguna prenda
        if (sel.All(v => v == 0))
        {
            ApplyPreset(0);
            return;
        }
        Apply();
    }

    Transform FindBone(string boneName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == boneName) return t;
        return null;
    }

    public List<string> Options(int slot)
    {
        var list = new List<string>();
        if (Optional[slot]) list.Add("Ninguno");
        if (options.TryGetValue(Slots[slot], out var gos))
            list.AddRange(gos.Select(g => g.name[(Slots[slot].Length + 1)..]));
        return list;
    }

    public string Current(int slot)
    {
        var o = Options(slot);
        return o.Count == 0 ? "-" : o[Mathf.Clamp(sel[slot], 0, o.Count - 1)];
    }

    public Color CurrentColor(int c) => ColorOptions[c][Mathf.Clamp(colorSel[c], 0, ColorOptions[c].Length - 1)];
    public string CurrentPatternName => PatternNames[Mathf.Clamp(pattern, 0, PatternNames.Length - 1)];
    public string CurrentPresetName => Presets[Mathf.Clamp(presetIndex, 0, Presets.Length - 1)].Name;

    public bool Set(string slot, string option)
    {
        Init();
        int s = Array.IndexOf(Slots, slot);
        if (s < 0) return false;
        int i = Options(s).IndexOf(option);
        if (i < 0) return false;
        sel[s] = i;
        Apply();
        return true;
    }

    public void Step(int slot, int dir)
    {
        Init();
        int n = Options(slot).Count;
        if (n == 0) return;
        sel[slot] = ((sel[slot] + dir) % n + n) % n;
        Apply();
    }

    public void StepColor(int c, int dir)
    {
        Init();
        int n = ColorOptions[c].Length;
        colorSel[c] = ((colorSel[c] + dir) % n + n) % n;
        Apply();
    }

    public void StepPattern(int dir)
    {
        Init();
        int n = PatternNames.Length;
        pattern = ((pattern + dir) % n + n) % n;
        Apply();
    }

    public void StepPreset(int dir)
    {
        Init();
        int n = Presets.Length;
        ApplyPreset(((presetIndex + dir) % n + n) % n);
    }

    public void ApplyPreset(int idx)
    {
        Init();
        presetIndex = Mathf.Clamp(idx, 0, Presets.Length - 1);
        var p = Presets[presetIndex];
        for (int s = 0; s < Slots.Length; s++)
        {
            var opts = Options(s);
            if (p.Pieces.TryGetValue(Slots[s], out string want))
            {
                int found = opts.IndexOf(want);
                if (found >= 0) sel[s] = found;
            }
        }
        mold = p.Mold;
        pattern = p.Pattern;
        smoothness = p.Smoothness;
        metallic = p.Metallic;
        for (int i = 0; i < colorSel.Length && i < p.Colors.Length; i++)
            colorSel[i] = Mathf.Clamp(p.Colors[i], 0, ColorOptions[i].Length - 1);
        Apply();
    }

    public void ResetMold()
    {
        Init();
        mold = MoldState.Default;
        smoothness = 0.2f;
        metallic = 0f;
        Apply();
    }

    public void Randomize()
    {
        Init();
        for (int s = 0; s < Slots.Length; s++)
        {
            int n = Options(s).Count;
            sel[s] = n == 0 ? 0 : UnityEngine.Random.Range(0, n);
        }
        if (UnityEngine.Random.value < 0.4f) sel[1] = 0; // Cara a veces libre
        if (UnityEngine.Random.value < 0.4f) sel[3] = 0; // Hombreras opcionales
        if (UnityEngine.Random.value < 0.35f) sel[4] = 0; // Cintura opcional
        for (int c = 0; c < ColorSlots.Length; c++)
            colorSel[c] = UnityEngine.Random.Range(0, ColorOptions[c].Length);
        pattern = UnityEngine.Random.Range(0, PatternNames.Length);
        smoothness = UnityEngine.Random.Range(0.12f, 0.72f);
        metallic = UnityEngine.Random.value < 0.25f ? UnityEngine.Random.Range(0.35f, 0.75f) : 0f;

        mold = new MoldState
        {
            estatura = UnityEngine.Random.Range(0.88f, 1.16f),
            tamanoCabeza = UnityEngine.Random.Range(0.86f, 1.24f),
            fornido = UnityEngine.Random.Range(0f, 80f),
            holgura = UnityEngine.Random.Range(-35f, 85f),
            largoPrenda = UnityEngine.Random.Range(0f, 100f),
            vuelo = UnityEngine.Random.Range(0f, 100f),
            hombreras = UnityEngine.Random.Range(0f, 95f),
            cuello = UnityEngine.Random.Range(0f, 90f),
            largoCapa = UnityEngine.Random.Range(0f, 100f),
            volumenAcc = UnityEngine.Random.Range(0f, 75f),
            escalaSombrero = UnityEngine.Random.Range(0.85f, 1.30f),
        };
        Apply();
    }

    public void Apply()
    {
        Init();
        foreach (var kv in options)
        {
            int s = Array.IndexOf(Slots, kv.Key);
            if (s < 0)
            {
                foreach (var g in kv.Value) g.SetActive(true);
                continue;
            }
            string want = Current(s);
            foreach (var g in kv.Value)
                g.SetActive(g.name == kv.Key + "_" + want);
        }
        ApplyMold();
        PaintAtlas();
    }

    public void ApplyMold()
    {
        if (!ready) return;

        // Proporciones seguras (escala uniforme en raíz y cabeza para evitar deformaciones en animación)
        if (rootBone != null)
        {
            float h = Mathf.Clamp(mold.estatura, 0.75f, 1.30f);
            rootBone.localScale = Vector3.one * h;
            rootBone.localPosition = baseRootPos;
        }
        if (headBone != null)
        {
            float hs = Mathf.Clamp(mold.tamanoCabeza, 0.75f, 1.45f);
            headBone.localScale = Vector3.one * hs;
        }

        // Pesos BlendShape sobre cuerpo y ropa activa
        float tightW = mold.holgura < 0f ? Mathf.Clamp(-mold.holgura * (100f / 60f), 0f, 100f) : 0f;
        float looseW = mold.holgura > 0f ? Mathf.Clamp(mold.holgura, 0f, 120f) : 0f;

        foreach (var r in bodyRenderers) ApplyBlendShapes(r, tightW, looseW, isHat: false);
        foreach (var r in clothRenderers)
        {
            if (!r.gameObject.activeSelf) continue;
            bool isHat = r.gameObject.name.StartsWith("Cabeza_");
            ApplyBlendShapes(r, tightW, looseW, isHat);
        }

        if (matCloth != null)
        {
            matCloth.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            matCloth.SetFloat("_Metallic", Mathf.Clamp01(metallic));
        }
    }

    void ApplyBlendShapes(SkinnedMeshRenderer r, float tightW, float looseW, bool isHat)
    {
        var mesh = r.sharedMesh;
        if (mesh == null || mesh.blendShapeCount == 0) return;

        SetShape(r, mesh, "Fornido", Mathf.Clamp(mold.fornido, 0f, 100f));
        SetShape(r, mesh, "Cenido", tightW);
        SetShape(r, mesh, "Ancho", looseW);
        SetShape(r, mesh, "Largo", Mathf.Clamp(mold.largoPrenda, 0f, 120f));
        SetShape(r, mesh, "Vuelo", Mathf.Clamp(mold.vuelo, 0f, 120f));
        SetShape(r, mesh, "Hombreras", Mathf.Clamp(mold.hombreras, 0f, 120f));
        SetShape(r, mesh, "Cuello", Mathf.Clamp(mold.cuello, 0f, 120f));
        SetShape(r, mesh, "CapaLarga", Mathf.Clamp(mold.largoCapa, 0f, 120f));

        float vol = Mathf.Clamp(mold.volumenAcc, 0f, 120f);
        if (isHat)
        {
            // Escala sombrero combina slider de tamaño de sombrero + volumen general
            float hatShape = Mathf.Clamp((mold.escalaSombrero - 1f) * 220f + vol * 0.25f, -60f, 130f);
            SetShape(r, mesh, "Volumen", hatShape);
        }
        else
        {
            SetShape(r, mesh, "Volumen", vol);
        }
    }

    static void SetShape(SkinnedMeshRenderer r, Mesh m, string name, float w)
    {
        int idx = m.GetBlendShapeIndex(name);
        if (idx >= 0) r.SetBlendShapeWeight(idx, w);
    }

    void PaintAtlas()
    {
        var col = new Dictionary<string, Color>(Fixed);
        col["skin"] = CurrentColor(0);
        col["hair"] = CurrentColor(1);
        col["primary"] = CurrentColor(2);
        col["secondary"] = CurrentColor(3);
        col["accent"] = CurrentColor(4);
        col["boots"] = CurrentColor(5);

        var sk = col["skin"];
        col["skin_shade"] = new Color(sk.r * 0.85f, sk.g * 0.72f, sk.b * 0.72f, 1f);

        const int Size = 512;
        const int CellSize = 128;
        var px = new Color32[Size * Size];
        Color p1 = col["primary"];
        Color p2 = col["secondary"];
        Color acc = col["accent"];

        for (int i = 0; i < Cells.Length; i++)
        {
            string cellName = Cells[i];
            Color b = col[cellName];
            int cx = (i % 4) * CellSize;
            int cy = (i / 4) * CellSize;
            bool patterned = cellName == "primary" || cellName == "secondary";
            Color alt = cellName == "primary" ? Color.Lerp(p2, acc, 0.35f) : Color.Lerp(p1, acc, 0.25f);

            for (int y = 0; y < CellSize; y++)
            {
                float v = y / (float)(CellSize - 1);
                float shade = 0.80f + 0.30f * v;
                for (int x = 0; x < CellSize; x++)
                {
                    float u = x / (float)(CellSize - 1);
                    Color baseCol = patterned ? PatternColor(pattern, b, alt, acc, u, v) : b;
                    Color32 c = new Color(
                        Mathf.Clamp01(baseCol.r * shade),
                        Mathf.Clamp01(baseCol.g * shade),
                        Mathf.Clamp01(baseCol.b * shade),
                        1f);
                    px[(cy + y) * Size + cx + x] = c;
                }
            }
        }

        atlas.SetPixels32(px);
        atlas.Apply(false);
        matBody.SetTexture("_BaseMap", atlas);
        matBody.mainTexture = atlas;
        matCloth.SetTexture("_BaseMap", atlas);
        matCloth.mainTexture = atlas;
    }

    static Color PatternColor(int pat, Color main, Color alt, Color acc, float u, float v)
    {
        switch (pat)
        {
            case 1: // Degradado
                return Color.Lerp(main * 0.78f, Color.Lerp(main, alt, 0.55f), v);
            case 2: // Rayas H
                return ((int)(v * 8f) % 2 == 0) ? main : Color.Lerp(main, alt, 0.72f);
            case 3: // Rayas V
                return ((int)(u * 8f) % 2 == 0) ? main : Color.Lerp(main, alt, 0.72f);
            case 4: // Cuadros
            {
                int gx = (int)(u * 6f);
                int gy = (int)(v * 6f);
                bool a = (gx + gy) % 2 == 0;
                return a ? main : Color.Lerp(main, alt, 0.65f);
            }
            case 5: // Lunares
            {
                float fu = (u * 4f) % 1f - 0.5f;
                float fv = (v * 4f) % 1f - 0.5f;
                return (fu * fu + fv * fv < 0.085f) ? acc : main;
            }
            case 6: // Escamas / Hex
            {
                float row = v * 6f;
                int ri = Mathf.FloorToInt(row);
                float fu = ((u * 5f + (ri % 2 == 0 ? 0f : 0.5f)) % 1f) - 0.5f;
                float fv = (row % 1f) - 0.5f;
                float d = Mathf.Sqrt(fu * fu + fv * fv);
                return d > 0.42f ? main * 0.72f : Color.Lerp(main, alt, 0.25f * (1f - d));
            }
            case 7: // Galaxia / Estrellas
            {
                Color bg = Color.Lerp(main * 0.55f, alt * 0.65f, 0.5f + 0.5f * Mathf.Sin(u * 6.28f + v * 4f));
                float sx = Mathf.Abs(((u * 5f) % 1f) - 0.5f);
                float sy = Mathf.Abs(((v * 5f) % 1f) - 0.5f);
                bool star = (sx < 0.06f && sy < 0.22f) || (sy < 0.06f && sx < 0.22f);
                return star ? Color.Lerp(acc, Color.white, 0.55f) : bg;
            }
            default: // Liso
                return main;
        }
    }

    void OnDestroy()
    {
        if (atlas != null) Destroy(atlas);
        if (matBody != null) Destroy(matBody);
        if (matCloth != null) Destroy(matCloth);
    }
}
