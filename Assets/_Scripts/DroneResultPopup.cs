// --- File: _Scripts\DroneResultPopup.cs ---
using System;
using System.Collections;
using System.Collections.Generic;
using BreakInfinity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DroneResultPopup : MonoBehaviour
{
    [Header("UI References")]
    public GameObject panelRoot;
    public RectTransform windowRect; 
    [Tooltip("Se disattivato (default), preserva la posizione, gli ancoraggi e il pivot impostati manualmente nell'Inspector/Prefab.")]
    public bool autoCenterOnEnable = false; 
    public TextMeshProUGUI logText; 
    public Button closeButton;

    [Header("--- SEZIONE BOTTINO SONDA ---")]
    [Tooltip("Contenitore principale per le ricompense del viaggio")]
    public GameObject lootContainer;

    [Header("1. Sezione Energia")]
    public GameObject energySection;
    public Image energyIcon;
    public TextMeshProUGUI energyText;

    [Header("2. Sezione Iridio")]
    public GameObject iridiumSection;
    public Image iridiumIcon;
    public TextMeshProUGUI iridiumText;

    [Header("3. Sezione Teorie Fisiche")]
    public GameObject theoriesSection;
    public Transform theoriesContainer;
    public GameObject theoryItemTemplate; // Template legacy (conservato per retrocompatibilità e font)
    [SerializeField] private ArtifactSlotUI theorySlotPrefab;
    [SerializeField] private Vector2 theorySlotSize = new Vector2(120f, 120f);
    [SerializeField] private Vector2 theorySlotSpacing = new Vector2(12f, 12f);
    [SerializeField] private float theoryDataLabelHeight = 24f;

    [Header("4. Sezione Capitolo della Storia")]
    public GameObject storySection;
    public Image storyIcon;
    public TextMeshProUGUI storyTitleText;

    [Header("Legacy / Fallback References")]
    public Image artifactIcon; 
    public GameObject artifactContainer; 
    public TextMeshProUGUI dataAmountText; 

    [Header("Animazione Scrittura")]
    public float charactersPerSecond = 60f;
    public AudioClip typingSound;

    private Action _onCollectCallback;
    private string _cachedLogContent;
    private BigDouble _cachedEnergyGained;
    private int _cachedIridiumGained;
    private Dictionary<PhysicalTheorySO, int> _cachedFoundTheories;
    private StoryChapterSO _cachedUnlockedChapter;

    private void Awake()
    {
        if (windowRect == null && panelRoot != null)
        {
            Transform winTrans = panelRoot.transform.Find("Window");
            if (winTrans != null) windowRect = winTrans.GetComponent<RectTransform>();
        }
        EnsureMinimalLayout();
        CenterWindow();
    }

    private void OnEnable()
    {
        EnsureMinimalLayout();
        CenterWindow();
    }

    private void EnsureMinimalLayout()
    {
        if (lootContainer != null)
        {
            Transform lootTitle = lootContainer.transform.Find("Loot_Title");
            if (lootTitle != null) lootTitle.gameObject.SetActive(false);
        }

        if (theoriesSection != null)
        {
            Transform theoriesHeader = theoriesSection.transform.Find("Theories_Header");
            if (theoriesHeader != null) theoriesHeader.gameObject.SetActive(false);
        }

        if (closeButton != null)
        {
            TextMeshProUGUI btnLabel = closeButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (btnLabel != null && btnLabel.text != "RISCUOTI")
            {
                btnLabel.text = "RISCUOTI";
            }
        }
    }

    public void CenterWindow()
    {
        if (!autoCenterOnEnable) return;
        if (windowRect != null)
        {
            windowRect.anchorMin = new Vector2(0.5f, 0.5f);
            windowRect.anchorMax = new Vector2(0.5f, 0.5f);
            windowRect.pivot = new Vector2(0.5f, 0.5f);
            windowRect.anchoredPosition = Vector2.zero;
        }
    }

    private IEnumerator DelayedCenterRoutine()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (lootContainer != null) LayoutRebuilder.ForceRebuildLayoutImmediate(lootContainer.GetComponent<RectTransform>());
        if (windowRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(windowRect);
        CenterWindow();
    }

    public void Show(DroneManager.DroneTripResult result, Action onCollect = null)
    {
        if (onCollect == null && DroneManager.Instance != null && result.slotIndex >= 0)
        {
            DroneManager.Instance.DismissDroneArrivalNotification(result.slotIndex);
        }
        Show(result.logText, result.energyGained, result.iridiumGained, result.rewardedTheories, result.unlockedChapter, onCollect);
    }

    public void Show(string logContent, Dictionary<PhysicalTheorySO, int> foundTheories, Action onCollect = null)
    {
        Show(logContent, 0, 0, foundTheories, null, onCollect);
    }

    public void Show(
        string logContent, 
        BigDouble energyGained, 
        int iridiumGained, 
        Dictionary<PhysicalTheorySO, int> foundTheories, 
        StoryChapterSO unlockedChapter = null,
        Action onCollect = null)
    {
        _onCollectCallback = onCollect;
        _cachedLogContent = logContent;
        _cachedEnergyGained = energyGained;
        _cachedIridiumGained = iridiumGained;
        _cachedFoundTheories = foundTheories != null ? new Dictionary<PhysicalTheorySO, int>(foundTheories) : null;
        _cachedUnlockedChapter = unlockedChapter;

        ShowInternal(logContent, energyGained, iridiumGained, foundTheories, unlockedChapter);
    }

    private void ShowInternal(
        string logContent,
        BigDouble energyGained,
        int iridiumGained,
        Dictionary<PhysicalTheorySO, int> foundTheories,
        StoryChapterSO unlockedChapter)
    {
        if (UIManager.Instance != null) UIManager.Instance.CloseAllMenusExcept(panelRoot);
        
        panelRoot.SetActive(true);
        panelRoot.transform.SetAsLastSibling();
        EnsureMinimalLayout();

        bool hasEnergy = energyGained > 0;
        bool hasIridium = iridiumGained > 0;
        bool hasTheories = foundTheories != null && foundTheories.Count > 0;
        bool hasStory = unlockedChapter != null;

        bool hasAnyLoot = hasEnergy || hasIridium || hasTheories || hasStory;

        // Gestione contenitore principale Bottino
        if (lootContainer != null)
        {
            lootContainer.SetActive(hasAnyLoot);
        }

        // 0. Pulsante RISCUOTI e log testuale configurati subito (così restano sempre reattivi)
        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(Close);
            closeButton.interactable = true;
        }

        string safeLog = logContent ?? string.Empty;
        if (logText != null)
        {
            bool hasLog = !string.IsNullOrWhiteSpace(safeLog);
            logText.gameObject.SetActive(hasLog);
            logText.text = safeLog;
            logText.maxVisibleCharacters = int.MaxValue;
        }

        // 1. Sezione Energia
        if (energySection != null)
        {
            energySection.SetActive(hasEnergy);
            if (hasEnergy && energyText != null)
            {
                energyText.text = $"+{FormatNumber(energyGained)}";
                energyText.SetAllDirty();
            }
        }

        // 2. Sezione Iridio
        if (iridiumSection != null)
        {
            iridiumSection.SetActive(hasIridium);
            if (hasIridium && iridiumText != null)
            {
                iridiumText.text = $"+{iridiumGained}";
                iridiumText.SetAllDirty();
            }
        }

        // 3. Sezione Capitolo della Storia
        if (storySection != null)
        {
            storySection.SetActive(hasStory);
            if (hasStory)
            {
                if (storyIcon != null)
                {
                    storyIcon.gameObject.SetActive(true);
                    if (unlockedChapter.chapterIcon != null)
                    {
                        storyIcon.sprite = unlockedChapter.chapterIcon;
                    }
                }

                if (storyTitleText != null)
                {
                    storyTitleText.text = $"<color=#FFD700>CAPITOLO SBLOCCATO:</color> {unlockedChapter.chapterTitle}";
                    storyTitleText.SetAllDirty();
                }
            }
        }

        if (artifactContainer != null)
        {
            artifactContainer.SetActive(false);
        }

        // 4. Sezione Teorie Fisiche (Griglia centrata con ArtifactSlotUI, badge +X TB e click su dettaglio)
        RefreshTheoriesGrid(foundTheories);

        CenterWindow();
        Canvas.ForceUpdateCanvases();
        if (lootContainer != null) LayoutRebuilder.ForceRebuildLayoutImmediate(lootContainer.GetComponent<RectTransform>());
        if (windowRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(windowRect);
        CenterWindow();
        StartCoroutine(DelayedCenterRoutine());
    }

    private void RefreshTheoriesGrid(Dictionary<PhysicalTheorySO, int> foundTheories)
    {
        if (theoriesSection == null) return;

        bool hasTheories = foundTheories != null && foundTheories.Count > 0;
        theoriesSection.SetActive(hasTheories);
        if (!hasTheories || theoriesContainer == null) return;

        for (int i = theoriesContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = theoriesContainer.GetChild(i);
            if (theoryItemTemplate != null && child.gameObject == theoryItemTemplate)
                continue;
            GameObject childGo = child.gameObject;
            childGo.SetActive(false);
            childGo.transform.SetParent(null, false);
            Destroy(childGo);
        }

        if (theoryItemTemplate != null)
        {
            theoryItemTemplate.SetActive(false);
        }

        ArtifactSlotUI slotPrefab = theorySlotPrefab != null ? theorySlotPrefab : ArtifactsMenuUI.GetDefaultSlotPrefab();
        if (slotPrefab == null)
        {
            Debug.LogWarning("[DroneResultPopup] Prefab ArtifactSlotUI mancante per la griglia teorie.");
            return;
        }

        ConfigureTheoriesGridContainer();

        TMP_FontAsset badgeFont = ResolveTheoryBadgeFont();
        float cellHeight = theorySlotSize.y + theoryDataLabelHeight + 4f;

        foreach (var kvp in foundTheories)
        {
            PhysicalTheorySO theory = kvp.Key;
            int amount = kvp.Value;
            if (theory == null) continue;

            GameObject wrapperGo = new GameObject($"TheoryLootSlot_{theory.id}", typeof(RectTransform));
            wrapperGo.transform.SetParent(theoriesContainer, false);
            wrapperGo.transform.localScale = Vector3.one;
            RectTransform wrapperRt = wrapperGo.GetComponent<RectTransform>();
            wrapperRt.sizeDelta = new Vector2(theorySlotSize.x, cellHeight);

            ArtifactSlotUI slot = Instantiate(slotPrefab, wrapperGo.transform, false);
            slot.name = $"ArtifactSlot_{theory.id}";
            slot.gameObject.SetActive(true);

            RectTransform slotRt = slot.GetComponent<RectTransform>();
            slotRt.anchorMin = new Vector2(0.5f, 1f);
            slotRt.anchorMax = new Vector2(0.5f, 1f);
            slotRt.pivot = new Vector2(0.5f, 1f);
            slotRt.anchoredPosition = Vector2.zero;
            slotRt.sizeDelta = theorySlotSize;
            slotRt.localScale = Vector3.one;

            PhysicalTheorySO capturedTheory = theory;
            ArtifactsMenuUI.ConfigureTheorySlotButton(slot, theory, () => OnTheorySlotClicked(capturedTheory));

            GameObject gainGo = new GameObject("DataGainText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            gainGo.transform.SetParent(wrapperGo.transform, false);
            gainGo.transform.localScale = Vector3.one;

            RectTransform gainRt = gainGo.GetComponent<RectTransform>();
            gainRt.anchorMin = new Vector2(0.5f, 0f);
            gainRt.anchorMax = new Vector2(0.5f, 0f);
            gainRt.pivot = new Vector2(0.5f, 0f);
            gainRt.anchoredPosition = Vector2.zero;
            gainRt.sizeDelta = new Vector2(theorySlotSize.x, theoryDataLabelHeight);

            TextMeshProUGUI gainTmp = gainGo.GetComponent<TextMeshProUGUI>();
            if (badgeFont != null) gainTmp.font = badgeFont;
            gainTmp.text = $"+{amount} TB";
            gainTmp.fontSize = 18f;
            gainTmp.fontStyle = FontStyles.Bold;
            gainTmp.color = new Color(0f, 1f, 0.8f, 1f);
            gainTmp.alignment = TextAlignmentOptions.Center;
            gainTmp.raycastTarget = false;
        }
    }

    private void ConfigureTheoriesGridContainer()
    {
        if (theoriesContainer == null) return;

        // Unity vieta più LayoutGroup sullo stesso GameObject: rimuove immediatamente eventuali layout legacy
        LayoutGroup[] existingLayouts = theoriesContainer.GetComponents<LayoutGroup>();
        for (int i = 0; i < existingLayouts.Length; i++)
        {
            if (existingLayouts[i] != null && !(existingLayouts[i] is GridLayoutGroup))
            {
                DestroyImmediate(existingLayouts[i]);
            }
        }

        GridLayoutGroup grid = theoriesContainer.GetComponent<GridLayoutGroup>();
        if (grid == null) grid = theoriesContainer.gameObject.AddComponent<GridLayoutGroup>();
        if (grid == null) return;

        grid.cellSize = new Vector2(theorySlotSize.x, theorySlotSize.y + theoryDataLabelHeight + 4f);
        grid.spacing = theorySlotSpacing;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.MiddleCenter;
        grid.constraint = GridLayoutGroup.Constraint.Flexible;

        ContentSizeFitter csf = theoriesContainer.GetComponent<ContentSizeFitter>();
        if (csf == null) csf = theoriesContainer.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform containerRt = theoriesContainer.GetComponent<RectTransform>();
        RectTransform sectionRt = theoriesSection != null ? theoriesSection.GetComponent<RectTransform>() : null;
        if (containerRt != null && sectionRt != null)
        {
            float targetWidth = sectionRt.rect.width > 0f ? sectionRt.rect.width : (sectionRt.sizeDelta.x > 0f ? sectionRt.sizeDelta.x : 780f);
            containerRt.sizeDelta = new Vector2(targetWidth, containerRt.sizeDelta.y);
        }
    }

    private TMP_FontAsset ResolveTheoryBadgeFont()
    {
        if (theoryItemTemplate != null)
        {
            TextMeshProUGUI templateTmp = theoryItemTemplate.GetComponentInChildren<TextMeshProUGUI>(true);
            if (templateTmp != null && templateTmp.font != null) return templateTmp.font;
        }
        return logText != null ? logText.font : null;
    }

    private void OnTheorySlotClicked(PhysicalTheorySO theory)
    {
        if (theory == null) return;

        if (panelRoot != null) panelRoot.SetActive(false);

        ArtifactsMenuUI.ShowTheoryDetails(theory, ReopenFromTheoryDetails);
    }

    private void ReopenFromTheoryDetails()
    {
        ShowInternal(
            _cachedLogContent,
            _cachedEnergyGained,
            _cachedIridiumGained,
            _cachedFoundTheories,
            _cachedUnlockedChapter
        );
    }

    private void Close()
    {
        if (panelRoot != null) panelRoot.SetActive(false);

        Action onCollect = _onCollectCallback;
        _onCollectCallback = null;
        onCollect?.Invoke();
    }

    private string FormatNumber(BigDouble number)
    {
        if (number < 10) return number.ToString("F2");
        if (number < 1000) return number.ToString("F0");

        long exponent = (long)BigDouble.Log10(number);
        if (exponent < 6) return (number / 1000).ToString("F2") + "k";
        if (exponent < 9) return (number / 1e6).ToString("F2") + "M";
        if (exponent < 12) return (number / 1e9).ToString("F2") + "B";
        if (exponent < 15) return (number / 1e12).ToString("F2") + "T";
        
        return $"{number.Mantissa:F2}e{number.Exponent}";
    }
}
