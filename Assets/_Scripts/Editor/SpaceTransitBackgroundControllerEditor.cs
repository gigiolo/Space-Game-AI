using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SpaceTransitBackgroundController))]
public class SpaceTransitBackgroundControllerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        // Disegna l'inspector predefinito
        DrawDefaultInspector();

        SpaceTransitBackgroundController controller = (SpaceTransitBackgroundController)target;

        EditorGUILayout.Space(15);
        EditorGUILayout.LabelField("Preset Rapidi Polvere Spaziale (Space Dust)", EditorStyles.boldLabel);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Configura al volo visibilità, dimensione e colore del pulviscolo cosmico:");

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Delicata\n(0.10 - Tenue)", GUILayout.Height(36)))
        {
            Undo.RecordObject(controller, "Set Dust Preset Delicate");
            controller.SetDustSize(0.10f);
            controller.SetDustColor(new Color(0.75f, 0.88f, 1f, 0.50f));
            controller.SetDustSpeed(12f);
            controller.SetDustEmissionRate(200f);
            EditorUtility.SetDirty(controller);
        }

        if (GUILayout.Button("Brillante\n(0.20 - Consigliata)", GUILayout.Height(36)))
        {
            Undo.RecordObject(controller, "Set Dust Preset Bright");
            controller.SetDustSize(0.20f);
            controller.SetDustColor(new Color(0.85f, 0.95f, 1f, 0.88f));
            controller.SetDustSpeed(16f);
            controller.SetDustEmissionRate(320f);
            EditorUtility.SetDirty(controller);
        }

        if (GUILayout.Button("Ipervelocità\n(0.35 - Visibile)", GUILayout.Height(36)))
        {
            Undo.RecordObject(controller, "Set Dust Preset Hyperdrive");
            controller.SetDustSize(0.35f);
            controller.SetDustColor(new Color(0.9f, 0.98f, 1f, 1.0f));
            controller.SetDustSpeed(22f);
            controller.SetDustEmissionRate(450f);
            EditorUtility.SetDirty(controller);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        if (GUILayout.Button("Riapplica Configurazione Polvere al ParticleSystem", GUILayout.Height(26)))
        {
            controller.ApplyDustConfig();
            EditorUtility.SetDirty(controller);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(15);
        EditorGUILayout.LabelField("Controlli Test Transizione Crociera (10 Secondi)", EditorStyles.boldLabel);

        if (Application.isPlaying)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            EditorGUILayout.LabelField($"Stato: {(controller.InTransit ? ">> IN CROCIERA <<" : "[ IN ORBITA ]")}", 
                controller.InTransit ? EditorStyles.whiteBoldLabel : EditorStyles.label);
            EditorGUILayout.LabelField($"Velocità Corrente: {controller.CurrentSpeed:F2} / {controller.CruiseSpeed:F2}");
            EditorGUILayout.LabelField($"Offset UV Accumulato: {controller.AccumulatedOffset}");

            EditorGUILayout.Space(5);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Avvia Crociera (10s Accel.)", GUILayout.Height(30)))
            {
                controller.SetTransitMode(true, 10.0f);
            }

            if (GUILayout.Button("Ritorno a Orbita (10s Decel.)", GUILayout.Height(30)))
            {
                controller.SetTransitMode(false, 10.0f);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }
        else
        {
            if (controller.SpaceDustParticles == null)
            {
                EditorGUILayout.Space(5);
                if (GUILayout.Button("Genera Space Dust in Scena", GUILayout.Height(28)))
                {
                    controller.SetupDustInEditor();
                }
            }

            EditorGUILayout.HelpBox("Entra in Play Mode per testare l'accelerazione a 10s e la fermata graduale.", MessageType.Info);
        }
    }
}
