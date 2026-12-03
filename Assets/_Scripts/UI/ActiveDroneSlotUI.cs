// --- File: _Scripts\UI\ActiveDroneSlotUI.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using UnityEngine.Serialization;

public class ActiveDroneSlotUI : MonoBehaviour
{
    [Header("Titolo Slot")]
    [FormerlySerializedAs("titleText")]
    [SerializeField] private TextMeshProUGUI slotTitleText;

    [Header("Stato: Idle (Baia Vuota)")]
    [SerializeField] private GameObject idleStateGroup;
    [FormerlySerializedAs("descText")]
    [SerializeField] private TextMeshProUGUI idleText;

    [Header("Stato: In Volo (Flying)")]
    [SerializeField] private GameObject flyingStateGroup;
    [SerializeField] private TextMeshProUGUI targetNameText;
    [FormerlySerializedAs("statusText")]
    [SerializeField] private TextMeshProUGUI countdownText;
    [SerializeField] private TextMeshProUGUI speedText;
    [SerializeField] private Slider travelProgressSlider;

    [Header("Stato: Completato (Ready to Claim)")]
    [SerializeField] private GameObject completedStateGroup;
    [FormerlySerializedAs("actionButton")]
    [SerializeField] private Button claimButton;

    [Header("Componenti Layout Destro (Opzionali)")]
    [SerializeField] private GameObject countdownGroup;
    [SerializeField] private GameObject rightContainer;

    [Header("Indicatore Anomalia")]
    [Tooltip("Indicatore visivo opzionale che si attiva se la sonda ha una telemetria anomala")]
    [SerializeField] private GameObject anomalyIndicator;

    private int _slotIndex;
    private DroneManager.ActiveDrone _activeDroneData;
    private Action _onClaimClicked;

    private void Awake()
    {
        ResolveOptionalReferences();
    }

    /// <summary>
    /// Risolve automaticamente i riferimenti opzionali se non assegnati nell'Inspector,
    /// senza sovrascrivere o forzare il layout, le dimensioni o gli stili configurati nel Prefab.
    /// </summary>
    private void ResolveOptionalReferences()
    {
        if (countdownGroup == null && countdownText != null && countdownText.transform.parent != null && countdownText.transform.parent != transform)
        {
            countdownGroup = countdownText.transform.parent.gameObject;
        }

        if (rightContainer == null)
        {
            Transform rTrans = transform.Find("Right_Container");
            if (rTrans != null) rightContainer = rTrans.gameObject;
        }
    }

    [Obsolete("SanitizeLayout è deprecato: le proprietà visive e di layout sono ora determinate esclusivamente dal Prefab.")]
    public void SanitizeLayout()
    {
        ResolveOptionalReferences();
    }

    private void ApplyStateVisuals(bool isIdle, bool isFlying, bool isCompleted)
    {
        SetGroupActive(idleStateGroup, isIdle);
        SetGroupActive(flyingStateGroup, isFlying);
        SetGroupActive(completedStateGroup, isCompleted);

        // Controllo diretto del gruppo Countdown (icona orologio gialla + testo timer)
        GameObject countGroup = countdownGroup != null ? countdownGroup 
            : (countdownText != null && countdownText.transform.parent != null && countdownText.transform.parent != transform ? countdownText.transform.parent.gameObject : null);
        
        SetGroupActive(countGroup, isFlying);

        // Controllo diretto del pulsante di claim (RECUPERA)
        if (claimButton != null)
        {
            SetGroupActive(claimButton.gameObject, isCompleted);
        }

        // Se è presente un Right_Container dedicato ad azioni/timer, mostralo solo quando necessario
        if (rightContainer != null)
        {
            SetGroupActive(rightContainer, isFlying || isCompleted);
        }
    }

    public void Setup(int slotIndex, DroneManager.ActiveDrone activeDroneData, Action onClaimClicked)
    {
        _slotIndex = slotIndex;
        _activeDroneData = activeDroneData;
        _onClaimClicked = onClaimClicked;

        ResolveOptionalReferences();

        if (slotTitleText != null)
        {
            slotTitleText.text = $"SLOT {slotIndex + 1:D2}";
        }

        if (claimButton != null)
        {
            claimButton.onClick.RemoveAllListeners();
            claimButton.onClick.AddListener(HandleClaimButtonClick);
        }

        UpdateVisualState();
    }

    private void Update()
    {
        UpdateAnomalyIndicator();

        // 1. STATO IDLE (Baia vuota)
        if (_activeDroneData == null)
        {
            ApplyStateVisuals(isIdle: true, isFlying: false, isCompleted: false);
            return;
        }

        // 2. STATO COMPLETATO (Pronto al riscatto)
        if (_activeDroneData.isCompleted)
        {
            ApplyStateVisuals(isIdle: false, isFlying: false, isCompleted: true);

            if (targetNameText != null && _activeDroneData.targetData != null)
            {
                targetNameText.text = _activeDroneData.targetData.targetName;
            }

            if (countdownText != null)
            {
                countdownText.text = "<color=#00FF00>ANALISI PRONTA</color>";
            }

            if (travelProgressSlider != null)
            {
                travelProgressSlider.value = 1f;
            }

            if (speedText != null)
            {
                speedText.gameObject.SetActive(false);
            }
            return;
        }

        // 3. STATO ATTERRAGGIO VISIVO
        if (_activeDroneData.isLanding)
        {
            ApplyStateVisuals(isIdle: false, isFlying: true, isCompleted: false);

            if (countdownText != null)
            {
                countdownText.text = "<color=orange>IN ATTERRAGGIO...</color>";
            }

            if (speedText != null)
            {
                speedText.gameObject.SetActive(false);
            }

            if (travelProgressSlider != null)
            {
                travelProgressSlider.value = 1f;
            }
            return;
        }

        // 4. STATO IN VOLO ATTIVO
        ApplyStateVisuals(isIdle: false, isFlying: true, isCompleted: false);
        UpdateFlightTelemetry();
    }

