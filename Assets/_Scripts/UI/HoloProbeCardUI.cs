using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Componente da assegnare al Prefab della singola scheda quadrata sonda nel carosello della Mappa 3D.
/// Tutti i riferimenti grafici e i colori sono configurabili dall'Inspector.
/// </summary>
public class HoloProbeCardUI : MonoBehaviour
{
    [Header("Interazione & Sfondo Card")]
    [SerializeField] private Button cardButton;
    [SerializeField] private Image cardBackground;
    [SerializeField] private Outline cardOutline;

    [Header("Testi Principali")]
    [SerializeField] private TextMeshProUGUI stateText;
    [SerializeField] private GameObject tierBadgeRoot;
    [SerializeField] private Image tierBadgeBackground;
    [SerializeField] private TextMeshProUGUI tierText;
    [SerializeField] private TextMeshProUGUI targetNameText;

    [Header("Stato: In Viaggio / Finestra")]
    [SerializeField] private GameObject flightGroup;
    [SerializeField] private Image progressFillImage;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("Stato: Arrivata a Destinazione")]
    [SerializeField] private GameObject readyGroup;
    [SerializeField] private Button openLogButton;
    [SerializeField] private TextMeshProUGUI openLogButtonText;

    [Header("Stato: Baia Libera")]
    [SerializeField] private GameObject freeGroup;
    [SerializeField] private TextMeshProUGUI freeHintText;

    [Header("Stile Colori Automatici (Opzionale)")]
    [Tooltip("Se false, mantiene intatti i colori configurati manualmente sul Prefab.")]
    [SerializeField] private bool applyStateColors = true;

    [SerializeField] private Color inFlightBgColor = new Color(0.05f, 0.15f, 0.26f, 0.95f);
    [SerializeField] private Color inFlightOutlineColor = new Color(0f, 0.88f, 1f, 0.68f);
    [SerializeField] private Color inFlightStateColor = new Color(0.25f, 0.92f, 1f, 1f);

    [SerializeField] private Color arrivedBgColor = new Color(0.05f, 0.20f, 0.14f, 0.96f);
    [SerializeField] private Color arrivedOutlineColor = new Color(0.18f, 1f, 0.58f, 0.85f);
    [SerializeField] private Color arrivedStateColor = new Color(0.25f, 1f, 0.62f, 1f);

    [SerializeField] private Color preLaunchBgColor = new Color(0.06f, 0.14f, 0.24f, 0.95f);
    [SerializeField] private Color preLaunchOutlineColor = new Color(1f, 0.75f, 0.22f, 0.70f);
    [SerializeField] private Color preLaunchStateColor = new Color(1f, 0.82f, 0.35f, 1f);

    [SerializeField] private Color freeBgColor = new Color(0.04f, 0.10f, 0.18f, 0.88f);
    [SerializeField] private Color freeOutlineColor = new Color(0.45f, 0.65f, 0.82f, 0.32f);
    [SerializeField] private Color freeStateColor = new Color(0.65f, 0.85f, 0.98f, 0.85f);

    private int _slotIndex;
    private Action<int> _onCardClicked;
    private Action<int> _onOpenLogClicked;
    private bool _listenersBound = false;

    public bool IsBusy { get; private set; }
    public bool IsReady { get; private set; }
    public DroneManager.ActiveDrone ActiveDrone { get; private set; }

    private void Awake()
    {
        ResolveFallbackReferences();
        BindListeners();
    }

    public void Bind(
        int slotIndex,
        DroneManager.ActiveDrone drone,
        bool isArrived,
        bool isFreeHintActive,
        DateTime nowUtc,
        Action<int> onCardClicked,
        Action<int> onOpenLogClicked)
    {
        _slotIndex = slotIndex;
        ActiveDrone = drone;
        _onCardClicked = onCardClicked;
        _onOpenLogClicked = onOpenLogClicked;

        ResolveFallbackReferences();
        BindListeners();

        if (drone != null)
        {
            IsBusy = true;
            IsReady = isArrived;
            ApplyBusyVisuals(drone, isArrived, nowUtc);
        }
        else
        {
            IsBusy = false;
            IsReady = false;
            ApplyFreeVisuals(slotIndex, isFreeHintActive);
        }
    }

    private void ApplyBusyVisuals(DroneManager.ActiveDrone drone, bool isArrived, DateTime nowUtc)
    {
        string targetName = drone.targetData != null ? drone.targetData.targetName : "Settore";
        int tier = drone.targetData != null ? drone.targetData.tierDistanceLevel : 1;

        if (tierBadgeRoot != null) tierBadgeRoot.SetActive(true);
        if (tierText != null) tierText.text = $"T{tier}";
        if (targetNameText != null) targetNameText.text = targetName;
        if (freeGroup != null) freeGroup.SetActive(false);

        if (isArrived)
        {
            if (stateText != null) stateText.text = "ARRIVATA";
            if (applyStateColors)
            {
                if (cardBackground != null) cardBackground.color = arrivedBgColor;
                if (cardOutline != null) cardOutline.effectColor = arrivedOutlineColor;
                if (stateText != null) stateText.color = arrivedStateColor;
                if (tierBadgeBackground != null) tierBadgeBackground.color = new Color(0.10f, 0.58f, 0.36f, 0.95f);
            }

            if (flightGroup != null) flightGroup.SetActive(false);
            if (readyGroup != null) readyGroup.SetActive(true);
            if (openLogButtonText != null && string.IsNullOrEmpty(openLogButtonText.text))
            {
                openLogButtonText.text = "APRI LOG";
            }
        }
        else if (drone.isPreLaunch)
        {
            if (stateText != null) stateText.text = "FINESTRA";
            if (applyStateColors)
            {
                if (cardBackground != null) cardBackground.color = preLaunchBgColor;
                if (cardOutline != null) cardOutline.effectColor = preLaunchOutlineColor;
                if (stateText != null) stateText.color = preLaunchStateColor;
                if (tierBadgeBackground != null) tierBadgeBackground.color = new Color(0.65f, 0.48f, 0.12f, 0.90f);
            }

            if (flightGroup != null) flightGroup.SetActive(true);
            if (readyGroup != null) readyGroup.SetActive(false);
            SetProgress(0f);
            if (timerText != null) timerText.text = FormatDuration(drone.launchTime - nowUtc);
        }
        else
        {
            if (stateText != null) stateText.text = "IN VIAGGIO";
            if (applyStateColors)
            {
                if (cardBackground != null) cardBackground.color = inFlightBgColor;
                if (cardOutline != null) cardOutline.effectColor = inFlightOutlineColor;
                if (stateText != null) stateText.color = inFlightStateColor;
                if (tierBadgeBackground != null) tierBadgeBackground.color = new Color(0f, 0.45f, 0.68f, 0.92f);
            }

            if (flightGroup != null) flightGroup.SetActive(true);
            if (readyGroup != null) readyGroup.SetActive(false);

            double totalSec = Math.Max(1.0, (drone.returnTime - drone.launchTime).TotalSeconds);
            double elapsedSec = Math.Max(0.0, (nowUtc - drone.launchTime).TotalSeconds);
            SetProgress(Mathf.Clamp01((float)(elapsedSec / totalSec)));

            if (timerText != null) timerText.text = FormatDuration(drone.returnTime - nowUtc);
        }
    }

    private void ApplyFreeVisuals(int slotIndex, bool isHintActive)
    {
        if (stateText != null) stateText.text = "PRONTA";
        if (tierBadgeRoot != null) tierBadgeRoot.SetActive(true);
        if (tierText != null) tierText.text = $"S{slotIndex + 1}";
        if (targetNameText != null) targetNameText.text = $"BAIA {slotIndex + 1:D2}";

        if (applyStateColors)
        {
            if (cardBackground != null)
            {
                cardBackground.color = isHintActive
                    ? new Color(0.08f, 0.22f, 0.34f, 0.96f)
                    : freeBgColor;
            }
            if (cardOutline != null)
            {
                cardOutline.effectColor = isHintActive
                    ? new Color(0.2f, 0.95f, 1f, 0.85f)
                    : freeOutlineColor;
            }
            if (stateText != null) stateText.color = freeStateColor;
            if (tierBadgeBackground != null) tierBadgeBackground.color = new Color(0.18f, 0.28f, 0.38f, 0.75f);
        }

        if (flightGroup != null) flightGroup.SetActive(false);
        if (readyGroup != null) readyGroup.SetActive(false);
        if (freeGroup != null) freeGroup.SetActive(true);
        if (freeHintText != null)
        {
            freeHintText.text = isHintActive ? "Tocca un settore!" : "Scegli settore";
        }
    }

    private void SetProgress(float value01)
    {
        if (progressFillImage != null) progressFillImage.fillAmount = value01;
        if (progressSlider != null) progressSlider.value = value01;
    }

    private void ResolveFallbackReferences()
    {
        if (cardButton == null) cardButton = GetComponent<Button>();
        if (cardBackground == null) cardBackground = GetComponent<Image>();
        if (cardOutline == null) cardOutline = GetComponent<Outline>();
    }

    private void BindListeners()
    {
        if (_listenersBound) return;
        _listenersBound = true;

        if (cardButton != null)
        {
            cardButton.onClick.AddListener(() => _onCardClicked?.Invoke(_slotIndex));
        }

        if (openLogButton != null)
        {
            openLogButton.onClick.AddListener(() => _onOpenLogClicked?.Invoke(_slotIndex));
        }
    }

    private static string FormatDuration(TimeSpan rem)
    {
        if (rem.TotalSeconds <= 0) return "00:00";
        if (rem.TotalHours >= 1) return $"{(int)rem.TotalHours}h {rem.Minutes:D2}m";
        return $"{rem.Minutes:D2}:{rem.Seconds:D2}";
    }
}
