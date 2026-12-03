using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(InterplanetaryTransitManager))]
public class InterplanetaryTransitManagerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        InterplanetaryTransitManager manager = (InterplanetaryTransitManager)target;

        // Disegna l'inspector predefinito
        DrawDefaultInspector();

        EditorGUILayout.Space(15);
        EditorGUILayout.LabelField("--- PANNELLO DI CONTROLLO NAVIGAZIONE ---", EditorStyles.boldLabel);

        // Monitoraggio in tempo reale della telemetria
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("TELEMETRIA DI ROTTA", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"Stato Flusso: {manager.CurrentFlowState}", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"Pianeta Attuale: {manager.CurrentPlanetId} -> Destinazione: {manager.TargetPlanetId}");

        if (manager.InTransit)
        {
            float remaining = manager.GetRemainingTransitSeconds();
            float progress = manager.GetTransitProgressNormalized();

            int h = (int)(remaining / 3600);
            int m = (int)((remaining % 3600) / 60);
            int s = (int)(remaining % 60);

            EditorGUILayout.LabelField($"Tempo Residuo: {h:D2}:{m:D2}:{s:D2} ({remaining:F1}s)");
            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), progress, $"Avanzamento: {(progress * 100f):F1}%");
        }
        else
        {
            EditorGUILayout.LabelField("Stato: Stazionario in orbita planetaria.");
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Regolazione durata centrale del viaggio nel Wormhole (Fase 3)
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("DURATA SECONDI CENTRALI WORMHOLE (FASE 3)", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"Durata Fase 3 attuale: {manager.Phase3TunnelDuration:F1}s   |   Durata totale salto: {manager.TotalCinematicDuration:F1}s");
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("2.0s\n(Breve)", GUILayout.Height(34)))
        {
            Undo.RecordObject(manager, "Set Phase 3 Duration 2s");
            manager.SetPhase3TunnelDuration(2.0f);
            EditorUtility.SetDirty(manager);
        }
        if (GUILayout.Button("4.5s\n(Default)", GUILayout.Height(34)))
        {
            Undo.RecordObject(manager, "Set Phase 3 Duration 4.5s");
            manager.SetPhase3TunnelDuration(4.5f);
            EditorUtility.SetDirty(manager);
        }
        if (GUILayout.Button("8.0s\n(Lungo)", GUILayout.Height(34)))
        {
            Undo.RecordObject(manager, "Set Phase 3 Duration 8s");
            manager.SetPhase3TunnelDuration(8.0f);
            EditorUtility.SetDirty(manager);
        }
        if (GUILayout.Button("15.0s\n(Esteso)", GUILayout.Height(34)))
        {
            Undo.RecordObject(manager, "Set Phase 3 Duration 15s");
            manager.SetPhase3TunnelDuration(15.0f);
            EditorUtility.SetDirty(manager);
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Scorciatoie per impostare rapidamente la durata del viaggio
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("PRESET RAPIDI DURATA VIAGGIO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Clicca un pulsante per sovrascrivere istantaneamente la durata del viaggio per test o gameplay.", MessageType.None);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("10 Secondi\n(Test Rapido)", GUILayout.Height(38)))
        {
            Undo.RecordObject(manager, "Set Duration 10s");
            manager.SetOverrideWithFixedDuration(true, 10f);
            EditorUtility.SetDirty(manager);
        }
        if (GUILayout.Button("30 Secondi", GUILayout.Height(38)))
        {
            Undo.RecordObject(manager, "Set Duration 30s");
            manager.SetOverrideWithFixedDuration(true, 30f);
            EditorUtility.SetDirty(manager);
        }
        if (GUILayout.Button("2 Minuti", GUILayout.Height(38)))
        {
            Undo.RecordObject(manager, "Set Duration 120s");
            manager.SetOverrideWithFixedDuration(true, 120f);
            EditorUtility.SetDirty(manager);
        }
        if (GUILayout.Button("4 Ore\n(Default)", GUILayout.Height(38)))
        {
            Undo.RecordObject(manager, "Set Duration 4h");
            manager.SetOverrideWithFixedDuration(false, 14400f);
            EditorUtility.SetDirty(manager);
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);

        // Azioni attive solo a runtime (Play Mode)
        if (Application.isPlaying)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("AZIONI RUNTIME (PLAY MODE)", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (!manager.InTransit)
            {
                GUI.backgroundColor = new Color(0.3f, 0.9f, 0.4f);
                if (GUILayout.Button("ATTIVA SALTO WORMHOLE", GUILayout.Height(36)))
                {
                    manager.ExecuteTransitLaunch();
                }
                GUI.backgroundColor = Color.white;
            }
            else
            {
                GUI.backgroundColor = new Color(0.2f, 0.8f, 1f);
                if (GUILayout.Button("COMPLETA SALTO ORA", GUILayout.Height(36)))
                {
                    manager.CompleteTransit();
                }
                GUI.backgroundColor = Color.white;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            if (GUILayout.Button("Riposiziona Stazione in Orbita Corretta", GUILayout.Height(28)))
            {
                OrbitalStructure station = Object.FindFirstObjectByType<OrbitalStructure>();
                if (station != null)
                {
                    station.ResetToCanonicalOrbitalPose();
                    Debug.Log("[InterplanetaryTransitManagerEditor] Posa della stazione ripristinata con successo.");
                }
            }

            EditorGUILayout.EndVertical();
        }
        else
        {
            EditorGUILayout.HelpBox("Entra in Play Mode per testare i pulsanti di decollo, completamento arrivo e riallineamento orbita.", MessageType.Info);
        }

        serializedObject.ApplyModifiedProperties();
    }
}
