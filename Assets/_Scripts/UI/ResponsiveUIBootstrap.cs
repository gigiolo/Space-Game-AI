using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Inizializzatore runtime leggero per la responsività multipiattaforma senza modificare
/// i layout manuali né le gerarchie dei prefab esistenti:
/// - Mantiene l'orientamento Portrait / PortraitUpsideDown sui dispositivi mobili.
/// - Collega ResponsiveCanvasScaler ai CanvasScaler portrait radice.
/// - Collega CameraAspectFitter alla Camera principale prospettica della scena.
/// </summary>
public static class ResponsiveUIBootstrap
{
    private static bool _sceneHooked = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        if (_sceneHooked)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _sceneHooked = false;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        EnforcePortraitOrientation();

        if (!_sceneHooked)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            _sceneHooked = true;
        }

        ApplyToActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToActiveScene();
    }

    private static void EnforcePortraitOrientation()
    {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        Screen.autorotateToLandscapeLeft = false;
        Screen.autorotateToLandscapeRight = false;
        Screen.autorotateToPortrait = true;
        Screen.autorotateToPortraitUpsideDown = true;
        Screen.orientation = ScreenOrientation.AutoRotation;
#endif
    }

    private static void ApplyToActiveScene()
    {
        AttachResponsiveCanvasScalers();
        AttachCameraAspectFitter();
    }

    private static void AttachResponsiveCanvasScalers()
    {
        CanvasScaler[] scalers = Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scalers.Length; i++)
        {
            CanvasScaler scaler = scalers[i];
            if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
                continue;

            // Applica solo ai Canvas progettati in Portrait (referenceResolution verticale)
            Vector2 refRes = scaler.referenceResolution;
            if (refRes.x <= 0f || refRes.y <= 0f || refRes.x >= refRes.y)
                continue;

            if (scaler.GetComponent<ResponsiveCanvasScaler>() == null)
            {
                scaler.gameObject.AddComponent<ResponsiveCanvasScaler>();
            }
        }
    }

    private static void AttachCameraAspectFitter()
    {
        Camera mainCam = Camera.main;
        if (mainCam == null || mainCam.orthographic)
            return;

        if (mainCam.GetComponent<CameraAspectFitter>() == null)
        {
            mainCam.gameObject.AddComponent<CameraAspectFitter>();
        }
    }
}
