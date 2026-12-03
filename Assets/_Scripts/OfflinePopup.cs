using UnityEngine;
using TMPro;
using BreakInfinity;
using System;
using System.Collections;
using UnityEngine.UI; 

public class OfflinePopup : MonoBehaviour
{
    [Header("UI References")]
    public GameObject popupPanel;
    public TextMeshProUGUI timeText;
    public TextMeshProUGUI earningsText;
    public TextMeshProUGUI emittersText;
    public TextMeshProUGUI capWarningText;
    public Button closeButton;

    [Header("Battery / Capacitors Visuals")]
    [Tooltip("L'immagine di riempimento interno (Image.Type = Filled, FillMethod = Horizontal).")]
    public Image batteryFillImage;
    [Tooltip("Sfondo della batteria (spazio non ancora riempito).")]
    public Image batteryBackgroundImage;
    [Tooltip("Cornice / sagoma esterna della batteria.")]
    public Image batteryFrameImage;

    [Header("Battery Settings")]
    public Color energyColor = new Color(0f, 1f, 0.4f, 1f); // Verde Neon
    public Color emptyColor = new Color(0.12f, 0.15f, 0.22f, 0.8f); // Grigio Scuro Trasparente
    [Tooltip("Durata dello svuotamento da destra verso sinistra (scarica nel conto).")]
    public float dischargeDuration = 0.35f;
    [Tooltip("Attesa dopo lo svuotamento prima della chiusura effettiva del pannello.")]
    public float postDischargeDelay = 0.25f;
    [SerializeField] private AudioClip dischargeSFX;

    [Header("Display Settings")]
    [Tooltip("Tempo minimo offline (in secondi) necessario affinché compaia il popup. Sotto questa soglia l'energia viene comunque accreditata al conto ma senza disturbare il giocatore con il pannello.")]
    public float minOfflineSecondsToShow = 60f;

    [Header("Layout Settings")]
    [Tooltip("Riferimento opzionale al RectTransform della finestra contenitore con ContentSizeFitter. Se vuoto, viene ricavato automaticamente da UIPopupEffect.mainPanel o popupPanel.")]
    public RectTransform windowRect;
    [Tooltip("Se vero, forza il pivot al centro (0.5, 0.5) e la posizione a (0, 0) per centrare perfettamente la finestra sullo schermo.")]
    public bool autoCenterOnEnable = true;

    private static float _lastHoloMapExitTime = -999f;
    private bool _isDischarging = false;
    private Coroutine _prepareRoutine;

