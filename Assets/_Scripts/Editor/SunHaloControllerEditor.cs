using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SunHaloController))]
public class SunHaloControllerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        SunHaloController controller = (SunHaloController)target;

        EditorGUILayout.Space(6);
        EditorGUILayout.HelpBox("☀️ REGOLATORE ALONE, RAGGI E CROCE SOLARE\nModifica qui in tempo reale le dimensioni fisiche, l'effetto croce di diffrazione e l'intensita' luminosa dell'alone. I valori si aggiornano sia in gioco che nell'Editor.", MessageType.Info);
        EditorGUILayout.Space(6);

        EditorGUI.BeginChangeCheck();

        EditorGUILayout.LabelField("DIMENSIONI ALONE", EditorStyles.boldLabel);
        float newSize = EditorGUILayout.Slider("Dimensione (Diametro)", controller.haloSize, 1f, 50f);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("LUMINOSITA' E RAGGI", EditorStyles.boldLabel);
        float newOverall = EditorGUILayout.Slider("Luminosita' Complessiva", controller.overallIntensity, 0.1f, 10f);
        float newCorona = EditorGUILayout.Slider("Alone Diffuso (Corona)", controller.coronaIntensity, 0f, 10f);
        float newRays = EditorGUILayout.Slider("Raggi 360° (Starburst)", controller.rayIntensity, 0f, 10f);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("EFFETTO CROCE OTTICA (DIFFRACTION SPIKES)", EditorStyles.boldLabel);
        float newCross = EditorGUILayout.Slider("Intensita' Croce (+)", controller.crossIntensity, 0f, 10f);
        float newStreak = EditorGUILayout.Slider("Fascio Orizzontale Anamorfico", controller.streakIntensity, 0f, 10f);
        float newAngle = EditorGUILayout.Slider("Rotazione Croce (0°=+, 45°=X)", controller.crossAngle, 0f, 90f);
        float newSharp = EditorGUILayout.Slider("Nitidezza / Sottigliezza Croce", controller.crossSharpness, 10f, 80f);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("DINAMICA ORBITA CAMERA (RAGGI OBLIQUI)", EditorStyles.boldLabel);
        float newTrack = EditorGUILayout.Slider("Sensibilita' Rotazione Camera", controller.cameraRayTrackRatio, 0f, 3f);
        float newDyn = EditorGUILayout.Slider("Dinamica Lunghezza Raggi", controller.rayLengthDynamics, 0f, 0.5f);
        float newIdleRot = EditorGUILayout.Slider("Rotazione Automatica Idle", controller.idleRotationSpeed, 0f, 0.1f);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SICUREZZA OTTICA", EditorStyles.boldLabel);
        float newLuma = EditorGUILayout.Slider("Tetto Max Luminanza (Clamp)", controller.maxLumaClamp, 1f, 20f);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(controller, "Change Sun Halo Properties");
            controller.haloSize = newSize;
            controller.overallIntensity = newOverall;
            controller.coronaIntensity = newCorona;
            controller.rayIntensity = newRays;
            controller.crossIntensity = newCross;
            controller.streakIntensity = newStreak;
            controller.crossAngle = newAngle;
            controller.crossSharpness = newSharp;
            controller.cameraRayTrackRatio = newTrack;
            controller.rayLengthDynamics = newDyn;
            controller.idleRotationSpeed = newIdleRot;
            controller.maxLumaClamp = newLuma;

            controller.ApplyToAdapter();
            controller.ApplyDirectly();
            EditorUtility.SetDirty(controller);
            if (!Application.isPlaying && controller.gameObject.scene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            }
        }

        EditorGUILayout.Space(12);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Reimposta Predefiniti Bilanciati"))
        {
            Undo.RecordObject(controller, "Reset Sun Halo Defaults");
            controller.haloSize = 14f;
            controller.overallIntensity = 0.93f;
            controller.coronaIntensity = 0.7f;
            controller.rayIntensity = 1.3f;
            controller.crossIntensity = 3.6f;
            controller.streakIntensity = 2.0f;
            controller.crossAngle = 0f;
            controller.crossSharpness = 21f;
            controller.cameraRayTrackRatio = 0.6f;
            controller.rayLengthDynamics = 0.20f;
            controller.idleRotationSpeed = 0.0f;
            controller.maxLumaClamp = 10.0f;

            controller.ApplyToAdapter();
            controller.ApplyDirectly();
            EditorUtility.SetDirty(controller);
            if (!Application.isPlaying && controller.gameObject.scene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            }
        }

        if (GUILayout.Button("Trova Riferimenti"))
        {
            controller.FindReferences();
            controller.ApplyToAdapter();
            EditorUtility.SetDirty(controller);
        }
        EditorGUILayout.EndHorizontal();

        // Se c'e' SolarExposureAdapter, mostra lo stato di eclissi in tempo reale
        if (SolarExposureAdapter.Instance != null)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("STATO DINAMICO ECLISSI", EditorStyles.boldLabel);
            float vis = SolarExposureAdapter.Instance.CurrentSunDiskVisibility;
            Rect r = EditorGUILayout.GetControlRect(false, 18);
            EditorGUI.ProgressBar(r, vis, $"Visibilita' Disco Solare: {(vis * 100f):F1}%");
        }
    }
}
