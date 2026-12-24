using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor utility that applies Solution 1 (fixed-height Top_Bar_Wrapper + aligned HUD below it)
/// to Core_Systems.prefab, either in the currently open Prefab Stage or directly on disk.
/// </summary>
public static class TopHudFixedLayoutTool
{
    private const string CorePrefabPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";

    [MenuItem("Tools/Space Inc/Apply Fixed Top HUD Layout")]
    public static void ApplyLayout()
    {
        PrefabStage currentStage = PrefabStageUtility.GetCurrentPrefabStage();
        if (currentStage != null && currentStage.assetPath == CorePrefabPath && currentStage.prefabContentsRoot != null)
        {
            ApplyToRoot(currentStage.prefabContentsRoot);
            EditorUtility.SetDirty(currentStage.prefabContentsRoot);
            EditorSceneManager.MarkSceneDirty(currentStage.scene);
            Debug.Log("[TopHudFixedLayoutTool] Applied fixed Top HUD layout to active Prefab Stage (Core_Systems.prefab).");
            return;
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(CorePrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"[TopHudFixedLayoutTool] Could not load {CorePrefabPath}");
            return;
        }

        try
        {
            ApplyToRoot(prefabRoot);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, CorePrefabPath);
            Debug.Log("[TopHudFixedLayoutTool] Applied and saved fixed Top HUD layout to Core_Systems.prefab.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void ApplyToRoot(GameObject root)
    {
        Transform mainHud = FindTransformByName(root.transform, "MainHUD");
        if (mainHud == null)
        {
            Debug.LogError("[TopHudFixedLayoutTool] MainHUD not found.");
            return;
        }

        // 1. Top_Bar_Wrapper: fixed height (10 + 148 + 14 = 172px, ending at y = -196)
        Transform topBarWrapper = FindTransformByName(mainHud, "Top_Bar_Wrapper");
        Transform topRow = FindTransformByName(mainHud, "Top_Row");
        Transform textContainer = FindTransformByName(mainHud, "Text_Container");
        Transform multiplierContainer = FindTransformByName(mainHud, "EnergyMultiplierConteiner");
        Transform logisticsContainer = FindTransformByName(mainHud, "LogisticCapContainer");
        Transform thermalBarContainer = FindTransformByName(mainHud, "Thermal_Bar_Container");

        if (topBarWrapper != null)
        {
            VerticalLayoutGroup vlg = topBarWrapper.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                Undo.RecordObject(vlg, "Adjust Top_Bar_Wrapper padding");
                vlg.padding.bottom = 14;
            }
        }

        if (topRow != null)
        {
            RectTransform topRowRt = topRow as RectTransform;
            if (topRowRt != null)
            {
                Undo.RecordObject(topRowRt, "Set Top_Row height to 148");
                topRowRt.sizeDelta = new Vector2(topRowRt.sizeDelta.x, 148f);
            }

            TopRowAutoHeight autoH = topRow.GetComponent<TopRowAutoHeight>();
            if (autoH != null)
            {
                SerializedObject so = new SerializedObject(autoH);
                SerializedProperty minHProp = so.FindProperty("minHeight");
                if (minHProp != null)
                {
                    minHProp.floatValue = 148f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        // 2. Keep EnergyMultiplierConteiner in Text_Container/Row3_Indicators (bottom-left)
        //    and place LogisticCapContainer as the 3rd row of Right_Column (bottom-right, [%] [icon]).
        Transform rightColumn = FindTransformByName(mainHud, "Right_Column");
        if (textContainer != null)
        {
            Transform row3 = textContainer.Find("Row3_Indicators");
            if (row3 == null)
            {
                GameObject row3Go = new GameObject("Row3_Indicators", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                Undo.RegisterCreatedObjectUndo(row3Go, "Create Row3_Indicators");
                row3 = row3Go.transform;
                row3.SetParent(textContainer, false);
                row3.SetAsLastSibling();
            }

            if (row3 is RectTransform row3Rt)
            {
                Undo.RecordObject(row3Rt, "Configure Row3_Indicators RectTransform");
                row3Rt.anchorMin = new Vector2(0f, 1f);
                row3Rt.anchorMax = new Vector2(0f, 1f);
                row3Rt.pivot = new Vector2(0f, 1f);
                row3Rt.sizeDelta = new Vector2(416f, 36f);
            }

            HorizontalLayoutGroup row3Hlg = row3.GetComponent<HorizontalLayoutGroup>();
            if (row3Hlg != null)
            {
                Undo.RecordObject(row3Hlg, "Configure Row3_Indicators HorizontalLayoutGroup");
                row3Hlg.padding = new RectOffset(0, 0, 0, 0);
                row3Hlg.spacing = 20f;
                row3Hlg.childAlignment = TextAnchor.MiddleLeft;
                row3Hlg.childForceExpandWidth = false;
                row3Hlg.childForceExpandHeight = false;
                row3Hlg.childControlWidth = false;
                row3Hlg.childControlHeight = false;
            }

            if (multiplierContainer != null)
            {
                if (multiplierContainer.parent != row3)
                {
                    Undo.SetTransformParent(multiplierContainer, row3, "Move EnergyMultiplierConteiner to Row3_Indicators");
                }
                multiplierContainer.SetSiblingIndex(0);

                if (multiplierContainer is RectTransform multRt)
                {
                    Undo.RecordObject(multRt, "Align EnergyMultiplierConteiner pivot");
                    multRt.pivot = new Vector2(0f, 0.5f);
                }

                Transform multPie = multiplierContainer.Find("MultiplierProgress_Pie");
                if (multPie != null) multPie.SetAsFirstSibling();

                HorizontalLayoutGroup hlg = multiplierContainer.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null)
                {
                    Undo.RecordObject(hlg, "Align EnergyMultiplierConteiner spacing");
                    hlg.padding.left = 8;
                    hlg.spacing = 12f;
                    hlg.childAlignment = TextAnchor.MiddleLeft;
                }
            }

        }

        if (logisticsContainer != null && rightColumn != null)
        {
            if (logisticsContainer.parent != rightColumn)
            {
                Undo.SetTransformParent(logisticsContainer, rightColumn, "Move LogisticCapContainer to Right_Column");
            }
            logisticsContainer.SetAsLastSibling();

            if (logisticsContainer is RectTransform logRt)
            {
                Undo.RecordObject(logRt, "Align LogisticCapContainer pivot");
                logRt.pivot = Vector2.zero;
            }

            Transform logText = logisticsContainer.Find("LogisticCapText");
            Transform logIcon = logisticsContainer.Find("LogisticCapIcon");
            if (logText != null) logText.SetSiblingIndex(0);
            if (logIcon != null) logIcon.SetSiblingIndex(1);

            HorizontalLayoutGroup hlg = logisticsContainer.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                Undo.RecordObject(hlg, "Align LogisticCapContainer alignment");
                hlg.padding.left = 4;
                hlg.padding.right = 0;
                hlg.spacing = 14f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
            }
        }

        // 3. Thermal_Bar_Container: sleek 6px edge bar along bottom of Top_Bar_Wrapper (ignoreLayout = true)
        if (thermalBarContainer != null)
        {
            LayoutElement le = thermalBarContainer.GetComponent<LayoutElement>();
            if (le == null) le = Undo.AddComponent<LayoutElement>(thermalBarContainer.gameObject);
            Undo.RecordObject(le, "Ignore layout on Thermal_Bar_Container");
            le.ignoreLayout = true;

            HorizontalLayoutGroup hlg = thermalBarContainer.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                Undo.RecordObject(hlg, "Disable HorizontalLayoutGroup on Thermal_Bar_Container");
                hlg.enabled = false;
            }

            ContentSizeFitter csf = thermalBarContainer.GetComponent<ContentSizeFitter>();
            if (csf != null)
            {
                Undo.RecordObject(csf, "Disable ContentSizeFitter on Thermal_Bar_Container");
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.enabled = false;
            }

            RectTransform thermalRt = thermalBarContainer as RectTransform;
            if (thermalRt != null)
            {
                Undo.RecordObject(thermalRt, "Anchor Thermal_Bar_Container as edge bar");
                thermalRt.anchorMin = new Vector2(0f, 0f);
                thermalRt.anchorMax = new Vector2(1f, 0f);
                thermalRt.pivot = new Vector2(0.5f, 0f);
                thermalRt.anchoredPosition = new Vector2(0f, 3f);
                thermalRt.sizeDelta = new Vector2(-24f, 6f);
            }

            Transform thermalIcon = thermalBarContainer.Find("Thermal Icon");
            if (thermalIcon != null)
            {
                thermalIcon.gameObject.SetActive(false);
            }

            Transform thermalSlider = thermalBarContainer.Find("ThermalSlider");
            if (thermalSlider is RectTransform sliderRt)
            {
                Undo.RecordObject(sliderRt, "Stretch ThermalSlider inside edge bar");
                sliderRt.anchorMin = Vector2.zero;
                sliderRt.anchorMax = Vector2.one;
                sliderRt.pivot = new Vector2(0.5f, 0.5f);
                sliderRt.anchoredPosition = Vector2.zero;
                sliderRt.sizeDelta = Vector2.zero;
            }

            ThermalBarUI thermalUi = thermalBarContainer.GetComponent<ThermalBarUI>();
            if (thermalUi != null)
            {
                SerializedObject so = new SerializedObject(thermalUi);
                SerializedProperty modeProp = so.FindProperty("overlayEdgeBarMode");
                if (modeProp != null)
                {
                    modeProp.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        if (topBarWrapper is RectTransform wrapperRt)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(wrapperRt);
        }

        // 4. Symmetric Top-Stretch ExpandedContainer + dynamic Left/RightNotificationContainer below it
        Transform expanded = FindTransformByName(mainHud, "ExpandedObjectiveContainer") ?? FindTransformByName(mainHud, "ExpandedContainer");
        if (expanded is RectTransform expRt)
        {
            Undo.RecordObject(expRt, "Set ExpandedContainer to symmetric Top-Stretch");
            float restingH = Mathf.Max(80f, expRt.rect.height > 1f ? expRt.rect.height : expRt.sizeDelta.y);
            float topY = -203f;
            expRt.anchorMin = new Vector2(0f, 1f);
            expRt.anchorMax = new Vector2(1f, 1f);
            expRt.pivot = new Vector2(0.5f, 1f);
            expRt.anchoredPosition = new Vector2(0f, topY);
            expRt.sizeDelta = new Vector2(-40f, restingH);
        }

        Transform leftNotif = FindTransformByName(mainHud, "UpLeftNotificationContainer") ?? FindTransformByName(mainHud, "LeftNotificationContainer");
        if (leftNotif is RectTransform leftRt)
        {
            Undo.RecordObject(leftRt, "Position LeftNotificationContainer below CollapsedContainer");
            leftRt.anchorMin = new Vector2(0f, 1f);
            leftRt.anchorMax = new Vector2(0f, 1f);
            leftRt.pivot = new Vector2(0f, 1f);
            leftRt.anchoredPosition = new Vector2(25f, -308f);
            leftRt.sizeDelta = new Vector2(Mathf.Max(185f, leftRt.sizeDelta.x), 400f);
        }

        Transform rightNotif = FindTransformByName(mainHud, "RightNotificationContainer");
        if (rightNotif is RectTransform rightRt)
        {
            Undo.RecordObject(rightRt, "Position RightNotificationContainer below Top_Bar_Wrapper");
            rightRt.anchorMin = new Vector2(1f, 1f);
            rightRt.anchorMax = new Vector2(1f, 1f);
            rightRt.pivot = new Vector2(1f, 1f);
            rightRt.anchoredPosition = new Vector2(-25f, -212f);
            rightRt.sizeDelta = new Vector2(80f, 444.33f);
        }

        Transform objPanel = FindTransformByName(mainHud, "Objective_notification_panel");
        if (objPanel != null)
        {
            LayoutElement le = objPanel.GetComponent<LayoutElement>();
            if (le != null)
            {
                Undo.RecordObject(le, "Ignore layout on Objective_notification_panel");
                le.ignoreLayout = true;
                le.minWidth = 0f;
                le.minHeight = 0f;
                le.preferredWidth = 0f;
                le.preferredHeight = 0f;
            }

            ObjectiveHUDWidget widget = objPanel.GetComponent<ObjectiveHUDWidget>();
            if (widget != null)
            {
                SerializedObject so = new SerializedObject(widget);
                SerializedProperty leftProp = so.FindProperty("leftNotificationContainer");
                if (leftProp != null && leftNotif != null) leftProp.objectReferenceValue = leftNotif;
                SerializedProperty rightProp = so.FindProperty("rightNotificationContainer");
                if (rightProp != null && rightNotif != null) rightProp.objectReferenceValue = rightNotif;
                SerializedProperty syncProp = so.FindProperty("syncLeftContainerBelowObjectives");
                if (syncProp != null) syncProp.boolValue = true;
                SerializedProperty syncRightProp = so.FindProperty("syncRightContainerWhenExpanded");
                if (syncRightProp != null) syncRightProp.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static Transform FindTransformByName(Transform root, string targetName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName) return t;
        }
        return null;
    }
}
