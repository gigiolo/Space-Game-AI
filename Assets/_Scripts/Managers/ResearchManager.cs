// --- File: _Scripts\Managers\ResearchManager.cs ---
using UnityEngine;
using UnityEngine.UI; 
using System.Collections.Generic;
using System.Linq; 
using BreakInfinity;
using TMPro;

[System.Serializable]
public class TierRequirement
{
    [Tooltip("Il Tier da sbloccare (es. 2)")]
    public int tierLevel;
    [Tooltip("Quanti upgrade totali (somma dei livelli di tutte le ricerche) servono per sbloccarlo.")]
    public int requiredTotalUpgrades;
}

public class ResearchManager : MonoBehaviour
{
    public static ResearchManager Instance { get; private set; }

    public event System.Action<ResearchItem> OnResearchPurchased;

    [Header("UI References")]
    public GameObject menuPanel;            
    public Transform listContent;            
    public ResearchSlotUI slotPrefab;    
    
    [Tooltip("Il nuovo prefab che fa da titolo per ogni Tier")]
    public ResearchTierHeaderUI headerPrefab; 

    [Header("Database & Requisiti")]
    public List<ResearchDefinition> researchDatabase; 
    
    [Tooltip("Imposta qui le regole di sblocco. Es: Tier 2 richiede 10 upgrade.")]
    public List<TierRequirement> tierRequirements = new List<TierRequirement>();

    [Header("Stato Runtime")]
    public List<ResearchItem> allResearches;

    [Header("--- NAVIGAZIONE SCHEDE (TABS) ---")]
    public Button tabResearchButton;
    public Button tabStationButton;
    public GameObject researchTabPanel;
    public GameObject stationTabPanel;
    public Image tabResearchImage;
    public Image tabStationImage;
    public TextMeshProUGUI tabResearchText;
    public TextMeshProUGUI tabStationText;
    public Transform stationListContent;

    [Header("Colori Tabs (Inspector)")]
    [SerializeField] private Color activeTabBackgroundColor = new Color(0f, 0.75f, 1f, 1f);
    [SerializeField] private Color activeTabTextColor = Color.white;
    [SerializeField] private Color inactiveTabBackgroundColor = new Color(0.15f, 0.2f, 0.28f, 1f);
    [SerializeField] private Color inactiveTabTextColor = new Color(0.7f, 0.8f, 0.9f, 1f);
    
    private List<ResearchSlotUI> _activeSlots = new List<ResearchSlotUI>();
    private List<ResearchTierHeaderUI> _activeHeaders = new List<ResearchTierHeaderUI>();

    // Cache per evitare calcoli LINQ e iterazioni su 55 elementi ad ogni frame o tick
    private int _cachedTotalUpgrades = -1;
    private int _cachedHighestUnlockedTier = 1;
    private int _maxTierInDatabase = 1;
    private ScrollRect _cachedScrollRect;
    private ScrollRect _cachedStationScrollRect;

    // Gestione anti-lag per lo scorrimento
    private float _lastScrollTime = -1f;
    private bool _needsAffordabilityRefreshAfterScroll = false;
    private float _lastEconomyRefreshTime = 0f;
    private const float SCROLL_COOLDOWN = 0.15f;
    private const float MIN_ECONOMY_REFRESH_INTERVAL = 0.18f; // ~5.5 Hz invece di 20 Hz ad ogni tick

    private void Awake() 
    {
        if (Instance != null && Instance != this) 
        {
            Debug.LogWarning($"[ResearchManager] Rilevato duplicato su {gameObject.name}. Lo distruggo per mantenere il Singleton.");
            Destroy(gameObject);
            return;
        }
        Instance = this;

        EnsureSubCanvas();
    }

    private void Start()
    {
        if(menuPanel) 
        {
            menuPanel.SetActive(false);
            if (UIManager.Instance != null)
                UIManager.Instance.RegisterMenu(menuPanel);
        }
        
        if (allResearches == null || allResearches.Count == 0) 
        {
            InitializeDatabase();
        }
        
        UpdateTierCache();
        InitializeUI();
        OptimizeScrollHierarchy();
        EnsureTabsCreated();
        
        if(GameManager.Instance)
            GameManager.Instance.OnEconomyUpdated += OnEconomyUpdated;
    }
    
