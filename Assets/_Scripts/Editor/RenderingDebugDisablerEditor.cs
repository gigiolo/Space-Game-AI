using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Helper per l'Editor di Unity per forzare la chiusura e disabilitazione
/// del Rendering Debugger (Display Stats) all'avvio dell'Editor, durante il Play Mode
/// o manualmente tramite menu.
/// </summary>
[InitializeOnLoad]
public static class RenderingDebugDisablerEditor
{
    static RenderingDebugDisablerEditor()
    {
        EditorApplication.delayCall += DisableNow;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        DisableNow();
    }

    [MenuItem("Tools/Rendering/Disabilita Overlay Debug (Display Stats)")]
    public static void DisableNow()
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
            Debug.LogWarning($"[RenderingDebugDisablerEditor] Errore disabilitazione debug: {ex.Message}");
        }
    }
}
