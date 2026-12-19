#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class HangarUIHierarchyBuilder
{
    private const string PREFABS_DIR = "Assets/Prefabs_UI";
    private const string ACTIVE_SLOT_PREFAB_PATH = "Assets/Prefabs_UI/ActiveDroneSlotPrefab.prefab";
    private const string DETAIL_POPUP_PREFAB_PATH = "Assets/Prefabs_UI/SectorDetailPopupPrefab.prefab";

    private const string FONT_GUID = "54b1d5fb33cf8cd46be58c19d3af12ab";      // Orbitron-Regular SDF
    private const string RECT_SPRITE_GUID = "97eddd4f4dee7484b9cdba6c2dd5660b"; // Rectangle 1.png
    private const string CIRCLE_SPRITE_GUID = "d9cbcf57cba02924bba3aca35c009a25"; // Circle2.png
    private const string SATELLITE_GUID = "3e0fccc476658a14f8cfecdbbcf05dac";     // satellite.png
    private const string FLASH_SPRITE_GUID = "90f456b195f3c41488425666b1dcf110";  // flash.png (Energia)
    private const string IRIDIUM_SPRITE_GUID = "cb40b533f298ba04894aaf515562583d"; // iridium.png (Iridio)
    private const string BOOK_SPRITE_GUID = "dfe815d41145ebe4b8fad25cbc20dac0";   // book.png (Capitolo Storia)
    private const string RING_SPRITE_GUID = "9e077714889849a5975f8294770f7ab8";   // RadarConcentricRing.png (Sonar/Radar Rings)
    private const string CLICK_SOUND_PATH = "Assets/Resources/Audio/SFX/click_003.ogg";

    private static AudioClip GetClickSound()
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(CLICK_SOUND_PATH);
    }

    private static TMP_FontAsset GetOrbitronFont()
    {
        string path = AssetDatabase.GUIDToAssetPath(FONT_GUID);
        return !string.IsNullOrEmpty(path) ? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) : null;
    }

    private static Sprite GetSpriteByGuid(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return !string.IsNullOrEmpty(path) ? AssetDatabase.LoadAssetAtPath<Sprite>(path) : null;
    }

    private static void SetSerializedProperty(SerializedObject so, string propertyName, Object value)
    {
        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop != null)
        {
            prop.objectReferenceValue = value;
        }
        else
        {
            Debug.LogWarning($"[Aetheris] Proprietà '{propertyName}' non trovata su {so.targetObject.GetType().Name}!");
        }
    }

    private static void SetSerializedProperty(SerializedObject so, string propertyName, bool value)
    {
        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop != null)
        {
            prop.boolValue = value;
        }
    }

    private static void SetSerializedProperty(SerializedObject so, string propertyName, float value)
    {
        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop != null)
        {
            prop.floatValue = value;
        }
    }

    private static void SetSerializedList<T>(SerializedObject so, string propertyName, System.Collections.Generic.List<T> list) where T : Object
    {
        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop != null)
        {
            prop.ClearArray();
            for (int i = 0; i < list.Count; i++)
            {
                prop.InsertArrayElementAtIndex(i);
                prop.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            }
        }
    }

    private static Transform FindDeepChild(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = FindDeepChild(child, name);
            if (found != null) return found;
        }
        return null;
    }

    // =========================================================================
    // 1. CREAZIONE PREFAB UI
    // =========================================================================

    [MenuItem("Aetheris/UI/1. Genera Prefabs UI (Nodi, Slot, Popup)")]
    public static void GenerateAllUIPrefabs()
    {
        if (!EditorUtility.DisplayDialog("Attenzione: Generazione Prefabs UI",
            "Questo comando rigenera i prefab UI in " + PREFABS_DIR + ". I prefab con layout personalizzati (come SectorDetailPopupPrefab) sono protetti da sovrascrittura.\n\nVuoi procedere?",
            "Procedi", "Annulla"))
        {
            return;
        }

        if (!Directory.Exists(PREFABS_DIR))
        {
            Directory.CreateDirectory(PREFABS_DIR);
            AssetDatabase.Refresh();
        }

        CreateActiveDroneSlotPrefab();
        CreateSectorDetailPopupPrefab();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[Aetheris] Prefabs UI generati con successo in " + PREFABS_DIR);
    }

    private static void CreateActiveDroneSlotPrefab(bool forceOverwrite = false)
    {
        if (File.Exists(ACTIVE_SLOT_PREFAB_PATH) && !forceOverwrite)
        {
            Debug.LogWarning($"[Aetheris] Il prefab {ACTIVE_SLOT_PREFAB_PATH} esiste già ed è protetto contro sovrascritture automatiche per preservare il layout manuale configurato nell'Editor.");
            return;
        }

        GameObject root = new GameObject("ActiveDroneSlotPrefab", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ActiveDroneSlotUI));
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(850f, 120f);

        Sprite rectSprite = GetSpriteByGuid(RECT_SPRITE_GUID);
        TMP_FontAsset font = GetOrbitronFont();

        Image rootImg = root.GetComponent<Image>();
        rootImg.sprite = rectSprite;
        rootImg.type = Image.Type.Sliced;
        rootImg.color = new Color(0.08f, 0.11f, 0.16f, 0.92f);

        // Titolo Slot (es. "SLOT 01")
        GameObject titleGo = new GameObject("SlotTitleText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        titleGo.transform.SetParent(root.transform, false);
        RectTransform titleRect = titleGo.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(0f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(25f, -15f);
        titleRect.sizeDelta = new Vector2(250f, 30f);
        TextMeshProUGUI titleTmp = titleGo.GetComponent<TextMeshProUGUI>();
        titleTmp.text = "SLOT 01";
        titleTmp.fontSize = 15f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = new Color(0f, 0.9f, 1f, 1f);
        if (font != null) titleTmp.font = font;

        // 1. Idle Group
        GameObject idleGo = new GameObject("IdleStateGroup", typeof(RectTransform));
        idleGo.transform.SetParent(root.transform, false);
        RectTransform idleRect = idleGo.GetComponent<RectTransform>();
        idleRect.anchorMin = Vector2.zero;
        idleRect.anchorMax = Vector2.one;
        idleRect.sizeDelta = Vector2.zero;

        GameObject idleTextGo = new GameObject("IdleText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        idleTextGo.transform.SetParent(idleGo.transform, false);
        RectTransform idleTextRect = idleTextGo.GetComponent<RectTransform>();
        idleTextRect.anchorMin = Vector2.zero;
        idleTextRect.anchorMax = Vector2.one;
        idleTextRect.anchoredPosition = new Vector2(0f, -10f);
        idleTextRect.sizeDelta = Vector2.zero;
        TextMeshProUGUI idleTmp = idleTextGo.GetComponent<TextMeshProUGUI>();
        idleTmp.text = "BAIA DISPONIBILE - Seleziona un settore dal Radar per lanciare";
        idleTmp.fontSize = 13f;
        idleTmp.alignment = TextAlignmentOptions.Center;
        idleTmp.color = new Color(0.5f, 0.6f, 0.7f, 1f);
        if (font != null) idleTmp.font = font;

        // 2. Flying Group
        GameObject flyGo = new GameObject("FlyingStateGroup", typeof(RectTransform));
        flyGo.transform.SetParent(root.transform, false);
        RectTransform flyRect = flyGo.GetComponent<RectTransform>();
        flyRect.anchorMin = Vector2.zero;
        flyRect.anchorMax = Vector2.one;
        flyRect.sizeDelta = Vector2.zero;

        // Target Name
        GameObject targetNameGo = new GameObject("TargetNameText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        targetNameGo.transform.SetParent(flyGo.transform, false);
        RectTransform targetNameRect = targetNameGo.GetComponent<RectTransform>();
        targetNameRect.anchorMin = new Vector2(0f, 1f);
        targetNameRect.anchorMax = new Vector2(0f, 1f);
        targetNameRect.pivot = new Vector2(0f, 1f);
        targetNameRect.anchoredPosition = new Vector2(25f, -45f);
        targetNameRect.sizeDelta = new Vector2(400f, 25f);
        TextMeshProUGUI targetNameTmp = targetNameGo.GetComponent<TextMeshProUGUI>();
        targetNameTmp.text = "BERSAGLIO: Settore Alpha";
        targetNameTmp.fontSize = 13f;
        targetNameTmp.color = Color.white;
        if (font != null) targetNameTmp.font = font;

        // Countdown Text
        GameObject countdownGo = new GameObject("CountdownText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        countdownGo.transform.SetParent(flyGo.transform, false);
        RectTransform countdownRect = countdownGo.GetComponent<RectTransform>();
        countdownRect.anchorMin = new Vector2(1f, 1f);
        countdownRect.anchorMax = new Vector2(1f, 1f);
        countdownRect.pivot = new Vector2(1f, 1f);
        countdownRect.anchoredPosition = new Vector2(-25f, -15f);
        countdownRect.sizeDelta = new Vector2(200f, 30f);
        TextMeshProUGUI countdownTmp = countdownGo.GetComponent<TextMeshProUGUI>();
        countdownTmp.text = "02:45";
        countdownTmp.fontSize = 16f;
        countdownTmp.fontStyle = FontStyles.Bold;
        countdownTmp.alignment = TextAlignmentOptions.Right;
        countdownTmp.color = new Color(1f, 0.75f, 0f, 1f);
        if (font != null) countdownTmp.font = font;

        // Speed Text
        GameObject speedGo = new GameObject("SpeedText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        speedGo.transform.SetParent(flyGo.transform, false);
        RectTransform speedRect = speedGo.GetComponent<RectTransform>();
        speedRect.anchorMin = new Vector2(1f, 1f);
        speedRect.anchorMax = new Vector2(1f, 1f);
        speedRect.pivot = new Vector2(1f, 1f);
        speedRect.anchoredPosition = new Vector2(-25f, -45f);
        speedRect.sizeDelta = new Vector2(200f, 25f);
        TextMeshProUGUI speedTmp = speedGo.GetComponent<TextMeshProUGUI>();
        speedTmp.text = "0.08 AL/s";
        speedTmp.fontSize = 12f;
        speedTmp.alignment = TextAlignmentOptions.Right;
        speedTmp.color = new Color(0.5f, 0.65f, 0.8f, 1f);
        if (font != null) speedTmp.font = font;

        // Travel Progress Slider
        GameObject sliderGo = new GameObject("TravelProgressSlider", typeof(RectTransform), typeof(Slider));
        sliderGo.transform.SetParent(flyGo.transform, false);
        RectTransform sliderRect = sliderGo.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0f, 0f);
        sliderRect.anchorMax = new Vector2(1f, 0f);
        sliderRect.pivot = new Vector2(0.5f, 0f);
        sliderRect.anchoredPosition = new Vector2(0f, 15f);
        sliderRect.sizeDelta = new Vector2(-50f, 16f);
        Slider slider = sliderGo.GetComponent<Slider>();

        GameObject sliderBg = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        sliderBg.transform.SetParent(sliderGo.transform, false);
        RectTransform bgRect = sliderBg.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.sizeDelta = Vector2.zero;
        Image bgImg = sliderBg.GetComponent<Image>();
        bgImg.sprite = rectSprite;
        bgImg.type = Image.Type.Sliced;
        bgImg.color = new Color(0.04f, 0.06f, 0.09f, 0.8f);

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderGo.transform, false);
        RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = Vector2.zero;
        fillAreaRect.anchorMax = Vector2.one;
        fillAreaRect.sizeDelta = Vector2.zero;

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fill.transform.SetParent(fillArea.transform, false);
        RectTransform fillRect = fill.GetComponent<RectTransform>();
        fillRect.sizeDelta = Vector2.zero;
        Image fillImg = fill.GetComponent<Image>();
        fillImg.sprite = rectSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.color = new Color(0f, 0.9f, 1f, 1f);

        slider.fillRect = fillRect;
        slider.targetGraphic = fillImg;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0.5f;

        // 3. Completed Group
        GameObject compGo = new GameObject("CompletedStateGroup", typeof(RectTransform));
        compGo.transform.SetParent(root.transform, false);
        RectTransform compRect = compGo.GetComponent<RectTransform>();
        compRect.anchorMin = Vector2.zero;
        compRect.anchorMax = Vector2.one;
        compRect.sizeDelta = Vector2.zero;
        compGo.SetActive(false);

        GameObject compTextGo = new GameObject("CompletedText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        compTextGo.transform.SetParent(compGo.transform, false);
        RectTransform compTextRect = compTextGo.GetComponent<RectTransform>();
        compTextRect.anchorMin = new Vector2(0f, 0.5f);
        compTextRect.anchorMax = new Vector2(0.6f, 0.5f);
        compTextRect.anchoredPosition = new Vector2(25f, 0f);
        compTextRect.sizeDelta = new Vector2(0f, 40f);
        TextMeshProUGUI compTmp = compTextGo.GetComponent<TextMeshProUGUI>();
        compTmp.text = "VOLO TERMINATO - DATI PRONTI";
        compTmp.fontSize = 14f;
        compTmp.color = new Color(0f, 1f, 0.4f, 1f);
        if (font != null) compTmp.font = font;

        // Claim Button
        GameObject claimBtnGo = new GameObject("ClaimButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        claimBtnGo.transform.SetParent(compGo.transform, false);
        RectTransform claimBtnRect = claimBtnGo.GetComponent<RectTransform>();
        claimBtnRect.anchorMin = new Vector2(1f, 0.5f);
        claimBtnRect.anchorMax = new Vector2(1f, 0.5f);
        claimBtnRect.pivot = new Vector2(1f, 0.5f);
        claimBtnRect.anchoredPosition = new Vector2(-25f, 0f);
        claimBtnRect.sizeDelta = new Vector2(200f, 50f);
        Image claimBtnImg = claimBtnGo.GetComponent<Image>();
        claimBtnImg.sprite = rectSprite;
        claimBtnImg.type = Image.Type.Sliced;
        claimBtnImg.color = new Color(0f, 0.78f, 0.35f, 1f);
        Button claimBtn = claimBtnGo.GetComponent<Button>();

        GameObject claimLabelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        claimLabelGo.transform.SetParent(claimBtnGo.transform, false);
        RectTransform claimLabelRect = claimLabelGo.GetComponent<RectTransform>();
        claimLabelRect.anchorMin = Vector2.zero;
        claimLabelRect.anchorMax = Vector2.one;
        claimLabelRect.sizeDelta = Vector2.zero;
        TextMeshProUGUI claimLabelTmp = claimLabelGo.GetComponent<TextMeshProUGUI>();
        claimLabelTmp.text = "LEGGI LOG";
        claimLabelTmp.fontSize = 15f;
        claimLabelTmp.fontStyle = FontStyles.Bold;
        claimLabelTmp.alignment = TextAlignmentOptions.Center;
        claimLabelTmp.color = Color.white;
        if (font != null) claimLabelTmp.font = font;

        // Wire ActiveDroneSlotUI
        ActiveDroneSlotUI slotUI = root.GetComponent<ActiveDroneSlotUI>();
        SerializedObject so = new SerializedObject(slotUI);
        SetSerializedProperty(so, "slotTitleText", titleTmp);
        SetSerializedProperty(so, "idleStateGroup", idleGo);
        SetSerializedProperty(so, "idleText", idleTmp);
        SetSerializedProperty(so, "flyingStateGroup", flyGo);
        SetSerializedProperty(so, "targetNameText", targetNameTmp);
        SetSerializedProperty(so, "countdownText", countdownTmp);
        SetSerializedProperty(so, "speedText", speedTmp);
        SetSerializedProperty(so, "travelProgressSlider", slider);
        SetSerializedProperty(so, "completedStateGroup", compGo);
        SetSerializedProperty(so, "claimButton", claimBtn);
        so.ApplyModifiedProperties();

        PrefabUtility.SaveAsPrefabAsset(root, ACTIVE_SLOT_PREFAB_PATH);
        Object.DestroyImmediate(root);
    }

    private static void CreateSectorDetailPopupPrefab(bool forceOverwrite = false)
    {
        if (File.Exists(DETAIL_POPUP_PREFAB_PATH) && !forceOverwrite)
        {
            Debug.LogWarning($"[Aetheris] Il prefab {DETAIL_POPUP_PREFAB_PATH} esiste già ed è protetto contro sovrascritture automatiche per preservare il layout manuale configurato nell'Editor.");
            return;
        }
        // 1. Root GameObject con Blocker, CanvasGroup e UIPopupEffect
        GameObject root = new GameObject("SectorDetailPopupPrefab", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(CanvasGroup), 
            typeof(UIPopupEffect), 
            typeof(SectorDetailPopup));

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.sizeDelta = Vector2.zero;
        rootRect.anchoredPosition = Vector2.zero;

        Image rootImg = root.GetComponent<Image>();
        rootImg.color = new Color(0f, 0f, 0f, 0.75f);
        rootImg.raycastTarget = true;

        CanvasGroup rootCg = root.GetComponent<CanvasGroup>();
        rootCg.alpha = 1f;
        rootCg.interactable = true;
        rootCg.blocksRaycasts = true;

        Sprite rectSprite = GetSpriteByGuid(RECT_SPRITE_GUID);
        Sprite circleSprite = GetSpriteByGuid(CIRCLE_SPRITE_GUID);
        Sprite satelliteSprite = GetSpriteByGuid(SATELLITE_GUID);
        Sprite flashSprite = GetSpriteByGuid(FLASH_SPRITE_GUID);
        Sprite iridiumSprite = GetSpriteByGuid(IRIDIUM_SPRITE_GUID);
        Sprite bookSprite = GetSpriteByGuid(BOOK_SPRITE_GUID);
        TMP_FontAsset font = GetOrbitronFont();
        AudioClip clickClip = GetClickSound();

        // 2. Finestra Modale Principale (Window) - Modello Panel_DroneResult
        GameObject windowGo = new GameObject("Window", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(ThemedUIElement), 
            typeof(VerticalLayoutGroup), 
            typeof(ContentSizeFitter));

        RectTransform windowRect = windowGo.GetComponent<RectTransform>();
        windowRect.anchorMin = new Vector2(0.5f, 0.5f);
        windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        windowRect.pivot = new Vector2(0.5f, 0.5f);
        windowRect.anchoredPosition = Vector2.zero;
        windowRect.sizeDelta = new Vector2(880f, 0f);

        Image windowImg = windowGo.GetComponent<Image>();
        if (rectSprite != null) windowImg.sprite = rectSprite;
        windowImg.type = Image.Type.Sliced;
        windowImg.color = new Color(0.08f, 0.11f, 0.17f, 0.98f);

        ThemedUIElement windowThemed = windowGo.GetComponent<ThemedUIElement>();
        windowThemed.type = UIStyleType.BackgroundWindow;

        VerticalLayoutGroup winVlg = windowGo.GetComponent<VerticalLayoutGroup>();
        winVlg.padding = new RectOffset(20, 20, 16, 20);
        winVlg.spacing = 14f;
        winVlg.childAlignment = TextAnchor.UpperCenter;
        winVlg.childControlWidth = true;
        winVlg.childControlHeight = false;
        winVlg.childForceExpandWidth = true;
        winVlg.childForceExpandHeight = false;

        ContentSizeFitter winCsf = windowGo.GetComponent<ContentSizeFitter>();
        winCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        winCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 3. Bordo Animato Neon Sincronizzato (Image (1)) - Primo figlio di root per rendering retrostante
        GameObject borderGo = new GameObject("Image (1)", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(ThemedUIElement), 
            typeof(LayoutElement), 
            typeof(UIBorderSyncer));
        borderGo.transform.SetParent(root.transform, false);

        RectTransform borderRect = borderGo.GetComponent<RectTransform>();
        borderRect.anchorMin = new Vector2(0.5f, 0.5f);
        borderRect.anchorMax = new Vector2(0.5f, 0.5f);
        borderRect.pivot = new Vector2(0.5f, 0.5f);
        borderRect.anchoredPosition = Vector2.zero;
        borderRect.sizeDelta = new Vector2(892f, 100f);

        Image borderImg = borderGo.GetComponent<Image>();
        if (rectSprite != null) borderImg.sprite = rectSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = new Color(0f, 0.9f, 1f, 0.9f);

        ThemedUIElement borderThemed = borderGo.GetComponent<ThemedUIElement>();
        borderThemed.type = UIStyleType.ButtonPrimary;

        LayoutElement borderLe = borderGo.GetComponent<LayoutElement>();
        borderLe.ignoreLayout = true;

        UIBorderSyncer borderSyncer = borderGo.GetComponent<UIBorderSyncer>();
        borderSyncer.targetPanel = windowRect;
        borderSyncer.borderPadding = new Vector2(10f, 10f);

        // Window come secondo figlio di root (sopra il bordo)
        windowGo.transform.SetParent(root.transform, false);

        // Configura UIPopupEffect su root
        UIPopupEffect popupEffect = root.GetComponent<UIPopupEffect>();
        popupEffect.mainPanel = windowRect;
        popupEffect.borderPanel = borderRect;
        popupEffect.startScale = 0.9f;
        popupEffect.openDuration = 0.15f;
        popupEffect.closeDuration = 0.15f;

        // 4. Header della Finestra (Titolo + BTN_Close standard)
        GameObject headerGo = new GameObject("Header", typeof(RectTransform), typeof(LayoutElement));
        headerGo.transform.SetParent(windowGo.transform, false);
        LayoutElement headerLe = headerGo.GetComponent<LayoutElement>();
        headerLe.minHeight = 56f;
        headerLe.preferredHeight = 56f;

        // Titolo Settore (Centrato in Header)
        GameObject titleGo = new GameObject("SectorTitleText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(ThemedUIElement));
        titleGo.transform.SetParent(headerGo.transform, false);
        RectTransform titleRect = titleGo.GetComponent<RectTransform>();
        titleRect.anchorMin = Vector2.zero;
        titleRect.anchorMax = Vector2.one;
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = Vector2.zero;
        titleRect.anchoredPosition = Vector2.zero;

        TextMeshProUGUI titleTmp = titleGo.GetComponent<TextMeshProUGUI>();
        titleTmp.text = "<color=#FFD700>-- DETTAGLI SETTORE --</color>";
        if (font != null) titleTmp.font = font;
        titleTmp.fontSize = 22f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.color = Color.white;

        ThemedUIElement titleThemed = titleGo.GetComponent<ThemedUIElement>();
        titleThemed.type = UIStyleType.TextTitle;

        // Bottone di Chiusura (in alto a destra)
        GameObject closeBtnGo = new GameObject("BTN_Close", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(Button), 
            typeof(ThemedUIElement), 
            typeof(LayoutElement), 
            typeof(UISoundController));
        closeBtnGo.transform.SetParent(headerGo.transform, false);

        RectTransform closeBtnRect = closeBtnGo.GetComponent<RectTransform>();
        closeBtnRect.anchorMin = new Vector2(1f, 0.5f);
        closeBtnRect.anchorMax = new Vector2(1f, 0.5f);
        closeBtnRect.pivot = new Vector2(1f, 0.5f);
        closeBtnRect.anchoredPosition = new Vector2(-4f, 0f);
        closeBtnRect.sizeDelta = new Vector2(48f, 48f);

        Image closeImg = closeBtnGo.GetComponent<Image>();
        if (circleSprite != null) closeImg.sprite = circleSprite;
        closeImg.color = new Color(0.2f, 0.25f, 0.35f, 1f);

        ThemedUIElement closeThemed = closeBtnGo.GetComponent<ThemedUIElement>();
        closeThemed.type = UIStyleType.ButtonClose;

        LayoutElement closeLe = closeBtnGo.GetComponent<LayoutElement>();
        closeLe.ignoreLayout = true;

        Button closeBtn = closeBtnGo.GetComponent<Button>();

        UISoundController closeSound = closeBtnGo.GetComponent<UISoundController>();
        if (clickClip != null) closeSound.clickSound = clickClip;
        closeSound.volume = 1f;
        closeSound.pitchRandom = 0.05f;

        GameObject closeLabelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        closeLabelGo.transform.SetParent(closeBtnGo.transform, false);
        RectTransform closeLabelRect = closeLabelGo.GetComponent<RectTransform>();
        closeLabelRect.anchorMin = Vector2.zero;
        closeLabelRect.anchorMax = Vector2.one;
        closeLabelRect.sizeDelta = Vector2.zero;

        TextMeshProUGUI closeTmp = closeLabelGo.GetComponent<TextMeshProUGUI>();
        closeTmp.text = "✕";
        closeTmp.fontSize = 18f;
        closeTmp.fontStyle = FontStyles.Bold;
        closeTmp.alignment = TextAlignmentOptions.Center;
        closeTmp.color = Color.white;
        if (font != null) closeTmp.font = font;

        // 5. Content_Area (Contenitore Sezioni Verticali)
        GameObject contentAreaGo = new GameObject("Content_Area", 
            typeof(RectTransform), 
            typeof(VerticalLayoutGroup), 
            typeof(ContentSizeFitter));
        contentAreaGo.transform.SetParent(windowGo.transform, false);

        VerticalLayoutGroup contentVlg = contentAreaGo.GetComponent<VerticalLayoutGroup>();
        contentVlg.padding = new RectOffset(0, 0, 0, 0);
        contentVlg.spacing = 12f;
        contentVlg.childAlignment = TextAnchor.UpperCenter;
        contentVlg.childControlWidth = true;
        contentVlg.childControlHeight = false;
        contentVlg.childForceExpandWidth = true;
        contentVlg.childForceExpandHeight = false;

        ContentSizeFitter contentCsf = contentAreaGo.GetComponent<ContentSizeFitter>();
        contentCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        contentCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // --- SEZIONE A: Card Info Settore (Icona + Distanza + Descrizione + Resa Iridio) ---
        GameObject infoCardGo = new GameObject("Card_SectorInfo", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(ThemedUIElement), 
            typeof(HorizontalLayoutGroup), 
            typeof(ContentSizeFitter));
        infoCardGo.transform.SetParent(contentAreaGo.transform, false);

        Image infoCardImg = infoCardGo.GetComponent<Image>();
        if (rectSprite != null) infoCardImg.sprite = rectSprite;
        infoCardImg.type = Image.Type.Sliced;
        infoCardImg.color = new Color(0.05f, 0.08f, 0.13f, 0.85f);

        ThemedUIElement infoCardThemed = infoCardGo.GetComponent<ThemedUIElement>();
        infoCardThemed.type = UIStyleType.BackgroundSlot;

        HorizontalLayoutGroup infoHlg = infoCardGo.GetComponent<HorizontalLayoutGroup>();
        infoHlg.padding = new RectOffset(16, 16, 12, 12);
        infoHlg.spacing = 16f;
        infoHlg.childAlignment = TextAnchor.MiddleLeft;
        infoHlg.childControlWidth = false;
        infoHlg.childControlHeight = false;
        infoHlg.childForceExpandWidth = false;
        infoHlg.childForceExpandHeight = false;

        ContentSizeFitter infoCsf = infoCardGo.GetComponent<ContentSizeFitter>();
        infoCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        infoCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Icona Settore
        GameObject iconGo = new GameObject("SectorIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconGo.transform.SetParent(infoCardGo.transform, false);
        RectTransform iconRect = iconGo.GetComponent<RectTransform>();
        iconRect.sizeDelta = new Vector2(80f, 80f);
        Image iconImg = iconGo.GetComponent<Image>();
        if (satelliteSprite != null) iconImg.sprite = satelliteSprite;
        iconImg.preserveAspect = true;
        iconImg.color = Color.white;

        // Colonna Testi Info (Distanza, Descrizione, Iridio)
        GameObject infoTextColGo = new GameObject("Info_Details", 
            typeof(RectTransform), 
            typeof(VerticalLayoutGroup), 
            typeof(ContentSizeFitter), 
            typeof(LayoutElement));
        infoTextColGo.transform.SetParent(infoCardGo.transform, false);

        LayoutElement infoColLe = infoTextColGo.GetComponent<LayoutElement>();
        infoColLe.flexibleWidth = 1f;

        VerticalLayoutGroup infoColVlg = infoTextColGo.GetComponent<VerticalLayoutGroup>();
        infoColVlg.padding = new RectOffset(0, 0, 0, 0);
        infoColVlg.spacing = 4f;
        infoColVlg.childAlignment = TextAnchor.UpperLeft;
        infoColVlg.childControlWidth = true;
        infoColVlg.childControlHeight = false;
        infoColVlg.childForceExpandWidth = true;
        infoColVlg.childForceExpandHeight = false;

        ContentSizeFitter infoColCsf = infoTextColGo.GetComponent<ContentSizeFitter>();
        infoColCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        infoColCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Distanza
        GameObject distGo = new GameObject("DistanceText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        distGo.transform.SetParent(infoTextColGo.transform, false);
        TextMeshProUGUI distTmp = distGo.GetComponent<TextMeshProUGUI>();
        distTmp.text = "Distanza: 0.08 AL | Fascia 1";
        distTmp.fontSize = 13f;
        distTmp.fontStyle = FontStyles.Bold;
        distTmp.color = new Color(0f, 0.9f, 1f, 1f);
        if (font != null) distTmp.font = font;

        // Descrizione
        GameObject descGo = new GameObject("SectorDescriptionText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        descGo.transform.SetParent(infoTextColGo.transform, false);
        TextMeshProUGUI descTmp = descGo.GetComponent<TextMeshProUGUI>();
        descTmp.text = "Descrizione del settore spaziale...";
        descTmp.fontSize = 12f;
        descTmp.color = new Color(0.72f, 0.80f, 0.90f, 1f);
        descTmp.textWrappingMode = TextWrappingModes.Normal;
        if (font != null) descTmp.font = font;

        // Resa Iridio
        GameObject iriGo = new GameObject("IridiumRewardText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        iriGo.transform.SetParent(infoTextColGo.transform, false);
        TextMeshProUGUI iriTmp = iriGo.GetComponent<TextMeshProUGUI>();
        iriTmp.text = "Resa Iridio: 2 - 5";
        iriTmp.fontSize = 13f;
        iriTmp.fontStyle = FontStyles.Bold;
        iriTmp.color = new Color(1f, 0.45f, 1f, 1f);
        if (font != null) iriTmp.font = font;

        // --- SEZIONE B: Condizioni Spaziali / Meteo di Settore (Condition_Group) ---
        GameObject condGroupGo = new GameObject("Condition_Group", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(ThemedUIElement), 
            typeof(VerticalLayoutGroup), 
            typeof(ContentSizeFitter));
        condGroupGo.transform.SetParent(contentAreaGo.transform, false);

        Image condImg = condGroupGo.GetComponent<Image>();
        if (rectSprite != null) condImg.sprite = rectSprite;
        condImg.type = Image.Type.Sliced;
        condImg.color = new Color(0.14f, 0.10f, 0.05f, 0.85f);

        ThemedUIElement condThemed = condGroupGo.GetComponent<ThemedUIElement>();
        condThemed.type = UIStyleType.BackgroundSlot;

        VerticalLayoutGroup condVlg = condGroupGo.GetComponent<VerticalLayoutGroup>();
        condVlg.padding = new RectOffset(14, 14, 10, 10);
        condVlg.spacing = 4f;
        condVlg.childAlignment = TextAnchor.UpperLeft;
        condVlg.childControlWidth = true;
        condVlg.childControlHeight = false;
        condVlg.childForceExpandWidth = true;
        condVlg.childForceExpandHeight = false;

        ContentSizeFitter condCsf = condGroupGo.GetComponent<ContentSizeFitter>();
        condCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        condCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Header riga condizione
        GameObject condHeadGo = new GameObject("Condition_HeaderRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        condHeadGo.transform.SetParent(condGroupGo.transform, false);
        HorizontalLayoutGroup condHeadHlg = condHeadGo.GetComponent<HorizontalLayoutGroup>();
        condHeadHlg.spacing = 10f;
        condHeadHlg.childAlignment = TextAnchor.MiddleLeft;
        condHeadHlg.childControlWidth = true;
        condHeadHlg.childControlHeight = false;
        condHeadHlg.childForceExpandWidth = true;
        condHeadHlg.childForceExpandHeight = false;

        GameObject condTitleGo = new GameObject("Text_ConditionTitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        condTitleGo.transform.SetParent(condHeadGo.transform, false);
        TextMeshProUGUI condTitleTmp = condTitleGo.GetComponent<TextMeshProUGUI>();
        condTitleTmp.text = "ANOMALIA METEOROLOGICA";
        condTitleTmp.fontSize = 14f;
        condTitleTmp.fontStyle = FontStyles.Bold;
        condTitleTmp.color = new Color(1f, 0.7f, 0.2f, 1f);
        if (font != null) condTitleTmp.font = font;

        GameObject condTimeGo = new GameObject("Text_TimeRemaining", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        condTimeGo.transform.SetParent(condHeadGo.transform, false);
        TextMeshProUGUI condTimeTmp = condTimeGo.GetComponent<TextMeshProUGUI>();
        condTimeTmp.text = "Rotazione tra: 14:32";
        condTimeTmp.fontSize = 12f;
        condTimeTmp.alignment = TextAlignmentOptions.Right;
        condTimeTmp.color = new Color(0f, 0.85f, 1f, 1f);
        if (font != null) condTimeTmp.font = font;

        GameObject condDescGo = new GameObject("Text_ConditionDesc", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        condDescGo.transform.SetParent(condGroupGo.transform, false);
        TextMeshProUGUI condDescTmp = condDescGo.GetComponent<TextMeshProUGUI>();
        condDescTmp.text = "Condizioni di instabilità termica rilevate.";
        condDescTmp.fontSize = 12f;
        condDescTmp.color = new Color(0.85f, 0.85f, 0.85f, 1f);
        condDescTmp.textWrappingMode = TextWrappingModes.Normal;
        if (font != null) condDescTmp.font = font;

        condGroupGo.SetActive(false);

        // --- SEZIONE C: Card Progresso Scansione ---
        GameObject progCardGo = new GameObject("Card_Progress", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(ThemedUIElement), 
            typeof(VerticalLayoutGroup), 
            typeof(ContentSizeFitter));
        progCardGo.transform.SetParent(contentAreaGo.transform, false);

        Image progImg = progCardGo.GetComponent<Image>();
        if (rectSprite != null) progImg.sprite = rectSprite;
        progImg.type = Image.Type.Sliced;
        progImg.color = new Color(0.05f, 0.08f, 0.13f, 0.85f);

        ThemedUIElement progThemed = progCardGo.GetComponent<ThemedUIElement>();
        progThemed.type = UIStyleType.BackgroundSlot;

        VerticalLayoutGroup progVlg = progCardGo.GetComponent<VerticalLayoutGroup>();
        progVlg.padding = new RectOffset(14, 14, 10, 12);
        progVlg.spacing = 8f;
        progVlg.childAlignment = TextAnchor.UpperCenter;
        progVlg.childControlWidth = true;
        progVlg.childControlHeight = false;
        progVlg.childForceExpandWidth = true;
        progVlg.childForceExpandHeight = false;

        ContentSizeFitter progCsf = progCardGo.GetComponent<ContentSizeFitter>();
        progCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        progCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject scanTextGo = new GameObject("ScanProgressText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        scanTextGo.transform.SetParent(progCardGo.transform, false);
        TextMeshProUGUI scanTmp = scanTextGo.GetComponent<TextMeshProUGUI>();
        scanTmp.text = "SCANSIONI: 2 / 5 (40%)";
        scanTmp.fontSize = 14f;
        scanTmp.fontStyle = FontStyles.Bold;
        scanTmp.alignment = TextAlignmentOptions.Center;
        scanTmp.color = Color.white;
        if (font != null) scanTmp.font = font;

        GameObject scanSliderGo = new GameObject("ScanProgressBar", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
        scanSliderGo.transform.SetParent(progCardGo.transform, false);
        LayoutElement sliderLe = scanSliderGo.GetComponent<LayoutElement>();
        sliderLe.minHeight = 18f;
        sliderLe.preferredHeight = 18f;

        Slider scanSlider = scanSliderGo.GetComponent<Slider>();

        GameObject sBg = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        sBg.transform.SetParent(scanSliderGo.transform, false);
        RectTransform sBgRect = sBg.GetComponent<RectTransform>();
        sBgRect.anchorMin = Vector2.zero;
        sBgRect.anchorMax = Vector2.one;
        sBgRect.sizeDelta = Vector2.zero;
        Image sBgImg = sBg.GetComponent<Image>();
        if (rectSprite != null) sBgImg.sprite = rectSprite;
        sBgImg.type = Image.Type.Sliced;
        sBgImg.color = new Color(0.04f, 0.06f, 0.09f, 0.95f);

        GameObject sFillArea = new GameObject("Fill Area", typeof(RectTransform));
        sFillArea.transform.SetParent(scanSliderGo.transform, false);
        RectTransform sFillAreaRect = sFillArea.GetComponent<RectTransform>();
        sFillAreaRect.anchorMin = Vector2.zero;
        sFillAreaRect.anchorMax = Vector2.one;
        sFillAreaRect.sizeDelta = Vector2.zero;

        GameObject sFill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        sFill.transform.SetParent(sFillArea.transform, false);
        RectTransform sFillRect = sFill.GetComponent<RectTransform>();
        sFillRect.sizeDelta = Vector2.zero;
        Image sFillImg = sFill.GetComponent<Image>();
        if (rectSprite != null) sFillImg.sprite = rectSprite;
        sFillImg.type = Image.Type.Sliced;
        sFillImg.color = new Color(0f, 0.9f, 1f, 1f);

        scanSlider.fillRect = sFillRect;
        scanSlider.targetGraphic = sFillImg;
        scanSlider.minValue = 0f;
        scanSlider.maxValue = 1f;
        scanSlider.value = 0.4f;

        // --- SEZIONE D: Card Costi & Durata Lancio ---
        GameObject costsCardGo = new GameObject("Card_LaunchCosts", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(ThemedUIElement), 
            typeof(HorizontalLayoutGroup), 
            typeof(ContentSizeFitter));
        costsCardGo.transform.SetParent(contentAreaGo.transform, false);

        Image costsImg = costsCardGo.GetComponent<Image>();
        if (rectSprite != null) costsImg.sprite = rectSprite;
        costsImg.type = Image.Type.Sliced;
        costsImg.color = new Color(0.05f, 0.08f, 0.13f, 0.85f);

        ThemedUIElement costsThemed = costsCardGo.GetComponent<ThemedUIElement>();
        costsThemed.type = UIStyleType.BackgroundSlot;

        HorizontalLayoutGroup costsHlg = costsCardGo.GetComponent<HorizontalLayoutGroup>();
        costsHlg.padding = new RectOffset(14, 14, 10, 10);
        costsHlg.spacing = 16f;
        costsHlg.childAlignment = TextAnchor.MiddleCenter;
        costsHlg.childControlWidth = true;
        costsHlg.childControlHeight = false;
        costsHlg.childForceExpandWidth = true;
        costsHlg.childForceExpandHeight = false;

        ContentSizeFitter costsCsf = costsCardGo.GetComponent<ContentSizeFitter>();
        costsCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        costsCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Sub-box Energia
        GameObject eBoxGo = new GameObject("Box_Energy", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        eBoxGo.transform.SetParent(costsCardGo.transform, false);
        HorizontalLayoutGroup eHlg = eBoxGo.GetComponent<HorizontalLayoutGroup>();
        eHlg.spacing = 8f;
        eHlg.childAlignment = TextAnchor.MiddleCenter;
        eHlg.childControlWidth = false;
        eHlg.childControlHeight = false;

        GameObject eIconGo = new GameObject("Energy_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        eIconGo.transform.SetParent(eBoxGo.transform, false);
        RectTransform eIconRect = eIconGo.GetComponent<RectTransform>();
        eIconRect.sizeDelta = new Vector2(28f, 28f);
        Image eIconImg = eIconGo.GetComponent<Image>();
        if (flashSprite != null) eIconImg.sprite = flashSprite;
        eIconImg.color = new Color(1f, 0.75f, 0.2f, 1f);
        eIconImg.preserveAspect = true;

        GameObject costGo = new GameObject("EnergyCostText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(ContentSizeFitter));
        costGo.transform.SetParent(eBoxGo.transform, false);
        ContentSizeFitter costCsf = costGo.GetComponent<ContentSizeFitter>();
        costCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        TextMeshProUGUI costTmp = costGo.GetComponent<TextMeshProUGUI>();
        costTmp.text = "COSTO: 1.50 K";
        costTmp.fontSize = 15f;
        costTmp.fontStyle = FontStyles.Bold;
        costTmp.color = new Color(1f, 0.75f, 0.2f, 1f);
        if (font != null) costTmp.font = font;

        // Sub-box Durata
        GameObject dBoxGo = new GameObject("Box_Duration", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        dBoxGo.transform.SetParent(costsCardGo.transform, false);
        HorizontalLayoutGroup dHlg = dBoxGo.GetComponent<HorizontalLayoutGroup>();
        dHlg.spacing = 8f;
        dHlg.childAlignment = TextAnchor.MiddleCenter;
        dHlg.childControlWidth = false;
        dHlg.childControlHeight = false;

        GameObject dIconGo = new GameObject("Duration_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        dIconGo.transform.SetParent(dBoxGo.transform, false);
        RectTransform dIconRect = dIconGo.GetComponent<RectTransform>();
        dIconRect.sizeDelta = new Vector2(24f, 24f);
        Image dIconImg = dIconGo.GetComponent<Image>();
        if (circleSprite != null) dIconImg.sprite = circleSprite;
        dIconImg.color = new Color(0f, 0.9f, 1f, 1f);
        dIconImg.preserveAspect = true;

        GameObject durationGo = new GameObject("FlightDurationText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(ContentSizeFitter));
        durationGo.transform.SetParent(dBoxGo.transform, false);
        ContentSizeFitter durationCsf = durationGo.GetComponent<ContentSizeFitter>();
        durationCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        TextMeshProUGUI durationTmp = durationGo.GetComponent<TextMeshProUGUI>();
        durationTmp.text = "DURATA: 01:30m";
        durationTmp.fontSize = 14f;
        durationTmp.color = Color.white;
        if (font != null) durationTmp.font = font;

        // --- SEZIONE E: Teoria Fisica Esclusiva (TheoryRewardGroup) ---
        GameObject theoryGroup = new GameObject("TheoryRewardGroup", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(ThemedUIElement), 
            typeof(HorizontalLayoutGroup), 
            typeof(LayoutElement));
        theoryGroup.transform.SetParent(contentAreaGo.transform, false);

        Image theoryBg = theoryGroup.GetComponent<Image>();
        if (rectSprite != null) theoryBg.sprite = rectSprite;
        theoryBg.type = Image.Type.Sliced;
        theoryBg.color = new Color(0.10f, 0.14f, 0.20f, 0.85f);

        ThemedUIElement theoryThemed = theoryGroup.GetComponent<ThemedUIElement>();
        theoryThemed.type = UIStyleType.BackgroundSlot;

        HorizontalLayoutGroup theoryHlg = theoryGroup.GetComponent<HorizontalLayoutGroup>();
        theoryHlg.padding = new RectOffset(14, 14, 8, 8);
        theoryHlg.spacing = 12f;
        theoryHlg.childAlignment = TextAnchor.MiddleLeft;
        theoryHlg.childControlWidth = false;
        theoryHlg.childControlHeight = false;

        LayoutElement theoryLe = theoryGroup.GetComponent<LayoutElement>();
        theoryLe.minHeight = 52f;
        theoryLe.preferredHeight = 52f;

        GameObject tIconGo = new GameObject("TheoryIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        tIconGo.transform.SetParent(theoryGroup.transform, false);
        RectTransform tIconRect = tIconGo.GetComponent<RectTransform>();
        tIconRect.sizeDelta = new Vector2(40f, 40f);
        Image tIconImg = tIconGo.GetComponent<Image>();
        if (bookSprite != null) tIconImg.sprite = bookSprite;
        tIconImg.color = Color.white;
        tIconImg.preserveAspect = true;

        GameObject tNameGo = new GameObject("TheoryNameText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        tNameGo.transform.SetParent(theoryGroup.transform, false);
        LayoutElement tNameLe = tNameGo.GetComponent<LayoutElement>();
        tNameLe.flexibleWidth = 1f;
        TextMeshProUGUI tNameTmp = tNameGo.GetComponent<TextMeshProUGUI>();
        tNameTmp.text = "TEORIA IN PALIO: Propulsione a vele...";
        tNameTmp.fontSize = 13f;
        tNameTmp.fontStyle = FontStyles.Bold;
        tNameTmp.color = new Color(1f, 0.85f, 0.3f, 1f);
        if (font != null) tNameTmp.font = font;

        theoryGroup.SetActive(false);

        // --- SEZIONE F: Stato Settore Completato / Rotta Stabilizzata (CompletedStatusGroup) ---
        GameObject compGroup = new GameObject("CompletedStatusGroup", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(ThemedUIElement), 
            typeof(HorizontalLayoutGroup), 
            typeof(LayoutElement));
        compGroup.transform.SetParent(contentAreaGo.transform, false);

        Image compBg = compGroup.GetComponent<Image>();
        if (rectSprite != null) compBg.sprite = rectSprite;
        compBg.type = Image.Type.Sliced;
        compBg.color = new Color(0.04f, 0.16f, 0.09f, 0.85f);

        ThemedUIElement compThemed = compGroup.GetComponent<ThemedUIElement>();
        compThemed.type = UIStyleType.BackgroundSlot;

        HorizontalLayoutGroup compHlg = compGroup.GetComponent<HorizontalLayoutGroup>();
        compHlg.padding = new RectOffset(12, 12, 8, 8);
        compHlg.childAlignment = TextAnchor.MiddleCenter;
        compHlg.childControlWidth = true;
        compHlg.childControlHeight = false;

        LayoutElement compLe = compGroup.GetComponent<LayoutElement>();
        compLe.minHeight = 44f;
        compLe.preferredHeight = 44f;

        GameObject passGo = new GameObject("PassiveRewardText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        passGo.transform.SetParent(compGroup.transform, false);
        TextMeshProUGUI passTmp = passGo.GetComponent<TextMeshProUGUI>();
        passTmp.text = "ROTTA STABILIZZATA: +2 Iridio Puro / ora";
        passTmp.fontSize = 14f;
        passTmp.fontStyle = FontStyles.Bold;
        passTmp.alignment = TextAlignmentOptions.Center;
        passTmp.color = new Color(0f, 1f, 0.5f, 1f);
        if (font != null) passTmp.font = font;

        compGroup.SetActive(false);

        // --- SEZIONE G: Bottone di Lancio (Action Button / Footer) ---
        GameObject footerGo = new GameObject("Footer_Launch", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        footerGo.transform.SetParent(contentAreaGo.transform, false);
        HorizontalLayoutGroup footerHlg = footerGo.GetComponent<HorizontalLayoutGroup>();
        footerHlg.childAlignment = TextAnchor.MiddleCenter;
        footerHlg.childControlWidth = false;
        footerHlg.childControlHeight = false;

        LayoutElement footerLe = footerGo.GetComponent<LayoutElement>();
        footerLe.minHeight = 72f;
        footerLe.preferredHeight = 72f;

        GameObject launchBtnGo = new GameObject("LaunchButton", 
            typeof(RectTransform), 
            typeof(CanvasRenderer), 
            typeof(Image), 
            typeof(Button), 
            typeof(ThemedUIElement), 
            typeof(UISoundController));
        launchBtnGo.transform.SetParent(footerGo.transform, false);

        RectTransform launchBtnRect = launchBtnGo.GetComponent<RectTransform>();
        launchBtnRect.sizeDelta = new Vector2(520f, 66f);

        Image launchBtnImg = launchBtnGo.GetComponent<Image>();
        if (rectSprite != null) launchBtnImg.sprite = rectSprite;
        launchBtnImg.type = Image.Type.Sliced;
        launchBtnImg.color = new Color(0f, 0.85f, 1f, 1f);

        ThemedUIElement launchThemed = launchBtnGo.GetComponent<ThemedUIElement>();
        launchThemed.type = UIStyleType.ButtonPrimary;

        Button launchBtn = launchBtnGo.GetComponent<Button>();

        UISoundController launchSound = launchBtnGo.GetComponent<UISoundController>();
        if (clickClip != null) launchSound.clickSound = clickClip;
        launchSound.volume = 1f;
        launchSound.pitchRandom = 0.05f;

        GameObject launchLabelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        launchLabelGo.transform.SetParent(launchBtnGo.transform, false);
        RectTransform launchLabelRect = launchLabelGo.GetComponent<RectTransform>();
        launchLabelRect.anchorMin = Vector2.zero;
        launchLabelRect.anchorMax = Vector2.one;
        launchLabelRect.sizeDelta = Vector2.zero;

        TextMeshProUGUI launchLabelTmp = launchLabelGo.GetComponent<TextMeshProUGUI>();
        launchLabelTmp.text = "LANCIA SONDA";
        launchLabelTmp.fontSize = 18f;
        launchLabelTmp.fontStyle = FontStyles.Bold;
        launchLabelTmp.alignment = TextAlignmentOptions.Center;
        launchLabelTmp.color = new Color(0.04f, 0.08f, 0.14f, 1f);
        if (font != null) launchLabelTmp.font = font;

        // 6. Collegamento SerializedProperties su SectorDetailPopup
        SectorDetailPopup popup = root.GetComponent<SectorDetailPopup>();
        SerializedObject so = new SerializedObject(popup);
        SetSerializedProperty(so, "popupRoot", root);
        SetSerializedProperty(so, "windowRect", windowRect);
        SetSerializedProperty(so, "sectorIcon", iconImg);
        SetSerializedProperty(so, "sectorTitleText", titleTmp);
        SetSerializedProperty(so, "sectorDescriptionText", descTmp);
        SetSerializedProperty(so, "distanceText", distTmp);
        SetSerializedProperty(so, "scanProgressText", scanTmp);
        SetSerializedProperty(so, "scanProgressBar", scanSlider);
        SetSerializedProperty(so, "energyCostText", costTmp);
        SetSerializedProperty(so, "flightDurationText", durationTmp);
        SetSerializedProperty(so, "iridiumRewardText", iriTmp);
        SetSerializedProperty(so, "conditionGroup", condGroupGo);
        SetSerializedProperty(so, "textConditionTitle", condTitleTmp);
        SetSerializedProperty(so, "textConditionDesc", condDescTmp);
        SetSerializedProperty(so, "textTimeRemaining", condTimeTmp);
        SetSerializedProperty(so, "theoryRewardGroup", theoryGroup);
        SetSerializedProperty(so, "theoryIcon", tIconImg);
        SetSerializedProperty(so, "theoryNameText", tNameTmp);
        SetSerializedProperty(so, "completedStatusGroup", compGroup);
        SetSerializedProperty(so, "passiveRewardText", passTmp);
        SetSerializedProperty(so, "launchButton", launchBtn);
        SetSerializedProperty(so, "launchButtonLabel", launchLabelTmp);
        SetSerializedProperty(so, "closeButton", closeBtn);
        so.ApplyModifiedProperties();

        root.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(root, DETAIL_POPUP_PREFAB_PATH);
        Object.DestroyImmediate(root);
        Debug.Log("[Aetheris] Prefab SectorDetailPopupPrefab creato e salvato con successo (Layout omogeneo Panel_DroneResult)!");
    }

    // =========================================================================
    // 2. CONFIGURAZIONE COMPLETA HANGAR UI
    // =========================================================================

    [MenuItem("Aetheris/UI/2. Configura Hangar Radar UI Completa")]
    public static void SetupHangarRadarUI()
    {
        if (!EditorUtility.DisplayDialog("Attenzione: Configurazione Hangar UI",
            "Questo comando riconfigura la gerarchia di Hangar UI in Core_Systems.prefab. Se hai apportato modifiche manuali di layout nell'Inspector, esse potrebbero essere modificate.\n\nVuoi procedere?",
            "Procedi", "Annulla"))
        {
            return;
        }

        // 1. Assicura che i prefab esistano
        if (!File.Exists(ACTIVE_SLOT_PREFAB_PATH) || !File.Exists(DETAIL_POPUP_PREFAB_PATH))
        {
            GenerateAllUIPrefabs();
        }

        // 2. Cerca HangarUI nella scena attiva o nel prefab Core_Systems
        HangarUI hangarUI = Object.FindFirstObjectByType<HangarUI>();
        GameObject prefabRoot = null;

        if (hangarUI == null)
        {
            string coreSystemsPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
            prefabRoot = PrefabUtility.LoadPrefabContents(coreSystemsPath);
            if (prefabRoot != null)
            {
                hangarUI = prefabRoot.GetComponentInChildren<HangarUI>(true);
            }
        }

        if (hangarUI == null)
        {
            Debug.LogError("[Aetheris] Impossibile trovare HangarUI nella scena attiva o in Core_Systems.prefab!");
            if (prefabRoot != null) PrefabUtility.UnloadPrefabContents(prefabRoot);
            return;
        }

        ConfigureHangarUIInstance(hangarUI);

        if (prefabRoot != null)
        {
            string coreSystemsPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, coreSystemsPath);
            PrefabUtility.UnloadPrefabContents(prefabRoot);
            Debug.Log("[Aetheris] Gerarchia HangarUI salvata con successo in Core_Systems.prefab!");
        }
        else
        {
            EditorUtility.SetDirty(hangarUI);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(hangarUI.gameObject.scene);
            Debug.Log("[Aetheris] Gerarchia HangarUI configurata con successo nella scena attiva!");
        }
    }

    private static void ConfigureHangarUIInstance(HangarUI hangar)
    {
        Transform hangarTransform = hangar.transform;
        Sprite rectSprite = GetSpriteByGuid(RECT_SPRITE_GUID);
        Sprite circleSprite = GetSpriteByGuid(CIRCLE_SPRITE_GUID);
        Sprite ringSprite = GetSpriteByGuid(RING_SPRITE_GUID);
        if (ringSprite == null) ringSprite = circleSprite;
        TMP_FontAsset font = GetOrbitronFont();

        // Trova Content_Area (il contenitore interno di UI_Window_Master)
        Transform contentArea = FindDeepChild(hangarTransform, "Content_Area");
        Transform containerParent = contentArea != null ? contentArea : hangarTransform;

        // 1. Barra Navigazione Schede (Tabs Bar)
        Transform tabsBar = FindDeepChild(hangarTransform, "Tabs_Navigation_Bar");
        bool isNewTabsBar = (tabsBar == null);
        if (isNewTabsBar)
        {
            GameObject tbGo = new GameObject("Tabs_Navigation_Bar", typeof(RectTransform));
            tbGo.transform.SetParent(containerParent, false);
            tabsBar = tbGo.transform;

            RectTransform tabsBarRect = tabsBar.GetComponent<RectTransform>();
            tabsBarRect.anchorMin = new Vector2(0f, 1f);
            tabsBarRect.anchorMax = new Vector2(1f, 1f);
            tabsBarRect.pivot = new Vector2(0.5f, 1f);
            tabsBarRect.anchoredPosition = Vector2.zero;
            tabsBarRect.sizeDelta = new Vector2(0f, 55f);

            LayoutElement tbLe = tabsBar.gameObject.AddComponent<LayoutElement>();
            tbLe.minHeight = 55f;
            tbLe.preferredHeight = 55f;
            tbLe.flexibleHeight = 0f;
            tbLe.flexibleWidth = 1f;
        }
        else if (tabsBar.parent != containerParent)
        {
            tabsBar.SetParent(containerParent, false);
        }

        // Bottone Tab Radar
        Transform tabRadar = tabsBar.Find("BTN_Tab_Radar");
        if (tabRadar == null)
        {
            GameObject bGo = new GameObject("BTN_Tab_Radar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            bGo.transform.SetParent(tabsBar, false);
            tabRadar = bGo.transform;
        }
        RectTransform tabRadarRect = tabRadar.GetComponent<RectTransform>();
        tabRadarRect.anchorMin = new Vector2(0f, 0f);
        tabRadarRect.anchorMax = new Vector2(0.5f, 1f);
        tabRadarRect.anchoredPosition = new Vector2(-5f, 0f);
        tabRadarRect.sizeDelta = new Vector2(-10f, 0f);
        Image tabRadarImg = tabRadar.GetComponent<Image>();
        tabRadarImg.sprite = rectSprite;
        tabRadarImg.type = Image.Type.Sliced;
        tabRadarImg.color = new Color(0f, 0.75f, 1f, 1f);
        Button tabRadarBtn = tabRadar.GetComponent<Button>();

        Transform tabRadarLabel = tabRadar.Find("Label");
        if (tabRadarLabel == null)
        {
            GameObject lGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            lGo.transform.SetParent(tabRadar, false);
            tabRadarLabel = lGo.transform;
        }
        TextMeshProUGUI tabRadarTmp = tabRadarLabel.GetComponent<TextMeshProUGUI>();
        tabRadarTmp.text = "RADAR CARTOGRAFICO";
        tabRadarTmp.fontSize = 14f;
        tabRadarTmp.fontStyle = FontStyles.Bold;
        tabRadarTmp.alignment = TextAlignmentOptions.Center;
        tabRadarTmp.color = Color.white;
        if (font != null) tabRadarTmp.font = font;

        // Bottone Tab Droni
        Transform tabDrones = tabsBar.Find("BTN_Tab_Drones");
        if (tabDrones == null)
        {
            GameObject bGo = new GameObject("BTN_Tab_Drones", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            bGo.transform.SetParent(tabsBar, false);
            tabDrones = bGo.transform;
        }
        RectTransform tabDronesRect = tabDrones.GetComponent<RectTransform>();
        tabDronesRect.anchorMin = new Vector2(0.5f, 0f);
        tabDronesRect.anchorMax = new Vector2(1f, 1f);
        tabDronesRect.anchoredPosition = new Vector2(5f, 0f);
        tabDronesRect.sizeDelta = new Vector2(-10f, 0f);
        Image tabDronesImg = tabDrones.GetComponent<Image>();
        tabDronesImg.sprite = rectSprite;
        tabDronesImg.type = Image.Type.Sliced;
        tabDronesImg.color = new Color(0.15f, 0.2f, 0.28f, 1f);
        Button tabDronesBtn = tabDrones.GetComponent<Button>();

        Transform tabDronesLabel = tabDrones.Find("Label");
        if (tabDronesLabel == null)
        {
            GameObject lGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            lGo.transform.SetParent(tabDrones, false);
            tabDronesLabel = lGo.transform;
        }
        TextMeshProUGUI tabDronesTmp = tabDronesLabel.GetComponent<TextMeshProUGUI>();
        tabDronesTmp.text = "STATO SONDE";
        tabDronesTmp.fontSize = 14f;
        tabDronesTmp.fontStyle = FontStyles.Bold;
        tabDronesTmp.alignment = TextAlignmentOptions.Center;
        tabDronesTmp.color = new Color(0.7f, 0.8f, 0.9f, 1f);
        if (font != null) tabDronesTmp.font = font;

        // 2. Pannello Scheda 1: Radar Tab Panel
        Transform radarPanel = FindDeepChild(hangarTransform, "RadarTabPanel");
        bool isNewRadarPanel = (radarPanel == null);
        if (isNewRadarPanel)
        {
            GameObject rpGo = new GameObject("RadarTabPanel", typeof(RectTransform), typeof(RadarCartograficoController));
            rpGo.transform.SetParent(containerParent, false);
            radarPanel = rpGo.transform;

            RectTransform radarPanelRect = radarPanel.GetComponent<RectTransform>();
            radarPanelRect.anchorMin = Vector2.zero;
            radarPanelRect.anchorMax = Vector2.one;
            radarPanelRect.offsetMin = Vector2.zero;
            radarPanelRect.offsetMax = Vector2.zero;

            LayoutElement rpLe = radarPanel.gameObject.AddComponent<LayoutElement>();
            rpLe.flexibleHeight = 1f;
            rpLe.flexibleWidth = 1f;
        }
        else if (radarPanel.parent != containerParent)
        {
            radarPanel.SetParent(containerParent, false);
        }

        // Barra Selezione Fasce (Tier Selector Bar) - Posizionata in basso nella scheda Radar
        Transform tierBar = radarPanel.Find("TierSelectorBar");
        if (tierBar == null)
        {
            GameObject tbGo = new GameObject("TierSelectorBar", typeof(RectTransform));
            tbGo.transform.SetParent(radarPanel, false);
            tierBar = tbGo.transform;
        }
        RectTransform tierBarRect = tierBar.GetComponent<RectTransform>();
        tierBarRect.anchorMin = new Vector2(0f, 0f);
        tierBarRect.anchorMax = new Vector2(1f, 0f);
        tierBarRect.pivot = new Vector2(0.5f, 0f);
        tierBarRect.anchoredPosition = new Vector2(0f, 8f);
        tierBarRect.sizeDelta = new Vector2(-20f, 48f);

        Image tbImg = tierBar.GetComponent<Image>();
        if (tbImg == null) tbImg = tierBar.gameObject.AddComponent<Image>();
        tbImg.sprite = rectSprite;
        tbImg.type = Image.Type.Sliced;
        tbImg.color = new Color(0.08f, 0.11f, 0.16f, 0.92f);

        // Prev Tier Button (<)
        Transform prevBtn = tierBar.Find("BTN_PrevTier");
        if (prevBtn == null)
        {
            GameObject bGo = new GameObject("BTN_PrevTier", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            bGo.transform.SetParent(tierBar, false);
            prevBtn = bGo.transform;
        }
        RectTransform prevRect = prevBtn.GetComponent<RectTransform>();
        prevRect.anchorMin = new Vector2(0f, 0.5f);
        prevRect.anchorMax = new Vector2(0f, 0.5f);
        prevRect.pivot = new Vector2(0f, 0.5f);
        prevRect.anchoredPosition = new Vector2(5f, 0f);
        prevRect.sizeDelta = new Vector2(46f, 38f);
        Image prevImg = prevBtn.GetComponent<Image>();
        prevImg.sprite = rectSprite;
        prevImg.type = Image.Type.Sliced;
        prevImg.color = new Color(0.18f, 0.22f, 0.32f, 1f);
        Button prevButton = prevBtn.GetComponent<Button>();

        Transform prevLabel = prevBtn.Find("Label");
        if (prevLabel == null)
        {
            GameObject lGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            lGo.transform.SetParent(prevBtn, false);
            prevLabel = lGo.transform;
        }
        TextMeshProUGUI prevTmp = prevLabel.GetComponent<TextMeshProUGUI>();
        prevTmp.text = "<";
        prevTmp.fontSize = 20f;
        prevTmp.fontStyle = FontStyles.Bold;
        prevTmp.alignment = TextAlignmentOptions.Center;
        prevTmp.color = Color.white;
        if (font != null) prevTmp.font = font;

        // Next Tier Button (>)
        Transform nextBtn = tierBar.Find("BTN_NextTier");
        if (nextBtn == null)
        {
            GameObject bGo = new GameObject("BTN_NextTier", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            bGo.transform.SetParent(tierBar, false);
            nextBtn = bGo.transform;
        }
        RectTransform nextRect = nextBtn.GetComponent<RectTransform>();
        nextRect.anchorMin = new Vector2(1f, 0.5f);
        nextRect.anchorMax = new Vector2(1f, 0.5f);
        nextRect.pivot = new Vector2(1f, 0.5f);
        nextRect.anchoredPosition = new Vector2(-5f, 0f);
        nextRect.sizeDelta = new Vector2(46f, 38f);
        Image nextImg = nextBtn.GetComponent<Image>();
        nextImg.sprite = rectSprite;
        nextImg.type = Image.Type.Sliced;
        nextImg.color = new Color(0.18f, 0.22f, 0.32f, 1f);
        Button nextButton = nextBtn.GetComponent<Button>();

        Transform nextLabel = nextBtn.Find("Label");
        if (nextLabel == null)
        {
            GameObject lGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            lGo.transform.SetParent(nextBtn, false);
            nextLabel = lGo.transform;
        }
        TextMeshProUGUI nextTmp = nextLabel.GetComponent<TextMeshProUGUI>();
        nextTmp.text = ">";
        nextTmp.fontSize = 20f;
        nextTmp.fontStyle = FontStyles.Bold;
        nextTmp.alignment = TextAlignmentOptions.Center;
        nextTmp.color = Color.white;
        if (font != null) nextTmp.font = font;

        // Tier Indicator Text
        Transform tierText = tierBar.Find("TierIndicatorText");
        if (tierText == null)
        {
            GameObject tGo = new GameObject("TierIndicatorText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            tGo.transform.SetParent(tierBar, false);
            tierText = tGo.transform;
        }
        RectTransform tierTextRect = tierText.GetComponent<RectTransform>();
        tierTextRect.anchorMin = new Vector2(0f, 0f);
        tierTextRect.anchorMax = new Vector2(1f, 1f);
        tierTextRect.anchoredPosition = Vector2.zero;
        tierTextRect.sizeDelta = new Vector2(-120f, 0f);
        TextMeshProUGUI tierTmp = tierText.GetComponent<TextMeshProUGUI>();
        tierTmp.text = "FASCIA 1: 0.01 - 0.10 AL";
        tierTmp.fontSize = 14f;
        tierTmp.fontStyle = FontStyles.Bold;
        tierTmp.alignment = TextAlignmentOptions.Center;
        tierTmp.color = new Color(0f, 0.9f, 1f, 1f);
        if (font != null) tierTmp.font = font;

        // 2b. Radar Viewport (contenitore con maschera e sfondo a tinta unita)
        Transform radarViewport = radarPanel.Find("RadarViewport");
        if (radarViewport == null)
        {
            GameObject vpGo = new GameObject("RadarViewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            vpGo.transform.SetParent(radarPanel, false);
            radarViewport = vpGo.transform;
        }
        RectTransform vpRect = radarViewport.GetComponent<RectTransform>();
        vpRect.anchorMin = new Vector2(0f, 0f);
        vpRect.anchorMax = new Vector2(1f, 1f);
        vpRect.offsetMin = new Vector2(10f, 62f);  // 62px sopra la barra di navigazione fasce in basso
        vpRect.offsetMax = new Vector2(-10f, -8f); // 8px sotto la barra schede in alto
        Image vpImg = radarViewport.GetComponent<Image>();
        vpImg.sprite = rectSprite;
        vpImg.type = Image.Type.Sliced;
        vpImg.color = new Color(0.035f, 0.05f, 0.08f, 1f); // Sfondo a tinta unita dark tactical space

        // 2c. Radar Content Root (dentro la viewport, per lo zoom & fade)
        Transform radarContentRoot = radarViewport.Find("RadarContentRoot");
        if (radarContentRoot == null)
        {
            radarContentRoot = radarPanel.Find("RadarContentRoot");
            if (radarContentRoot == null)
            {
                GameObject rcrGo = new GameObject("RadarContentRoot", typeof(RectTransform), typeof(CanvasGroup));
                rcrGo.transform.SetParent(radarViewport, false);
                radarContentRoot = rcrGo.transform;
            }
            else
            {
                radarContentRoot.SetParent(radarViewport, false);
            }
        }
        RectTransform rcrRect = radarContentRoot.GetComponent<RectTransform>();
        rcrRect.anchorMin = new Vector2(0.5f, 0.5f);
        rcrRect.anchorMax = new Vector2(0.5f, 0.5f);
        rcrRect.pivot = new Vector2(0.5f, 0.5f);
        rcrRect.anchoredPosition = Vector2.zero;
        rcrRect.sizeDelta = new Vector2(760f, 760f);
        CanvasGroup rcrCanvasGroup = radarContentRoot.GetComponent<CanvasGroup>();
        if (rcrCanvasGroup == null) rcrCanvasGroup = radarContentRoot.gameObject.AddComponent<CanvasGroup>();

        // Rimuove eventuale vecchio Image su RadarContentRoot (per evitare quadrati opachi rotanti)
        Image oldRcrImg = radarContentRoot.GetComponent<Image>();
        if (oldRcrImg != null) Object.DestroyImmediate(oldRcrImg);

        // 2d. Radar Grid Container (STATICO - Cerchi concentrici sonar/radar e assi cartesiani)
        Transform gridContainer = radarContentRoot.Find("RadarGridContainer");
        if (gridContainer == null)
        {
            GameObject gcGo = new GameObject("RadarGridContainer", typeof(RectTransform));
            gcGo.transform.SetParent(radarContentRoot, false);
            gridContainer = gcGo.transform;
        }
        gridContainer.SetAsFirstSibling();
        RectTransform gridRect = gridContainer.GetComponent<RectTransform>();
        gridRect.anchorMin = new Vector2(0.5f, 0.5f);
        gridRect.anchorMax = new Vector2(0.5f, 0.5f);
        gridRect.pivot = new Vector2(0.5f, 0.5f);
        gridRect.anchoredPosition = Vector2.zero;
        gridRect.sizeDelta = new Vector2(760f, 760f);

        // Assi Crosshair (Croce radar)
        Transform chH = gridContainer.Find("Crosshair_H");
        if (chH == null)
        {
            GameObject chGo = new GameObject("Crosshair_H", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            chGo.transform.SetParent(gridContainer, false);
            chH = chGo.transform;
        }
        RectTransform chHRect = chH.GetComponent<RectTransform>();
        chHRect.anchorMin = new Vector2(0.5f, 0.5f);
        chHRect.anchorMax = new Vector2(0.5f, 0.5f);
        chHRect.anchoredPosition = Vector2.zero;
        chHRect.sizeDelta = new Vector2(720f, 1.5f);
        Image chHImg = chH.GetComponent<Image>();
        chHImg.sprite = rectSprite;
        chHImg.color = new Color(0.45f, 0.5f, 0.6f, 0.15f);
        chHImg.raycastTarget = false;

        Transform chV = gridContainer.Find("Crosshair_V");
        if (chV == null)
        {
            GameObject cvGo = new GameObject("Crosshair_V", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cvGo.transform.SetParent(gridContainer, false);
            chV = cvGo.transform;
        }
        RectTransform chVRect = chV.GetComponent<RectTransform>();
        chVRect.anchorMin = new Vector2(0.5f, 0.5f);
        chVRect.anchorMax = new Vector2(0.5f, 0.5f);
        chVRect.anchoredPosition = Vector2.zero;
        chVRect.sizeDelta = new Vector2(1.5f, 720f);
        Image chVImg = chV.GetComponent<Image>();
        chVImg.sprite = rectSprite;
        chVImg.color = new Color(0.45f, 0.5f, 0.6f, 0.15f);
        chVImg.raycastTarget = false;

        // 4 Cerchi Concentrici Grigi (Sonar Style - Ampia visuale da 720px)
        float[] ringDiameters = new float[] { 180f, 360f, 540f, 720f };
        string[] defaultLabels = new string[] { "0.025 AL", "0.050 AL", "0.075 AL", "0.100 AL" };
        var ringLabels = new System.Collections.Generic.List<TextMeshProUGUI>();

        for (int i = 0; i < ringDiameters.Length; i++)
        {
            int ringIdx = i + 1;
            float diam = ringDiameters[i];
            float radius = diam * 0.5f;

            Transform ringObj = gridContainer.Find($"Ring_{ringIdx}");
            if (ringObj == null)
            {
                GameObject rGo = new GameObject($"Ring_{ringIdx}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                rGo.transform.SetParent(gridContainer, false);
                ringObj = rGo.transform;
            }
            RectTransform ringRect = ringObj.GetComponent<RectTransform>();
            ringRect.anchorMin = new Vector2(0.5f, 0.5f);
            ringRect.anchorMax = new Vector2(0.5f, 0.5f);
            ringRect.pivot = new Vector2(0.5f, 0.5f);
            ringRect.anchoredPosition = Vector2.zero;
            ringRect.sizeDelta = new Vector2(diam, diam);
            Image ringImg = ringObj.GetComponent<Image>();
            ringImg.sprite = ringSprite;
            ringImg.color = (i == ringDiameters.Length - 1)
                ? new Color(0.55f, 0.65f, 0.8f, 0.45f)
                : new Color(0.45f, 0.5f, 0.6f, 0.28f);
            ringImg.raycastTarget = false;

            // Testo di distanza lungo l'asse verticale superiore
            Transform lblObj = gridContainer.Find($"DistLabel_{ringIdx}");
            if (lblObj == null)
            {
                GameObject lGo = new GameObject($"DistLabel_{ringIdx}", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                lGo.transform.SetParent(gridContainer, false);
                lblObj = lGo.transform;
            }
            RectTransform lblRect = lblObj.GetComponent<RectTransform>();
            lblRect.anchorMin = new Vector2(0.5f, 0.5f);
            lblRect.anchorMax = new Vector2(0.5f, 0.5f);
            lblRect.pivot = new Vector2(0.5f, 0f);
            lblRect.anchoredPosition = new Vector2(0f, radius + 2f);
            lblRect.sizeDelta = new Vector2(80f, 16f);
            TextMeshProUGUI lblTmp = lblObj.GetComponent<TextMeshProUGUI>();
            lblTmp.text = defaultLabels[i];
            lblTmp.fontSize = 10f;
            lblTmp.fontStyle = FontStyles.Bold;
            lblTmp.alignment = TextAlignmentOptions.Center;
            lblTmp.color = new Color(0.6f, 0.72f, 0.85f, 0.75f);
            lblTmp.raycastTarget = false;
            if (font != null) lblTmp.font = font;

            ringLabels.Add(lblTmp);
        }

        // 2e. Nodes Container (ROTATING CONTAINER - dedicato ai nodi che orbitano)
        Transform nodesContainer = radarContentRoot.Find("NodesContainer");
        if (nodesContainer == null)
        {
            GameObject ncGo = new GameObject("NodesContainer", typeof(RectTransform));
            ncGo.transform.SetParent(radarContentRoot, false);
            nodesContainer = ncGo.transform;
        }
        RectTransform ncRect = nodesContainer.GetComponent<RectTransform>();
        ncRect.anchorMin = new Vector2(0.5f, 0.5f);
        ncRect.anchorMax = new Vector2(0.5f, 0.5f);
        ncRect.pivot = new Vector2(0.5f, 0.5f);
        ncRect.anchoredPosition = Vector2.zero;
        ncRect.sizeDelta = new Vector2(760f, 760f);

        // 2f. Center Planet Container (CENTRAL ICON DEL GIOCATORE - mai stretchata, circolare con maschera)
        Transform planetContainer = radarContentRoot.Find("CenterPlanetContainer");
        if (planetContainer == null)
        {
            GameObject pcGo = new GameObject("CenterPlanetContainer", typeof(RectTransform));
            pcGo.transform.SetParent(radarContentRoot, false);
            planetContainer = pcGo.transform;
        }
        planetContainer.SetAsLastSibling(); // Sempre visibile sopra i nodi e le linee
        RectTransform pcRect = planetContainer.GetComponent<RectTransform>();
        pcRect.anchorMin = new Vector2(0.5f, 0.5f);
        pcRect.anchorMax = new Vector2(0.5f, 0.5f);
        pcRect.pivot = new Vector2(0.5f, 0.5f);
        pcRect.anchoredPosition = Vector2.zero;
        pcRect.sizeDelta = new Vector2(68f, 68f);

        // Bordo Halo Pianeta
        Transform pBorder = planetContainer.Find("PlanetBorderRing");
        if (pBorder == null)
        {
            GameObject pbGo = new GameObject("PlanetBorderRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pbGo.transform.SetParent(planetContainer, false);
            pBorder = pbGo.transform;
        }
        RectTransform pbRect = pBorder.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(0.5f, 0.5f);
        pbRect.anchorMax = new Vector2(0.5f, 0.5f);
        pbRect.anchoredPosition = Vector2.zero;
        pbRect.sizeDelta = new Vector2(68f, 68f);
        Image pbImg = pBorder.GetComponent<Image>();
        pbImg.sprite = ringSprite;
        pbImg.color = new Color(0f, 0.85f, 1f, 0.85f);
        pbImg.raycastTarget = false;

        // Maschera Circolare per il Pianeta (taglia via bordi quadrati neri)
        Transform pMask = planetContainer.Find("PlanetMask");
        if (pMask == null)
        {
            GameObject pmGo = new GameObject("PlanetMask", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
            pmGo.transform.SetParent(planetContainer, false);
            pMask = pmGo.transform;
        }
        RectTransform pmRect = pMask.GetComponent<RectTransform>();
        pmRect.anchorMin = new Vector2(0.5f, 0.5f);
        pmRect.anchorMax = new Vector2(0.5f, 0.5f);
        pmRect.anchoredPosition = Vector2.zero;
        pmRect.sizeDelta = new Vector2(62f, 62f);
        Image pmImg = pMask.GetComponent<Image>();
        pmImg.sprite = circleSprite;
        pmImg.raycastTarget = false;
        Mask maskComp = pMask.GetComponent<Mask>();
        maskComp.showMaskGraphic = false;

        // Icona Effettiva del Pianeta (figlia della Maschera)
        Transform planetIcon = pMask.Find("CenterPlanetIcon");
        if (planetIcon == null)
        {
            planetIcon = radarContentRoot.Find("CenterPlanetIcon");
            if (planetIcon == null)
            {
                GameObject piGo = new GameObject("CenterPlanetIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                piGo.transform.SetParent(pMask, false);
                planetIcon = piGo.transform;
            }
            else
            {
                planetIcon.SetParent(pMask, false);
            }
        }
        RectTransform piRect = planetIcon.GetComponent<RectTransform>();
        piRect.anchorMin = new Vector2(0.5f, 0.5f);
        piRect.anchorMax = new Vector2(0.5f, 0.5f);
        piRect.pivot = new Vector2(0.5f, 0.5f);
        piRect.anchoredPosition = Vector2.zero;
        piRect.sizeDelta = new Vector2(62f, 62f);
        Image piImg = planetIcon.GetComponent<Image>();
        piImg.sprite = circleSprite;
        piImg.color = Color.white;
        piImg.raycastTarget = false;

        // Dot centrale
        Transform pDot = planetContainer.Find("CenterDot");
        if (pDot == null)
        {
            GameObject pdGo = new GameObject("CenterDot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pdGo.transform.SetParent(planetContainer, false);
            pDot = pdGo.transform;
        }
        RectTransform pdRect = pDot.GetComponent<RectTransform>();
        pdRect.anchorMin = new Vector2(0.5f, 0.5f);
        pdRect.anchorMax = new Vector2(0.5f, 0.5f);
        pdRect.anchoredPosition = Vector2.zero;
        pdRect.sizeDelta = new Vector2(6f, 6f);
        Image pdImg = pDot.GetComponent<Image>();
        pdImg.sprite = circleSprite;
        pdImg.color = Color.white;
        pdImg.raycastTarget = false;

        // Wire RadarCartograficoController
        RadarCartograficoController radarCtrl = radarPanel.GetComponent<RadarCartograficoController>();
        SerializedObject radarSo = new SerializedObject(radarCtrl);
        SetSerializedProperty(radarSo, "zoomContainer", rcrRect);
        SetSerializedProperty(radarSo, "centralPlanetIcon", piImg);
        SetSerializedProperty(radarSo, "tierIndicatorText", tierTmp);
        SetSerializedProperty(radarSo, "prevTierButton", prevButton);
        SetSerializedProperty(radarSo, "nextTierButton", nextButton);
        SetSerializedProperty(radarSo, "zoomCanvasGroup", rcrCanvasGroup);
        SetSerializedProperty(radarSo, "nodesParent", ncRect);
        SetSerializedProperty(radarSo, "mapRotationTransform", ncRect);
        SetSerializedProperty(radarSo, "radarGridContainer", gridRect);
        SetSerializedList(radarSo, "ringDistanceLabels", ringLabels);
        SetSerializedProperty(radarSo, "rotationSpeed", 2f);
        SetSerializedProperty(radarSo, "isRotationEnabled", true);
        SetSerializedProperty(radarSo, "keepPlanetStatic", true);

        Sprite satelliteSprite = GetSpriteByGuid(SATELLITE_GUID);
        if (satelliteSprite != null)
        {
            SetSerializedProperty(radarSo, "probeIconSprite", satelliteSprite);
        }
        radarSo.ApplyModifiedProperties();

        // 3. Pannello Scheda 2: Drones Tab Panel
        Transform dronesPanel = FindDeepChild(hangarTransform, "DronesTabPanel");
        bool isNewDronesPanel = (dronesPanel == null);
        if (isNewDronesPanel)
        {
            GameObject dpGo = new GameObject("DronesTabPanel", typeof(RectTransform));
            dpGo.transform.SetParent(containerParent, false);
            dronesPanel = dpGo.transform;

            RectTransform dronesPanelRect = dronesPanel.GetComponent<RectTransform>();
            dronesPanelRect.anchorMin = Vector2.zero;
            dronesPanelRect.anchorMax = Vector2.one;
            dronesPanelRect.offsetMin = Vector2.zero;
            dronesPanelRect.offsetMax = Vector2.zero;

            LayoutElement dpLe = dronesPanel.gameObject.AddComponent<LayoutElement>();
            dpLe.flexibleHeight = 1f;
            dpLe.flexibleWidth = 1f;
        }
        else if (dronesPanel.parent != containerParent)
        {
            dronesPanel.SetParent(containerParent, false);
        }

        // Summary Text
        Transform summaryText = FindDeepChild(dronesPanel, "AvailableSlotsSummaryText");
        if (summaryText == null)
        {
            GameObject stGo = new GameObject("AvailableSlotsSummaryText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            stGo.transform.SetParent(dronesPanel, false);
            summaryText = stGo.transform;
        }
        RectTransform stRect = summaryText.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0f, 1f);
        stRect.anchorMax = new Vector2(1f, 1f);
        stRect.pivot = new Vector2(0.5f, 1f);
        stRect.anchoredPosition = new Vector2(0f, -5f);
        stRect.sizeDelta = new Vector2(0f, 35f);
        TextMeshProUGUI stTmp = summaryText.GetComponent<TextMeshProUGUI>();
        stTmp.text = "SONDE ATTIVE: 0 / 1 DISPONIBILI";
        stTmp.fontSize = 14f;
        stTmp.alignment = TextAlignmentOptions.Center;
        stTmp.color = new Color(0.7f, 0.85f, 1f, 1f);
        if (font != null) stTmp.font = font;

        // Content Parent per gli slot (riutilizza Scroll_View_List se presente per garantire lo scrolling pulito)
        Transform existingScrollView = FindDeepChild(hangarTransform, "Scroll_View_List");
        Transform contentParent = null;

        if (existingScrollView != null)
        {
            if (existingScrollView.parent != dronesPanel)
            {
                existingScrollView.SetParent(dronesPanel, false);
            }
            existingScrollView.gameObject.SetActive(true);
            RectTransform svRect = existingScrollView.GetComponent<RectTransform>();
            svRect.anchorMin = Vector2.zero;
            svRect.anchorMax = Vector2.one;
            svRect.offsetMin = new Vector2(5f, 5f);
            svRect.offsetMax = new Vector2(-5f, -45f);

            contentParent = FindDeepChild(existingScrollView, "Content");
        }

        if (contentParent == null)
        {
            contentParent = FindDeepChild(dronesPanel, "DronesContentParent");
            if (contentParent == null)
            {
                GameObject cpGo = new GameObject("DronesContentParent", typeof(RectTransform), typeof(VerticalLayoutGroup));
                cpGo.transform.SetParent(dronesPanel, false);
                contentParent = cpGo.transform;
            }
            RectTransform cpRect = contentParent.GetComponent<RectTransform>();
            cpRect.anchorMin = Vector2.zero;
            cpRect.anchorMax = Vector2.one;
            cpRect.offsetMin = new Vector2(5f, 5f);
            cpRect.offsetMax = new Vector2(-5f, -45f);
        }

        VerticalLayoutGroup vlg = contentParent.GetComponent<VerticalLayoutGroup>();
        if (vlg != null)
        {
            vlg.spacing = 15f;
            vlg.childControlHeight = false;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
        }

        dronesPanel.gameObject.SetActive(false);

        // 4. Sector Detail Popup (posizionato a livello di MainHUD/Canvas parallelo a Hangar per consentire la chiusura di Hangar)
        Transform popupParent = hangarTransform.parent != null ? hangarTransform.parent : hangarTransform;
        Transform popupTransform = popupParent.Find("SectorDetailPopup") ?? hangarTransform.Find("SectorDetailPopup");
        if (popupTransform == null)
        {
            GameObject popupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DETAIL_POPUP_PREFAB_PATH);
            if (popupPrefab != null)
            {
                GameObject pInst = (GameObject)PrefabUtility.InstantiatePrefab(popupPrefab, popupParent);
                pInst.name = "SectorDetailPopup";
                popupTransform = pInst.transform;
            }
        }
        else if (popupTransform.parent != popupParent)
        {
            popupTransform.SetParent(popupParent, false);
            popupTransform.SetAsLastSibling();
        }

        SectorDetailPopup detailPopup = popupTransform != null ? popupTransform.GetComponent<SectorDetailPopup>() : null;

        // 5. Wire HangarUI
        SerializedObject hangarSo = new SerializedObject(hangar);
        SetSerializedProperty(hangarSo, "tabRadarButton", tabRadarBtn);
        SetSerializedProperty(hangarSo, "tabDronesButton", tabDronesBtn);
        SetSerializedProperty(hangarSo, "radarTabPanel", radarPanel.gameObject);
        SetSerializedProperty(hangarSo, "dronesTabPanel", dronesPanel.gameObject);
        SetSerializedProperty(hangarSo, "radarController", radarCtrl);
        SetSerializedProperty(hangarSo, "sectorDetailPopup", detailPopup);
        SetSerializedProperty(hangarSo, "activeDronesContainer", contentParent);
        SetSerializedProperty(hangarSo, "availableSlotsSummaryText", stTmp);

        GameObject activeSlotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ACTIVE_SLOT_PREFAB_PATH);
        if (activeSlotPrefab != null)
        {
            ActiveDroneSlotUI slotComp = activeSlotPrefab.GetComponent<ActiveDroneSlotUI>();
            SetSerializedProperty(hangarSo, "activeDroneSlotPrefab", slotComp != null ? (Object)slotComp : activeSlotPrefab);
        }

        hangarSo.ApplyModifiedProperties();

        hangar.radarController = radarCtrl;
        hangar.sectorDetailPopup = detailPopup;
    }

    // =========================================================================
    // 3. CONFIGURAZIONE PANEL_DRONERESULT (BOTTINO DELLA SONDA)
    // =========================================================================

    [MenuItem("Aetheris/UI/4. Configura Panel_DroneResult (Bottino Sonda)")]
    public static void SetupDroneResultPopupHierarchy()
    {
        if (!EditorUtility.DisplayDialog("Attenzione: Configurazione Panel_DroneResult",
            "Questo comando riconfigura Panel_DroneResult in Core_Systems.prefab da codice C#.\nSe hai personalizzato il layout manualmente, potrebbe essere alterato.\n\nVuoi procedere?",
            "Procedi", "Annulla"))
        {
            return;
        }

        string coreSystemsPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
        GameObject coreSystemsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(coreSystemsPath);
        if (coreSystemsPrefab == null)
        {
            Debug.LogError("[Aetheris] Impossibile trovare Core_Systems.prefab!");
            return;
        }

        // Cerca DroneResultPopup
        DroneResultPopup popup = coreSystemsPrefab.GetComponentInChildren<DroneResultPopup>(true);
        if (popup == null)
        {
            Debug.LogError("[Aetheris] DroneResultPopup non trovato in Core_Systems.prefab!");
            return;
        }

        Transform panelTransform = popup.transform;
        Transform windowTransform = panelTransform.Find("Window");
        if (windowTransform == null) windowTransform = FindDeepChild(panelTransform, "Window");
        if (windowTransform == null)
        {
            Debug.LogError("[Aetheris] Window non trovato in Panel_DroneResult!");
            return;
        }

        // Assicura che la Window sia sempre perfettamente centrata con pivot centrale (0.5, 0.5)
        RectTransform winRect = windowTransform.GetComponent<RectTransform>();
        if (winRect != null)
        {
            winRect.anchorMin = new Vector2(0.5f, 0.5f);
            winRect.anchorMax = new Vector2(0.5f, 0.5f);
            winRect.pivot = new Vector2(0.5f, 0.5f);
            winRect.anchoredPosition = Vector2.zero;
        }

        // Assicura che anche il bordo animato (Image (1)) sia centrato
        Transform borderTransform = panelTransform.Find("Image (1)");
        if (borderTransform != null)
        {
            RectTransform borderRect = borderTransform.GetComponent<RectTransform>();
            if (borderRect != null)
            {
                borderRect.anchorMin = new Vector2(0.5f, 0.5f);
                borderRect.anchorMax = new Vector2(0.5f, 0.5f);
                borderRect.pivot = new Vector2(0.5f, 0.5f);
                borderRect.anchoredPosition = Vector2.zero;
            }
        }

        Transform contentArea = windowTransform.Find("Content_Area");
        if (contentArea == null) contentArea = FindDeepChild(windowTransform, "Content_Area");
        if (contentArea == null)
        {
            Debug.LogError("[Aetheris] Content_Area non trovato in Panel_DroneResult!");
            return;
        }

        TMP_FontAsset font = GetOrbitronFont();
        Sprite rectSprite = GetSpriteByGuid(RECT_SPRITE_GUID);
        Sprite flashSprite = GetSpriteByGuid(FLASH_SPRITE_GUID);
        Sprite iridiumSprite = GetSpriteByGuid(IRIDIUM_SPRITE_GUID);
        Sprite bookSprite = GetSpriteByGuid(BOOK_SPRITE_GUID);

        // Se esiste il vecchio Artifact_Container, lo disattiviamo
        Transform oldArtifactContainer = contentArea.Find("Artifact_Container");
        if (oldArtifactContainer != null)
        {
            oldArtifactContainer.gameObject.SetActive(false);
        }

        // 1. Contenitore principale Bottino (Loot_Container)
        Transform lootTransform = contentArea.Find("Loot_Container");
        if (lootTransform == null)
        {
            GameObject lootGo = new GameObject("Loot_Container", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            lootGo.transform.SetParent(contentArea, false);
            lootTransform = lootGo.transform;
        }

        RectTransform lootRect = lootTransform.GetComponent<RectTransform>();
        lootRect.anchorMin = new Vector2(0f, 1f);
        lootRect.anchorMax = new Vector2(1f, 1f);
        lootRect.pivot = new Vector2(0.5f, 1f);
        lootRect.sizeDelta = new Vector2(0f, 0f);

        VerticalLayoutGroup lootVlg = lootTransform.GetComponent<VerticalLayoutGroup>();
        lootVlg.spacing = 14f;
        lootVlg.padding = new RectOffset(10, 10, 8, 8);
        lootVlg.childAlignment = TextAnchor.UpperCenter;
        lootVlg.childControlWidth = true;
        lootVlg.childControlHeight = false;
        lootVlg.childForceExpandWidth = true;
        lootVlg.childForceExpandHeight = false;

        ContentSizeFitter lootCsf = lootTransform.GetComponent<ContentSizeFitter>();
        lootCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        lootCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Header / Titolo Bottino (nascosto per presentazione minimale)
        Transform lootTitleTrans = lootTransform.Find("Loot_Title");
        if (lootTitleTrans != null)
        {
            lootTitleTrans.gameObject.SetActive(false);
        }

        // =====================================================================
        // SEZIONE 1: ENERGIA (Layout Orizzontale: Icona + Valore centrato)
        // =====================================================================
        Transform energySecTrans = lootTransform.Find("Section_Energy");
        if (energySecTrans == null)
        {
            GameObject esGo = new GameObject("Section_Energy", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            esGo.transform.SetParent(lootTransform, false);
            energySecTrans = esGo.transform;
        }
        HorizontalLayoutGroup esHlg = energySecTrans.GetComponent<HorizontalLayoutGroup>();
        esHlg.spacing = 15f;
        esHlg.childAlignment = TextAnchor.MiddleCenter;
        esHlg.childControlWidth = false;
        esHlg.childControlHeight = false;
        esHlg.childForceExpandWidth = false;
        esHlg.childForceExpandHeight = false;

        LayoutElement esLe = energySecTrans.GetComponent<LayoutElement>();
        esLe.minHeight = 44f;
        esLe.preferredHeight = 44f;

        Transform eIconTrans = energySecTrans.Find("Energy_Icon");
        if (eIconTrans == null)
        {
            GameObject eIconGo = new GameObject("Energy_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            eIconGo.transform.SetParent(energySecTrans, false);
            eIconTrans = eIconGo.transform;
        }
        RectTransform eIconRect = eIconTrans.GetComponent<RectTransform>();
        eIconRect.sizeDelta = new Vector2(42f, 42f);
        Image eIconImg = eIconTrans.GetComponent<Image>();
        if (flashSprite != null) eIconImg.sprite = flashSprite;
        eIconImg.color = new Color(0f, 0.9f, 1f, 1f);
        eIconImg.preserveAspect = true;

        Transform eTextTrans = energySecTrans.Find("Energy_Text");
        if (eTextTrans == null)
        {
            GameObject eTextGo = new GameObject("Energy_Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(ContentSizeFitter));
            eTextGo.transform.SetParent(energySecTrans, false);
            eTextTrans = eTextGo.transform;
        }
        ContentSizeFitter eCsf = eTextTrans.GetComponent<ContentSizeFitter>();
        if (eCsf == null) eCsf = eTextTrans.gameObject.AddComponent<ContentSizeFitter>();
        eCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        eCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        RectTransform eTextRect = eTextTrans.GetComponent<RectTransform>();
        eTextRect.sizeDelta = new Vector2(0f, 42f);
        TextMeshProUGUI eTmp = eTextTrans.GetComponent<TextMeshProUGUI>();
        if (font != null) eTmp.font = font;
        eTmp.fontSize = 32f;
        eTmp.fontStyle = FontStyles.Bold;
        eTmp.color = new Color(0f, 1f, 1f, 1f);
        eTmp.alignment = TextAlignmentOptions.Center;
        eTmp.text = "+0";

        // =====================================================================
        // SEZIONE 2: IRIDIO (Layout Orizzontale: Icona + Valore centrato)
        // =====================================================================
        Transform iriSecTrans = lootTransform.Find("Section_Iridium");
        if (iriSecTrans == null)
        {
            GameObject isGo = new GameObject("Section_Iridium", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            isGo.transform.SetParent(lootTransform, false);
            iriSecTrans = isGo.transform;
        }
        HorizontalLayoutGroup isHlg = iriSecTrans.GetComponent<HorizontalLayoutGroup>();
        isHlg.spacing = 15f;
        isHlg.childAlignment = TextAnchor.MiddleCenter;
        isHlg.childControlWidth = false;
        isHlg.childControlHeight = false;
        isHlg.childForceExpandWidth = false;
        isHlg.childForceExpandHeight = false;

        LayoutElement isLe = iriSecTrans.GetComponent<LayoutElement>();
        isLe.minHeight = 44f;
        isLe.preferredHeight = 44f;

        Transform iIconTrans = iriSecTrans.Find("Iridium_Icon");
        if (iIconTrans == null)
        {
            GameObject iIconGo = new GameObject("Iridium_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iIconGo.transform.SetParent(iriSecTrans, false);
            iIconTrans = iIconGo.transform;
        }
        RectTransform iIconRect = iIconTrans.GetComponent<RectTransform>();
        iIconRect.sizeDelta = new Vector2(42f, 42f);
        Image iIconImg = iIconTrans.GetComponent<Image>();
        if (iridiumSprite != null) iIconImg.sprite = iridiumSprite;
        iIconImg.color = new Color(0.85f, 0.2f, 1f, 1f);
        iIconImg.preserveAspect = true;

        Transform iTextTrans = iriSecTrans.Find("Iridium_Text");
        if (iTextTrans == null)
        {
            GameObject iTextGo = new GameObject("Iridium_Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(ContentSizeFitter));
            iTextGo.transform.SetParent(iriSecTrans, false);
            iTextTrans = iTextGo.transform;
        }
        ContentSizeFitter iCsf = iTextTrans.GetComponent<ContentSizeFitter>();
        if (iCsf == null) iCsf = iTextTrans.gameObject.AddComponent<ContentSizeFitter>();
        iCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        iCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        RectTransform iTextRect = iTextTrans.GetComponent<RectTransform>();
        iTextRect.sizeDelta = new Vector2(0f, 42f);
        TextMeshProUGUI iTmp = iTextTrans.GetComponent<TextMeshProUGUI>();
        if (font != null) iTmp.font = font;
        iTmp.fontSize = 32f;
        iTmp.fontStyle = FontStyles.Bold;
        iTmp.color = new Color(1f, 0.45f, 1f, 1f);
        iTmp.alignment = TextAlignmentOptions.Center;
        iTmp.text = "+0";

        // =====================================================================
        // SEZIONE 3: TEORIE FISICHE (Centrate, ciascuna con la propria icona)
        // =====================================================================
        Transform thSecTrans = lootTransform.Find("Section_Theories");
        if (thSecTrans == null)
        {
            GameObject tsGo = new GameObject("Section_Theories", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            tsGo.transform.SetParent(lootTransform, false);
            thSecTrans = tsGo.transform;
        }
        VerticalLayoutGroup tsVlg = thSecTrans.GetComponent<VerticalLayoutGroup>();
        tsVlg.spacing = 8f;
        tsVlg.childAlignment = TextAnchor.UpperCenter;
        tsVlg.childControlWidth = true;
        tsVlg.childControlHeight = false;
        tsVlg.childForceExpandWidth = true;
        tsVlg.childForceExpandHeight = false;

        ContentSizeFitter tsCsf = thSecTrans.GetComponent<ContentSizeFitter>();
        tsCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        tsCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        Transform thHeadTrans = thSecTrans.Find("Theories_Header");
        if (thHeadTrans != null)
        {
            thHeadTrans.gameObject.SetActive(false);
        }

        Transform thContTrans = thSecTrans.Find("Theories_Container");
        if (thContTrans == null)
        {
            GameObject tcGo = new GameObject("Theories_Container", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            tcGo.transform.SetParent(thSecTrans, false);
            thContTrans = tcGo.transform;
        }
        HorizontalLayoutGroup legacyTcHlg = thContTrans.GetComponent<HorizontalLayoutGroup>();
        if (legacyTcHlg != null)
        {
            Object.DestroyImmediate(legacyTcHlg, true);
        }
        GridLayoutGroup tcGrid = thContTrans.GetComponent<GridLayoutGroup>() ?? thContTrans.gameObject.AddComponent<GridLayoutGroup>();
        tcGrid.cellSize = new Vector2(120f, 148f);
        tcGrid.spacing = new Vector2(12f, 12f);
        tcGrid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        tcGrid.startAxis = GridLayoutGroup.Axis.Horizontal;
        tcGrid.childAlignment = TextAnchor.MiddleCenter;
        tcGrid.constraint = GridLayoutGroup.Constraint.Flexible;

        ContentSizeFitter tcCsf = thContTrans.GetComponent<ContentSizeFitter>();
        tcCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        tcCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Template item teoria
        Transform thItemTrans = thContTrans.Find("TheoryItemTemplate");
        if (thItemTrans == null)
        {
            GameObject tiGo = new GameObject("TheoryItemTemplate", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            tiGo.transform.SetParent(thContTrans, false);
            thItemTrans = tiGo.transform;
        }
        Image tiBg = thItemTrans.GetComponent<Image>();
        if (rectSprite != null) tiBg.sprite = rectSprite;
        tiBg.color = new Color(0.08f, 0.12f, 0.18f, 0.85f);
        tiBg.type = Image.Type.Sliced;

        HorizontalLayoutGroup tiHlg = thItemTrans.GetComponent<HorizontalLayoutGroup>();
        tiHlg.padding = new RectOffset(8, 12, 6, 6);
        tiHlg.spacing = 10f;
        tiHlg.childAlignment = TextAnchor.MiddleCenter;
        tiHlg.childControlWidth = false;
        tiHlg.childControlHeight = false;
        tiHlg.childForceExpandWidth = false;
        tiHlg.childForceExpandHeight = false;

        LayoutElement tiLe = thItemTrans.GetComponent<LayoutElement>();
        tiLe.minHeight = 52f;
        tiLe.preferredHeight = 52f;

        Transform tiIconTrans = thItemTrans.Find("Theory_Icon");
        if (tiIconTrans == null)
        {
            GameObject tiIconGo = new GameObject("Theory_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            tiIconGo.transform.SetParent(thItemTrans, false);
            tiIconTrans = tiIconGo.transform;
        }
        RectTransform tiIconRect = tiIconTrans.GetComponent<RectTransform>();
        tiIconRect.sizeDelta = new Vector2(40f, 40f);
        Image tiIconImg = tiIconTrans.GetComponent<Image>();
        tiIconImg.preserveAspect = true;
        tiIconImg.color = Color.white;

        Transform tiNameTrans = thItemTrans.Find("Theory_Name");
        if (tiNameTrans == null)
        {
            GameObject tiNameGo = new GameObject("Theory_Name", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            tiNameGo.transform.SetParent(thItemTrans, false);
            tiNameTrans = tiNameGo.transform;
        }
        RectTransform tiNameRect = tiNameTrans.GetComponent<RectTransform>();
        tiNameRect.sizeDelta = new Vector2(180f, 38f);
        TextMeshProUGUI tiNameTmp = tiNameTrans.GetComponent<TextMeshProUGUI>();
        if (font != null) tiNameTmp.font = font;
        tiNameTmp.fontSize = 20f;
        tiNameTmp.fontStyle = FontStyles.Bold;
        tiNameTmp.color = Color.white;
        tiNameTmp.alignment = TextAlignmentOptions.Center;
        tiNameTmp.text = "Teoria";

        thItemTrans.gameObject.SetActive(false); // Inattivo di base, usato come template per spawn

        // =====================================================================
        // SEZIONE 4: CAPITOLO DELLA STORIA (Centrato)
        // =====================================================================
        Transform storySecTrans = lootTransform.Find("Section_Story");
        if (storySecTrans == null)
        {
            GameObject ssGo = new GameObject("Section_Story", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            ssGo.transform.SetParent(lootTransform, false);
            storySecTrans = ssGo.transform;
        }
        HorizontalLayoutGroup ssHlg = storySecTrans.GetComponent<HorizontalLayoutGroup>();
        ssHlg.spacing = 15f;
        ssHlg.childAlignment = TextAnchor.MiddleCenter;
        ssHlg.childControlWidth = false;
        ssHlg.childControlHeight = false;
        ssHlg.childForceExpandWidth = false;
        ssHlg.childForceExpandHeight = false;

        LayoutElement ssLe = storySecTrans.GetComponent<LayoutElement>();
        ssLe.minHeight = 48f;
        ssLe.preferredHeight = 48f;

        Transform sIconTrans = storySecTrans.Find("Story_Icon");
        if (sIconTrans == null)
        {
            GameObject sIconGo = new GameObject("Story_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            sIconGo.transform.SetParent(storySecTrans, false);
            sIconTrans = sIconGo.transform;
        }
        RectTransform sIconRect = sIconTrans.GetComponent<RectTransform>();
        sIconRect.sizeDelta = new Vector2(44f, 44f);
        Image sIconImg = sIconTrans.GetComponent<Image>();
        if (bookSprite != null) sIconImg.sprite = bookSprite;
        sIconImg.color = new Color(1f, 0.84f, 0f, 1f);
        sIconImg.preserveAspect = true;

        Transform sTextTrans = storySecTrans.Find("Story_Text");
        if (sTextTrans == null)
        {
            GameObject sTextGo = new GameObject("Story_Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(ContentSizeFitter));
            sTextGo.transform.SetParent(storySecTrans, false);
            sTextTrans = sTextGo.transform;
        }
        ContentSizeFitter sCsf = sTextTrans.GetComponent<ContentSizeFitter>();
        if (sCsf == null) sCsf = sTextTrans.gameObject.AddComponent<ContentSizeFitter>();
        sCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        sCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        RectTransform sTextRect = sTextTrans.GetComponent<RectTransform>();
        sTextRect.sizeDelta = new Vector2(0f, 44f);
        TextMeshProUGUI sTmp = sTextTrans.GetComponent<TextMeshProUGUI>();
        if (font != null) sTmp.font = font;
        sTmp.fontSize = 22f;
        sTmp.fontStyle = FontStyles.Bold;
        sTmp.color = new Color(1f, 0.84f, 0f, 1f);
        sTmp.alignment = TextAlignmentOptions.Center;
        sTmp.text = "CAPITOLO SBLOCCATO";

        // =====================================================================
        // SEZIONE 5: PULSANTE RISCUOTI IN BASSO (sostituisce BTN_Close in Header)
        // =====================================================================
        Transform headerTrans = windowTransform.Find("Header");
        Transform collectBtnTrans = windowTransform.Find("BTN_Collect") ?? (headerTrans != null ? headerTrans.Find("BTN_Close") : null);
        if (collectBtnTrans == null)
        {
            GameObject cbGo = new GameObject("BTN_Collect",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button),
                typeof(ThemedUIElement),
                typeof(LayoutElement),
                typeof(UISoundController));
            cbGo.transform.SetParent(windowTransform, false);
            collectBtnTrans = cbGo.transform;
        }
        else
        {
            collectBtnTrans.name = "BTN_Collect";
            if (collectBtnTrans.parent != windowTransform)
            {
                collectBtnTrans.SetParent(windowTransform, false);
            }
        }
        collectBtnTrans.SetAsLastSibling();

        Image cbImg = collectBtnTrans.GetComponent<Image>();
        if (cbImg != null)
        {
            if (rectSprite != null) cbImg.sprite = rectSprite;
            cbImg.type = Image.Type.Sliced;
            cbImg.color = new Color(0f, 0.5281637f, 1f, 1f);
        }

        ThemedUIElement cbTheme = collectBtnTrans.GetComponent<ThemedUIElement>();
        if (cbTheme != null) cbTheme.type = UIStyleType.ButtonPrimary;

        LayoutElement cbLe = collectBtnTrans.GetComponent<LayoutElement>() ?? collectBtnTrans.gameObject.AddComponent<LayoutElement>();
        cbLe.ignoreLayout = false;
        cbLe.minWidth = -1f;
        cbLe.preferredWidth = -1f;
        cbLe.minHeight = 58f;
        cbLe.preferredHeight = 58f;

        Button collectBtn = collectBtnTrans.GetComponent<Button>();
        TextMeshProUGUI cbTmp = collectBtnTrans.GetComponentInChildren<TextMeshProUGUI>(true);
        if (cbTmp != null)
        {
            cbTmp.text = "RISCUOTI";
            cbTmp.enableAutoSizing = false;
            cbTmp.fontSize = 22f;
            cbTmp.fontStyle = FontStyles.Bold;
            cbTmp.color = Color.white;
            cbTmp.alignment = TextAlignmentOptions.Center;
            if (font != null) cbTmp.font = font;
        }

        // =====================================================================
        // WIRE REFERENCES ON DRONERESULTPOPUP
        // =====================================================================
        SerializedObject popupSo = new SerializedObject(popup);
        SetSerializedProperty(popupSo, "windowRect", winRect);
        if (collectBtn != null) SetSerializedProperty(popupSo, "closeButton", collectBtn);
        SetSerializedProperty(popupSo, "lootContainer", lootTransform.gameObject);
        SetSerializedProperty(popupSo, "energySection", energySecTrans.gameObject);
        SetSerializedProperty(popupSo, "energyIcon", eIconImg);
        SetSerializedProperty(popupSo, "energyText", eTmp);

        SetSerializedProperty(popupSo, "iridiumSection", iriSecTrans.gameObject);
        SetSerializedProperty(popupSo, "iridiumIcon", iIconImg);
        SetSerializedProperty(popupSo, "iridiumText", iTmp);

        SetSerializedProperty(popupSo, "theoriesSection", thSecTrans.gameObject);
        SetSerializedProperty(popupSo, "theoriesContainer", thContTrans);
        SetSerializedProperty(popupSo, "theoryItemTemplate", thItemTrans.gameObject);

        SetSerializedProperty(popupSo, "storySection", storySecTrans.gameObject);
        SetSerializedProperty(popupSo, "storyIcon", sIconImg);
        SetSerializedProperty(popupSo, "storyTitleText", sTmp);

        popupSo.ApplyModifiedProperties();

        EditorUtility.SetDirty(popup);
        EditorUtility.SetDirty(coreSystemsPrefab);
        PrefabUtility.SavePrefabAsset(coreSystemsPrefab);

        Debug.Log("[Aetheris] Panel_DroneResult configurato con successo nel prefab Core_Systems!");
    }

    // =========================================================================
    // 4. MASTER SETUP (ONE CLICK)
    // =========================================================================

    [MenuItem("Aetheris/Esegui Setup Completo (Settori + Prefab + Hangar UI)")]
    public static void RunMasterSetup()
    {
        if (!EditorUtility.DisplayDialog("Attenzione: Setup Completo",
            "Questo comando esegue il setup completo del sistema cartografico e della UI.\nI prefab con layout personalizzati manuali sono protetti da sovrascrittura.\n\nVuoi procedere?",
            "Procedi", "Annulla"))
        {
            return;
        }

        Debug.Log("[Aetheris] === AVVIO SETUP COMPLETO SISTEMA CARTOGRAFICO ===");
        SectorGeneratorTool.GenerateAllUniversalSectors();
        GenerateAllUIPrefabs();
        SetupHangarRadarUI();
        SetupDroneResultPopupHierarchy();
        SyncSectorDetailPopupInCoreSystems();
        Debug.Log("[Aetheris] === SETUP COMPLETO TERMINATO CON SUCCESSO! ===");
        EditorUtility.DisplayDialog("Aetheris Setup", "Setup cartografico completato con successo!\n\n1. Settori Universali (Tier 1-5) generati\n2. Prefabs UI creati (Nodi, Slot, Popup)\n3. Gerarchia HangarUI e Panel_DroneResult configurate e collegate\n4. SectorDetailPopup uniformato allo stile Panel_DroneResult", "Ottimo!");
    }

    // =========================================================================
    // 5. UNIFORMA SECTORDETAILPOPUP (MODELLO PANEL_DRONERESULT)
    // =========================================================================

    [MenuItem("Aetheris/UI/5. Uniforma SectorDetailPopup (Stile Panel_DroneResult)")]
    public static void UniformSectorDetailPopupHierarchy()
    {
        if (!EditorUtility.DisplayDialog("Attenzione: Uniformazione SectorDetailPopup",
            "Questo comando sincronizza SectorDetailPopup in Core_Systems. Il prefab SectorDetailPopupPrefab è protetto da sovrascrittura automatica per preservare le tue modifiche manuali.\n\nVuoi procedere?",
            "Procedi", "Annulla"))
        {
            return;
        }

        Debug.Log("[Aetheris] === AVVIO UNIFORMAZIONE SECTORDETAILPOPUP ===");
        CreateSectorDetailPopupPrefab();
        SyncSectorDetailPopupInCoreSystems();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Aetheris] SectorDetailPopup uniformato con successo secondo lo stile Panel_DroneResult!");
        EditorUtility.DisplayDialog("Aetheris UI", "SectorDetailPopup uniformato con successo secondo il modello Panel_DroneResult!\n\n1. Prefab SectorDetailPopupPrefab rigenerato con Window dinamica, ContentSizeFitter e bordo al neon UIBorderSyncer.\n2. Animazioni UIPopupEffect e suoni collegati.\n3. Core_Systems aggiornato con i nuovi riferimenti.", "Ottimo!");
    }

    public static void SyncSectorDetailPopupInCoreSystems()
    {
        string coreSystemsPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
        GameObject coreSystemsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(coreSystemsPath);
        if (coreSystemsPrefab == null)
        {
            Debug.LogWarning("[Aetheris] Core_Systems.prefab non trovato per il sync di SectorDetailPopup.");
            return;
        }

        HangarUI hangar = coreSystemsPrefab.GetComponentInChildren<HangarUI>(true);
        if (hangar == null)
        {
            Debug.LogWarning("[Aetheris] HangarUI non trovato in Core_Systems.prefab.");
            return;
        }

        GameObject popupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DETAIL_POPUP_PREFAB_PATH);
        if (popupPrefab == null)
        {
            Debug.LogError("[Aetheris] DETAIL_POPUP_PREFAB_PATH non trovato!");
            return;
        }

        Transform parentTransform = hangar.transform.parent != null ? hangar.transform.parent : hangar.transform;
        Transform existing = parentTransform.Find("SectorDetailPopup") ?? hangar.transform.Find("SectorDetailPopup");
        SectorDetailPopup detailPopup;
        if (existing != null)
        {
            detailPopup = existing.GetComponent<SectorDetailPopup>();
            if (existing.parent != parentTransform)
            {
                existing.SetParent(parentTransform, false);
                existing.SetAsLastSibling();
            }
            Debug.Log("[Aetheris] SectorDetailPopup è già presente in HangarUI: preservata l'istanza e il layout esistente.");
        }
        else
        {
            GameObject pInst = (GameObject)PrefabUtility.InstantiatePrefab(popupPrefab, parentTransform);
            pInst.name = "SectorDetailPopup";
            pInst.SetActive(false);
            detailPopup = pInst.GetComponent<SectorDetailPopup>();
        }
        SerializedObject hangarSo = new SerializedObject(hangar);
        SetSerializedProperty(hangarSo, "sectorDetailPopup", detailPopup);
        hangarSo.ApplyModifiedProperties();
        hangar.sectorDetailPopup = detailPopup;

        EditorUtility.SetDirty(hangar);
        EditorUtility.SetDirty(coreSystemsPrefab);
        PrefabUtility.SavePrefabAsset(coreSystemsPrefab);
        Debug.Log("[Aetheris] SectorDetailPopup sincronizzato in Core_Systems.prefab!");
    }
}
#endif