    private void OnDisable()
    {
        _needsAffordabilityRefreshAfterScroll = false;
    }

    private void OnDestroy()
    {
        if (GameManager.Instance)
            GameManager.Instance.OnEconomyUpdated -= OnEconomyUpdated;

        if (_cachedScrollRect != null)
            _cachedScrollRect.onValueChanged.RemoveListener(OnScrollMoved);

        if (_cachedStationScrollRect != null)
            _cachedStationScrollRect.onValueChanged.RemoveListener(OnScrollMoved);
    }

    private void OnScrollMoved(Vector2 position)
    {
        _lastScrollTime = Time.unscaledTime;
        _needsAffordabilityRefreshAfterScroll = true;
    }

    private void Update()
    {
        if (_needsAffordabilityRefreshAfterScroll && menuPanel != null && menuPanel.activeSelf)
        {
            if (Time.unscaledTime - _lastScrollTime >= SCROLL_COOLDOWN)
            {
                _needsAffordabilityRefreshAfterScroll = false;
                ExecuteAffordabilityRefresh();
            }
        }
    }

    /// <summary>
    /// Isola la gerarchia del menu in un Sub-Canvas dedicato.
    /// In questo modo lo scorrimento del menu non sporca il Root Canvas della scena
    /// e gli aggiornamenti frequenti della UI di gioco (es. energia, HUD) non causano
    /// il ricalcolo continuo dei vertici e delle mesh del menu di ricerca.
    /// </summary>
    public void EnsureSubCanvas()
    {
        if (menuPanel == null) return;

        Canvas subCanvas = menuPanel.GetComponent<Canvas>();
        if (subCanvas == null)
        {
            subCanvas = menuPanel.AddComponent<Canvas>();
            subCanvas.overrideSorting = false;
        }

        GraphicRaycaster raycaster = menuPanel.GetComponent<GraphicRaycaster>();
        if (raycaster == null)
        {
            menuPanel.AddComponent<GraphicRaycaster>();
        }
    }

    /// <summary>
    /// Chiamato ad ogni tick dell'economia (es. 20 volte/sec).
    /// Congela l'aggiornamento durante qualsiasi movimento (touch drag, rotellina, inerzia)
    /// per azzerare micro-stutter e ricalcoli di mesh Canvas.
    /// A riposo applica un throttling a ~5.5Hz.
    /// </summary>
    private void OnEconomyUpdated()
    {
        if (menuPanel == null || !menuPanel.activeSelf) return;

        // Se l'utente sta scorrendo (rotellina, touch, drag o recente inerzia),
        // congeliamo completamente il ciclo di verifica per non provocare micro-stutter
        bool isResearchScrolling = _cachedScrollRect != null && Mathf.Abs(_cachedScrollRect.velocity.y) > 5f;
        bool isStationScrolling = _cachedStationScrollRect != null && Mathf.Abs(_cachedStationScrollRect.velocity.y) > 5f;
        bool isRecentScroll = (Time.unscaledTime - _lastScrollTime) < SCROLL_COOLDOWN;

        if (isResearchScrolling || isStationScrolling || isRecentScroll)
        {
            _needsAffordabilityRefreshAfterScroll = true;
            return;
        }

        // Throttling: anche a riposo limitiamo la frequenza a intervalli ragionevoli (~5.5 Hz)
        if (Time.unscaledTime - _lastEconomyRefreshTime < MIN_ECONOMY_REFRESH_INTERVAL)
        {
            return;
        }

        ExecuteAffordabilityRefresh();
    }

