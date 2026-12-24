// --- File: _Scripts\MenuNotificationController.cs ---
using UnityEngine;
using UnityEngine.Serialization;
using BreakInfinity;
using System.Collections;

public class MenuNotificationController : MonoBehaviour
{
    [Header("Riferimenti Bottoni")]
    [Tooltip("Trascina qui l'oggetto con lo script AttentionPulseEffect del bottone Ricerca.")]
    public AttentionPulseEffect researchButtonEffect;

    [FormerlySerializedAs("spaceshipButtonEffect")]
    [Tooltip("Trascina qui l'oggetto con lo script AttentionPulseEffect del bottone Artefatti / Teorie.")]
    public AttentionPulseEffect artifactsButtonEffect;

    [Tooltip("Trascina qui l'oggetto con lo script AttentionPulseEffect del bottone Planet Status (in alto a sinistra).")]
    public AttentionPulseEffect planetButtonEffect; 

    [Tooltip("Trascina qui l'oggetto con lo script AttentionPulseEffect del bottone Hangar.")]
    public AttentionPulseEffect hangarButtonEffect; // <--- NUOVO

    [Header("Notification Dots (Alternativa al Pulse)")]
    [Tooltip("Se assegnato, il bottone Ricerca usa il pallino di notifica e disattiva il vecchio pulse.")]
    public NotificationDotEffect researchNotificationDot;

    [Tooltip("Se assegnato, il bottone Artefatti / Teorie usa il pallino di notifica e disattiva il vecchio pulse.")]
    public NotificationDotEffect artifactsNotificationDot;

    [Tooltip("Se assegnato, il bottone Hangar / Mappa 3D usa il pallino di notifica e disattiva il vecchio pulse.")]
    public NotificationDotEffect hangarNotificationDot;

    [Header("Riferimenti UI per Stop")]
    [Tooltip("Trascina qui il pannello del PlanetStatusPopup. Se è aperto, smettiamo di pulsare.")]
    public GameObject planetPopupPanel; 

    [Header("Configurazione Controllo")]
    [Tooltip("Ogni quanti secondi controllare se ci sono notifiche (per performance).")]
    public float checkInterval = 1.0f;

    private PlanetStatusButtonController _planetStatusController;
    private bool _hasCachedPlanetController = false;

    private void Start()
    {
        // Avvia il loop di controllo
        StartCoroutine(CheckRoutine());
    }

    private IEnumerator CheckRoutine()
    {
        WaitForSeconds wait = new WaitForSeconds(checkInterval);

        while (true)
        {
            CheckResearchAvailability();
            CheckArtifactsAvailability();
            CheckPlanetAvailability(); 
            CheckHangarAvailability(); // <--- NUOVO
            yield return wait;
        }
    }

    private void SetButtonNotification(NotificationDotEffect dot, AttentionPulseEffect pulse, bool active)
    {
        if (dot != null)
        {
            dot.SetActive(active);
            if (pulse != null)
            {
                pulse.SetActive(false);
            }
            return;
        }

        if (pulse != null)
        {
            pulse.SetActive(active);
        }
    }

    // --- LOGICA RICERCA ---
    private void CheckResearchAvailability()
    {
        if ((researchNotificationDot == null && researchButtonEffect == null) || ResearchManager.Instance == null || GameManager.Instance == null) return;

        if (ResearchManager.Instance.menuPanel != null && ResearchManager.Instance.menuPanel.activeSelf)
        {
            SetButtonNotification(researchNotificationDot, researchButtonEffect, false);
            return;
        }

        bool canAffordAny = false;
        BigDouble currentEnergy = GameManager.Instance.CurrentEnergy;

        foreach (var item in ResearchManager.Instance.allResearches)
        {
            if (!item.IsMaxed() && currentEnergy >= item.GetCost())
            {
                canAffordAny = true;
                break; 
            }
        }

        SetButtonNotification(researchNotificationDot, researchButtonEffect, canAffordAny);
    }

