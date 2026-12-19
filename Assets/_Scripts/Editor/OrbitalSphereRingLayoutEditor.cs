// --- File: _Scripts/Editor/OrbitalSphereRingLayoutEditor.cs ---
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(OrbitalSphereRingLayout))]
public class OrbitalSphereRingLayoutEditor : Editor
{
    public override void OnInspectorGUI()
    {
        OrbitalSphereRingLayout layout = (OrbitalSphereRingLayout)target;

        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        if (EditorGUI.EndChangeCheck())
        {
            ApplyWithUndo(layout);
        }

        EditorGUILayout.Space(8);
        if (GUILayout.Button("Allinea Tutte le Sfere Ora", GUILayout.Height(28)))
        {
            ApplyWithUndo(layout);
        }

        var slots = layout.GetRegisteredSlots();
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField($"Sfere Collegate al Quadrante ({slots.Count})", EditorStyles.boldLabel);

        if (slots.Count == 0)
        {
            EditorGUILayout.HelpBox(
                "Nessuna sfera trovata nei figli. Aggiungi il componente 'OrbitalRingSlotItem' alle sfere figlie di questo oggetto.",
                MessageType.Info);
            return;
        }

        int maxSectors = Mathf.Max(2, layout.sectorCount);
        for (int i = 0; i < slots.Count; i++)
        {
            OrbitalRingSlotItem item = slots[i];
            if (item == null) continue;

            if (item.followSlot != null)
            {
                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                GUI.enabled = false;
                EditorGUILayout.ObjectField(item.gameObject, typeof(GameObject), true);
                GUI.enabled = true;
                EditorGUILayout.LabelField($"Segue → {item.followSlot.name}", EditorStyles.miniLabel, GUILayout.Width(190));
                EditorGUILayout.EndHorizontal();
                continue;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUI.enabled = false;
            EditorGUILayout.ObjectField(item.gameObject, typeof(GameObject), true);
            GUI.enabled = true;

            int norm = layout.NormalizeSector(item.sector);
            float angle = layout.GetAngleDegreesForSector(item.sector, item.fineAngleOffsetDeg);
            EditorGUILayout.LabelField($"Ore {norm}/{maxSectors} ({angle:0.#}°)", GUILayout.Width(135));
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            int newSector = EditorGUILayout.IntSlider("Settore", norm, 1, maxSectors);
            float newFine = EditorGUILayout.Slider("Offset Angolo (°)", item.fineAngleOffsetDeg, -180f, 180f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(item, "Change Orbital Sector");
                RecordAllSlotsTransformUndo(slots);
                item.sector = newSector;
                item.fineAngleOffsetDeg = newFine;
                EditorUtility.SetDirty(item);
                layout.ApplyLayout(allowOutsideScene: true);
                MarkAllSlotsDirty(slots);
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndVertical();
        }
    }

    private static void RecordAllSlotsTransformUndo(System.Collections.Generic.IReadOnlyList<OrbitalRingSlotItem> slots)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] != null)
            {
                Undo.RecordObject(slots[i].transform, "Align Orbital Ring Slots");
            }
        }
    }

    private static void MarkAllSlotsDirty(System.Collections.Generic.IReadOnlyList<OrbitalRingSlotItem> slots)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] != null)
            {
                EditorUtility.SetDirty(slots[i].transform);
            }
        }
    }

    private static void ApplyWithUndo(OrbitalSphereRingLayout layout)
    {
        if (layout == null) return;
        var slots = layout.GetRegisteredSlots();
        RecordAllSlotsTransformUndo(slots);
        layout.ApplyLayout(allowOutsideScene: true);
        MarkAllSlotsDirty(slots);
        SceneView.RepaintAll();
    }
}

[CustomEditor(typeof(OrbitalRingSlotItem))]
public class OrbitalRingSlotItemEditor : Editor
{
    public override void OnInspectorGUI()
    {
        OrbitalRingSlotItem item = (OrbitalRingSlotItem)target;
        OrbitalSphereRingLayout layout = item.GetLayoutManager();

        serializedObject.Update();

        if (layout != null)
        {
            int maxSectors = Mathf.Max(2, layout.sectorCount);
            SerializedProperty sectorProp = serializedObject.FindProperty("sector");
            SerializedProperty fineAngleProp = serializedObject.FindProperty("fineAngleOffsetDeg");
            SerializedProperty radialOffsetProp = serializedObject.FindProperty("radialOffset");
            SerializedProperty normalOffsetProp = serializedObject.FindProperty("normalOffset");
            SerializedProperty autoApplyProp = serializedObject.FindProperty("autoApply");
            SerializedProperty followSlotProp = serializedObject.FindProperty("followSlot");

            EditorGUILayout.LabelField("Posizione sul Quadrante Orbitale (Orologio)", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(followSlotProp);

            OrbitalRingSlotItem effective = item.ResolveEffectiveSlot();
            bool isFollowing = (effective != item);
            if (isFollowing)
            {
                EditorGUILayout.HelpBox(
                    $"Questo elemento segue automaticamente '{effective.name}'. Modifica settore e offset direttamente su '{effective.name}', oppure imposta Follow Slot su None.",
                    MessageType.Info);
            }

            GUI.enabled = !isFollowing;
            EditorGUILayout.IntSlider(sectorProp, 1, maxSectors, new GUIContent($"Settore (1..{maxSectors})"));
            EditorGUILayout.PropertyField(fineAngleProp);
            EditorGUILayout.PropertyField(radialOffsetProp);
            EditorGUILayout.PropertyField(normalOffsetProp);
            GUI.enabled = true;
            EditorGUILayout.PropertyField(autoApplyProp);

            if (serializedObject.ApplyModifiedProperties())
            {
                if (item.autoApply)
                {
                    var allSlots = layout.GetRegisteredSlots();
                    for (int i = 0; i < allSlots.Count; i++)
                    {
                        if (allSlots[i] != null) Undo.RecordObject(allSlots[i].transform, "Align Orbital Slots");
                    }
                    layout.ApplyLayout(allowOutsideScene: true);
                    for (int i = 0; i < allSlots.Count; i++)
                    {
                        if (allSlots[i] != null) EditorUtility.SetDirty(allSlots[i].transform);
                    }
                    SceneView.RepaintAll();
                }
            }

            float angle = layout.GetAngleDegreesForSector(effective.sector, effective.fineAngleOffsetDeg);
            float effectiveR = Mathf.Max(0.01f, layout.ringRadius + effective.radialOffset);
            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(
                $"Angolo sul piano anello: {angle:0.##}° | Raggio effettivo: {effectiveR:0.###} (R base: {layout.ringRadius:0.###})",
                MessageType.None);

            if (GUILayout.Button("Allinea Ora al Settore"))
            {
                Undo.RecordObject(item.transform, "Align Orbital Sphere");
                layout.ApplyLayout(allowOutsideScene: true);
                EditorUtility.SetDirty(item.transform);
                SceneView.RepaintAll();
            }
        }
        else
        {
            DrawDefaultInspector();
            EditorGUILayout.HelpBox(
                "Nessun componente 'OrbitalSphereRingLayout' trovato nei genitori. Aggiungilo su AAA_Orbital_Structures.",
                MessageType.Warning);
        }
    }
}