    private void ExecuteAffordabilityRefresh()
    {
        _lastEconomyRefreshTime = Time.unscaledTime;

        if (researchTabPanel != null && researchTabPanel.activeSelf)
        {
            BigDouble currentEnergy = GameManager.Instance != null ? GameManager.Instance.CurrentEnergy : 0;
            for (int i = 0; i < _activeSlots.Count; i++)
            {
                var slot = _activeSlots[i];
                if (slot != null) slot.RefreshAffordability(currentEnergy);
            }
        }
        else if (stationTabPanel != null && stationTabPanel.activeSelf)
        {
            if (OrbitalStationManager.Instance != null)
            {
                OrbitalStationManager.Instance.RefreshAffordability();
            }
        }
    }

    private void OptimizeScrollHierarchy()
    {
        EnsureSubCanvas();

        if (listContent != null)
        {
            OptimizeViewport(listContent.parent, ref _cachedScrollRect);
        }

        if (stationListContent != null)
        {
            OptimizeViewport(stationListContent.parent, ref _cachedStationScrollRect);
        }
    }

    private void OptimizeViewport(Transform viewport, ref ScrollRect cachedSr)
    {
        if (viewport == null) return;

        // Sostituisci Mask (stencil) con RectMask2D (2D clip culling) per dimezzare le draw calls
        // e non renderizzare tutti gli slot fuori schermo durante lo scorrimento
        Mask mask = viewport.GetComponent<Mask>();
        if (mask != null)
        {
            DestroyImmediate(mask);
        }

        Image img = viewport.GetComponent<Image>();
        if (img != null)
        {
            img.enabled = false;
        }

        if (viewport.GetComponent<RectMask2D>() == null)
        {
            viewport.gameObject.AddComponent<RectMask2D>();
        }

        ScrollRect sr = viewport.GetComponentInParent<ScrollRect>();
        if (sr != null)
        {
            if (cachedSr != null && cachedSr != sr)
            {
                cachedSr.onValueChanged.RemoveListener(OnScrollMoved);
            }

            cachedSr = sr;
            if (sr.scrollSensitivity <= 1f)
            {
                sr.scrollSensitivity = 25f;
            }

            sr.onValueChanged.RemoveListener(OnScrollMoved);
            sr.onValueChanged.AddListener(OnScrollMoved);
        }
    }

    public void ToggleMenu()
    {
        if (menuPanel == null) return;
        bool opening = !menuPanel.activeSelf;

        if (!opening)
        {
            _needsAffordabilityRefreshAfterScroll = false;
            UIPopupEffect effect = menuPanel.GetComponent<UIPopupEffect>();
            if (effect != null) effect.Close();
            else menuPanel.SetActive(false);
        }
        else
        {
            if (UIManager.Instance != null)
                UIManager.Instance.CloseAllMenusExcept(menuPanel);

            menuPanel.SetActive(true);

            OptimizeScrollHierarchy();
            EnsureTabsCreated();

            if (_activeSlots.Count == 0 && allResearches != null && allResearches.Count > 0)
            {
                Debug.Log("<color=yellow>[ResearchManager] La UI era vuota, forzo la ricostruzione.</color>");
                InitializeUI();
            }

            if (stationTabPanel != null && stationTabPanel.activeSelf)
            {
                if (OrbitalStationManager.Instance != null)
                {
                    OrbitalStationManager.Instance.RefreshAllSlots();
                }
            }
            else
            {
                UpdateAllSlots();
            }

            Canvas.ForceUpdateCanvases();
            if (listContent != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(listContent.GetComponent<RectTransform>());
            }
        }
    }

