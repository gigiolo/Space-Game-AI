using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tool Editor per creare il Prefab della scheda sonda (Assets/Prefabs_UI/HoloProbeDock.prefab)
/// e configurare l'oggetto HoloProbeDockUI gia' presente in Core_Systems.prefab.
/// </summary>
public static class HoloProbeDockBuilder
{
    private const string CoreSystemsPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
    private const string CardPrefabPath = "Assets/Prefabs_UI/HoloProbeDock.prefab";

    // GUID asset di stile gia' usati nel progetto (ActiveDroneSlotPrefab / Core_Systems)
    private const string FontGuid = "54b1d5fb33cf8cd46be58c19d3af12ab";        // Orbitron-Regular SDF
    private const string PanelSpriteGuid = "97eddd4f4dee7484b9cdba6c2dd5660b"; // Frame 9-slice UI
    private const string CircleSpriteGuid = "326c457f5e53f254caa60b15d3934c15"; // Circle UI

    [MenuItem("Aetheris/UI/Configura HoloProbeDockUI e Prefab HoloProbeDock")]
    public static void BuildAll()
    {
        HoloProbeCardUI cardPrefab = CreateOrUpdateCardPrefab();
        if (cardPrefab == null)
        {
            Debug.LogError("[HoloProbeDockBuilder] Creazione di HoloProbeDock.prefab fallita.");
            return;
        }

        ConfigureCoreSystemsDock(cardPrefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[HoloProbeDockBuilder] Configurazione completata: HoloProbeDock.prefab creato e HoloProbeDockUI in Core_Systems.prefab impostato!");
    }

    private static HoloProbeCardUI CreateOrUpdateCardPrefab()
    {
        GameObject existingAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CardPrefabPath);
        if (existingAsset != null)
        {
            HoloProbeCardUI existingCard = existingAsset.GetComponent<HoloProbeCardUI>();
            if (existingCard != null) return existingCard;
        }

        TMP_FontAsset font = LoadByGuid<TMP_FontAsset>(FontGuid);
        Sprite panelSprite = LoadByGuid<Sprite>(PanelSpriteGuid);
        Sprite circleSprite = LoadByGuid<Sprite>(CircleSpriteGuid);

        GameObject root = new GameObject("HoloProbeDock", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement), typeof(HoloProbeCardUI));
        RectTransform rootRt = root.GetComponent<RectTransform>();
        rootRt.sizeDelta = new Vector2(220f, 220f);

        LayoutElement le = root.GetComponent<LayoutElement>();
        le.minWidth = 220f;
        le.minHeight = 220f;
        le.preferredWidth = 220f;
        le.preferredHeight = 220f;
        le.flexibleWidth = 0f;
        le.flexibleHeight = 0f;

        Image bgImg = root.GetComponent<Image>();
        if (panelSprite != null)
        {
            bgImg.sprite = panelSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.pixelsPerUnitMultiplier = 2.5f;
        }
        bgImg.color = new Color(0.05f, 0.14f, 0.24f, 0.96f);

        Outline outline = root.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0.85f, 1f, 0.65f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        Button cardButton = root.GetComponent<Button>();
        cardButton.targetGraphic = bgImg;

        // 1. Header: Stato a sinistra + Pillola Tier a destra
        TextMeshProUGUI stateText = CreateTMP("StateText", root.transform, font, "IN VIAGGIO", 14f, FontStyles.Bold, new Color(0.25f, 0.92f, 1f, 1f), TextAlignmentOptions.MidlineLeft);
        RectTransform stateRt = stateText.rectTransform;
        stateRt.anchorMin = new Vector2(0.07f, 0.79f);
        stateRt.anchorMax = new Vector2(0.68f, 0.94f);
        stateRt.offsetMin = Vector2.zero;
        stateRt.offsetMax = Vector2.zero;