    private void Start()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(OnCloseButtonClicked);
            closeButton.onClick.AddListener(OnCloseButtonClicked);
        }

        if (PlanetOrbitCamera.Instance != null)
        {
            PlanetOrbitCamera.Instance.OnHoloMapModeChanged -= HandleHoloMapModeChanged;
            PlanetOrbitCamera.Instance.OnHoloMapModeChanged += HandleHoloMapModeChanged;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnOfflineProductionCalculated += UpdateUI;
            if (!IsHoloMapActiveOrRecent() && GameManager.Instance.LastOfflineEarnings > 0 && GameManager.Instance.LastOfflineTimeSpan.TotalSeconds >= minOfflineSecondsToShow)
            {
                UpdateUI();
                return;
            }
        }

        // Se non ci sono guadagni offline o siamo nella/usciti dalla mappa 3D, disattiva il pannello
        DismissImmediate();
        if (GameManager.Instance != null && GameManager.Instance.LastOfflineEarnings > 0 && GameManager.Instance.LastOfflineTimeSpan.TotalSeconds < minOfflineSecondsToShow)
        {
            GameManager.Instance.ClearLastOfflineEarnings();
        }
    }

    private void OnDestroy()
    {
        if (closeButton != null)
            closeButton.onClick.RemoveListener(OnCloseButtonClicked);

        if (GameManager.Instance != null)
            GameManager.Instance.OnOfflineProductionCalculated -= UpdateUI;

        if (PlanetOrbitCamera.Instance != null)
            PlanetOrbitCamera.Instance.OnHoloMapModeChanged -= HandleHoloMapModeChanged;
    }

    private void OnEnable()
    {
        // Se siamo nella mappa 3D o stiamo rientrando da essa, o non ci sono guadagni validi, sopprimi subito
        if (IsHoloMapActiveOrRecent())
        {
            DismissImmediate();
            return;
        }

        bool hasValidEarnings = GameManager.Instance != null 
            && GameManager.Instance.LastOfflineEarnings > 0 
            && GameManager.Instance.LastOfflineTimeSpan.TotalSeconds >= minOfflineSecondsToShow;

        if (!hasValidEarnings)
        {
            DismissImmediate();
            return;
        }

        CenterWindow();
    }

    private void OnDisable()
    {
        if (_prepareRoutine != null)
        {
            StopCoroutine(_prepareRoutine);
            _prepareRoutine = null;
        }
    }

    private bool IsHoloMapActiveOrRecent()
    {
        bool inHoloMap = (PlanetOrbitCamera.Instance != null && (PlanetOrbitCamera.Instance.IsInHoloMapMode || PlanetOrbitCamera.Instance.IsTransitioningHoloMap))
                      || (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen)
                      || (Time.unscaledTime - _lastHoloMapExitTime < 3.0f);
        return inHoloMap;
    }

    private void HandleHoloMapModeChanged(bool isInHoloMap)
    {
        if (!isInHoloMap)
        {
            _lastHoloMapExitTime = Time.unscaledTime;
            DismissImmediate();
        }
    }

    public void DismissImmediate()
    {
        if (_prepareRoutine != null)
        {
            StopCoroutine(_prepareRoutine);
            _prepareRoutine = null;
        }

        UIPopupEffect effect = GetComponent<UIPopupEffect>();
        if (effect != null)
        {
            effect.StopAllCoroutines();
        }

        if (popupPanel != null) popupPanel.SetActive(false);
        gameObject.SetActive(false);
    }

    public void UpdateUI()
    {
        if (GameManager.Instance == null) return;

        // Se siamo nella mappa 3D o stiamo rientrando da essa, non mostrare mai il pannello
        if (IsHoloMapActiveOrRecent())
        {
            DismissImmediate();
            GameManager.Instance.ClearLastOfflineEarnings();
            return;
        }

        TimeSpan timeAway = GameManager.Instance.LastOfflineTimeSpan;
        BigDouble earnings = GameManager.Instance.LastOfflineEarnings;

        // Se il tempo offline è inferiore alla soglia minima (o non ci sono guadagni), non mostrare il pannello
        if (timeAway.TotalSeconds < minOfflineSecondsToShow || (earnings <= 0 && GameManager.Instance.LastOfflineEmittersGained <= 0))
        {
            DismissImmediate();
            GameManager.Instance.ClearLastOfflineEarnings();
            return;
        }

        _isDischarging = false;

        string timeStr = "";
        if (timeAway.Days > 0) timeStr += $"{timeAway.Days}d ";
        if (timeAway.Hours > 0) timeStr += $"{timeAway.Hours}h ";
        timeStr += $"{timeAway.Minutes}m {timeAway.Seconds}s";

        string earnStr = FormatNumber(earnings);

        if (timeText != null)
        {
            timeText.text = $"Tempo Offline: <color=yellow>{timeStr}</color>";
            timeText.SetAllDirty(); 
        }

        if (earningsText != null)
        {
            earningsText.text = $"Guadagno:\n<size=120%><color=#00FFFF>+{earnStr}</color></size>";
            earningsText.SetAllDirty();
        }

        if (emittersText != null)
        {
            int gained = GameManager.Instance.LastOfflineEmittersGained;
            if (gained > 0)
            {
                emittersText.gameObject.SetActive(true);
                emittersText.text = $"Nuovi Emitter: <color=#00FF00>+{gained}</color>";
                emittersText.SetAllDirty();
            }
            else
            {
                emittersText.gameObject.SetActive(false);
            }
        }

        // --- AGGIORNAMENTO BATTERIA / CONDENSATORI ---
        double maxSec = GameManager.Instance.MaxOfflineSeconds > 0 ? GameManager.Instance.MaxOfflineSeconds : 28800;
        float fillRatio = Mathf.Clamp01((float)(timeAway.TotalSeconds / maxSec));

        if (batteryFillImage != null)
        {
            batteryFillImage.type = Image.Type.Filled;
            batteryFillImage.fillMethod = Image.FillMethod.Horizontal;
            batteryFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            batteryFillImage.color = energyColor;
            batteryFillImage.fillAmount = fillRatio;
        }

        if (batteryBackgroundImage != null)
        {
            batteryBackgroundImage.color = emptyColor;
        }

        if (capWarningText != null)
        {
            bool died = timeAway.TotalSeconds >= GameManager.Instance.MaxOfflineSeconds;
            capWarningText.gameObject.SetActive(died);
            if (died)
            {
                TimeSpan maxSpan = TimeSpan.FromSeconds(GameManager.Instance.MaxOfflineSeconds);
                string maxHoursStr;
                if (maxSpan.TotalHours >= 1)
                {
                    int totalHours = (int)maxSpan.TotalHours;
                    maxHoursStr = maxSpan.Minutes > 0 ? $"{totalHours}h {maxSpan.Minutes}m" : $"{totalHours} ore";
                }
                else
                {
                    maxHoursStr = $"{maxSpan.Minutes}m";
                }

                capWarningText.text = $"Capacità degli accumulatori esaurita dopo {maxHoursStr} di produzione.";
                capWarningText.SetAllDirty();
            }
        }

        // Assicuriamoci che il CanvasGroup parta trasparente (alpha = 0) per non mostrare
        // alcun glitch visivo mentre ContentSizeFitter e i LayoutGroup calcolano le dimensioni verticali
        CanvasGroup cg = GetComponent<CanvasGroup>();
        if (cg != null)
        {
            cg.alpha = 0f;
        }

        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
        gameObject.SetActive(true);

        if (popupPanel != null && !popupPanel.activeSelf)
        {
            popupPanel.SetActive(true);
        }

        // Passaggio 1: Aggiornamento layout sincrono immediato (quando alpha = 0)
        AdjustLayoutAndCenter();

        // Passaggio 2: Aggiornamento differito al frame successivo (ancora invisibile) per garantire
        // che i LayoutGroup e ContentSizeFitter annidati convergano alla misura perfetta prima della comparsa a video
        if (_prepareRoutine != null) StopCoroutine(_prepareRoutine);
        _prepareRoutine = StartCoroutine(PrepareLayoutRoutine());

        PlanetOrbitCamera.IsInputBlocked = true;
    }

    public RectTransform GetWindowRect()
    {
        if (windowRect != null) return windowRect;

        UIPopupEffect effect = GetComponent<UIPopupEffect>();
        if (effect != null && effect.mainPanel != null)
        {
            windowRect = effect.mainPanel;
            return windowRect;
        }

        if (popupPanel != null)
        {
            Transform win = popupPanel.transform.Find("Window");
            if (win != null)
            {
                windowRect = win.GetComponent<RectTransform>();
                return windowRect;
            }
            windowRect = popupPanel.GetComponent<RectTransform>();
            return windowRect;
        }

        return GetComponent<RectTransform>();
    }

    public void CenterWindow()
    {
        if (!autoCenterOnEnable) return;
        RectTransform win = GetWindowRect();
        if (win != null)
        {
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.anchoredPosition = Vector2.zero;
        }
    }

    public void AdjustLayoutAndCenter()
    {
        RectTransform win = GetWindowRect();
        if (win == null) return;

        // Salva la scala locale (es. se UIPopupEffect ha impostato la startScale a 0.9)
        // per calcolare la geometria a scala naturale 1:1 senza distorsioni
        Vector3 prevScale = win.localScale;
        win.localScale = Vector3.one;

        // 1. Centra la finestra
        CenterWindow();

        // 2. Forza l'aggiornamento della geometria di tutti i testi TMP attivi
        // affinché ContentSizeFitter e VerticalLayoutGroup ricevano subito i corretti preferredHeight
        TMP_Text[] texts = win.GetComponentsInChildren<TMP_Text>(false);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null)
            {
                texts[i].ForceMeshUpdate();
            }
        }

        // 3. Rebuild dei layout dal basso verso l'alto (dai figli più profondi al pannello Window principale)
        Canvas.ForceUpdateCanvases();
        RectTransform[] childrenRects = win.GetComponentsInChildren<RectTransform>(false);
        for (int i = childrenRects.Length - 1; i >= 0; i--)
        {
            if (childrenRects[i] != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(childrenRects[i]);
            }
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(win);
        Canvas.ForceUpdateCanvases();

        // Secondo passaggio di rebuild per propagare le dimensioni nei layout annidati (Content_Area -> Window)
        for (int i = childrenRects.Length - 1; i >= 0; i--)
        {
            if (childrenRects[i] != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(childrenRects[i]);
            }
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(win);
        Canvas.ForceUpdateCanvases();

        if (popupPanel != null)
        {
            RectTransform panelRect = popupPanel.GetComponent<RectTransform>();
            if (panelRect != null && panelRect != win)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);
            }
        }

        // 4. Centra nuovamente la finestra ora che le dimensioni definitive sono calcolate
        CenterWindow();

        // 5. Ripristina la scala locale per l'animazione di apertura di UIPopupEffect
        win.localScale = prevScale;

        // 6. Sincronizza subito il bordo neon (UIBorderSyncer), se presente
        UIBorderSyncer syncer = GetComponentInChildren<UIBorderSyncer>(true);
        if (syncer == null && popupPanel != null)
        {
            syncer = popupPanel.GetComponentInChildren<UIBorderSyncer>(true);
        }
        if (syncer != null)
        {
            syncer.SyncBorder();
        }
    }

    private IEnumerator PrepareLayoutRoutine()
    {
        yield return null;

        AdjustLayoutAndCenter();

        UIPopupEffect popupEffect = GetComponent<UIPopupEffect>();
        if (popupEffect == null && popupPanel != null)
            popupEffect = popupPanel.GetComponent<UIPopupEffect>();

        // Se non è presente UIPopupEffect a gestire la dissolvenza in apertura, rendi visibile il pannello ora che è formattato
        if (popupEffect == null)
        {
            CanvasGroup cg = GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
                cg.interactable = true;
            }
        }

        _prepareRoutine = null;
    }

    public void ClosePopup()
    {
        OnCloseButtonClicked();
    }

    public void OnCloseButtonClicked()
    {
        if (_isDischarging) return;

        UIPopupEffect effect = GetComponent<UIPopupEffect>();
        if (effect == null && popupPanel != null)
            effect = popupPanel.GetComponent<UIPopupEffect>();

        if (effect != null && effect.IsClosing) return;

        if (batteryFillImage != null && batteryFillImage.fillAmount > 0f && gameObject.activeInHierarchy)
        {
            StartCoroutine(DischargeAndCloseRoutine());
        }
        else
        {
            FinalizeClose();
        }
    }

    private IEnumerator DischargeAndCloseRoutine()
    {
        _isDischarging = true;

        if (dischargeSFX != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(dischargeSFX);
        }

        float startFill = batteryFillImage.fillAmount;
        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, dischargeDuration);

        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            // Svuotamento fluido verso sinistra (scarica energia)
            batteryFillImage.fillAmount = Mathf.Lerp(startFill, 0f, t);
            yield return null;
        }

        batteryFillImage.fillAmount = 0f;

        if (postDischargeDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(postDischargeDelay);
        }

        _isDischarging = false;
        FinalizeClose();
    }

    private void FinalizeClose()
    {
        _isDischarging = false;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ClearLastOfflineEarnings();
        }

        UIPopupEffect effect = GetComponent<UIPopupEffect>();
        if (effect == null && popupPanel != null)
        {
            effect = popupPanel.GetComponent<UIPopupEffect>();
        }

        if (effect != null && effect.isActiveAndEnabled && !effect.IsClosing)
        {
            effect.Close(false);
        }
        else
        {
            if (popupPanel != null) popupPanel.SetActive(false);
            gameObject.SetActive(false);
        }

        PlanetOrbitCamera.IsInputBlocked = false;
    }

    // --- METODO FORMATTAZIONE NUMERI ---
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