    // --- LOGICA ARTEFATTI / TEORIE ---
    private void CheckArtifactsAvailability()
    {
        if ((artifactsNotificationDot == null && artifactsButtonEffect == null) || DroneManager.Instance == null || GameManager.Instance == null) return;

        if (ArtifactsMenuUI.Instance != null && ArtifactsMenuUI.Instance.IsMenuOpen)
        {
            SetButtonNotification(artifactsNotificationDot, artifactsButtonEffect, false);
            return;
        }

        bool hasArtifactsAction = false;
        var allTheories = DroneManager.Instance.allTheories;
        var theoryDb = DroneManager.Instance.theoryDatabase;
        var activeTheoryIDs = DroneManager.Instance.activeTheoryIDs;
        bool hasFreeMatrixSlot = activeTheoryIDs != null && activeTheoryIDs.Count < DroneManager.Instance.GetMaxActiveTheories();

        if (allTheories != null && theoryDb != null)
        {
            BigDouble currentIridium = GameManager.Instance.PureIridium;

            for (int i = 0; i < allTheories.Count; i++)
            {
                var theory = allTheories[i];
                if (theory == null || !theoryDb.TryGetValue(theory.id, out var state)) continue;

                // 1. Teorizzabile o potenziabile (dati sufficienti + Iridio Puro sufficiente)
                if (state.level < PhysicalTheorySO.MAX_LEVEL)
                {
                    int requiredData = theory.GetDataRequiredForLevel(state.level);
                    BigDouble requiredIridium = theory.GetIridiumCostForLevel(state.level);
                    if (state.accumulatedData >= requiredData && currentIridium >= requiredIridium)
                    {
                        hasArtifactsAction = true;
                        break;
                    }
                }
                // 2. Al livello massimo con dati convertibili in Iridio Puro
                else if (state.accumulatedData > 0)
                {
                    hasArtifactsAction = true;
                    break;
                }

                // 3. Teoria già sbloccata ma non equipaggiata con almeno uno slot libero nella Matrice
                if (state.level > 0 && hasFreeMatrixSlot && activeTheoryIDs != null && !activeTheoryIDs.Contains(theory.id))
                {
                    hasArtifactsAction = true;
                    break;
                }
            }
        }

        SetButtonNotification(artifactsNotificationDot, artifactsButtonEffect, hasArtifactsAction);
    }

    // --- LOGICA PIANETA ---
    private void CheckPlanetAvailability()
    {
        if (planetButtonEffect == null || PlanetManager.Instance == null) return;

        if (!_hasCachedPlanetController)
        {
            _planetStatusController = planetButtonEffect.GetComponent<PlanetStatusButtonController>();
            _hasCachedPlanetController = true;
        }

        // Se il bottone Planet Status usa già l'animazione dedicata del vortice a due livelli
        // con soppressione del lampeggio attiva, manteniamo l'icona frontale statica senza inversioni di colore.
        if (_planetStatusController != null && _planetStatusController.SuppressButtonFlashWhenReady)
        {
            planetButtonEffect.SetActive(false);
            return;
        }

        if (planetPopupPanel != null && planetPopupPanel.activeSelf)
        {
            planetButtonEffect.SetActive(false);
            return;
        }

        if (InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit)
        {
            planetButtonEffect.SetActive(false);
            return;
        }

        bool isReadyForWormhole = PlanetManager.Instance.IsPreparationComplete();
        planetButtonEffect.SetActive(isReadyForWormhole);
    }

    // --- LOGICA MAPPA 3D / SONDE ---
    private void CheckHangarAvailability()
    {
        // Se manca il riferimento o il manager, usciamo
        if ((hangarNotificationDot == null && hangarButtonEffect == null) || DroneManager.Instance == null) return;

        // Se la Mappa 3D (o l'eventuale pannello legacy) è già aperta, spegni l'effetto
        bool isMapOpen = (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen)
                      || (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsInHoloMapMode)
                      || (HangarUI.Instance != null && HangarUI.Instance.IsMenuOpen);

        if (isMapOpen)
        {
            SetButtonNotification(hangarNotificationDot, hangarButtonEffect, false);
            return;
        }

        bool hasCompletedDrones = false;

        // Controlliamo se c'è almeno un drone con la missione completata (pronto per essere letto)
        foreach (var drone in DroneManager.Instance.activeDrones)
        {
            if (drone != null && drone.isCompleted)
            {
                hasCompletedDrones = true;
                break;
            }
        }

        // Accende o spegne l'effetto in base al risultato
        SetButtonNotification(hangarNotificationDot, hangarButtonEffect, hasCompletedDrones);
    }
}