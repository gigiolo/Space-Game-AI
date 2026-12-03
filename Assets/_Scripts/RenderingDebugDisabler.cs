using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Disabilita automaticamente l'interfaccia a schermo del Rendering Debugger (Display Stats / URP Debugger)
/// sia in Play Mode che nelle build, evitando aperture accidentali da scorciatoie o gesture touch.
/// </summary>
public static class RenderingDebugDisabler
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OnSubsystemRegistration()
    {
        DisableAllDebugUI();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void OnBeforeSceneLoad()
    {
        DisableAllDebugUI();
    }

    public static void DisableAllDebugUI()
    {
        try
        {
            if (DebugManager.instance != null)
            {
                DebugManager.instance.displayRuntimeUI = false;
                DebugManager.instance.displayPersistentRuntimeUI = false;
                DebugManager.instance.enableRuntimeUI = false;
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[RenderingDebugDisabler] Impossibile disabilitare DebugManager: {ex.Message}");
        }
    }
}