    private void UpdateVisualState()
    {
        if (_activeDroneData == null)
        {
            ApplyStateVisuals(isIdle: true, isFlying: false, isCompleted: false);

            if (idleText != null)
            {
                idleText.text = "BAIA DISPONIBILE - Seleziona un settore dal Radar per lanciare";
            }
        }
        else if (_activeDroneData.isCompleted)
        {
            ApplyStateVisuals(isIdle: false, isFlying: false, isCompleted: true);

            if (targetNameText != null && _activeDroneData.targetData != null)
            {
                targetNameText.text = _activeDroneData.targetData.targetName;
            }
        }
        else
        {
            ApplyStateVisuals(isIdle: false, isFlying: true, isCompleted: false);
            UpdateFlightTelemetry();
        }

        UpdateAnomalyIndicator();
    }

    private void UpdateAnomalyIndicator()
    {
        bool hasAnomaly = _activeDroneData != null && !string.IsNullOrEmpty(_activeDroneData.activeEventId);
        SetGroupActive(anomalyIndicator, hasAnomaly);
    }

    private void UpdateFlightTelemetry()
    {
        if (_activeDroneData == null || _activeDroneData.targetData == null) return;

        if (targetNameText != null)
        {
            targetNameText.text = _activeDroneData.targetData.targetName;
        }

        // Caso PRE-LANCIO: Sonda programmata in attesa dell'apertura della finestra di lancio
        if (DateTime.UtcNow < _activeDroneData.launchTime)
        {
            TimeSpan waitRemaining = _activeDroneData.launchTime - DateTime.UtcNow;
            if (waitRemaining.TotalSeconds < 0) waitRemaining = TimeSpan.Zero;
            string waitStr = waitRemaining.TotalHours >= 1
                ? string.Format("{0:D2}:{1:D2}:{2:D2}", (int)waitRemaining.TotalHours, waitRemaining.Minutes, waitRemaining.Seconds)
                : string.Format("{0:D2}:{1:D2}", waitRemaining.Minutes, waitRemaining.Seconds);

            if (countdownText != null)
            {
                countdownText.text = $"<color=#FFB74D>PRE-LANCIO: T -{waitStr}</color>";
            }

            if (travelProgressSlider != null)
            {
                travelProgressSlider.value = 0f;
            }

            if (speedText != null)
            {
                speedText.gameObject.SetActive(true);
                speedText.text = "<color=#FFB74D>In attesa di finestra orbitale...</color>";
            }
            return;
        }

        // Calcolo e formattazione countdown temporale volo effettivo
        TimeSpan remaining = _activeDroneData.returnTime - DateTime.UtcNow;
        if (remaining.TotalSeconds < 0) remaining = TimeSpan.Zero;

        string timeStr;
        if (remaining.TotalHours >= 1)
        {
            timeStr = string.Format("{0:D2}:{1:D2}:{2:D2}", (int)remaining.TotalHours, remaining.Minutes, remaining.Seconds);
        }
        else
        {
            timeStr = string.Format("{0:D2}:{1:D2}", remaining.Minutes, remaining.Seconds);
        }

        if (countdownText != null)
        {
            countdownText.text = timeStr;
        }

        // Barra di progresso normalizzata (0 a 1) basata sul ciclo effettivo di volo
        double totalSeconds = (_activeDroneData.returnTime - _activeDroneData.launchTime).TotalSeconds;
        if (totalSeconds <= 0) totalSeconds = _activeDroneData.targetData.durationSeconds;
        double elapsedSeconds = (DateTime.UtcNow - _activeDroneData.launchTime).TotalSeconds;
        float progress = totalSeconds > 0 ? Mathf.Clamp01((float)(elapsedSeconds / totalSeconds)) : 1f;

        if (travelProgressSlider != null)
        {
            travelProgressSlider.value = progress;
        }

        // Calcolo velocità apparente (profilo sinusoidale)
        if (speedText != null)
        {
            speedText.gameObject.SetActive(true);

            float speedCurve = Mathf.Pow(Mathf.Sin(progress * Mathf.PI), 2f);
            float theoreticalMaxSpeed = _activeDroneData.targetData.distanceLightYears * 500000f;
            float currentSpeed = theoreticalMaxSpeed * speedCurve;

            if (currentSpeed < 0.01f) currentSpeed = 0f;

            if (currentSpeed > 300000f)
            {
                float speedInC = currentSpeed / 300000f;
                speedText.text = $"Velocità: <color=#00FFFF>{speedInC:F5} c</color>";
            }
            else
            {
                speedText.text = $"Velocità: <color=#00FFFF>{currentSpeed:N2} km/s</color>";
            }
        }
    }

    private void HandleClaimButtonClick()
    {
        if (_onClaimClicked != null)
        {
            _onClaimClicked.Invoke();
        }
        else if (DroneManager.Instance != null)
        {
            DroneManager.Instance.ClaimDrone(_slotIndex);
        }
    }

    private void SetGroupActive(GameObject group, bool active)
    {
        if (group != null && group.activeSelf != active)
        {
            group.SetActive(active);
        }
    }
}

