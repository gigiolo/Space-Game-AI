using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Gestore della HUD per gli indicatori dei cantieri della Stazione Spaziale in corso.
/// Ascolta OrbitalStationManager e mostra/rimuove dinamicamente le icone con il conto alla rovescia.
/// Posizionato sul lato sinistro della HUD sotto le statistiche di produzione energetica.
/// </summary>
public class StationConstructionHUDManager : MonoBehaviour
{
    public static StationConstructionHUDManager Instance { get; private set; }

    [Header("Configurazione UI")]
    [Tooltip("Contenitore verticale con VerticalLayoutGroup per gli elementi.")]
    public Transform container;

    [Tooltip("Prefab del singolo indicatore di cantiere (StationConstructionHUDItemUI).")]
    public StationConstructionHUDItemUI itemPrefab;

    [Header("Auto-Setup")]
    [Tooltip("Offset del container rispetto all'angolo in alto a sinistra del MainHUD.")]
    public Vector2 containerAnchoredPosition = new Vector2(35f, -190f);

    private readonly Dictionary<string, StationConstructionHUDItemUI> _activeItems = new Dictionary<string, StationConstructionHUDItemUI>();
    private bool _eventsSubscribed = false;
    private GameObject _runtimeFallbackPrefabObj = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        EnsureHierarchy();
        TrySubscribeEvents();
        RefreshAllJobs();
    }

    private void OnEnable()
    {
        TrySubscribeEvents();
        RefreshAllJobs();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        UnsubscribeEvents();

        if (_runtimeFallbackPrefabObj != null)
        {
            Destroy(_runtimeFallbackPrefabObj);
        }
    }

    private void TrySubscribeEvents()
    {
        if (_eventsSubscribed) return;

        if (OrbitalStationManager.Instance != null)
        {
            OrbitalStationManager.Instance.OnConstructionStarted += HandleConstructionStarted;
            OrbitalStationManager.Instance.OnConstructionCompleted += HandleConstructionCompleted;
            _eventsSubscribed = true;
        }
    }

    private void UnsubscribeEvents()
    {
        if (!_eventsSubscribed) return;

        if (OrbitalStationManager.Instance != null)
        {
            OrbitalStationManager.Instance.OnConstructionStarted -= HandleConstructionStarted;
            OrbitalStationManager.Instance.OnConstructionCompleted -= HandleConstructionCompleted;
        }
        _eventsSubscribed = false;
    }

    private void Update()
    {
        if (!_eventsSubscribed)
        {
            TrySubscribeEvents();
        }

        SyncWithActiveJobs();
    }

    /// <summary>
    /// Assicura che il Container e il Prefab esistano, creandoli dinamicamente come fallback
    /// se non sono ancora stati assegnati nell'Inspector.
    /// </summary>
    public void EnsureHierarchy()
    {
        if (container == null)
        {
            // 1. Cerca MainHUD tramite UIManager o in scena
            Transform parentHUD = null;
            if (UIManager.Instance != null && UIManager.Instance.mainHUDGroup != null)
            {
                parentHUD = UIManager.Instance.mainHUDGroup.transform;
            }
            else
            {
                GameObject mainHUDObj = GameObject.Find("MainHUD");
                if (mainHUDObj != null) parentHUD = mainHUDObj.transform;
            }

            if (parentHUD != null)
            {
                Transform existingContainer = parentHUD.Find("UpLeftNotificationContainer") ?? parentHUD.Find("LeftNotificationContainer");
                if (existingContainer == null)
                {
                    existingContainer = parentHUD.Find("StationConstructionHUDContainer");
                }

                if (existingContainer != null)
                {
                    container = existingContainer;
                }
                else
                {
                    GameObject newContainerObj = new GameObject("StationConstructionHUDContainer");
                    newContainerObj.transform.SetParent(parentHUD, false);

                    RectTransform rt = newContainerObj.AddComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = containerAnchoredPosition;
                    rt.sizeDelta = new Vector2(200f, 400f);

                    VerticalLayoutGroup vlg = newContainerObj.AddComponent<VerticalLayoutGroup>();
                    vlg.childAlignment = TextAnchor.UpperCenter;
                    vlg.spacing = 10f;
                    vlg.childControlWidth = false;
                    vlg.childControlHeight = true;
                    vlg.childForceExpandWidth = false;
                    vlg.childForceExpandHeight = false;

                    ContentSizeFitter csf = newContainerObj.AddComponent<ContentSizeFitter>();
                    csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                    csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

                    container = newContainerObj.transform;
                }
            }
        }

        if (itemPrefab == null && _runtimeFallbackPrefabObj == null)
        {
            CreateRuntimeFallbackPrefab();
        }
    }

    private void CreateRuntimeFallbackPrefab()
    {
        _runtimeFallbackPrefabObj = new GameObject("StationConstructionHUDItem_RuntimeFallback");
        _runtimeFallbackPrefabObj.SetActive(false);
        _runtimeFallbackPrefabObj.transform.SetParent(transform, false);

        RectTransform rootRT = _runtimeFallbackPrefabObj.AddComponent<RectTransform>();
        rootRT.sizeDelta = new Vector2(80f, 80f);

        LayoutElement layoutElement = _runtimeFallbackPrefabObj.AddComponent<LayoutElement>();
        layoutElement.preferredWidth = 80f;
        layoutElement.preferredHeight = 80f;
        layoutElement.minWidth = 80f;
        layoutElement.minHeight = 80f;
        layoutElement.flexibleWidth = 0;
        layoutElement.flexibleHeight = 0;

        // Figlio Icona
        GameObject iconObj = new GameObject("Icon");
        iconObj.transform.SetParent(_runtimeFallbackPrefabObj.transform, false);
        RectTransform iconRT = iconObj.AddComponent<RectTransform>();
        iconRT.anchorMin = new Vector2(0f, 0.5f);
        iconRT.anchorMax = new Vector2(0f, 0.5f);
        iconRT.pivot = new Vector2(0.5f, 0.5f);
        iconRT.anchoredPosition = new Vector2(40f, 0f);
        iconRT.sizeDelta = new Vector2(40f, 40f);
        Image iconImg = iconObj.AddComponent<Image>();
        iconImg.raycastTarget = false;
        iconImg.preserveAspect = true;
        iconImg.color = StationConstructionHUDItemUI.DefaultAccentColor;

        // Figlio Timer Text
        GameObject timerObj = new GameObject("TimerText");
        timerObj.transform.SetParent(_runtimeFallbackPrefabObj.transform, false);
        RectTransform timerRT = timerObj.AddComponent<RectTransform>();
        timerRT.anchorMin = new Vector2(0f, 0.5f);
        timerRT.anchorMax = new Vector2(0f, 0.5f);
        timerRT.pivot = new Vector2(0f, 0.5f);
        timerRT.anchoredPosition = new Vector2(72f, 0f);
        timerRT.sizeDelta = new Vector2(104f, 40f);

        TextMeshProUGUI tmp = timerObj.AddComponent<TextMeshProUGUI>();
        tmp.text = "00:00";
        tmp.fontSize = 22f;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.color = StationConstructionHUDItemUI.DefaultAccentColor;
        tmp.raycastTarget = false;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Orbitron-Bold SDF");
        if (font != null) tmp.font = font;

        StationConstructionHUDItemUI itemScript = _runtimeFallbackPrefabObj.AddComponent<StationConstructionHUDItemUI>();
        itemScript.iconImage = iconImg;
        itemScript.timerText = tmp;

        itemPrefab = itemScript;
    }

    private void HandleConstructionStarted(StationConstructionJob job)
    {
        if (job == null) return;
        EnsureHierarchy();
        SpawnItemForJob(job);
    }

    private void HandleConstructionCompleted(StationPieceItem piece)
    {
        if (piece == null) return;
        DismissItem(piece.id);
    }

    public void SpawnItemForJob(StationConstructionJob job)
    {
        if (job == null || string.IsNullOrEmpty(job.pieceId)) return;
        if (container == null || itemPrefab == null) return;

        // Se già presente e non in uscita, aggiorniamolo
        if (_activeItems.TryGetValue(job.pieceId, out var existingItem) && existingItem != null)
        {
            if (!existingItem.IsExiting) return;
            _activeItems.Remove(job.pieceId);
        }

        StationPieceItem pieceData = null;
        if (OrbitalStationManager.Instance != null)
        {
            pieceData = OrbitalStationManager.Instance.GetPiece(job.pieceId);
        }

        StationConstructionHUDItemUI newItem = Instantiate(itemPrefab, container);
        newItem.gameObject.SetActive(true);
        newItem.Setup(job, pieceData);

        _activeItems[job.pieceId] = newItem;
    }

    public void DismissItem(string pieceId)
    {
        if (string.IsNullOrEmpty(pieceId)) return;

        if (_activeItems.TryGetValue(pieceId, out var item))
        {
            if (item != null)
            {
                item.Dismiss();
            }
            _activeItems.Remove(pieceId);
        }
    }

    /// <summary>
    /// Comportamento a fisarmonica: richiude tutte le altre pillole di costruzione aperte.
    /// </summary>
    public void CollapseAllExcept(StationConstructionHUDItemUI expandedItem)
    {
        foreach (var kvp in _activeItems)
        {
            StationConstructionHUDItemUI item = kvp.Value;
            if (item != null && item != expandedItem && item.IsExpanded && !item.IsExiting)
            {
                item.Collapse();
            }
        }
    }

    /// <summary>
    /// Sincronizza lo stato degli indicatori HUD con la lista di activeJobs del manager,
    /// rimuovendo i job completati e istanziando quelli mancanti.
    /// </summary>
    public void SyncWithActiveJobs()
    {
        if (OrbitalStationManager.Instance == null) return;

        var currentJobs = OrbitalStationManager.Instance.activeJobs;
        if (currentJobs != null)
        {
            for (int i = 0; i < currentJobs.Count; i++)
            {
                var job = currentJobs[i];
                if (job != null && !job.IsCompleted && !_activeItems.ContainsKey(job.pieceId))
                {
                    EnsureHierarchy();
                    SpawnItemForJob(job);
                }
            }
        }

        // Rimozione di eventuali elementi la cui costruzione non è più attiva
        List<string> toRemove = null;
        foreach (var kvp in _activeItems)
        {
            string pieceId = kvp.Key;
            var item = kvp.Value;

            if (item == null)
            {
                if (toRemove == null) toRemove = new List<string>();
                toRemove.Add(pieceId);
                continue;
            }

            if (!OrbitalStationManager.Instance.IsPieceUnderConstruction(pieceId) && !item.IsExiting)
            {
                item.Dismiss();
                if (toRemove == null) toRemove = new List<string>();
                toRemove.Add(pieceId);
            }
        }

        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
            {
                _activeItems.Remove(toRemove[i]);
            }
        }
    }

    public void RefreshAllJobs()
    {
        if (OrbitalStationManager.Instance == null) return;
        EnsureHierarchy();

        var jobs = OrbitalStationManager.Instance.activeJobs;
        if (jobs == null) return;

        for (int i = 0; i < jobs.Count; i++)
        {
            var job = jobs[i];
            if (job != null && !job.IsCompleted)
            {
                SpawnItemForJob(job);
            }
        }
    }
}
