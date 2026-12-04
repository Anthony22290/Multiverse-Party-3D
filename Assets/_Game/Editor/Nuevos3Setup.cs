#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 2026-11-25 · Crea las escenas de Parkour Loco, Una Bala y Botón del Caos en Assets/001_Scenes/ y las añade a Build Settings. Cada escena solo lleva cámara, luz y el director:
/// todo lo demás se construye al jugar. Menú: Multiverse → Nuevos 5 → Crear escenas.
/// </summary>
public static class Nuevos3Setup
{
    const string Character = "Assets/_Game/ToyStyle/Fiestero_Juguete.prefab";
    static readonly (string scene, string title, Type director)[] Games =
    {
        ("ParkourLoco", "Parkour Loco", typeof(ParkourDirector)),
        ("UnaBala", "Una Bala", typeof(BalaDirector)),
        ("BotonCaos", "Botón del Caos", typeof(BotonDirector)),
    };

    [MenuItem("Multiverse/Nuevos 3 (2026-11-25)/Crear escenas")]
    static void Menu() => Debug.Log(Build());

    public static string Build()
    {
        if (EditorApplication.isPlaying) return "FAIL detén Play primero";
        if (EditorSceneManager.GetActiveScene().isDirty) return "FAIL la escena abierta tiene cambios sin guardar";
        var character = AssetDatabase.LoadAssetAtPath<GameObject>(Character);
        if (character == null) return "FAIL falta " + Character;
        string current = EditorSceneManager.GetActiveScene().path;
        var log = new System.Text.StringBuilder();
        foreach (var (sceneName, title, type) in Games)
        {
            string path = "Assets/001_Scenes/" + sceneName + ".unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); cam.tag = "MainCamera";
            cam.transform.SetPositionAndRotation(new Vector3(0, 6, -12), Quaternion.Euler(20, 0, 0));
            var c = cam.GetComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.1f, .1f, .18f);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.6f, .62f, .7f);
            var dir = new GameObject(title);
            var d = (MonoBehaviour)dir.AddComponent(type);
            var field = type.GetField("characterPrefab"); field?.SetValue(d, character);
            EditorSceneManager.SaveScene(scene, path);
            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == path)) { list.Add(new EditorBuildSettingsScene(path, true)); EditorBuildSettings.scenes = list.ToArray(); }
            log.Append("OK ").Append(path).Append('\n');
        }
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(current) && File.Exists(current)) EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
        return log.ToString();
    }
}
#endif