        GameObject tierBadge = new GameObject("TierBadge", typeof(RectTransform), typeof(Image));
        tierBadge.transform.SetParent(root.transform, false);
        RectTransform tierRt = tierBadge.GetComponent<RectTransform>();
        tierRt.anchorMin = new Vector2(0.69f, 0.78f);
        tierRt.anchorMax = new Vector2(0.93f, 0.94f);
        tierRt.offsetMin = Vector2.zero;
        tierRt.offsetMax = Vector2.zero;
        Image tierBg = tierBadge.GetComponent<Image>();
        if (panelSprite != null)
        {
            tierBg.sprite = panelSprite;
            tierBg.type = Image.Type.Sliced;
            tierBg.pixelsPerUnitMultiplier = 4f;
        }
        tierBg.color = new Color(0f, 0.45f, 0.68f, 0.92f);

        TextMeshProUGUI tierText = CreateTMP("TierText", tierBadge.transform, font, "T1", 13.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        StretchFull(tierText.rectTransform);

        // 2. Corpo centrale: Nome destinazione
        TextMeshProUGUI targetNameText = CreateTMP("TargetName", root.transform, font, "SETTORE ALPHA", 20f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        RectTransform nameRt = targetNameText.rectTransform;
        nameRt.anchorMin = new Vector2(0.07f, 0.36f);
        nameRt.anchorMax = new Vector2(0.93f, 0.76f);
        nameRt.offsetMin = Vector2.zero;
        nameRt.offsetMax = Vector2.zero;
        targetNameText.enableAutoSizing = true;
        targetNameText.fontSizeMin = 13f;
        targetNameText.fontSizeMax = 21f;
        targetNameText.textWrappingMode = TextWrappingModes.Normal;
        targetNameText.overflowMode = TextOverflowModes.Ellipsis;

        // 3A. Gruppo In Viaggio (barra progresso + countdown)
        GameObject flightGroup = new GameObject("FlightGroup", typeof(RectTransform));
        flightGroup.transform.SetParent(root.transform, false);
        RectTransform fgRt = flightGroup.GetComponent<RectTransform>();
        fgRt.anchorMin = new Vector2(0.07f, 0.07f);
        fgRt.anchorMax = new Vector2(0.93f, 0.34f);
        fgRt.offsetMin = Vector2.zero;
        fgRt.offsetMax = Vector2.zero;

        GameObject barBg = new GameObject("ProgressBarBg", typeof(RectTransform), typeof(Image));
        barBg.transform.SetParent(flightGroup.transform, false);
        RectTransform barBgRt = barBg.GetComponent<RectTransform>();
        barBgRt.anchorMin = new Vector2(0f, 0.68f);
        barBgRt.anchorMax = new Vector2(1f, 0.92f);
        barBgRt.offsetMin = Vector2.zero;
        barBgRt.offsetMax = Vector2.zero;
        Image barBgImg = barBg.GetComponent<Image>();
        barBgImg.color = new Color(0.02f, 0.06f, 0.12f, 0.95f);

        GameObject barFill = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        barFill.transform.SetParent(barBg.transform, false);
        StretchFull(barFill.GetComponent<RectTransform>());
        Image progressFillImg = barFill.GetComponent<Image>();
        if (panelSprite != null)
        {
            progressFillImg.sprite = panelSprite;
        }
        else if (circleSprite != null)
        {
            progressFillImg.sprite = circleSprite;
        }
        progressFillImg.type = Image.Type.Filled;
        progressFillImg.fillMethod = Image.FillMethod.Horizontal;
        progressFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        progressFillImg.fillAmount = 0.5f;
        progressFillImg.color = new Color(0f, 0.90f, 1f, 1f);

        TextMeshProUGUI timerText = CreateTMP("TimerText", flightGroup.transform, font, "02:14", 18f, FontStyles.Bold, new Color(1f, 0.78f, 0.25f, 1f), TextAlignmentOptions.Center);
        RectTransform tmRt = timerText.rectTransform;
        tmRt.anchorMin = new Vector2(0f, 0f);
        tmRt.anchorMax = new Vector2(1f, 0.62f);
        tmRt.offsetMin = Vector2.zero;
        tmRt.offsetMax = Vector2.zero;

        // 3B. Gruppo Arrivata (pulsante APRI LOG)
        GameObject readyGroup = new GameObject("ReadyGroup", typeof(RectTransform));
        readyGroup.transform.SetParent(root.transform, false);
        RectTransform rgRt = readyGroup.GetComponent<RectTransform>();
        rgRt.anchorMin = new Vector2(0.07f, 0.07f);
        rgRt.anchorMax = new Vector2(0.93f, 0.34f);
        rgRt.offsetMin = Vector2.zero;
        rgRt.offsetMax = Vector2.zero;

        GameObject logBtnGo = new GameObject("BTN_OpenLog", typeof(RectTransform), typeof(Image), typeof(Button));
        logBtnGo.transform.SetParent(readyGroup.transform, false);
        StretchFull(logBtnGo.GetComponent<RectTransform>());
        Image logBtnBg = logBtnGo.GetComponent<Image>();
        if (panelSprite != null)
        {
            logBtnBg.sprite = panelSprite;
            logBtnBg.type = Image.Type.Sliced;
            logBtnBg.pixelsPerUnitMultiplier = 3f;
        }
        logBtnBg.color = new Color(0.10f, 0.78f, 0.44f, 1f);
        Button openLogBtn = logBtnGo.GetComponent<Button>();
        openLogBtn.targetGraphic = logBtnBg;

        TextMeshProUGUI openLogTxt = CreateTMP("Label", logBtnGo.transform, font, "APRI LOG", 16f, FontStyles.Bold, new Color(0.02f, 0.08f, 0.05f, 1f), TextAlignmentOptions.Center);
        StretchFull(openLogTxt.rectTransform);
        readyGroup.SetActive(false);

        // 3C. Gruppo Baia Libera
        GameObject freeGroup = new GameObject("FreeGroup", typeof(RectTransform));
        freeGroup.transform.SetParent(root.transform, false);
        RectTransform frRt = freeGroup.GetComponent<RectTransform>();
        frRt.anchorMin = new Vector2(0.07f, 0.07f);
        frRt.anchorMax = new Vector2(0.93f, 0.34f);
        frRt.offsetMin = Vector2.zero;
        frRt.offsetMax = Vector2.zero;

        TextMeshProUGUI freeHintText = CreateTMP("HintText", freeGroup.transform, font, "Scegli settore", 14f, FontStyles.Normal, new Color(0.58f, 0.82f, 0.96f, 0.85f), TextAlignmentOptions.Center);
        StretchFull(freeHintText.rectTransform);
        freeGroup.SetActive(false);

        // Collega tutti i campi serializzati di HoloProbeCardUI
        HoloProbeCardUI cardComp = root.GetComponent<HoloProbeCardUI>();
        SerializedObject so = new SerializedObject(cardComp);
        so.FindProperty("cardButton").objectReferenceValue = cardButton;
        so.FindProperty("cardBackground").objectReferenceValue = bgImg;
        so.FindProperty("cardOutline").objectReferenceValue = outline;
        so.FindProperty("stateText").objectReferenceValue = stateText;
        so.FindProperty("tierBadgeRoot").objectReferenceValue = tierBadge;
        so.FindProperty("tierBadgeBackground").objectReferenceValue = tierBg;
        so.FindProperty("tierText").objectReferenceValue = tierText;
        so.FindProperty("targetNameText").objectReferenceValue = targetNameText;
        so.FindProperty("flightGroup").objectReferenceValue = flightGroup;
        so.FindProperty("progressFillImage").objectReferenceValue = progressFillImg;
        so.FindProperty("timerText").objectReferenceValue = timerText;
        so.FindProperty("readyGroup").objectReferenceValue = readyGroup;
        so.FindProperty("openLogButton").objectReferenceValue = openLogBtn;
        so.FindProperty("openLogButtonText").objectReferenceValue = openLogTxt;
        so.FindProperty("freeGroup").objectReferenceValue = freeGroup;
        so.FindProperty("freeHintText").objectReferenceValue = freeHintText;
        so.FindProperty("applyStateColors").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject savedAsset = PrefabUtility.SaveAsPrefabAsset(root, CardPrefabPath);
        Object.DestroyImmediate(root);

        return savedAsset != null ? savedAsset.GetComponent<HoloProbeCardUI>() : null;
    }

    private static void ConfigureCoreSystemsDock(HoloProbeCardUI cardPrefab)
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(CoreSystemsPath);
        if (prefabRoot == null)
        {
            Debug.LogError("[HoloProbeDockBuilder] Impossibile caricare Core_Systems.prefab.");
            return;
        }

        try
        {
            Transform dockTransform = FindChildRecursive(prefabRoot.transform, "HoloProbeDockUI");
            if (dockTransform == null)
            {
                Debug.LogError("[HoloProbeDockBuilder] HoloProbeDockUI non trovato in Core_Systems.prefab.");
                return;
            }

            GameObject dockGo = dockTransform.gameObject;

            // Rimuovi eventuale UIPopupEffect dal root per evitare conflitti quando alterna tra collassato ed espanso
            UIPopupEffect legacyEffect = dockGo.GetComponent<UIPopupEffect>();
            if (legacyEffect != null)
            {
                Object.DestroyImmediate(legacyEffect, true);
            }

            Transform visuals = dockTransform.Find("Visuals");
            if (visuals == null)
            {
                Debug.LogError("[HoloProbeDockBuilder] Visuals non trovato sotto HoloProbeDockUI.");
                return;
            }

            Transform window = visuals.Find("Window");
            if (window == null)
            {
                Debug.LogError("[HoloProbeDockBuilder] Window non trovato sotto Visuals.");
                return;
            }

            // 1. Aggiorna titolo Header e pulisci vecchio onClick di BTN_Close (ereditato da Research_Panel)
            Transform header = window.Find("Header");
            Button closeBtn = null;
            if (header != null)
            {
                Transform titleTrans = header.Find("Text (TMP)");
                if (titleTrans != null)
                {
                    TextMeshProUGUI titleTmp = titleTrans.GetComponent<TextMeshProUGUI>();
                    if (titleTmp != null) titleTmp.text = "FLOTTA SONDE";
                }

                Transform infoTrans = header.Find("BTN_Info");
                if (infoTrans != null)
                {
                    InfoButtonTrigger infoTrigger = infoTrans.GetComponent<InfoButtonTrigger>();
                    if (infoTrigger != null)
                    {
                        SerializedObject infoSo = new SerializedObject(infoTrigger);
                        SerializedProperty tProp = infoSo.FindProperty("infoTitle");
                        SerializedProperty cProp = infoSo.FindProperty("infoContent");
                        if (tProp != null) tProp.stringValue = "Flotta Sonde";
                        if (cProp != null) cProp.stringValue = "Controlla lo stato delle tue sonde nello spazio.\nTocca una sonda in viaggio per inquadrarne il settore, oppure premi APRI LOG al suo arrivo.";
                        infoSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                Transform closeTrans = header.Find("BTN_Close") ?? header.Find("CloseButton");
                if (closeTrans == null)
                {
                    TMP_FontAsset closeFont = LoadByGuid<TMP_FontAsset>(FontGuid);
                    Sprite closeSprite = LoadByGuid<Sprite>(PanelSpriteGuid);

                    GameObject closeGo = new GameObject("BTN_Close", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                    closeGo.transform.SetParent(header, false);
                    RectTransform cRt = closeGo.GetComponent<RectTransform>();
                    cRt.anchorMin = new Vector2(1f, 1f);
                    cRt.anchorMax = new Vector2(1f, 1f);
                    cRt.pivot = new Vector2(0.5f, 0.5f);
                    cRt.anchoredPosition = new Vector2(-50f, -50f);
                    cRt.sizeDelta = new Vector2(60f, 60f);

                    LayoutElement cLe = closeGo.GetComponent<LayoutElement>();
                    cLe.ignoreLayout = true;

                    Image cImg = closeGo.GetComponent<Image>();
                    if (closeSprite != null)
                    {
                        cImg.sprite = closeSprite;
                        cImg.type = Image.Type.Sliced;
                        cImg.pixelsPerUnitMultiplier = 3f;
                    }
                    cImg.color = new Color(0.06f, 0.16f, 0.28f, 0.95f);

                    closeBtn = closeGo.GetComponent<Button>();
                    closeBtn.targetGraphic = cImg;

                    TextMeshProUGUI closeTxt = CreateTMP("Text (TMP)", closeGo.transform, closeFont, "X", 28f, FontStyles.Bold, new Color(0.36f, 0.70f, 1f, 1f), TextAlignmentOptions.Center);
                    StretchFull(closeTxt.rectTransform);
                }
                else
                {
                    closeBtn = closeTrans.GetComponent<Button>();
                    if (closeBtn != null)
                    {
                        SerializedObject btnSo = new SerializedObject(closeBtn);
                        SerializedProperty callsProp = btnSo.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
                        if (callsProp != null)
                        {
                            callsProp.ClearArray();
                            btnSo.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }
                }
            }

            // 2. Usa CarouselScroll esistente dentro Window o crealo se mancante
            Transform existingScroll = window.Find("CarouselScroll");
            ScrollRect scrollRect;
            Transform contentTransform;
            if (existingScroll != null && existingScroll.GetComponent<ScrollRect>() != null)
            {
                scrollRect = existingScroll.GetComponent<ScrollRect>();
                contentTransform = scrollRect.content != null ? scrollRect.content.transform : FindChildRecursive(existingScroll, "Content");
            }
            else
            {
                GameObject scrollGo = new GameObject("CarouselScroll", typeof(RectTransform), typeof(ScrollRect), typeof(LayoutElement));
                scrollGo.transform.SetParent(window, false);

                LayoutElement scrollLe = scrollGo.GetComponent<LayoutElement>();
                scrollLe.flexibleHeight = 1f;
                scrollLe.flexibleWidth = 1f;
                scrollLe.minHeight = 230f;

                scrollRect = scrollGo.GetComponent<ScrollRect>();
                scrollRect.horizontal = true;
                scrollRect.vertical = false;
                scrollRect.movementType = ScrollRect.MovementType.Elastic;
                scrollRect.elasticity = 0.12f;
                scrollRect.inertia = true;
                scrollRect.decelerationRate = 0.135f;

                GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
                viewportGo.transform.SetParent(scrollGo.transform, false);
                StretchFull(viewportGo.GetComponent<RectTransform>());
                Image vpImg = viewportGo.GetComponent<Image>();
                vpImg.color = new Color(0f, 0f, 0f, 0.01f);

                GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
                contentGo.transform.SetParent(viewportGo.transform, false);
                RectTransform contentRt = contentGo.GetComponent<RectTransform>();
                contentRt.anchorMin = new Vector2(0f, 0.5f);
                contentRt.anchorMax = new Vector2(0f, 0.5f);
                contentRt.pivot = new Vector2(0f, 0.5f);
                contentRt.anchoredPosition = Vector2.zero;
                contentRt.sizeDelta = new Vector2(0f, 224f);

                HorizontalLayoutGroup hlg = contentGo.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 18f;
                hlg.padding = new RectOffset(10, 10, 0, 0);
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

                scrollRect.viewport = viewportGo.GetComponent<RectTransform>();
                scrollRect.content = contentRt;
                contentTransform = contentGo.transform;
            }

            // 3. Preserva CollapsedProbeButton esistente (spostandolo su dockTransform se era dentro Header/Visuals)
            Transform existingCollapsed = FindChildRecursive(dockTransform, "CollapsedProbeButton");
            GameObject collapsedGo;
            Button expandBtn;
            Image ringImg;
            TextMeshProUGUI colStatusTxt;
            TextMeshProUGUI colCountTxt;
            GameObject readyDotGo;

            if (existingCollapsed != null)
            {
                if (existingCollapsed.IsChildOf(visuals))
                {
                    existingCollapsed.SetParent(dockTransform, worldPositionStays: true);
                }
                collapsedGo = existingCollapsed.gameObject;
                expandBtn = collapsedGo.GetComponent<Button>() ?? collapsedGo.GetComponentInChildren<Button>(true);
                Transform ringT = existingCollapsed.Find("Ring");
                ringImg = ringT != null ? ringT.GetComponent<Image>() : null;
                Transform statusT = existingCollapsed.Find("StatusText");
                colStatusTxt = statusT != null ? statusT.GetComponent<TextMeshProUGUI>() : null;
                Transform countT = existingCollapsed.Find("CountText");
                colCountTxt = countT != null ? countT.GetComponent<TextMeshProUGUI>() : null;
                Transform dotT = existingCollapsed.Find("ReadyDot");
                readyDotGo = dotT != null ? dotT.gameObject : null;
            }
            else
            {
                TMP_FontAsset font = LoadByGuid<TMP_FontAsset>(FontGuid);
                Sprite circleSprite = LoadByGuid<Sprite>(CircleSpriteGuid);
                Sprite panelSprite = LoadByGuid<Sprite>(PanelSpriteGuid);

                collapsedGo = new GameObject("CollapsedProbeButton", typeof(RectTransform), typeof(Image), typeof(Button));
                collapsedGo.transform.SetParent(dockTransform, false);
                RectTransform colRt = collapsedGo.GetComponent<RectTransform>();
                colRt.anchorMin = new Vector2(0.5f, 0.5f);
                colRt.anchorMax = new Vector2(0.5f, 0.5f);
                colRt.pivot = new Vector2(0.5f, 0.5f);
                colRt.anchoredPosition = new Vector2(0f, -545f);
                colRt.sizeDelta = new Vector2(110f, 110f);

                Image colBg = collapsedGo.GetComponent<Image>();
                colBg.sprite = circleSprite != null ? circleSprite : panelSprite;
                colBg.color = new Color(0.04f, 0.12f, 0.22f, 0.95f);

                expandBtn = collapsedGo.GetComponent<Button>();
                expandBtn.targetGraphic = colBg;

                GameObject ringGo = new GameObject("Ring", typeof(RectTransform), typeof(Image));
                ringGo.transform.SetParent(collapsedGo.transform, false);
                RectTransform ringRt = ringGo.GetComponent<RectTransform>();
                ringRt.anchorMin = Vector2.zero;
                ringRt.anchorMax = Vector2.one;
                ringRt.offsetMin = new Vector2(-5f, -5f);
                ringRt.offsetMax = new Vector2(5f, 5f);
                ringImg = ringGo.GetComponent<Image>();
                ringImg.sprite = circleSprite != null ? circleSprite : panelSprite;
                ringImg.color = new Color(0f, 0.85f, 1f, 0.60f);
                ringImg.raycastTarget = false;
                ringGo.transform.SetAsFirstSibling();

                colStatusTxt = CreateTMP("StatusText", collapsedGo.transform, font, "SONDE", 15f, FontStyles.Bold, new Color(0.55f, 0.92f, 1f, 1f), TextAlignmentOptions.Center);
                colStatusTxt.rectTransform.anchorMin = new Vector2(0.08f, 0.50f);
                colStatusTxt.rectTransform.anchorMax = new Vector2(0.92f, 0.84f);
                colStatusTxt.rectTransform.offsetMin = Vector2.zero;
                colStatusTxt.rectTransform.offsetMax = Vector2.zero;

                colCountTxt = CreateTMP("CountText", collapsedGo.transform, font, "0/3", 24f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                colCountTxt.rectTransform.anchorMin = new Vector2(0.08f, 0.14f);
                colCountTxt.rectTransform.anchorMax = new Vector2(0.92f, 0.54f);
                colCountTxt.rectTransform.offsetMin = Vector2.zero;
                colCountTxt.rectTransform.offsetMax = Vector2.zero;

                readyDotGo = new GameObject("ReadyDot", typeof(RectTransform), typeof(Image));
                readyDotGo.transform.SetParent(collapsedGo.transform, false);
                RectTransform dotRt = readyDotGo.GetComponent<RectTransform>();
                dotRt.anchorMin = new Vector2(1f, 1f);
                dotRt.anchorMax = new Vector2(1f, 1f);
                dotRt.pivot = new Vector2(0.5f, 0.5f);
                dotRt.anchoredPosition = new Vector2(-12f, -12f);
                dotRt.sizeDelta = new Vector2(24f, 24f);
                Image dotImg = readyDotGo.GetComponent<Image>();
                dotImg.sprite = circleSprite != null ? circleSprite : panelSprite;
                dotImg.color = new Color(0.15f, 1f, 0.55f, 1f);
                dotImg.raycastTarget = false;
                readyDotGo.SetActive(false);
            }

            // 4. Aggiungi e collega il componente HoloProbeDockUI sul root
            HoloProbeDockUI dockComp = dockGo.GetComponent<HoloProbeDockUI>();
            if (dockComp == null)
            {
                dockComp = dockGo.AddComponent<HoloProbeDockUI>();
            }

            Transform borderT = visuals.Find("Image (1)") ?? visuals.Find("Border");

            SerializedObject dockSo = new SerializedObject(dockComp);
            dockSo.FindProperty("collapsedRoot").objectReferenceValue = collapsedGo;
            dockSo.FindProperty("expandButton").objectReferenceValue = expandBtn;
            dockSo.FindProperty("collapsedRingImage").objectReferenceValue = ringImg;
            dockSo.FindProperty("collapsedStatusText").objectReferenceValue = colStatusTxt;
            dockSo.FindProperty("collapsedCountText").objectReferenceValue = colCountTxt;
            dockSo.FindProperty("collapsedReadyDot").objectReferenceValue = readyDotGo;
            dockSo.FindProperty("expandedRoot").objectReferenceValue = visuals.gameObject;
            dockSo.FindProperty("carouselScrollRect").objectReferenceValue = scrollRect;
            dockSo.FindProperty("cardsContainer").objectReferenceValue = contentTransform;
            dockSo.FindProperty("collapseButton").objectReferenceValue = closeBtn;
            dockSo.FindProperty("mainPanel").objectReferenceValue = window.GetComponent<RectTransform>();
            dockSo.FindProperty("borderPanel").objectReferenceValue = borderT != null ? borderT.GetComponent<RectTransform>() : null;
            dockSo.FindProperty("cardPrefab").objectReferenceValue = cardPrefab;
            dockSo.FindProperty("autoPositionAboveTierBar").boolValue = false;
            dockSo.ApplyModifiedPropertiesWithoutUndo();

            // 5. Collega customProbeDockUI su HolographicMap3DController
            HolographicMap3DController mapCtrl = prefabRoot.GetComponentInChildren<HolographicMap3DController>(true);
            if (mapCtrl != null)
            {
                SerializedObject mapSo = new SerializedObject(mapCtrl);
                mapSo.FindProperty("customProbeDockUI").objectReferenceValue = dockComp;
                mapSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Disattiva all'avvio fuori dalla Mappa 3D
            dockGo.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, CoreSystemsPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static T LoadByGuid<T>(string guid) where T : Object
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return !string.IsNullOrEmpty(path) ? AssetDatabase.LoadAssetAtPath<T>(path) : null;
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
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform res = FindChildRecursive(parent.GetChild(i), name);
            if (res != null) return res;
        }
        return null;
    }
}
