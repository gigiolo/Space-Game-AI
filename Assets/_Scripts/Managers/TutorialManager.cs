// --- File: _Scripts\Managers\TutorialManager.cs ---
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using System.Collections;
using BreakInfinity;

public enum FTUEStep
{
    NotStarted,
    TapEnergy,
    OpenResearch,
    BuyFirstUpgrade,
    CloseResearch,
    HoldOverdrive,
    ExplainLogistics,
    Completed
}

public enum TutorialContext
{
    FirstAsteroid,
    FirstHangar,
    FirstBottleneck,
    FirstPlanet,
    FirstSpaceship,
    FirstTheory,
    FirstInfoButton
}

public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    [Header("--- 1. CANVAS GROUPS (Per Dissolvenze) ---")]
    public CanvasGroup energyButtonCanvasGroup;
    public CanvasGroup topHudCanvasGroup;
    public CanvasGroup researchButtonCanvasGroup;
    public CanvasGroup planetStatusCanvasGroup;
    [FormerlySerializedAs("spaceshipButtonCanvasGroup")]
    public CanvasGroup artifactsButtonCanvasGroup;
    public CanvasGroup hangarButtonCanvasGroup;
    public CanvasGroup shopButtonCanvasGroup;
    public CanvasGroup optionsButtonCanvasGroup;

    [Header("--- 2. PULSE EFFECTS ---")]
    public AttentionPulseEffect energyPulseEffect;
    public AttentionPulseEffect researchPulseEffect;
    public AttentionPulseEffect planetPulseEffect;
    [FormerlySerializedAs("spaceshipPulseEffect")]
    public AttentionPulseEffect artifactsPulseEffect;
    public AttentionPulseEffect hangarPulseEffect;

    [Header("--- 3. BOTTONI (Per rilevare il click) ---")]
    public Button researchMenuButton;
    public Button planetStatusButton;
    [FormerlySerializedAs("spaceshipButton")]
    public Button artifactsButton;
    public Button hangarButton;

    [Header("--- 4. PANNELLI (Per rilevare la chiusura) ---")]
    public GameObject researchPanel;
    public GameObject planetStatusPanel;
    [FormerlySerializedAs("spaceshipPanel")]
    public GameObject artifactsPanel;
    public GameObject hangarPanel;

    [Header("--- ICONE TEMPORANEE ---")]
    public Image energyButtonIcon;
    [Tooltip("L'icona temporanea per la prima fase (es. la fabbrica/emitter)")]
    public Sprite tutorialEmitterIcon;
    [Tooltip("L'icona originale dell'energia a cui tornare dopo il primo click")]
    public Sprite defaultEnergyIcon;

    [Header("--- TESTI FTUE (Core Loop) ---")]
    [TextArea(2, 3)] public string step1_ClickEnergy = "INIZIALIZZAZIONE SISTEMI. TOCCARE IL NUCLEO CENTRALE PER ATTIVARE IL PRIMO EMITTER DI NANOBOT.";
    [TextArea(2, 3)] public string step2_ClickResearch = "PRODUZIONE DI ENERGIA AVVIATA. ACCEDERE AL TERMINALE [RICERCHE] PER POTENZIARE I NANOBOT.";
    [TextArea(2, 3)] public string step3_BuyResearch = "SELEZIONA E ACQUISTA IL PRIMO UPGRADE [EFFICIENZA NANOBOT] PER INCREMENTARE LA RESA.";
    [TextArea(2, 3)] public string step4_CloseResearch = "OTTIMO. CHIUDERE IL TERMINALE RICERCHE PER TORNARE ALLA PLANCIA PRINCIPALE.";
    [TextArea(2, 3)] public string step5_HoldOverdrive = "MECCANICA OVERDRIVE: TIENI PREMUTO IL TASTO CENTRALE PER MOLTIPLICARE IL FLUSSO. RILASCIA PRIMA DEL SURRISCALDAMENTO!";
    [TextArea(2, 3)] public string step6_ExplainLogistics = "SISTEMI DI BORDO SBLOCCATI. IL LIMITE LOGISTICO DETERMINA IL MASSIMO FLUSSO: POTENZIALO PER SOSTENERE LA CRESCITA.";

    [Header("--- TESTI TUTORIAL CONTESTUALI ---")]
    [TextArea(2, 3)] public string context_Asteroid = "AVVISO RADAR: Rilevato frammento di asteroide in orbita! Toccalo prima che si allontani per estrarre risorse e Iridio Puro.";
    [TextArea(2, 3)] public string context_Hangar = "HANGAR SONDE: Da qui puoi assemblare e inviare sonde nello spazio per esplorare settori e recuperare antiche Teorie Fisiche.";
    [TextArea(2, 3)] public string context_Bottleneck = "ALLARME LOGISTICO: La produzione supera la capacità di trasporto! Potenzia la Logistica nel menu Ricerche per evitare dispersioni.";
    [TextArea(2, 3)] public string context_Planet = "NAVIGAZIONE PLANETARIA: Monitora l'Energy Production Value e attiva il Wormhole per trasferirti verso nuovi mondi.";
    [TextArea(2, 3)] public string context_Spaceship = "FLOTTA SPAZIALE: Sistema dismesso.";
    [TextArea(2, 3)] public string context_Theory = "MATRICE DELLE TEORIE: Equipaggia le teorie fisiche scoperte negli slot della matrice per ottenere bonus permanenti.";
    [TextArea(2, 3)] public string context_InfoButtons = "INFO TERMINALE: Tocca l'icona [?] presente nei pannelli per consultare in qualsiasi momento le specifiche tecniche dettagliate.";

    [Header("--- DEBUG / TESTING ---")]
    [Tooltip("Se spuntato, disabilita del tutto il tutorial: sblocca istantaneamente tutta la UI fin dall'avvio e non avvia né il FTUE né le guide contestuali.")]
    public bool disableTutorial = false;

    // Stato runtime
    private FTUEStep _currentStep = FTUEStep.NotStarted;
    public FTUEStep CurrentStep => _currentStep;
    public bool IsFTUEActive => _currentStep != FTUEStep.NotStarted && _currentStep != FTUEStep.Completed;

    private Coroutine _ftueRoutine;
    private AttentionPulseEffect _highlightedSlotPulse;
    private MenuNotificationController _menuNotif;
    private RewardNotificationManager _rewardNotif;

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
        if (disableTutorial || !enabled)
        {
            BypassAndUnlockEverything();
            return;
        }

        bool isAlreadyCompleted = CheckIfAlreadyCompleted();

        if (isAlreadyCompleted)
        {
            BypassAndUnlockEverything();
            return;
        }

        SetupInitialFTUEState();
    }

    private void BypassAndUnlockEverything()
    {
        SetAllUIVisible();
        _currentStep = FTUEStep.Completed;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.IsFirstSession = false;
            GameManager.Instance.IsTutorialCompleted = true;
        }
    }

    private bool CheckIfAlreadyCompleted()
    {
        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.IsTutorialCompleted || !GameManager.Instance.IsFirstSession || GameManager.Instance.EmitterCount > 0)
            {
                return true;
            }
        }

        SaveData save = SaveManager.Load();
        if (save != null)
        {
            if (save.isTutorialCompleted || !save.isFirstSession || save.emitterCount > 0 ||
                (!string.IsNullOrEmpty(save.lifetimeEarnings) && save.lifetimeEarnings != "0"))
            {
                return true;
            }
        }

        return false;
    }

    private void SetupInitialFTUEState()
    {
        // 1. Blocca notifiche automatiche durante il FTUE per evitare distrazioni
        _menuNotif = FindFirstObjectByType<MenuNotificationController>();
        _rewardNotif = FindFirstObjectByType<RewardNotificationManager>();

        if (_menuNotif != null)
        {
            _menuNotif.StopAllCoroutines();
            _menuNotif.enabled = false;
        }
        if (_rewardNotif != null) _rewardNotif.enabled = false;

        if (NotificationManager.Instance != null && NotificationManager.Instance.notificationContainer != null)
        {
            NotificationManager.Instance.notificationContainer.gameObject.SetActive(false);
        }

        // 2. Nascondi gli elementi HUD non ancora sbloccati
        HideCanvasGroup(energyButtonCanvasGroup);
        HideCanvasGroup(topHudCanvasGroup);
        HideCanvasGroup(researchButtonCanvasGroup);
        HideCanvasGroup(planetStatusCanvasGroup);
        HideCanvasGroup(artifactsButtonCanvasGroup);
        HideCanvasGroup(hangarButtonCanvasGroup);
        HideCanvasGroup(shopButtonCanvasGroup);
        HideCanvasGroup(optionsButtonCanvasGroup);

        // 3. Imposta l'icona iniziale del generatore sul tasto centrale
        if (energyButtonIcon != null && tutorialEmitterIcon != null)
        {
            energyButtonIcon.sprite = tutorialEmitterIcon;
        }
    }

    /// <summary>
    /// Chiamato da IntroSequenceController al termine della sequenza iniziale cinetica.
    /// </summary>
    public void StartTutorialSequence()
    {
        if (disableTutorial || !enabled || _currentStep == FTUEStep.Completed)
        {
            BypassAndUnlockEverything();
            return;
        }
        if (_ftueRoutine != null) StopCoroutine(_ftueRoutine);
        _ftueRoutine = StartCoroutine(FTUERoutine());
    }

    private IEnumerator FTUERoutine()
    {
        // ==========================================
        // PASSO 1: PRIMO TOCCO ENERGIA (CREA 1° EMITTER)
        // ==========================================
        _currentStep = FTUEStep.TapEnergy;

        if (ShipTerminalController.Instance != null)
            ShipTerminalController.Instance.ShowLog(step1_ClickEnergy, LogCategory.Tutorial, true);

        yield return StartCoroutine(WaitForLogToFinishTyping());

        // Riveliamo il solo pulsante centrale
        yield return StartCoroutine(FadeCanvasGroup(energyButtonCanvasGroup, 0f, 1f, 0.8f));
        if (energyPulseEffect != null) energyPulseEffect.SetActive(true);

        bool tapped = false;
        void HandleInput() { tapped = true; }
        if (GameManager.Instance != null) GameManager.Instance.OnFirstInput += HandleInput;

        yield return new WaitUntil(() => tapped || (GameManager.Instance != null && GameManager.Instance.EmitterCount > 0));

        if (GameManager.Instance != null) GameManager.Instance.OnFirstInput -= HandleInput;
        if (energyPulseEffect != null) energyPulseEffect.SetActive(false);

        // Ripristina icona standard
        if (energyButtonIcon != null && defaultEnergyIcon != null)
        {
            energyButtonIcon.sprite = defaultEnergyIcon;
        }

        // Assicura che il primo emitter sia stato assegnato
        if (GameManager.Instance != null && GameManager.Instance.EmitterCount == 0)
        {
            GameManager.Instance.AddInstantEmitters(1);
        }

        // Riveliamo Top HUD (Score, Income, Emitters)
        yield return StartCoroutine(FadeCanvasGroup(topHudCanvasGroup, 0f, 1f, 0.6f));
        yield return new WaitForSeconds(0.4f);

        // ==========================================
        // PASSO 2: APERTURA MENU RICERCHE
        // ==========================================
        _currentStep = FTUEStep.OpenResearch;

        if (ShipTerminalController.Instance != null)
            ShipTerminalController.Instance.ShowLog(step2_ClickResearch, LogCategory.Tutorial, true);

        yield return StartCoroutine(WaitForLogToFinishTyping());

        yield return StartCoroutine(FadeCanvasGroup(researchButtonCanvasGroup, 0f, 1f, 0.6f));
        if (researchPulseEffect != null) researchPulseEffect.SetActive(true);

        yield return new WaitUntil(() => researchPanel != null && researchPanel.activeInHierarchy);

        if (researchPulseEffect != null) researchPulseEffect.SetActive(false);
        yield return new WaitForSeconds(0.3f);

        // ==========================================
        // PASSO 3: ACQUISTO EFFETTIVO 1° UPGRADE
        // ==========================================
        _currentStep = FTUEStep.BuyFirstUpgrade;

        if (ShipTerminalController.Instance != null)
            ShipTerminalController.Instance.ShowLog(step3_BuyResearch, LogCategory.Tutorial, true);

        // Evidenziamo il tasto di acquisto del primo slot se presente
        HighlightFirstResearchSlot(true);

        bool researchPurchased = false;
        void HandleResearchBuy(ResearchItem item) { researchPurchased = true; }

        if (ResearchManager.Instance != null)
        {
            ResearchManager.Instance.OnResearchPurchased += HandleResearchBuy;
            // Se il giocatore ha già comprato un livello
            if (ResearchManager.Instance.allResearches != null && ResearchManager.Instance.allResearches.Count > 0 && ResearchManager.Instance.allResearches[0].currentLevel > 0)
            {
                researchPurchased = true;
            }
        }

        yield return new WaitUntil(() => researchPurchased);

        if (ResearchManager.Instance != null)
            ResearchManager.Instance.OnResearchPurchased -= HandleResearchBuy;

        HighlightFirstResearchSlot(false);
        yield return new WaitForSeconds(0.4f);

        // ==========================================
        // PASSO 4: CHIUSURA MENU RICERCHE
        // ==========================================
        _currentStep = FTUEStep.CloseResearch;

        if (ShipTerminalController.Instance != null)
            ShipTerminalController.Instance.ShowLog(step4_CloseResearch, LogCategory.Tutorial, true);

        yield return new WaitUntil(() => researchPanel == null || !researchPanel.activeInHierarchy);
        yield return new WaitForSeconds(0.4f);

        // ==========================================
        // PASSO 5: MECCANICA OVERDRIVE & CALORE (HOLD)
        // ==========================================
        _currentStep = FTUEStep.HoldOverdrive;

        if (ShipTerminalController.Instance != null)
            ShipTerminalController.Instance.ShowLog(step5_HoldOverdrive, LogCategory.Tutorial, true);

        if (energyPulseEffect != null) energyPulseEffect.SetActive(true);

        // Attendiamo che il giocatore sperimenti l'overdrive del tasto centrale
        bool holdSuccess = false;
        float holdDuration = 0f;

        while (!holdSuccess)
        {
            if (GameManager.Instance != null)
            {
                bool isPressing = GameManager.Instance.CurrentEnergyButtonState == GameManager.EnergyButtonState.RampingUp ||
                                  GameManager.Instance.CurrentEnergyButtonState == GameManager.EnergyButtonState.HoldingMax;

                if (isPressing)
                {
                    holdDuration += Time.deltaTime;
                    if (energyPulseEffect != null && energyPulseEffect.isActiveAndEnabled)
                        energyPulseEffect.SetActive(false);

                    if (holdDuration >= 1.5f || GameManager.Instance.CurrentEnergyMultiplier > 1.05f)
                    {
                        holdSuccess = true;
                    }
                }
                else
                {
                    holdDuration = 0f;
                }
            }
            yield return null;
        }

        if (energyPulseEffect != null) energyPulseEffect.SetActive(false);
        yield return new WaitForSeconds(0.5f);

        // ==========================================
        // PASSO 6: SPIEGAZIONE LOGISTICA & SBLOCCO TOTALE
        // ==========================================
        _currentStep = FTUEStep.ExplainLogistics;

        if (ShipTerminalController.Instance != null)
            ShipTerminalController.Instance.ShowLog(step6_ExplainLogistics, LogCategory.Tutorial, true);

        // Riveliamo tutti i restanti pulsanti della dashboard
        StartCoroutine(FadeCanvasGroup(planetStatusCanvasGroup, 0f, 1f, 0.8f));
        StartCoroutine(FadeCanvasGroup(artifactsButtonCanvasGroup, 0f, 1f, 0.8f));
        StartCoroutine(FadeCanvasGroup(hangarButtonCanvasGroup, 0f, 1f, 0.8f));
        StartCoroutine(FadeCanvasGroup(shopButtonCanvasGroup, 0f, 1f, 0.8f));
        StartCoroutine(FadeCanvasGroup(optionsButtonCanvasGroup, 0f, 1f, 0.8f));

        yield return new WaitForSeconds(4.5f);

        if (ShipTerminalController.Instance != null)
            ShipTerminalController.Instance.CloseTerminal();

        // ==========================================
        // COMPLETAMENTO FTUE & RIPRISTINO SISTEMI
        // ==========================================
        CompleteFTUE();
    }

    private void CompleteFTUE()
    {
        _currentStep = FTUEStep.Completed;
        SetAllUIVisible();

        // Ripristino notifiche e sistemi in background
        if (NotificationManager.Instance != null && NotificationManager.Instance.notificationContainer != null)
        {
            NotificationManager.Instance.notificationContainer.gameObject.SetActive(true);
        }

        if (_menuNotif != null)
        {
            _menuNotif.enabled = true;
            _menuNotif.StartCoroutine("CheckRoutine");
        }

        if (_rewardNotif != null) _rewardNotif.enabled = true;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.IsTutorialCompleted = true;
            GameManager.Instance.IsIntroCompleted = true;
            GameManager.Instance.IsFirstSession = false;
            GameManager.Instance.SaveGame();
        }

        Debug.Log("<color=green>[TutorialManager] FTUE Core Loop completato con successo!</color>");
    }

    private void HighlightFirstResearchSlot(bool highlight)
    {
        if (ResearchManager.Instance == null) return;
        var firstSlot = ResearchManager.Instance.GetFirstActiveSlot();
        if (firstSlot == null || firstSlot.buyButton == null) return;

        if (highlight)
        {
            _highlightedSlotPulse = firstSlot.buyButton.GetComponent<AttentionPulseEffect>();
            if (_highlightedSlotPulse == null)
            {
                _highlightedSlotPulse = firstSlot.buyButton.gameObject.AddComponent<AttentionPulseEffect>();
            }
            _highlightedSlotPulse.SetActive(true);
        }
        else
        {
            if (_highlightedSlotPulse != null)
            {
                _highlightedSlotPulse.SetActive(false);
                _highlightedSlotPulse = null;
            }
        }
    }

    // ==========================================
    // SISTEMA TUTORIAL CONTESTUALI (DISACCOPPIATO)
    // ==========================================

    public void NotifyAsteroidSpawned()
    {
        if (!CanTriggerContextual()) return;
        if (GameManager.Instance.TutContextAsteroid) return;

        GameManager.Instance.TutContextAsteroid = true;
        GameManager.Instance.SaveGame();

        TriggerContextualMessage(context_Asteroid);
    }

    public void NotifyHangarOpened()
    {
        if (!CanTriggerContextual()) return;
        if (GameManager.Instance.TutContextHangar) return;

        GameManager.Instance.TutContextHangar = true;
        GameManager.Instance.SaveGame();

        TriggerContextualMessage(context_Hangar);
    }

    public void NotifyBottleneckReached()
    {
        if (!CanTriggerContextual()) return;
        if (GameManager.Instance.TutContextBottleneck) return;

        GameManager.Instance.TutContextBottleneck = true;
        GameManager.Instance.SaveGame();

        TriggerContextualMessage(context_Bottleneck);
    }

    public void NotifyPlanetOpened()
    {
        if (!CanTriggerContextual()) return;
        if (GameManager.Instance.TutContextPlanet) return;

        GameManager.Instance.TutContextPlanet = true;
        GameManager.Instance.SaveGame();

        TriggerContextualMessage(context_Planet);
    }

    public void NotifySpaceshipOpened()
    {
        // Flotta navi dismessa con l'introduzione del Wormhole diretto.
    }

    public void NotifyTheoryDiscovered()
    {
        if (!CanTriggerContextual()) return;
        if (GameManager.Instance.TutContextTheory) return;

        GameManager.Instance.TutContextTheory = true;
        GameManager.Instance.SaveGame();

        TriggerContextualMessage(context_Theory);
    }

    public void NotifyInfoButtonUsed()
    {
        if (!CanTriggerContextual()) return;
        if (GameManager.Instance.TutContextInfoButtons) return;

        GameManager.Instance.TutContextInfoButtons = true;
        GameManager.Instance.SaveGame();

        TriggerContextualMessage(context_InfoButtons);
    }

    private bool CanTriggerContextual()
    {
        if (disableTutorial || !enabled) return false;
        if (GameManager.Instance == null) return false;
        if (!GameManager.Instance.AreTutorialHintsEnabled) return false;
        if (!GameManager.Instance.IsTutorialCompleted || _currentStep != FTUEStep.Completed) return false;
        return true;
    }

    private void TriggerContextualMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        if (ShipTerminalController.Instance != null)
        {
            ShipTerminalController.Instance.ShowLog(message, LogCategory.Tutorial, false);
        }
    }

    // ==========================================
    // IMPOSTAZIONI & OPZIONI
    // ==========================================

    public void SetHintsEnabled(bool enabled)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AreTutorialHintsEnabled = enabled;
            GameManager.Instance.SaveGame();
        }
    }

    public void ResetContextualTutorials()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.TutContextAsteroid = false;
            GameManager.Instance.TutContextHangar = false;
            GameManager.Instance.TutContextBottleneck = false;
            GameManager.Instance.TutContextPlanet = false;
            GameManager.Instance.TutContextTheory = false;
            GameManager.Instance.TutContextInfoButtons = false;
            GameManager.Instance.SaveGame();
        }
        Debug.Log("<color=cyan>[TutorialManager] Guide contestuali ripristinate!</color>");
    }

    // ==========================================
    // UTILITY GRAFICHE
    // ==========================================

    private IEnumerator WaitForLogToFinishTyping()
    {
        yield return new WaitForSeconds(0.2f);

        if (ShipTerminalController.Instance != null && ShipTerminalController.Instance.terminalText != null)
        {
            yield return new WaitUntil(() =>
                ShipTerminalController.Instance.terminalText.maxVisibleCharacters >=
                ShipTerminalController.Instance.terminalText.text.Length - 1
            );
        }

        yield return new WaitForSeconds(0.3f);
    }

    private void HideCanvasGroup(CanvasGroup cg)
    {
        if (cg != null)
        {
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
        }
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup cg, float start, float end, float duration)
    {
        if (cg == null) yield break;
        if (end > 0f) cg.blocksRaycasts = true;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            cg.alpha = Mathf.Lerp(start, end, timer / duration);
            yield return null;
        }
        cg.alpha = end;
        if (end == 0f) cg.blocksRaycasts = false;
    }

    public void SetAllUIVisible()
    {
        SetVisible(energyButtonCanvasGroup);
        SetVisible(topHudCanvasGroup);
        SetVisible(researchButtonCanvasGroup);
        SetVisible(planetStatusCanvasGroup);
        SetVisible(artifactsButtonCanvasGroup);
        SetVisible(hangarButtonCanvasGroup);
        SetVisible(shopButtonCanvasGroup);
        SetVisible(optionsButtonCanvasGroup);

        if (energyButtonIcon != null && defaultEnergyIcon != null)
        {
            energyButtonIcon.sprite = defaultEnergyIcon;
        }
    }

    private void SetVisible(CanvasGroup cg)
    {
        if (cg != null)
        {
            cg.alpha = 1f;
            cg.blocksRaycasts = true;
        }
    }
}
