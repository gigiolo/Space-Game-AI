using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BrightStarsLayerController))]
public class BrightStarsLayerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        BrightStarsLayerController controller = (BrightStarsLayerController)target;

        EditorGUILayout.Space(6);
        DrawBanner(controller);
        EditorGUILayout.Space(8);

        // Sezione Preset Rapidi
        EditorGUILayout.LabelField("⭐ PRESET RAPIDI DI VOLTA STELLARE", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Imposta bilanciamenti precalibrati per resa astrofotografica o cinematografica:");

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Delicata\n(Realistica)", GUILayout.Height(36)))
        {
            Undo.RecordObject(controller, "Set Star Preset Delicate");
            controller.PresetDelicateRealistic();
            MarkDirty(controller);
        }

        if (GUILayout.Button("Cinematografica\n(HDR Brillante)", GUILayout.Height(36)))
        {
            Undo.RecordObject(controller, "Set Star Preset Cinematic HDR");
            controller.PresetCinematicHDR();
            MarkDirty(controller);
        }

        if (GUILayout.Button("Ammasso Ricco\n(Alta Densità)", GUILayout.Height(36)))
        {
            Undo.RecordObject(controller, "Set Star Preset Rich Cluster");
            controller.PresetRichCluster();
            MarkDirty(controller);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("🎲 Rimescola Mappa Stellare (Nuovo Seme)", GUILayout.Height(32)))
        {
            Undo.RecordObject(controller, "Reroll Star Map Seed");
            controller.RegenerateLayer(Random.Range(100, 99999));
            MarkDirty(controller);
        }

        if (GUILayout.Button("Rigenera Mesh Ora", GUILayout.Height(32)))
        {
            Undo.RecordObject(controller, "Rebuild Star Mesh");
            controller.BuildStarsMesh();
            controller.ApplyMaterialProperties();
            MarkDirty(controller);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        if (GUILayout.Button("🎯 Centra Perfettamente Volta (Reset a 0,0,0)", GUILayout.Height(28)))
        {
            if (controller.transform.parent != null && controller.transform.parent.name.Contains("SkySphere"))
            {
                Undo.RecordObject(controller.transform.parent, "Reset SkySphere Position");
                controller.transform.parent.localPosition = Vector3.zero;
            }
            Undo.RecordObject(controller.transform, "Reset Layer Position");
            controller.transform.localPosition = Vector3.zero;
            controller.BuildStarsMesh();
            controller.ApplyMaterialProperties();
            MarkDirty(controller);
            Debug.Log("<color=green>[BrightStarsLayer]</color> Volta celeste riallineata all'origine (0,0,0) per isotropia 360° perfetta.");
        }

        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("PARAMETRI DETTAGLIATI", EditorStyles.boldLabel);

        // Disegna inspector standard con change check
        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(controller, "Modify Bright Star Layer Properties");
            controller.BuildStarsMesh();
            controller.ApplyMaterialProperties();
            MarkDirty(controller);
        }
    }

    private void DrawBanner(BrightStarsLayerController controller)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("✨ LAYER STELLE MAGGIORI AD ALTA LUMINOSITÀ", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"Popolazione: {controller.StarCount} stelle | Seme: {controller.RandomSeed} | Draw Call: 1 (Batched Quad Cluster)");
        EditorGUILayout.LabelField($"Luminosità Globale: {controller.GlobalBrightness:F2} | Scintillazione: {controller.TwinkleSpeed:F1}x ({controller.TwinkleAmount * 100:F0}%)");
        EditorGUILayout.EndVertical();
    }

    private void MarkDirty(BrightStarsLayerController controller)
    {
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(controller.gameObject);
        if (!Application.isPlaying && controller.gameObject.scene.IsValid())
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
    }
}