    /// <summary>
    /// Configura e garantisce la presenza delle due schede parallele [RICERCHE] e [STAZIONE ORBITALE].
    /// </summary>
    public void EnsureTabsCreated()
    {
        if (menuPanel == null || listContent == null) return;

        ScrollRect researchScrollRect = listContent.GetComponentInParent<ScrollRect>();
        if (researchScrollRect == null) return;

        Transform contentAreaTransform = researchScrollRect.transform.parent; // Content_Area
        if (contentAreaTransform == null) return;
        Transform windowTransform = contentAreaTransform.parent; // Window
        if (windowTransform == null) return;

        if (researchTabPanel == null) researchTabPanel = contentAreaTransform.gameObject;

        // Auto-rilevamento componenti grafici se l'utente ha trascinato manualmente i bottoni nell'Inspector
        if (tabResearchButton != null)
        {
            if (tabResearchImage == null) tabResearchImage = tabResearchButton.GetComponent<Image>();
            if (tabResearchText == null) tabResearchText = tabResearchButton.GetComponentInChildren<TextMeshProUGUI>();
        }
        if (tabStationButton != null)
        {
            if (tabStationImage == null) tabStationImage = tabStationButton.GetComponent<Image>();
            if (tabStationText == null) tabStationText = tabStationButton.GetComponentInChildren<TextMeshProUGUI>();
        }
        if (stationTabPanel != null && stationListContent == null)
        {
            ScrollRect sr = stationTabPanel.GetComponentInChildren<ScrollRect>();
            if (sr != null) stationListContent = sr.content;
        }

        // 1. Controlla o crea la TabBar solo se non sono già stati assegnati bottoni manuali
        Transform existingTabBar = windowTransform.Find("TabBar_Research_Station");
        if (existingTabBar == null && tabResearchButton == null)
        {
            GameObject tabBarGO = new GameObject("TabBar_Research_Station", typeof(RectTransform));
            tabBarGO.transform.SetParent(windowTransform, false);

            RectTransform tabRect = tabBarGO.GetComponent<RectTransform>();
            tabRect.anchorMin = new Vector2(0f, 1f);
            tabRect.anchorMax = new Vector2(1f, 1f);
            tabRect.pivot = new Vector2(0.5f, 1f);
            tabRect.anchoredPosition = new Vector2(0f, -125f);
            tabRect.sizeDelta = new Vector2(-40f, 48f);

            HorizontalLayoutGroup hlg = tabBarGO.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            // Sposta leggermente Content_Area per fare spazio alla TabBar
            RectTransform contentAreaRect = contentAreaTransform.GetComponent<RectTransform>();
            if (contentAreaRect != null)
            {
                contentAreaRect.anchoredPosition = new Vector2(450f, -685f);
                contentAreaRect.sizeDelta = new Vector2(860f, 970f);
            }

            // Tasto 1: RICERCHE
            GameObject btnResGO = CreateTabButton(tabBarGO.transform, "Tab_Research", "RICERCHE");
            tabResearchButton = btnResGO.GetComponent<Button>();
            tabResearchImage = btnResGO.GetComponent<Image>();
            tabResearchText = btnResGO.GetComponentInChildren<TextMeshProUGUI>();

            // Tasto 2: STAZIONE ORBITALE
            GameObject btnStaGO = CreateTabButton(tabBarGO.transform, "Tab_Station", "STAZIONE ORBITALE");
            tabStationButton = btnStaGO.GetComponent<Button>();
            tabStationImage = btnStaGO.GetComponent<Image>();
            tabStationText = btnStaGO.GetComponentInChildren<TextMeshProUGUI>();
        }

        // 2. Controlla o crea Station_Content_Area (clonata da Content_Area)
        Transform existingStationArea = windowTransform.Find("Station_Content_Area");
        if (existingStationArea != null)
        {
            stationTabPanel = existingStationArea.gameObject;
            ScrollRect sr = stationTabPanel.GetComponentInChildren<ScrollRect>();
            if (sr != null) stationListContent = sr.content;
        }
        else if (stationTabPanel == null)
        {
            GameObject stationAreaGO = Instantiate(contentAreaTransform.gameObject, windowTransform);
            stationAreaGO.name = "Station_Content_Area";
            stationTabPanel = stationAreaGO;

            ScrollRect stationSR = stationAreaGO.GetComponentInChildren<ScrollRect>();
            if (stationSR != null)
            {
                stationListContent = stationSR.content;
                List<GameObject> toDestroy = new List<GameObject>();
                foreach (Transform child in stationListContent) toDestroy.Add(child.gameObject);
                foreach (var g in toDestroy)
                {
                    if (Application.isPlaying) Destroy(g);
                    else DestroyImmediate(g);
                }
            }
            stationTabPanel.SetActive(false);
        }

        // 3. Registra Listener click sui bottoni tab
        if (tabResearchButton != null)
        {
            tabResearchButton.onClick.RemoveAllListeners();
            tabResearchButton.onClick.AddListener(SwitchToResearchTab);
        }
        if (tabStationButton != null)
        {
            tabStationButton.onClick.RemoveAllListeners();
            tabStationButton.onClick.AddListener(SwitchToStationTab);
        }

        // 4. Costruisci gli slot della stazione se vuoti
        if (stationListContent != null && OrbitalStationManager.Instance != null && stationListContent.childCount == 0)
        {
            OrbitalStationManager.Instance.BuildStationUI(stationListContent, slotPrefab, headerPrefab);
        }

        ApplyTabColors(isResearchActive: stationTabPanel == null || !stationTabPanel.activeSelf);
    }

