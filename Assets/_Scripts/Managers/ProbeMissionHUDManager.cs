using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gestore HUD dedicato alle pillole delle sonde in viaggio.
/// Crea un container separato in basso a sinistra (BottomLeftProbeContainer) dentro MainHUD
/// e sincronizza dinamicamente le pillole con le sonde in volo di DroneManager.
/// Quando una sonda arriva a destinazione, la pillola scompare perché subentra la notifica
/// che apre direttamente DroneResultPopup.
/// </summary>
public class ProbeMissionHUDManager : MonoBehaviour
{
    public static ProbeMissionHUDManager Instance { get; private set; }

    [Header("Configurazione UI")]
    [Tooltip("Contenitore verticale in basso a sinistra per le pillole sonda.")]
    public Transform container;

    [Tooltip("Prefab opzionale della singola pillola sonda (ProbeMissionHUDItemUI). Se vuoto viene generato identico a quello della stazione.")]
    public ProbeMissionHUDItemUI itemPrefab;

    [Header("Auto-Setup")]
    [Tooltip("Offset del container rispetto all'angolo in basso a sinistra del MainHUD.")]
    public Vector2 containerAnchoredPosition = new Vector2(35f, 35f);

    private readonly Dictionary<int, ProbeMissionHUDItemUI> _activeItems = new Dictionary<int, ProbeMissionHUDItemUI>();
    private readonly HashSet<int> _inFlightSlotsBuffer = new HashSet<int>();
    private readonly List<int> _toRemoveBuffer = new List<int>();
    private GameObject _runtimeFallbackPrefabObj = null;
    private Coroutine _openMapFocusRoutine = null;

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
        RefreshAllProbes();
    }

    private void OnEnable()
    {
        RefreshAllProbes();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (_runtimeFallbackPrefabObj != null)
        {
            Destroy(_runtimeFallbackPrefabObj);
        }
    }

    private void Update()
    {
        SyncWithActiveProbes();
    }

    public void EnsureHierarchy()
    {
        if (container == null)
        {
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
                Transform existingContainer = parentHUD.Find("BottomLeftProbeContainer");
                if (existingContainer != null)
                {
                    container = existingContainer;
                }
                else
                {
                    GameObject newContainerObj = new GameObject("BottomLeftProbeContainer");
                    newContainerObj.transform.SetParent(parentHUD, false);

                    RectTransform rt = newContainerObj.AddComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 0f);
                    rt.pivot = new Vector2(0f, 0f);
                    rt.anchoredPosition = containerAnchoredPosition;
                    rt.sizeDelta = new Vector2(264f, 400f);

                    VerticalLayoutGroup vlg = newContainerObj.AddComponent<VerticalLayoutGroup>();
                    vlg.childAlignment = TextAnchor.LowerLeft;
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
        _runtimeFallbackPrefabObj = new GameObject("ProbeMissionHUDItem_RuntimeFallback");
        _runtimeFallbackPrefabObj.SetActive(false);
        _runtimeFallbackPrefabObj.transform.SetParent(transform, false);

        RectTransform rootRT = _runtimeFallbackPrefabObj.AddComponent<RectTransform>();
        rootRT.sizeDelta = new Vector2(80f, 80f);

        LayoutElement layoutElement = _runtimeFallbackPrefabObj.AddComponent<LayoutElement>();
        layoutElement.preferredWidth = 80f;
        layoutElement.preferredHeight = 80f;
        layoutElement.minWidth = 80f;
        layoutElement.minHeight = 80f;
        layoutElement.flexibleWidth = 0f;
        layoutElement.flexibleHeight = 0f;

        // Bordo / anello base (#0087FF)
        Image borderImg = _runtimeFallbackPrefabObj.AddComponent<Image>();
        Sprite borderSprite = Resources.Load<Sprite>("Button_circle");
        if (borderSprite != null)
        {
            borderImg.sprite = borderSprite;
            borderImg.type = Image.Type.Sliced;
        }
        borderImg.color = ProbeMissionHUDItemUI.DefaultAccentColor;
        borderImg.raycastTarget = true;

        Button toggleBtn = _runtimeFallbackPrefabObj.AddComponent<Button>();
        toggleBtn.transition = Selectable.Transition.None;
        toggleBtn.targetGraphic = borderImg;

        // Sfondo scuro interno (Content)
        GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        contentObj.transform.SetParent(_runtimeFallbackPrefabObj.transform, false);
        RectTransform contentRT = contentObj.GetComponent<RectTransform>();
        contentRT.anchorMin = Vector2.zero;
        contentRT.anchorMax = Vector2.one;
        contentRT.offsetMin = new Vector2(3f, 3f);
        contentRT.offsetMax = new Vector2(-3f, -3f);
        Image bgImg = contentObj.GetComponent<Image>();
        if (borderSprite != null)
        {
            bgImg.sprite = borderSprite;
            bgImg.type = Image.Type.Sliced;
        }
        bgImg.color = Color.black;
        bgImg.raycastTarget = false;

        // Icona sonda (a sinistra)
        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconObj.transform.SetParent(_runtimeFallbackPrefabObj.transform, false);
        RectTransform iconRT = iconObj.GetComponent<RectTransform>();
        iconRT.anchorMin = new Vector2(0f, 0.5f);
        iconRT.anchorMax = new Vector2(0f, 0.5f);
        iconRT.pivot = new Vector2(0.5f, 0.5f);
        iconRT.anchoredPosition = new Vector2(40f, 0f);
        iconRT.sizeDelta = new Vector2(40f, 40f);
        Image iconImg = iconObj.GetComponent<Image>();
        iconImg.raycastTarget = false;
        iconImg.preserveAspect = true;
        iconImg.color = ProbeMissionHUDItemUI.DefaultAccentColor;
        Sprite probeSprite = Resources.Load<Sprite>("Icons/satellite");
        if (probeSprite == null) probeSprite = Resources.Load<Sprite>("satellite");
        if (probeSprite != null) iconImg.sprite = probeSprite;

        // Anello radiale dinamico (#CA41FF)
        GameObject prObj = new GameObject("ProgressRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        prObj.transform.SetParent(_runtimeFallbackPrefabObj.transform, false);
        RectTransform prRT = prObj.GetComponent<RectTransform>();
        prRT.anchorMin = new Vector2(0f, 0.5f);
        prRT.anchorMax = new Vector2(0f, 0.5f);
        prRT.pivot = new Vector2(0.5f, 0.5f);
        prRT.anchoredPosition = new Vector2(40f, 0f);
        prRT.sizeDelta = new Vector2(80f, 80f);
        Image prImg = prObj.GetComponent<Image>();
        if (borderSprite != null) prImg.sprite = borderSprite;
        prImg.color = ProbeMissionHUDItemUI.DefaultProgressColor;
        prImg.type = Image.Type.Filled;
        prImg.fillMethod = Image.FillMethod.Radial360;
        prImg.fillOrigin = (int)Image.Origin360.Top;
        prImg.fillClockwise = true;
        prImg.raycastTarget = false;

        // Timer Text
        GameObject timerObj = new GameObject("TimerText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        timerObj.transform.SetParent(_runtimeFallbackPrefabObj.transform, false);
        RectTransform timerRT = timerObj.GetComponent<RectTransform>();
        timerRT.anchorMin = new Vector2(0f, 0.5f);
        timerRT.anchorMax = new Vector2(0f, 0.5f);
        timerRT.pivot = new Vector2(0f, 0.5f);
        timerRT.anchoredPosition = new Vector2(72f, 0f);
        timerRT.sizeDelta = new Vector2(114f, 40f);

        TextMeshProUGUI tmp = timerObj.GetComponent<TextMeshProUGUI>();
        tmp.text = "00:00";
        tmp.fontSize = 22f;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.color = ProbeMissionHUDItemUI.DefaultAccentColor;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Orbitron-Bold SDF");
        if (font != null) tmp.font = font;

        ProbeMissionHUDItemUI itemScript = _runtimeFallbackPrefabObj.AddComponent<ProbeMissionHUDItemUI>();
        itemScript.borderImage = borderImg;
        itemScript.backgroundImage = bgImg;
        itemScript.iconImage = iconImg;
        itemScript.progressRingImage = prImg;
        itemScript.timerText = tmp;
        itemScript.toggleButton = toggleBtn;

        itemPrefab = itemScript;
    }

    public void SpawnItemForDrone(DroneManager.ActiveDrone drone)
    {
        if (drone == null || container == null || itemPrefab == null) return;

        if (_activeItems.TryGetValue(drone.slotIndex, out var existingItem) && existingItem != null)
        {
            if (!existingItem.IsExiting)
            {
                existingItem.UpdateDroneReference(drone);
                return;
            }
            _activeItems.Remove(drone.slotIndex);
        }

        ProbeMissionHUDItemUI newItem = Instantiate(itemPrefab, container);
        newItem.gameObject.SetActive(true);
        newItem.Setup(drone);

        _activeItems[drone.slotIndex] = newItem;
    }

    public void DismissItem(int slotIndex)
    {
        if (_activeItems.TryGetValue(slotIndex, out var item))
        {
            if (item != null)
            {
                item.Dismiss();
            }
            _activeItems.Remove(slotIndex);
        }
    }

    /// <summary>
    /// Comportamento a fisarmonica: richiude tutte le altre pillole sonda aperte.
    /// </summary>
    public void CollapseAllExcept(ProbeMissionHUDItemUI expandedItem)
    {
        foreach (var kvp in _activeItems)
        {
            ProbeMissionHUDItemUI item = kvp.Value;
            if (item != null && item != expandedItem && item.IsExpanded && !item.IsExiting)
            {
                item.Collapse();
            }
        }
    }

    public void RefreshAllProbes()
    {
        EnsureHierarchy();
        SyncWithActiveProbes();
    }

    /// <summary>
    /// Apre la Mappa 3D (se chiusa) e poi fa focus sul settore di destinazione della sonda
    /// (cambiando Tier e aprendo il pannello del pianeta/settore).
    /// </summary>
    public void OpenMapAndFocusSector(SectorTargetSO target)
    {
        if (target == null) return;

        if (_openMapFocusRoutine != null)
        {
            StopCoroutine(_openMapFocusRoutine);
        }
        _openMapFocusRoutine = StartCoroutine(OpenMapAndFocusRoutine(target));
    }

    private IEnumerator OpenMapAndFocusRoutine(SectorTargetSO target)
    {
        if (PlanetOrbitCamera.Instance != null && !PlanetOrbitCamera.Instance.IsInHoloMapMode)
        {
            PlanetOrbitCamera.Instance.StartTransitionToHoloMap();

            float timeout = 3.0f;
            float elapsed = 0f;
            while (elapsed < timeout)
            {
                if (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen
                    && (PlanetOrbitCamera.Instance == null || !PlanetOrbitCamera.Instance.IsTransitioningHoloMap))
                {
                    break;
                }
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }
        else if (HolographicMap3DController.Instance != null && !HolographicMap3DController.Instance.IsFullscreen)
        {
            HolographicMap3DController.Instance.EnterFullscreenMapMode(fadeHUD: true, prepareForEntryZoom: false);
            yield return null;
        }

        if (HolographicMap3DController.Instance != null)
        {
            HolographicMap3DController.Instance.FocusOnSector(target);
        }

        _openMapFocusRoutine = null;
    }

    private void SyncWithActiveProbes()
    {
        if (DroneManager.Instance == null) return;

        EnsureHierarchy();
        if (container == null || itemPrefab == null) return;

        List<DroneManager.ActiveDrone> activeDrones = DroneManager.Instance.activeDrones;
        DateTime nowUtc = DateTime.UtcNow;

        _inFlightSlotsBuffer.Clear();
        if (activeDrones != null)
        {
            for (int i = 0; i < activeDrones.Count; i++)
            {
                DroneManager.ActiveDrone drone = activeDrones[i];
                if (drone == null) continue;

                // Mostriamo le pillole solo per le sonde effettivamente in viaggio.
                // All'arrivo la pillola sparisce e subentra la notifica che apre DroneResultPopup.
                bool isArrived = drone.isCompleted || nowUtc >= drone.returnTime;
                if (isArrived) continue;

                _inFlightSlotsBuffer.Add(drone.slotIndex);

                if (!_activeItems.TryGetValue(drone.slotIndex, out var existing) || existing == null || existing.IsExiting)
                {
                    SpawnItemForDrone(drone);
                }
                else
                {
                    existing.UpdateDroneReference(drone);
                }
            }
        }

        _toRemoveBuffer.Clear();
        foreach (var kvp in _activeItems)
        {
            if (!_inFlightSlotsBuffer.Contains(kvp.Key) || kvp.Value == null)
            {
                _toRemoveBuffer.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _toRemoveBuffer.Count; i++)
        {
            DismissItem(_toRemoveBuffer[i]);
        }
    }
}
