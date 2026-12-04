#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>2026-11-25 · Fotos del Mundo de Inicio sin entrar en Play: construye la plaza, la fotografía y descarta los cambios.</summary>
public static class HubPreview
{
    const string Scene = "Assets/001_Scenes/MundoDeInicio.unity";

    public static string Shots()
    {
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var hub = Object.FindAnyObjectByType<MultiverseHub>();
        if (hub == null) return "ERROR: sin MultiverseHub";
        hub.BuildWorld();
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "Claude_Capturas", "HubRediseno"));
        Directory.CreateDirectory(dir);
        var go = new GameObject("Cámara de fotos", typeof(Camera));
        var cam = go.GetComponent<Camera>(); cam.fieldOfView = 55; cam.farClipPlane = 260; cam.nearClipPlane = .15f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.52f, .8f, .93f);
        go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
        void Shot(string name, Vector3 at, Vector3 look) { go.transform.position = at; go.transform.LookAt(look); ClaudeBridge.CaptureCamera(cam, Path.Combine(dir, name + ".png"), 1600, 900); }
        Shot("1_aerea", new Vector3(0, 60, -52), new Vector3(0, 0, 4));
        Shot("2_jugador", new Vector3(0, 4.6f, -11), new Vector3(0, 2.4f, 8));
        Shot("3_portales", new Vector3(0, 9, 2), new Vector3(0, 3, 24));
        Shot("4_lateral", new Vector3(-30, 14, -20), new Vector3(0, 2, 6));
        Object.DestroyImmediate(go);
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);   // descarta la plaza construida
        return "fotos en " + dir;
    }

    /// <summary>Quita la plaza guardada en la escena: se construye al arrancar (HubSpin/HubBillboard viven en
    /// MultiverseHub.cs y no se pueden guardar en una escena; en la build salían como "script perdido").</summary>
    public static string Clear()
    {
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var hub = Object.FindAnyObjectByType<MultiverseHub>();
        if (hub == null) return "ERROR: sin MultiverseHub";
        int n = 0; for (int i = hub.transform.childCount - 1; i >= 0; i--) { Object.DestroyImmediate(hub.transform.GetChild(i).gameObject); n++; }
        EditorUtility.SetDirty(hub); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return "plaza quitada de la escena (" + n + "); se construye al arrancar";
    }

    public static string Rebuild()
    {
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var hub = Object.FindAnyObjectByType<MultiverseHub>();
        if (hub == null) return "ERROR: sin MultiverseHub";
        hub.BuildWorld();
        EditorUtility.SetDirty(hub); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return "Mundo de Inicio reconstruido y guardado";
    }
}
#endif
