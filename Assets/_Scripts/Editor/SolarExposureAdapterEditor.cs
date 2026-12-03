using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SolarExposureAdapter))]
public class SolarExposureAdapterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        SolarExposureAdapter adapter = (SolarExposureAdapter)target;

        // Banner informativo in tempo reale
        EditorGUILayout.Space(4);
        DrawStatusBanner(adapter);
        EditorGUILayout.Space(6);

        // Sezione regolazione diretta alone
        EditorGUILayout.LabelField("☀️ REGOLAZIONE RAPIDA ALONE SOLARE", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();

        float newSize = EditorGUILayout.Slider("Dimensione (Diametro)", adapter.HaloSize, 1f, 50f);
        float newOverall = EditorGUILayout.Slider("Luminosita' Complessiva", adapter.HaloOverallIntensity, 0.1f, 10f);
        float newCorona = EditorGUILayout.Slider("Alone Diffuso (Corona)", adapter.HaloCoronaIntensity, 0f, 10f);
        float newRays = EditorGUILayout.Slider("Raggi 360° (Starburst)", adapter.HaloRayIntensity, 0f, 10f);
        float newCross = EditorGUILayout.Slider("Effetto Croce (Diffraction)", adapter.HaloCrossIntensity, 0f, 10f);
        float newStreak = EditorGUILayout.Slider("Fascio Orizzontale", adapter.HaloStreakIntensity, 0f, 10f);
        float newLuma = EditorGUILayout.Slider("Tetto Max Luminanza", adapter.HaloMaxLumaClamp, 1f, 20f);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("🪐 DINAMICA ORBITA CAMERA (RAGGI OBLIQUI)", EditorStyles.boldLabel);
        float newTrack = EditorGUILayout.Slider("Sensibilita' Rotazione Camera", adapter.CameraRayTrackRatio, 0f, 3f);
        float newDyn = EditorGUILayout.Slider("Dinamica Lunghezza Raggi", adapter.RayLengthDynamics, 0f, 0.5f);
        float newIdleRot = EditorGUILayout.Slider("Rotazione Automatica Idle", adapter.IdleRotationSpeed, 0f, 0.1f);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(adapter, "Change Sun Halo Properties");
            adapter.HaloSize = newSize;
            adapter.HaloOverallIntensity = newOverall;
            adapter.HaloCoronaIntensity = newCorona;
            adapter.HaloRayIntensity = newRays;
            adapter.HaloCrossIntensity = newCross;
            adapter.HaloStreakIntensity = newStreak;
            adapter.HaloMaxLumaClamp = newLuma;
            adapter.CameraRayTrackRatio = newTrack;
            adapter.RayLengthDynamics = newDyn;
            adapter.IdleRotationSpeed = newIdleRot;
            EditorUtility.SetDirty(adapter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(adapter);
            if (!Application.isPlaying && adapter.gameObject.scene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(adapter.gameObject.scene);
            }
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Reimposta Predefiniti Bilanciati"))
        {
            Undo.RecordObject(adapter, "Reset Sun Halo Defaults");
            adapter.HaloSize = 14f;
            adapter.HaloOverallIntensity = 0.93f;
            adapter.HaloCoronaIntensity = 0.7f;
            adapter.HaloRayIntensity = 1.3f;
            adapter.HaloCrossIntensity = 3.6f;
            adapter.HaloStreakIntensity = 2.0f;
            adapter.HaloMaxLumaClamp = 10.0f;
            adapter.CameraRayTrackRatio = 0.6f;
            adapter.RayLengthDynamics = 0.20f;
            adapter.IdleRotationSpeed = 0.0f;
            EditorUtility.SetDirty(adapter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(adapter);
            if (!Application.isPlaying && adapter.gameObject.scene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(adapter.gameObject.scene);
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        bool prevPreview = adapter.PreviewInEditMode;
        bool newPreview = EditorGUILayout.ToggleLeft("🧪 Anteprima Eclissi Dinamica in Edit Mode", prevPreview, EditorStyles.boldLabel);
        if (newPreview != prevPreview)
        {
            Undo.RecordObject(adapter, "Toggle Eclipse Preview");
            adapter.PreviewInEditMode = newPreview;
            EditorUtility.SetDirty(adapter);
        }

        EditorGUILayout.Space(4);
        if (GUILayout.Button("✨ Verifica / Rigenera Layer Stelle Maggiori", GUILayout.Height(28)))
        {
            adapter.AutoDetectReferences();
            if (adapter.BrightStarsLayer != null)
            {
                adapter.BrightStarsLayer.RegenerateLayer();
            }
            EditorUtility.SetDirty(adapter);
            if (!Application.isPlaying && adapter.gameObject.scene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(adapter.gameObject.scene);
            }
        }

        EditorGUILayout.Space(10);

        // Disegna l'Inspector standard per la configurazione dei campi avanzati
        DrawDefaultInspector();

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("MONITORAGGIO DINAMICO IN TEMPO REALE", EditorStyles.boldLabel);

        // Barre di stato geometriche del disco solare
        float totalDiskVis = adapter.CurrentSunDiskVisibility;
        float planetVis = adapter.CurrentPlanetVisibility;
        float screenVis = adapter.CurrentScreenVisibility;
        float blinding = adapter.CurrentSunBlinding;
        float starVis = adapter.CurrentStarVisibility;

        Rect r0 = EditorGUILayout.GetControlRect(false, 20);
        EditorGUI.ProgressBar(r0, totalDiskVis, $"☀️ Superficie Disco Solare Visibile: {(totalDiskVis * 100f):F1}%");

        Rect r1 = EditorGUILayout.GetControlRect(false, 18);
        EditorGUI.ProgressBar(r1, planetVis, $"🪐 Visibilita' Fuori dal Pianeta: {(planetVis * 100f):F1}%");

        Rect r2 = EditorGUILayout.GetControlRect(false, 18);
        EditorGUI.ProgressBar(r2, screenVis, $"📱 Visibilita' a Schermo (Viewport): {(screenVis * 100f):F1}%");

        Rect r3 = EditorGUILayout.GetControlRect(false, 18);
        EditorGUI.ProgressBar(r3, blinding, $"👓 Abbagliamento Solare Camera: {(blinding * 100f):F0}%");

        Rect r4 = EditorGUILayout.GetControlRect(false, 18);
        EditorGUI.ProgressBar(r4, starVis, $"✨ Visibilita' Volta Stellare: {(starVis * 100f):F0}%");

        EditorGUILayout.Space(10);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Trova Riferimenti Auto"))
        {
            Undo.RecordObject(adapter, "Auto Detect References");
            adapter.AutoDetectReferences();
            EditorUtility.SetDirty(adapter);
        }
        EditorGUILayout.EndHorizontal();

        if (GUI.changed)
        {
            EditorUtility.SetDirty(adapter);
        }
    }

    private void DrawStatusBanner(SolarExposureAdapter adapter)
    {
        if (adapter.CurrentPlanetVisibility <= 0.001f)
        {
            EditorGUILayout.HelpBox("🌑 ECLISSI TOTALE: Il Sole e' completamente nascosto dietro al pianeta. L'alone e il flare sono azzerati (GPU overdraw = 0); la volta celeste e' visibile al 100%.", MessageType.Info);
        }
        else if (adapter.CurrentPlanetVisibility < 0.999f)
        {
            EditorGUILayout.HelpBox($"🌘 ECLISSI PARZIALE: Solo il {(adapter.CurrentPlanetVisibility * 100f):F1}% del Sole e' visibile. Alone e raggi si riducono al solo spicchio emerso.", MessageType.Warning);
        }
        else if (adapter.CurrentScreenVisibility <= 0.001f)
        {
            EditorGUILayout.HelpBox("🛰️ SOLE FUORI SCHERMO: Il Sole e' al di fuori del campo visivo della telecamera.", MessageType.None);
        }
        else if (adapter.CurrentSunBlinding >= 0.95f)
        {
            EditorGUILayout.HelpBox("☀️ SOLE IN PIENO QUADRO: Abbaglio massimo attivo. Le stelle sono completamente invisibili (spazio nero profondo).", MessageType.Warning);
        }
        else if (adapter.CurrentSunBlinding > 0.05f)
        {
            EditorGUILayout.HelpBox($"✨ ADATTAMENTO OTTICO: Sole in fase di inquadratura. Visibilita' stelle al {(adapter.CurrentStarVisibility * 100f):F0}%.", MessageType.None);
        }
        else
        {
            EditorGUILayout.HelpBox("🌌 SPAZIO PROFONDO: Il Sole non abbaglia l'inquadratura. Tutte le stelle sono visibili.", MessageType.None);
        }
    }
}