    private GameObject CreateTabButton(Transform parent, string name, string label)
    {
        GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnGO.transform.SetParent(parent, false);

        Image img = btnGO.GetComponent<Image>();
        img.color = inactiveTabBackgroundColor;

        Button btn = btnGO.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;

        GameObject textGO = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGO.transform.SetParent(btnGO.transform, false);

        RectTransform textRect = textGO.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 20;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = inactiveTabTextColor;
        tmp.raycastTarget = false;

        if (slotPrefab != null && slotPrefab.titleText != null && slotPrefab.titleText.font != null)
        {
            tmp.font = slotPrefab.titleText.font;
        }

        return btnGO;
    }

    public void SwitchToResearchTab()
    {
        EnsureTabsCreated();
        if (researchTabPanel != null) researchTabPanel.SetActive(true);
        if (stationTabPanel != null) stationTabPanel.SetActive(false);
        ApplyTabColors(isResearchActive: true);
        UpdateAllSlots();
    }

    public void SwitchToStationTab()
    {
        EnsureTabsCreated();
        if (researchTabPanel != null) researchTabPanel.SetActive(false);
        if (stationTabPanel != null) stationTabPanel.SetActive(true);
        ApplyTabColors(isResearchActive: false);

        if (_cachedStationScrollRect == null)
        {
            OptimizeScrollHierarchy();
        }

        if (OrbitalStationManager.Instance != null)
        {
            if (stationListContent != null && stationListContent.childCount == 0)
            {
                OrbitalStationManager.Instance.BuildStationUI(stationListContent, slotPrefab, headerPrefab);
            }
            OrbitalStationManager.Instance.RefreshAllSlots();
        }
    }

    public void OpenStationTab()
    {
        OpenMenu();
        SwitchToStationTab();
    }

    private void ApplyTabColors(bool isResearchActive)
    {
        if (tabResearchImage != null) tabResearchImage.color = isResearchActive ? activeTabBackgroundColor : inactiveTabBackgroundColor;
        if (tabResearchText != null) tabResearchText.color = isResearchActive ? activeTabTextColor : inactiveTabTextColor;

        if (tabStationImage != null) tabStationImage.color = !isResearchActive ? activeTabBackgroundColor : inactiveTabBackgroundColor;
        if (tabStationText != null) tabStationText.color = !isResearchActive ? activeTabTextColor : inactiveTabTextColor;
    }

    public void OpenMenu()
    {
        if (menuPanel == null) return;
        if (!menuPanel.activeSelf)
        {
            ToggleMenu();
        }
    }

    public void CloseMenu()
    {
        if (menuPanel == null) return;
        if (menuPanel.activeSelf)
        {
            ToggleMenu();
        }
    }

    public void UpdateTierCache()
    {
        int total = 0;
        if (allResearches != null)
        {
            for (int i = 0; i < allResearches.Count; i++)
            {
                if (allResearches[i] != null) total += allResearches[i].currentLevel;
            }
        }
        _cachedTotalUpgrades = total;

        if (_maxTierInDatabase <= 1 && allResearches != null && allResearches.Count > 0)
        {
            _maxTierInDatabase = allResearches.Max(r => r.tier);
        }

        int highest = 1;
        for (int i = 1; i <= _maxTierInDatabase; i++)
        {
            if (IsTierUnlocked(i)) highest = i;
            else break; 
        }
        _cachedHighestUnlockedTier = highest;
    }

