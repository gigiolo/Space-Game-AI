using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TransitAsteroidSpawner))]
public class TransitAsteroidSpawnerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        TransitAsteroidSpawner spawner = (TransitAsteroidSpawner)target;

        EditorGUILayout.Space(15);
        EditorGUILayout.LabelField("Configurazione Visuale Realistica", EditorStyles.boldLabel);
        if (GUILayout.Button("Rigenera & Aggiorna Asteroidi (Geometrie 3D + Contrasto)", GUILayout.Height(30)))
        {
            SpaceGame.EditorTools.AsteroidVisualUpgradeTool.ExecuteCompleteAsteroidUpgrade();
        }

        EditorGUILayout.Space(15);
        EditorGUILayout.LabelField("Controlli Test Spawner Crociera", EditorStyles.boldLabel);

        if (Application.isPlaying)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField($"Stato Spawner: {(spawner.IsActive ? ">> ATTIVO (Generazione in corso) <<" : "[ INATTIVO ]")}", 
                spawner.IsActive ? EditorStyles.whiteBoldLabel : EditorStyles.label);

            EditorGUILayout.Space(5);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Genera Tier 1 (Macro)", GUILayout.Height(30)))
            {
                spawner.DebugSpawnTier1();
            }

            if (GUILayout.Button("Genera Tier 2 (Standard)", GUILayout.Height(30)))
            {
                spawner.DebugSpawnTier2();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }
        else
        {
            EditorGUILayout.HelpBox("Entra in Play Mode per testare i comandi di spawn manuale e fratturazione.", MessageType.Info);
        }
    }
}

