using UnityEditor;
using UnityEngine;

/// <summary>
/// Custom Inspector per WormholeVisualController.
/// Permette allo sviluppatore di scegliere con un clic il livello di dettaglio poligonale ottimale
/// per smartphone (o personalizzarlo liberamente), monitorando in tempo reale il numero esatto
/// di triangoli e l'impatto prestazionale sui dispositivi mobili.
/// </summary>
[CustomEditor(typeof(WormholeVisualController))]
[CanEditMultipleObjects]
public class WormholeVisualControllerEditor : Editor
{
    private SerializedProperty _wormholeRendererProp;
    private SerializedProperty _meshFilterProp;
    private SerializedProperty _polyPresetProp;
    private SerializedProperty _sphereTopologyProp;
    private SerializedProperty _icosphereSubdivisionsProp;
    private SerializedProperty _uvRingsProp;
    private SerializedProperty _uvSegmentsProp;
    private SerializedProperty _sphereRadiusProp;
    private SerializedProperty _autoApplyAtStartProp;

    private void OnEnable()
    {
        _wormholeRendererProp = serializedObject.FindProperty("wormholeRenderer");
        _meshFilterProp = serializedObject.FindProperty("meshFilter");
        _polyPresetProp = serializedObject.FindProperty("polyPreset");
        _sphereTopologyProp = serializedObject.FindProperty("sphereTopology");
        _icosphereSubdivisionsProp = serializedObject.FindProperty("icosphereSubdivisions");
        _uvRingsProp = serializedObject.FindProperty("uvRings");
        _uvSegmentsProp = serializedObject.FindProperty("uvSegments");
        _sphereRadiusProp = serializedObject.FindProperty("sphereRadius");
        _autoApplyAtStartProp = serializedObject.FindProperty("autoApplyAtStart");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        WormholeVisualController controller = (WormholeVisualController)target;

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Controllo Poligoni & Mobile Target", EditorStyles.boldLabel);

        // Selettore Preset
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(_polyPresetProp, new GUIContent("Preset Poligonale Mobile"));
        bool presetChanged = EditorGUI.EndChangeCheck();

        WormholeVisualController.MobilePolyPreset currentPreset = (WormholeVisualController.MobilePolyPreset)_polyPresetProp.enumValueIndex;

        // Se Custom, mostra gli slider manuali
        if (currentPreset == WormholeVisualController.MobilePolyPreset.Custom)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(_sphereTopologyProp, new GUIContent("Topologia Sfera"));
            ProceduralSphereBuilder.SphereTopology topology = (ProceduralSphereBuilder.SphereTopology)_sphereTopologyProp.enumValueIndex;

            if (topology == ProceduralSphereBuilder.SphereTopology.Icosphere)
            {
                EditorGUILayout.IntSlider(_icosphereSubdivisionsProp, 2, 5, new GUIContent("Suddivisioni Icosphere"));
            }
            else
            {
                EditorGUILayout.IntSlider(_uvRingsProp, 16, 128, new GUIContent("Anelli (Latitudine)"));
                EditorGUILayout.IntSlider(_uvSegmentsProp, 32, 256, new GUIContent("Segmenti (Longitudine)"));
            }
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.PropertyField(_sphereRadiusProp, new GUIContent("Raggio Sfera (0.5 = Unità Unity)"));
        EditorGUILayout.PropertyField(_autoApplyAtStartProp, new GUIContent("Auto-Applica all'Avvio"));

        // Riquadro Statistiche Poligoni Correnti
        EditorGUILayout.Space(6);
        DrawPolycountBadge(controller);

        // Pulsanti Azione
        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("Rigenera Sfera Adesso", GUILayout.Height(28)))
        {
            serializedObject.ApplyModifiedProperties();
            controller.ApplyPresetValues();
            controller.EnsureHighPolyMesh(true);
            SceneView.RepaintAll();
        }

        if (GUILayout.Button("Salva nel Prefab", GUILayout.Height(28)))
        {
            serializedObject.ApplyModifiedProperties();
            controller.ApplyPresetValues();
            Mesh mesh = controller.GenerateMesh();
            WormholeSetupTool.EnsureHighPolySphereMesh(true);
            WormholeSetupTool.ApplyHighPolySphereMenu();
            SceneView.RepaintAll();
        }

        EditorGUILayout.EndHorizontal();

        // Riferimenti Componenti (Foldable)
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Riferimenti Interni", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_wormholeRendererProp, new GUIContent("Mesh Renderer"));
        EditorGUILayout.PropertyField(_meshFilterProp, new GUIContent("Mesh Filter"));

        bool hasChanges = serializedObject.ApplyModifiedProperties();
        if (hasChanges || presetChanged)
        {
            controller.ApplyPresetValues();
            controller.EnsureHighPolyMesh(true);
            SceneView.RepaintAll();
        }
    }

    private void DrawPolycountBadge(WormholeVisualController controller)
    {
        var (verts, tris) = controller.GetCurrentMeshPolyCount();
        if (tris == 0)
        {
            var estimated = controller.GetEstimatedPolyCount();
            verts = estimated.vertices;
            tris = estimated.triangles;
        }

        string perfLevel;
        MessageType msgType;

        if (tris <= 3000)
        {
            perfLevel = "🟢 Ultra Leggero: perfetto per qualsiasi smartphone anche economico (Zero impatto frame rate).";
            msgType = MessageType.Info;
        }
        else if (tris <= 6000)
        {
            perfLevel = "🟢 Consigliato Smartphone: ideale a 60 FPS, curvatura perfetta senza spigoli visibili.";
            msgType = MessageType.Info;
        }
        else if (tris <= 12000)
        {
            perfLevel = "🟡 Dettaglio Alto: consigliato per smartphone di fascia media/alta.";
            msgType = MessageType.Warning;
        }
        else
        {
            perfLevel = "🟠 Dettaglio Estremo: consigliato principalmente per PC / Flagship ad alte prestazioni.";
            msgType = MessageType.Warning;
        }

        string infoText = $"Complessità Geometrica Sfera:\n• Triangoli: {tris:N0}\n• Vertici: {verts:N0}\n\n{perfLevel}";
        EditorGUILayout.HelpBox(infoText, msgType);
    }
}