    public int GetTotalUpgrades()
    {
        if (_cachedTotalUpgrades < 0) UpdateTierCache();
        return _cachedTotalUpgrades;
    }

    public bool IsTierUnlocked(int tier)
    {
        if (tier <= 1) return true; 
        
        var req = tierRequirements.Find(t => t.tierLevel == tier);
        if (req != null) return GetTotalUpgrades() >= req.requiredTotalUpgrades;
        return true; 
    }

    public int UpgradesNeededForTier(int tier)
    {
        var req = tierRequirements.Find(t => t.tierLevel == tier);
        if (req != null) return Mathf.Max(0, req.requiredTotalUpgrades - GetTotalUpgrades());
        return 0;
    }

    public int GetHighestUnlockedTier()
    {
        if (_cachedTotalUpgrades < 0) UpdateTierCache();
        return _cachedHighestUnlockedTier;
    }

    public static List<TierRequirement> GetDefaultTierRequirements()
    {
        return new List<TierRequirement>
        {
            new TierRequirement { tierLevel = 2, requiredTotalUpgrades = 42 },
            new TierRequirement { tierLevel = 3, requiredTotalUpgrades = 98 },
            new TierRequirement { tierLevel = 4, requiredTotalUpgrades = 170 },
            new TierRequirement { tierLevel = 5, requiredTotalUpgrades = 240 },
            new TierRequirement { tierLevel = 6, requiredTotalUpgrades = 290 },
            new TierRequirement { tierLevel = 7, requiredTotalUpgrades = 355 },
            new TierRequirement { tierLevel = 8, requiredTotalUpgrades = 465 },
            new TierRequirement { tierLevel = 9, requiredTotalUpgrades = 520 },
            new TierRequirement { tierLevel = 10, requiredTotalUpgrades = 610 },
            new TierRequirement { tierLevel = 11, requiredTotalUpgrades = 645 },
            new TierRequirement { tierLevel = 12, requiredTotalUpgrades = 700 },
            new TierRequirement { tierLevel = 13, requiredTotalUpgrades = 775 },
            new TierRequirement { tierLevel = 14, requiredTotalUpgrades = 815 },
        };
    }

    // TASTO DESTRO SULLO SCRIPT IN EDITOR -> "Test: Carica Database"
    [ContextMenu("Test: Carica Database")]
    public void InitializeDatabase()
    {
        if (tierRequirements == null || tierRequirements.Count == 0)
        {
            tierRequirements = GetDefaultTierRequirements();
        }

        if (allResearches == null) allResearches = new List<ResearchItem>();
        allResearches.RemoveAll(x => x == null || x.info == null);

        if (researchDatabase == null)
        {
            researchDatabase = new List<ResearchDefinition>();
        }

        // Assicura che eventuali nuove ricerche presenti in Resources/ResearchData (es. 03c_res_t1_log)
        // vengano integrate anche se researchDatabase era già serializzato nel prefab.
        var loaded = Resources.LoadAll<ResearchDefinition>("ResearchData");
        if (loaded != null && loaded.Length > 0)
        {
            for (int i = 0; i < loaded.Length; i++)
            {
                var def = loaded[i];
                if (def == null) continue;
                if (!researchDatabase.Exists(d => d != null && d.id == def.id))
                {
                    researchDatabase.Add(def);
                }
            }
            researchDatabase = researchDatabase
                .Where(d => d != null)
                .OrderBy(d => d.tier)
                .ThenBy(d => d.name, System.StringComparer.Ordinal)
                .ToList();
        }
        else if (researchDatabase.Count == 0)
        {
            Debug.LogError("<color=red>[ResearchManager] ERRORE: La lista 'Research Database' è vuota! Trascina le ricerche nell'Inspector!</color>");
            return;
        }

        int added = 0;
        foreach (var def in researchDatabase)
        {
            if (def == null) continue;

            if (!allResearches.Exists(r => r.id == def.id))
            {
                allResearches.Add(new ResearchItem(def));
                added++;
            }
        }
        Debug.Log($"<color=green>[ResearchManager] Database caricato! Aggiunte {added} nuove ricerche. Totale in Runtime: {allResearches.Count}</color>");
        _maxTierInDatabase = allResearches != null && allResearches.Count > 0 ? allResearches.Max(r => r.tier) : 1;
        UpdateTierCache();
    }

