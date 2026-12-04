#if UNITY_EDITOR
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 2026-11-21 · Perfil y vestuario: el Fiestero de juguete se copia a Resources para que el menú y la plaza
/// lo carguen en tiempo de ejecución (Resources/PartyCharacters/Fiestero).
/// </summary>
public static class PerfilSetup
{
    const string Source = "Assets/_Game/ToyStyle/Fiestero_Juguete.prefab";
    const string Target = "Assets/_Game/Resources/PartyCharacters/Fiestero.prefab";

    /// <summary>
    /// Rehace Fiestero_Juguete.prefab (lo usan los 11 minijuegos de juguete) desde Fiestero.fbx, para que lleve todas las
    /// prendas nuevas del vestuario, y lo copia a Resources para el menú y la plaza. El GUID del prefab no cambia.
    /// </summary>
    [MenuItem("Multiverse/Perfil/Preparar personaje del menú")]
    public static string Prepare()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Game/Resources/PartyCharacters")) AssetDatabase.CreateFolder("Assets/_Game/Resources", "PartyCharacters");
        string fbx = "Assets/002_Modelos/Personajes/Fiestero/Fiestero.fbx";
        var ch = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
        PrefabUtility.UnpackPrefabInstance(ch, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        ch.name = "Fiestero";
        var anim = ch.GetComponent<Animator>(); if (anim == null) anim = ch.AddComponent<Animator>();
        anim.runtimeAnimatorController = BuildController();
        var fmat = AssetDatabase.LoadAssetAtPath<Material>("Assets/002_Modelos/Personajes/Fiestero/Fiestero.mat");
        foreach (var r in ch.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(fmat, r.sharedMaterials.Length).ToArray();
        ch.AddComponent<CharacterLook>();
        PrefabUtility.SaveAsPrefabAsset(ch, Source);
        PrefabUtility.SaveAsPrefabAsset(ch, Target);
        int parts = ch.GetComponentsInChildren<Renderer>(true).Length;
        Object.DestroyImmediate(ch);
        AssetDatabase.SaveAssets();
        return "OK " + parts + " piezas · estados " + string.Join(",", ((UnityEditor.Animations.AnimatorController)AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller)).layers[0].stateMachine.states.Select(x => x.state.name)) + " · " + Source + " y " + Target;
    }

    /// <summary>Jerarquía del primer kart de CarrerasLocas (para sentar al Fiestero en el sitio del piloto).</summary>
    public static string KartHierarchy()
    {
        var path = System.IO.Directory.GetFiles("Assets/001_Scenes", "CarrerasLocas.unity", System.IO.SearchOption.AllDirectories).FirstOrDefault();
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
        var sb = new StringBuilder(path);
        try
        {
            var kart = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CrazyKartController>(true)).FirstOrDefault();
            if (kart == null) return "sin kart";
            void Walk(Transform t, int d)
            {
                if (d > 6) return;
                var r = t.GetComponent<Renderer>();
                sb.Append("\n").Append(new string(' ', d * 2)).Append(t.name).Append(" pos=").Append(t.localPosition.ToString("0.00")).Append(" esc=").Append(t.localScale.ToString("0.00"))
                  .Append(r != null ? " [" + string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name : "-")) + "] b=" + r.bounds.size.ToString("0.00") : "");
                foreach (Transform c in t) Walk(c, d + 1);
            }
            Walk(kart.transform, 0);
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        return sb.ToString();
    }

    const string Dir = "Assets/002_Modelos/Personajes/Fiestero/", Controller = "Assets/_Game/Resources/PartyCharacters/Fiestero_Fiesta.controller";
    static readonly string[] OneShot = { "Death", "Attack", "Hit", "Jump", "Punch", "Kart_Throw" };
    // Nombres de los piratas que usan Arena, Zombis, Escape y Código Mortal → clip del Fiestero que los sustituye.
    static readonly (string state, string clip)[] Aliases = { ("Jump_Idle", "Jump"), ("Jump_Land", "Idle"), ("HitReact", "Hit"), ("Duck", "Victory") };

    /// <summary>
    /// 2026-11-21 · Controlador del Fiestero con todos sus clips (bailes, aplauso, kart) y alias con los nombres de los
    /// estados de los piratas, así los minijuegos antiguos lo animan sin cambiar su código.
    /// </summary>
    static UnityEditor.Animations.AnimatorController BuildController()
    {
        var clips = new System.Collections.Generic.Dictionary<string, AnimationClip>();
        foreach (var fbx in System.IO.Directory.GetFiles(Dir, "Fiestero@*.fbx"))
        {
            string path = fbx.Replace('\\', '/'), name = System.IO.Path.GetFileNameWithoutExtension(path).Substring("Fiestero@".Length);
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp != null)
            {
                bool ch = false, loop = !OneShot.Contains(name);
                if (imp.animationType != ModelImporterAnimationType.Generic) { imp.animationType = ModelImporterAnimationType.Generic; ch = true; }
                if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; ch = true; }
                var cl = imp.clipAnimations != null && imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
                foreach (var c in cl) if (c.loopTime != loop || !c.lockRootPositionXZ) { c.loopTime = loop; c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true; ch = true; }
                if (cl.Length > 0) imp.clipAnimations = cl;
                if (ch) imp.SaveAndReimport();
            }
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip != null) clips[name] = clip;
        }
        AssetDatabase.DeleteAsset(Controller);
        var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(Controller);
        var sm = ctrl.layers[0].stateMachine;
        UnityEditor.Animations.AnimatorState idle = null;
        foreach (var kv in clips.OrderBy(k => k.Key)) { var st = sm.AddState(kv.Key); st.motion = kv.Value; if (kv.Key == "Idle") idle = st; }
        foreach (var (state, clip) in Aliases) if (clips.TryGetValue(clip, out var c) && !clips.ContainsKey(state)) sm.AddState(state).motion = c;
        if (idle != null) sm.defaultState = idle;
        EditorUtility.SetDirty(ctrl); AssetDatabase.SaveAssets();
        return ctrl;
    }

    public static string ListOptions()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Target) ?? AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var look = go.GetComponent<CharacterLook>(); look.Init();
        var sb = new StringBuilder();
        for (int s = 0; s < CharacterLook.Slots.Length; s++) sb.Append("\n").Append(CharacterLook.Slots[s]).Append(": ").Append(string.Join(", ", look.Options(s)));
        sb.Append("\nDefault: ").Append(look.Encode());
        Object.DestroyImmediate(go);
        return sb.ToString();
    }
}
#endif
