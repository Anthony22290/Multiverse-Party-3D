using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 2026-11-25 · Aspecto común de todo el juego (menú, plaza y minijuegos): post-procesado base y bordes suaves.
/// - Activa el post-procesado y el antialiasing (SMAA en PC, FXAA en móvil) en la cámara principal.
/// - Un Volume global de prioridad baja: tonemapping neutro, bloom suave (luces, farolas, objetos que brillan),
///   colores algo más vivos, un poco de contraste y una viñeta suave.
/// Los juegos que ya traen su propio post-procesado (Arena del Caos, Sala de Escape, Invasión Zombi) tienen más
/// prioridad, así que conservan su aspecto; este solo rellena lo que ellos no tocan.
/// </summary>
public sealed class PartyLook : MonoBehaviour
{
    static PartyLook instance;
    Volume volume;
    float nextCheck;
    Camera lastCam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Aspecto del juego (post-procesado)"); DontDestroyOnLoad(go);
        instance = go.AddComponent<PartyLook>();
        instance.BuildVolume();
        SceneManager.sceneLoaded += (s, m) => { instance.lastCam = null; instance.nextCheck = 0f; };
    }

    // En Android/iOS (también con el editor en esa plataforma) hay píxeles sueltos muy brillantes que el bloom
    // convertía en manchas blancas por toda la pantalla: en móvil, sin bloom.
#if UNITY_ANDROID || UNITY_IOS
    const bool Mobile = true;
#else
    static bool Mobile => Application.isMobilePlatform;
#endif

    void BuildVolume()
    {
        bool mobile = Mobile;
        volume = gameObject.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = -10f; volume.weight = 1f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.name = "Aspecto común (runtime)";
        var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
        var bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(mobile ? 0f : .5f);   // 0 en móvil: anula también el bloom del perfil del proyecto (SampleSceneProfile) bloom.threshold.Override(1.0f); bloom.scatter.Override(.62f);
        bloom.highQualityFiltering.Override(!mobile);
        bloom.clamp.Override(6f);   // tope de brillo: en Android algunos píxeles salían con valores enormes y el bloom quemaba la pantalla
        var blur = profile.Add<MotionBlur>(true); blur.intensity.Override(0f);   // el perfil del proyecto trae desenfoque de movimiento
        var color = profile.Add<ColorAdjustments>(true);
        color.saturation.Override(14f); color.contrast.Override(8f); color.postExposure.Override(.1f);
        var lift = profile.Add<LiftGammaGain>(true);
        lift.gain.Override(new Vector4(1f, .99f, .96f, 0f));   // luces un pelín cálidas
        lift.lift.Override(new Vector4(.98f, .99f, 1.02f, 0f)); // sombras un pelín frías
        var vignette = profile.Add<Vignette>(true); vignette.intensity.Override(.18f); vignette.smoothness.Override(.5f);
        volume.sharedProfile = profile;
    }

    void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + .5f;
        var cam = Camera.main;
        if (cam == null || cam == lastCam) return;
        lastCam = cam;
        var data = cam.GetUniversalAdditionalCameraData();
        if (data == null) return;
        data.renderPostProcessing = true;
        if (data.antialiasing == AntialiasingMode.None)
        {
            data.antialiasing = Mobile ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }
    }
}