    public void LoadResearchLevels(List<ResearchSaveData> savedData)
    {
        InitializeDatabase(); 
        if (allResearches != null)
        {
            foreach(var res in allResearches) if (res != null) res.currentLevel = 0;
        }

        if (savedData != null && savedData.Count > 0)
        {
            int loadedCount = 0;
            foreach (var saved in savedData)
            {
                if (saved == null || string.IsNullOrEmpty(saved.id)) continue;
                var item = allResearches.Find(r => r != null && string.Equals(r.id?.Trim(), saved.id.Trim(), System.StringComparison.OrdinalIgnoreCase));
                if (item != null)
                {
                    item.currentLevel = saved.level;
                    loadedCount++;
                }
                else
                {
                    Debug.LogWarning($"<color=yellow>[ResearchManager]</color> Ricerca salvata con ID '{saved.id}' (Liv. {saved.level}) non trovata nel database.");
                }
            }
            Debug.Log($"<color=green>[ResearchManager]</color> Caricate {loadedCount}/{savedData.Count} ricerche dal salvataggio.");
        }
        else
        {
            Debug.Log("<color=grey>[ResearchManager]</color> Nessuna ricerca attiva nel file di salvataggio (tutte a Livello 0).");
        }

        UpdateTierCache();
        RecalculateAllResearches();
    }

    // TASTO DESTRO SULLO SCRIPT IN EDITOR -> "Test: Costruisci UI"
    [ContextMenu("Test: Costruisci UI")]
    void InitializeUI()
    {
        if (slotPrefab == null)
        {
            Debug.LogError("<color=red>[ResearchManager] ERRORE: Manca lo 'Slot Prefab'!</color>");
            return;
        }

        foreach (Transform child in listContent) DestroyImmediate(child.gameObject);
        _activeSlots.Clear();
        _activeHeaders.Clear();

        if (allResearches == null || allResearches.Count == 0)
        {
            Debug.LogWarning("[ResearchManager] Impossibile costruire la UI: nessuna ricerca nel database Runtime.");
            return;
        }

        var groupedResearches = allResearches
            .Where(r => r != null && r.info != null)
            .GroupBy(r => r.tier)
            .OrderBy(g => g.Key);

        foreach (var group in groupedResearches)
        {
            int currentTier = group.Key;

            if (headerPrefab != null)
            {
                ResearchTierHeaderUI header = Instantiate(headerPrefab, listContent);
                header.transform.localScale = Vector3.one;
                header.Setup(currentTier);
                _activeHeaders.Add(header);
            }

            foreach (var research in group)
            {
                ResearchSlotUI newSlot = Instantiate(slotPrefab, listContent);
                newSlot.transform.localScale = Vector3.one; 
                newSlot.Setup(research, OnBuyResearch);
                _activeSlots.Add(newSlot);
            }
        }
        Debug.Log($"<color=cyan>[ResearchManager] UI Costruita con {_activeHeaders.Count} Titoli e {_activeSlots.Count} Slot.</color>");
    }

    void OnBuyResearch(ResearchItem item)
    {
        if (item.IsMaxed()) return;
        if (!IsTierUnlocked(item.tier)) return; 

        if (GameManager.Instance.TrySpend(item.GetCost()))
        {
            BigDouble incomeBefore = GameManager.Instance.EffectiveIncomePerSec;
            item.currentLevel++;
            UpdateTierCache();
            RecalculateAllResearches(); 
            if (UIManager.Instance != null)
                UIManager.Instance.OnResearchIncomeChanged(incomeBefore, GameManager.Instance.EffectiveIncomePerSec);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayResearchTintinnio();
            OnResearchPurchased?.Invoke(item);
            if (GameManager.Instance != null) GameManager.Instance.SaveGame();
        }
    }

