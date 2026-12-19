using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor utility that structures MainHUD/LeftNotificationContainer/Objective_notification_panel
/// inside Core_Systems.prefab with free RectTransforms (no rigid LayoutGroups inside the card)
/// and a collapsed 80x80 icon identical to NotificationButton.prefab.
/// </summary>
public static class ObjectiveNotificationPanelSetupTool
{
    private const string CorePrefabPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
    private const string RoundedSpriteGuid = "97eddd4f4dee7484b9cdba6c2dd5660b";
    private const string CircleSpriteGuid = "d9cbcf57cba02924bba3aca35c009a25";
    private const string RingSpriteGuid = "be9910d036a5bfc41a98989871ab85cd";
    private const string DefaultIconGuid = "14e88caca59bfeb4fbad9f4dfa4dfa34";
    private const string ClickSoundGuid = "42bda9e2fddd8d744b3e3b463048874c";
    private const string MainFontGuid = "54b1d5fb33cf8cd46be58c19d3af12ab";

    [MenuItem("Tools/Space Inc/Simplify Objective Panel To 1 Row")]
    public static void SimplifyToSingleRowMinimal()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(CorePrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"[ObjectivePanelSetup] Could not load {CorePrefabPath}");
            return;
        }

        try
        {
            Transform panelTransform = FindTransformByName(prefabRoot.transform, "Objective_notification_panel");
            if (panelTransform == null)
            {
                Debug.LogError("[ObjectivePanelSetup] Objective_notification_panel not found in Core_Systems.prefab");
                return;
            }

            ObjectiveHUDWidget widget = panelTransform.GetComponent<ObjectiveHUDWidget>();
            if (widget == null)
            {
                Debug.LogError("[ObjectivePanelSetup] ObjectiveHUDWidget missing on Objective_notification_panel");
                return;
            }

            SerializedObject so = new SerializedObject(widget);
            so.FindProperty("hideStepCounterAndDivider").boolValue = true;
            so.FindProperty("hideRewardDisplay").boolValue = true;
            so.FindProperty("hideHintButton").boolValue = true;
            so.FindProperty("hideProgressText").boolValue = true;
            so.FindProperty("hintDrawerTopOffset").floatValue = 42f;

            GameObject expandedGo = so.FindProperty("expandedContainer").objectReferenceValue as GameObject;
            if (expandedGo != null)
            {
                RectTransform expRt = expandedGo.GetComponent<RectTransform>();
                if (expRt != null)
                {
                    expRt.anchorMin = new Vector2(0f, 1f);
                    expRt.anchorMax = new Vector2(0f, 1f);
                    expRt.pivot = new Vector2(0f, 1f);
                    expRt.anchoredPosition = new Vector2(25f, -270f);
                    expRt.sizeDelta = new Vector2(1030f, 96f);
                }

                // Hide StepCounterText, ProgressText, RewardText, HintButton, CollapseToggleButton, RowDivider
                DeactivateIfFound(expandedGo.transform, "StepCounterText");
                DeactivateIfFound(expandedGo.transform, "ProgressText");
                DeactivateIfFound(expandedGo.transform, "RewardText");
                DeactivateIfFound(expandedGo.transform, "HintButton");
                DeactivateIfFound(expandedGo.transform, "CollapseToggleButton");
                DeactivateIfFound(expandedGo.transform, "RowDivider");

                // Shift ProgressCircle (parent of ProgressCircleFill) to top-right
                Image fillImg = so.FindProperty("progressFillImage").objectReferenceValue as Image;
                if (fillImg != null && fillImg.transform.parent != null && fillImg.transform.parent != expandedGo.transform)
                {
                    RectTransform circleRt = fillImg.transform.parent.GetComponent<RectTransform>();
                    if (circleRt != null)
                    {
                        circleRt.anchoredPosition = new Vector2(-16f, -13f);
                    }
                }

                TMP_Text titleTxt = so.FindProperty("titleText").objectReferenceValue as TMP_Text;
                if (titleTxt != null)
                {
                    RectTransform tRt = titleTxt.rectTransform;
                    tRt.anchorMin = new Vector2(0f, 1f);
                    tRt.anchorMax = new Vector2(1f, 1f);
                    tRt.pivot = new Vector2(0.5f, 1f);
                    tRt.anchoredPosition = new Vector2(21f, -12f);
                    tRt.sizeDelta = new Vector2(-146f, 26f);
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, CorePrefabPath);
            Debug.Log("[ObjectivePanelSetup] Successfully simplified Objective_notification_panel to minimal 1-row layout in Core_Systems.prefab");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void DeactivateIfFound(Transform parent, string childName)
    {
        Transform t = parent.Find(childName);
        if (t != null) t.gameObject.SetActive(false);
    }

    [MenuItem("Tools/Space Inc/Setup Objective Notification Panel")]
    public static void SetupPanel()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(CorePrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"[ObjectivePanelSetup] Could not load {CorePrefabPath}");
            return;
        }

        try
        {
            Transform panelTransform = FindTransformByName(prefabRoot.transform, "Objective_notification_panel");
            if (panelTransform == null)
            {
                Debug.LogError("[ObjectivePanelSetup] Objective_notification_panel not found in Core_Systems.prefab");
                return;
            }

            Transform leftContainer = FindTransformByName(prefabRoot.transform, "LeftNotificationContainer");
            if (leftContainer == null)
            {
                Debug.LogError("[ObjectivePanelSetup] LeftNotificationContainer not found in Core_Systems.prefab");
                return;
            }

            // Place Objective_notification_panel at the top of LeftNotificationContainer
            if (panelTransform.parent != leftContainer)
            {
                panelTransform.SetParent(leftContainer, false);
            }
            panelTransform.SetSiblingIndex(0);

            Sprite roundedSprite = LoadAssetByGuid<Sprite>(RoundedSpriteGuid);
            Sprite circleSprite = LoadAssetByGuid<Sprite>(CircleSpriteGuid);
            Sprite ringSprite = LoadAssetByGuid<Sprite>(RingSpriteGuid);
            Sprite defaultIconSprite = LoadAssetByGuid<Sprite>(DefaultIconGuid);
            AudioClip clickSound = LoadAssetByGuid<AudioClip>(ClickSoundGuid);
            TMP_FontAsset mainFont = LoadAssetByGuid<TMP_FontAsset>(MainFontGuid);

            GameObject panelGo = panelTransform.gameObject;
            ConfigureRootPanel(panelGo);

            // Rebuild children inside Objective_notification_panel only
            for (int i = panelTransform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(panelTransform.GetChild(i).gameObject);
            }

            // Content wrapper (toggled by ObjectiveHUDWidget.SetWidgetVisible)
            GameObject contentGo = CreateUIChild("Content", panelTransform);
            StretchFull(contentGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            // 1) EXPANDED CONTAINER (anchored top-left at CollapsedContainer 25,-270)
            GameObject expandedGo = CreateUIChild("ExpandedContainer", contentGo.transform);
            RectTransform expandedRt = expandedGo.GetComponent<RectTransform>();
            SetTopLeftRect(expandedRt, new Vector2(25f, -270f), new Vector2(1030f, 96f));

            // Border frame (statusAccentGraphic)
            GameObject borderGo = CreateUIChild("Border", expandedGo.transform);
            StretchFull(borderGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = roundedSprite;
            borderImg.type = Image.Type.Sliced;
            borderImg.pixelsPerUnitMultiplier = 3f;
            borderImg.color = new Color(0f, 0.5019608f, 0.9960785f, 1f);
            borderImg.raycastTarget = true;

            // Dark background inside border
            GameObject bgGo = CreateUIChild("Background", expandedGo.transform);
            StretchFull(bgGo.GetComponent<RectTransform>(), 3f, 3f, 3f, 3f);
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = roundedSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.pixelsPerUnitMultiplier = 3f;
            bgImg.color = new Color(0.02f, 0.03f, 0.05f, 0.94f);
            bgImg.raycastTarget = true;

            // Subtle horizontal divider between Row 1 and Row 2
            GameObject rowDividerGo = CreateUIChild("RowDivider", expandedGo.transform);
            RectTransform rowDividerRt = rowDividerGo.GetComponent<RectTransform>();
            rowDividerRt.anchorMin = new Vector2(0f, 1f);
            rowDividerRt.anchorMax = new Vector2(1f, 1f);
            rowDividerRt.pivot = new Vector2(0.5f, 1f);
            rowDividerRt.anchoredPosition = new Vector2(0f, -40f);
            rowDividerRt.sizeDelta = new Vector2(-28f, 1.5f);
            Image rowDividerImg = rowDividerGo.AddComponent<Image>();
            rowDividerImg.color = new Color(0.2f, 0.8f, 1f, 0.22f);
            rowDividerImg.raycastTarget = false;

            Button mainActionBtn = borderGo.AddComponent<Button>();
            mainActionBtn.targetGraphic = bgImg;
            mainActionBtn.transition = Selectable.Transition.ColorTint;

            AttentionPulseEffect pulse = borderGo.AddComponent<AttentionPulseEffect>();
            pulse.backgroundImage = bgImg;
            pulse.iconImage = borderImg;
            pulse.pulseCount = 3;
            pulse.intervalDelay = 2.5f;
            pulse.singleFlashDuration = 0.28f;
            pulse.forcePureBlack = true;

            Color greenAccent = new Color(0.2627451f, 1f, 0.25882354f, 1f);

            // Row 1: StepCounter (left) | ProgressText + ProgressCircle + Hint + Collapse (right)
            TextMeshProUGUI stepCounterTmp = CreateTMP(
                "StepCounterText",
                expandedGo.transform,
                mainFont,
                "OBIETTIVO 1/9",
                20f,
                FontStyles.Bold | FontStyles.Italic,
                greenAccent,
                TextAlignmentOptions.MidlineLeft);
            SetTopLeftRect(stepCounterTmp.rectTransform, new Vector2(16f, -9f), new Vector2(420f, 24f));

            TextMeshProUGUI progressTmp = CreateTMP(
                "ProgressText",
                expandedGo.transform,
                mainFont,
                "0/1",
                20f,
                FontStyles.Italic,
                Color.white,
                TextAlignmentOptions.MidlineRight);
            SetTopRightRect(progressTmp.rectTransform, new Vector2(-114f, -9f), new Vector2(240f, 24f));

            GameObject circleBgGo = CreateUIChild("ProgressCircleBg", expandedGo.transform);
            SetTopRightRect(circleBgGo.GetComponent<RectTransform>(), new Vector2(-16f, -13f), new Vector2(24f, 24f));
            Image circleBgImg = circleBgGo.AddComponent<Image>();
            circleBgImg.sprite = circleSprite;
            circleBgImg.type = Image.Type.Simple;
            circleBgImg.preserveAspect = true;
            circleBgImg.color = new Color(0.14f, 0.18f, 0.24f, 0.9f);
            circleBgImg.raycastTarget = false;

            GameObject circleFillGo = CreateUIChild("ProgressCircleFill", circleBgGo.transform);
            StretchFull(circleFillGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image circleFillImg = circleFillGo.AddComponent<Image>();
            circleFillImg.sprite = circleSprite;
            circleFillImg.type = Image.Type.Filled;
            circleFillImg.preserveAspect = true;
            circleFillImg.fillMethod = Image.FillMethod.Radial360;
            circleFillImg.fillOrigin = (int)Image.Origin360.Top;
            circleFillImg.fillClockwise = true;
            circleFillImg.fillAmount = 0f;
            circleFillImg.color = new Color(0.2f, 0.8f, 1f, 1f);
            circleFillImg.raycastTarget = false;

            Button hintBtn = CreateMiniButton(
                "HintButton",
                expandedGo.transform,
                roundedSprite,
                mainFont,
                "?",
                new Vector2(-46f, -9f),
                new Vector2(26f, 24f),
                greenAccent);

            Button collapseBtn = CreateMiniButton(
                "CollapseToggleButton",
                expandedGo.transform,
                roundedSprite,
                mainFont,
                "-",
                new Vector2(-14f, -9f),
                new Vector2(26f, 24f),
                greenAccent);

            // Row 2: Title (left) | Reward (right)
            TextMeshProUGUI titleTmp = CreateTMP(
                "TitleText",
                expandedGo.transform,
                mainFont,
                "Costruisci il primo Emettitore",
                23f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.MidlineLeft);
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 16f;
            titleTmp.fontSizeMax = 23f;
            titleTmp.overflowMode = TextOverflowModes.Ellipsis;
            RectTransform titleRt = titleTmp.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(21f, -12f);
            titleRt.sizeDelta = new Vector2(-146f, 26f);

            TextMeshProUGUI inlineHintTmp = CreateTMP(
                "InlineHintText",
                expandedGo.transform,
                mainFont,
                "APRI [RICERCHE] E ACQUISTA 'PROTOCOLLI DI ESPANSIONE'.",
                15f,
                FontStyles.Normal,
                new Color(0.78f, 0.94f, 1f, 0.96f),
                TextAlignmentOptions.TopLeft);
            inlineHintTmp.enableAutoSizing = true;
            inlineHintTmp.fontSizeMin = 12f;
            inlineHintTmp.fontSizeMax = 15f;
            inlineHintTmp.textWrappingMode = TextWrappingModes.Normal;
            inlineHintTmp.overflowMode = TextOverflowModes.Ellipsis;
            RectTransform inlineHintRt = inlineHintTmp.rectTransform;
            inlineHintRt.anchorMin = Vector2.zero;
            inlineHintRt.anchorMax = Vector2.one;
            inlineHintRt.pivot = new Vector2(0.5f, 0.5f);
            inlineHintRt.offsetMin = new Vector2(94f, 14f);
            inlineHintRt.offsetMax = new Vector2(-16f, -42f);

            stepCounterTmp.gameObject.SetActive(false);
            progressTmp.gameObject.SetActive(false);
            rowDividerGo.SetActive(false);
            hintBtn.gameObject.SetActive(false);
            collapseBtn.gameObject.SetActive(false);

            TextMeshProUGUI rewardTmp = CreateTMP(
                "RewardText",
                expandedGo.transform,
                mainFont,
                "+15 Iridio",
                22f,
                FontStyles.Bold,
                new Color(1f, 0.84f, 0.42f, 1f),
                TextAlignmentOptions.MidlineRight);
            rewardTmp.enableAutoSizing = true;
            rewardTmp.fontSizeMin = 15f;
            rewardTmp.fontSizeMax = 22f;
            rewardTmp.overflowMode = TextOverflowModes.Ellipsis;
            SetTopRightRect(rewardTmp.rectTransform, new Vector2(-14f, -46f), new Vector2(240f, 34f));

            rewardTmp.gameObject.SetActive(false);

            // 2) COLLAPSED CONTAINER (80x80 icon always visible on far left as toggle)
            GameObject collapsedGo = CreateUIChild("CollapsedContainer", contentGo.transform);
            SetTopLeftRect(collapsedGo.GetComponent<RectTransform>(), new Vector2(25f, -270f), new Vector2(80f, 80f));

            Image collapsedRootImg = collapsedGo.AddComponent<Image>();
            collapsedRootImg.sprite = circleSprite;
            collapsedRootImg.color = new Color(1f, 0.16470589f, 0.42745098f, 1f);
            collapsedRootImg.raycastTarget = true;

            Button expandBtn = collapsedGo.AddComponent<Button>();
            expandBtn.targetGraphic = collapsedRootImg;
            expandBtn.transition = Selectable.Transition.ColorTint;

            UISoundController soundCtrl = collapsedGo.AddComponent<UISoundController>();
            soundCtrl.clickSound = clickSound;
            soundCtrl.volume = 1f;
            soundCtrl.pitchRandom = 0.05f;

            // Inner 75x75 black circle
            GameObject iconBgGo = CreateUIChild("Background", collapsedGo.transform);
            RectTransform iconBgRt = iconBgGo.GetComponent<RectTransform>();
            iconBgRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconBgRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconBgRt.pivot = new Vector2(0.5f, 0.5f);
            iconBgRt.anchoredPosition = Vector2.zero;
            iconBgRt.sizeDelta = new Vector2(75f, 75f);
            Image iconBgImg = iconBgGo.AddComponent<Image>();
            iconBgImg.sprite = circleSprite;
            iconBgImg.color = Color.black;
            iconBgImg.raycastTarget = true;

            // Outer 80x80 Ring (ThemedUIElement type 3 = ButtonSecondary)
            GameObject ringGo = CreateUIChild("Ring", collapsedGo.transform);
            StretchFull(ringGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image ringImg = ringGo.AddComponent<Image>();
            ringImg.sprite = ringSprite;
            ringImg.color = new Color(0.7372549f, 0.07450981f, 0.99607843f, 1f);
            ringImg.raycastTarget = false;
            ThemedUIElement ringTheme = ringGo.AddComponent<ThemedUIElement>();
            ringTheme.type = UIStyleType.ButtonSecondary;

            // Center 40x40 Icon_Img (ThemedUIElement type 3 = ButtonSecondary)
            GameObject iconImgGo = CreateUIChild("Icon_Img", collapsedGo.transform);
            RectTransform iconImgRt = iconImgGo.GetComponent<RectTransform>();
            iconImgRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconImgRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconImgRt.pivot = new Vector2(0.5f, 0.5f);
            iconImgRt.anchoredPosition = Vector2.zero;
            iconImgRt.sizeDelta = new Vector2(40f, 40f);
            Image iconGraphic = iconImgGo.AddComponent<Image>();
            iconGraphic.sprite = defaultIconSprite;
            iconGraphic.color = new Color(0.7372549f, 0.07450981f, 0.99607843f, 1f);
            iconGraphic.raycastTarget = false;
            ThemedUIElement iconTheme = iconImgGo.AddComponent<ThemedUIElement>();
            iconTheme.type = UIStyleType.ButtonSecondary;

            ColorInvertEffect invert = collapsedGo.AddComponent<ColorInvertEffect>();
            invert.backgroundFill = iconBgImg;
            invert.iconGraphic = iconGraphic;
            invert.duration = 0.1f;

            collapsedGo.SetActive(true);

            // Wire ObjectiveHUDWidget
            ObjectiveHUDWidget widget = panelGo.GetComponent<ObjectiveHUDWidget>();
            if (widget == null) widget = panelGo.AddComponent<ObjectiveHUDWidget>();

            SerializedObject so = new SerializedObject(widget);
            so.FindProperty("widgetCanvasGroup").objectReferenceValue = panelGo.GetComponent<CanvasGroup>();
            so.FindProperty("contentRoot").objectReferenceValue = contentGo;
            so.FindProperty("expandedContainer").objectReferenceValue = expandedGo;
            so.FindProperty("collapsedContainer").objectReferenceValue = collapsedGo;
            so.FindProperty("stepCounterText").objectReferenceValue = stepCounterTmp;
            so.FindProperty("titleText").objectReferenceValue = titleTmp;
            so.FindProperty("progressText").objectReferenceValue = progressTmp;
            so.FindProperty("rewardText").objectReferenceValue = rewardTmp;
            so.FindProperty("progressFillImage").objectReferenceValue = circleFillImg;
            so.FindProperty("progressSlider").objectReferenceValue = null;
            so.FindProperty("mainActionButton").objectReferenceValue = mainActionBtn;
            so.FindProperty("hintButton").objectReferenceValue = hintBtn;
            so.FindProperty("collapseToggleButton").objectReferenceValue = collapseBtn;
            so.FindProperty("expandButton").objectReferenceValue = expandBtn;
            so.FindProperty("claimPulseEffect").objectReferenceValue = pulse;
            so.FindProperty("hintDrawerText").objectReferenceValue = inlineHintTmp;
            so.FindProperty("hintDrawerTopOffset").floatValue = 42f;
            so.FindProperty("layoutElement").objectReferenceValue = panelGo.GetComponent<LayoutElement>();
            so.FindProperty("expandedSize").vector2Value = new Vector2(1030f, 96f);
            so.FindProperty("collapsedSize").vector2Value = new Vector2(80f, 80f);
            so.FindProperty("statusAccentGraphic").objectReferenceValue = borderImg;
            so.FindProperty("rowDividerGraphic").objectReferenceValue = rowDividerImg;
            so.FindProperty("inProgressColor").colorValue = new Color(0.2f, 0.8f, 1f, 1f);
            so.FindProperty("readyToClaimColor").colorValue = new Color(0.3f, 1f, 0.55f, 1f);
            so.FindProperty("hideDuringTransit").boolValue = true;
            so.FindProperty("hideStepCounterAndDivider").boolValue = true;
            so.FindProperty("hideRewardDisplay").boolValue = true;
            so.FindProperty("hideHintButton").boolValue = true;
            so.FindProperty("hideProgressText").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, CorePrefabPath);
            Debug.Log("[ObjectivePanelSetup] Successfully configured LeftNotificationContainer/Objective_notification_panel in Core_Systems.prefab");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void ConfigureRootPanel(GameObject panelGo)
    {
        RectTransform rt = panelGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(390f, 118f);
        rt.localScale = Vector3.one;

        // Clean root components so CollapsedContainer (80x80 circle) has no rectangular frame behind it
        ThemedUIElement themed = panelGo.GetComponent<ThemedUIElement>();
        if (themed != null) Object.DestroyImmediate(themed);

        AttentionPulseEffect oldPulse = panelGo.GetComponent<AttentionPulseEffect>();
        if (oldPulse != null) Object.DestroyImmediate(oldPulse);

        Button oldBtn = panelGo.GetComponent<Button>();
        if (oldBtn != null) Object.DestroyImmediate(oldBtn);

        Image oldImg = panelGo.GetComponent<Image>();
        if (oldImg != null) Object.DestroyImmediate(oldImg);

        LayoutElement le = panelGo.GetComponent<LayoutElement>();
        if (le == null) le = panelGo.AddComponent<LayoutElement>();
        le.preferredWidth = 390f;
        le.preferredHeight = 118f;
        le.minWidth = 390f;
        le.minHeight = 118f;

        CanvasGroup cg = panelGo.GetComponent<CanvasGroup>();
        if (cg == null) cg = panelGo.AddComponent<CanvasGroup>();
        cg.alpha = 1f;
        cg.interactable = true;
        cg.blocksRaycasts = true;
    }

    private static GameObject CreateUIChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void StretchFull(RectTransform rt, float left, float right, float top, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    private static void SetTopLeftRect(RectTransform rt, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
    }

    private static void SetTopRightRect(RectTransform rt, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
    }

    private static TextMeshProUGUI CreateTMP(
        string name,
        Transform parent,
        TMP_FontAsset font,
        string text,
        float fontSize,
        FontStyles style,
        Color color,
        TextAlignmentOptions alignment)
    {
        GameObject go = CreateUIChild(name, parent);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button CreateMiniButton(
        string name,
        Transform parent,
        Sprite roundedSprite,
        TMP_FontAsset font,
        string label,
        Vector2 topRightPos,
        Vector2 size,
        Color bgColor)
    {
        GameObject go = CreateUIChild(name, parent);
        SetTopRightRect(go.GetComponent<RectTransform>(), topRightPos, size);

        Image img = go.AddComponent<Image>();
        img.sprite = roundedSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 2f;
        img.color = bgColor;

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        TextMeshProUGUI tmp = CreateTMP(
            "Label",
            go.transform,
            font,
            label,
            15f,
            FontStyles.Bold,
            new Color(0.1f, 0.1f, 0.1f, 1f),
            TextAlignmentOptions.Center);
        StretchFull(tmp.rectTransform, 0f, 0f, 0f, 0f);

        return btn;
    }

    private static Transform FindTransformByName(Transform root, string targetName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName) return t;
        }
        return null;
    }

    private static T LoadAssetByGuid<T>(string guid) where T : Object
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<T>(path);
    }
}