    public ResearchSlotUI GetFirstActiveSlot()
    {
        return _activeSlots != null && _activeSlots.Count > 0 ? _activeSlots[0] : null;
    }

    public void UpdateAllSlots()
    {
        if (menuPanel == null || !menuPanel.activeSelf) return;
        
        _activeSlots.RemoveAll(s => s == null);
        _activeHeaders.RemoveAll(h => h == null);

        UpdateTierCache();

        foreach (var header in _activeHeaders) header.RefreshUI();
        foreach (var slot in _activeSlots) slot.RefreshUI();
    }

    public void RecalculateAllResearches()
    {
        if (GameManager.Instance == null) return;

        GameManager.Instance.ResearchMultiplier = 1;
        GameManager.Instance.LogisticsResearchBonus = 0;
        GameManager.Instance.LogisticsMultiplier = 1; 
        GameManager.Instance.StorageResearchBonus = 0;
        GameManager.Instance.EmitterCapResearchBonus = 0; 
        GameManager.Instance.ClickPowerResearchBonus = 0; 
        GameManager.Instance.EmitterSpeedResearchBonus = 0;
        GameManager.Instance.CoolingResearchBonus = 0;
        
        for (int i = 0; i < allResearches.Count; i++)
        {
            ResearchItem item = allResearches[i];
            if (item != null && item.currentLevel > 0) ApplyEffectBasedOnTotalLevel(item);
        }
        
        GameManager.Instance.UpdateCapsFromResearch();
        UpdateAllSlots(); 
    }

    void ApplyEffectBasedOnTotalLevel(ResearchItem item)
    {
        if (item.target == ResearchTarget.GlobalProduction && item.type == ResearchType.Multiplier)
        {
            BigDouble multiplierFromThisResearch;
            if (item.info.isExponentialBonus) multiplierFromThisResearch = BigDouble.Pow(item.bonusValue, item.currentLevel);
            else multiplierFromThisResearch = 1 + (item.bonusValue * item.currentLevel);

            GameManager.Instance.ResearchMultiplier *= multiplierFromThisResearch;
        }
        else if (item.target == ResearchTarget.LogisticsCapacity && item.type == ResearchType.Multiplier)
        {
            BigDouble multiplierFromThisResearch;
            if (item.info.isExponentialBonus) multiplierFromThisResearch = BigDouble.Pow(item.bonusValue, item.currentLevel);
            else multiplierFromThisResearch = 1 + (item.bonusValue * item.currentLevel);

            GameManager.Instance.LogisticsMultiplier *= multiplierFromThisResearch;
        }
        else if (item.target == ResearchTarget.ProductionAndLogistics && item.type == ResearchType.Multiplier)
        {
            BigDouble multiplierFromThisResearch;
            if (item.info.isExponentialBonus) multiplierFromThisResearch = BigDouble.Pow(item.bonusValue, item.currentLevel);
            else multiplierFromThisResearch = 1 + (item.bonusValue * item.currentLevel);

            GameManager.Instance.ResearchMultiplier *= multiplierFromThisResearch;
            GameManager.Instance.LogisticsMultiplier *= multiplierFromThisResearch;
        }
        else if (item.type == ResearchType.Additive)
        {
            double totalAdditive = item.bonusValue * item.currentLevel;

            if (item.target == ResearchTarget.LogisticsCapacity) GameManager.Instance.LogisticsResearchBonus += totalAdditive;
            else if (item.target == ResearchTarget.StorageCapacity) GameManager.Instance.StorageResearchBonus += totalAdditive;
            else if (item.target == ResearchTarget.EmitterMaxCap) GameManager.Instance.EmitterCapResearchBonus += (int)totalAdditive;
            else if (item.target == ResearchTarget.ClickPower) GameManager.Instance.ClickPowerResearchBonus += (float)totalAdditive;
            else if (item.target == ResearchTarget.EmitterProductionSpeed) GameManager.Instance.EmitterSpeedResearchBonus += totalAdditive;
            else if (item.target == ResearchTarget.CoolingCapacity) GameManager.Instance.CoolingResearchBonus += (float)totalAdditive;
        }
    }
}