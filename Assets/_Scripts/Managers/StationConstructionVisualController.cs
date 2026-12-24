using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controller visivo 3D per la costruzione e l'upgrade progressivo delle strutture spaziali.
/// Implementa la sequenza richiesta:
/// 1. Al click di acquisto, l'elemento comprato compare SUBITO nello spazio attorno al pianeta,
///    ma in veste di OLOGRAMMA (azzurro/ciano e semitrasparente).
/// 2. Durante il tempo del cantiere, avviene la dissolvenza progressiva dall'ologramma ciano
///    verso la solida texture grigio scuro standard della stazione spaziale.
/// 3. In caso di upgrade da uno stadio precedente (es. Livello 1 -> Livello 2), il nuovo ologramma
///    si sovrappone visivamente al vecchio stadio, e il vecchio stadio sfuma gradualmente fino a scomparire.
/// 4. Al termine del cantiere, la struttura è solida al 100% e le luci/sistemi si accendono.
/// </summary>
public class StationConstructionVisualController : MonoBehaviour
{
    public static StationConstructionVisualController Instance { get; private set; }

    [Header("Impostazioni Ologramma & Dissolvenza")]
    [Tooltip("Colore azzurro/ciano dell'ologramma iniziale (compare subito al click di acquisto)")]
    [ColorUsage(true, true)]
    public Color hologramColor = new Color(0.0f, 0.85f, 1.0f, 1.0f); // Neon Ciano Olografico

    [Tooltip("Se attivo, applica dithering di trasparenza sull'ologramma iniziale usando hologramStartAlpha; disattivo = ologramma nitido a pixel pieni")]
    public bool useDitheredHologramAlpha = false;

    [Range(0.2f, 1.0f)]
    [Tooltip("Opacità iniziale dell'ologramma all'acquisto (usato solo se useDitheredHologramAlpha è attivo)")]
    public float hologramStartAlpha = 1.0f;

    [Range(0.1f, 0.8f)]
    [Tooltip("Punto di avanzamento cantiere (0..1) in cui l'eventuale vecchio stadio inizia a svanire in dissolvenza (default 0.35 = 35%)")]
    public float prevStageFadeStartFraction = 0.35f;

    [Tooltip("Intensità del bagliore d'accento opzionale durante la transizione (0 per dissolvenza pura e trasparente)")]
    public float fadeGlowIntensity = 0.0f;

    [Tooltip("Colore del bagliore d'accento opzionale")]
    [ColorUsage(true, true)]
    public Color fadeGlowColor = new Color(0f, 0.85f, 1.0f, 1.0f);

    [Header("Accensione Luci al Completamento")]
    [Tooltip("Durata in secondi dell'animazione di accensione progressiva delle luci al termine della costruzione")]
    public float lightPowerUpDuration = 0.8f;

    [Header("Audio SFX Opzionali")]
    public AudioClip constructionStartSFX;
    public AudioClip constructionCompleteSFX;

    [Header("Testing & Debug Tools")]
    [Tooltip("Tasto da premere in Play Mode per avviare istantaneamente una costruzione di test")]
    public KeyCode debugTriggerKey = KeyCode.T;

    [Tooltip("Pezzo da testare (es. 'orbital_ring', 'probe_dock', 'mod_logistics')")]
    public string debugPieceId = "orbital_ring";

    [Tooltip("Livello di destinazione da testare (es. 2 = transizione da Livello 1 a Livello 2)")]
    [Range(1, 64)]
    public int debugTargetLevel = 2;

    [Tooltip("Durata in secondi del test rapido")]
    public float debugTestDurationSeconds = 10f;

    [Header("Anteprima Slider in Tempo Reale")]
    [Tooltip("Spunta per forzare la dissolvenza di anteprima tramite lo slider sottostante (anche in Editor)")]
    public bool previewInInspector = false;

    [Range(0f, 1f)]
    [Tooltip("Trascina questo slider per simulare la transizione (0.0 = compare ologramma ciano semitrasparente, 1.0 = solido grigio scuro con luci accese)")]
    public float previewSlider = 0.5f;

    private MaterialPropertyBlock _mpb;

    private class ConstructionVisualPair
    {
        public string pieceId;
        public int targetLevel = 1;
        public GameObject targetModel;
        public GameObject prevModel;
        public bool isOverlayUpgradeOnSameModel;
        public bool isSphereUpgradePreview;
        public GameObject sphereUpgradeHoloShell;
        public Renderer sphereUpgradeHoloRenderer;
        public List<Renderer> targetRenderers = new List<Renderer>();
        public List<Renderer> prevRenderers = new List<Renderer>();
        public List<Light> targetLights = new List<Light>();
        public List<Light> prevLights = new List<Light>();
        public List<float> targetLightOriginalIntensities = new List<float>();
        public List<float> prevLightOriginalIntensities = new List<float>();
    }

    private Dictionary<string, ConstructionVisualPair> _activePairs = new Dictionary<string, ConstructionVisualPair>();
    private Dictionary<string, Coroutine> _runningPowerUpCoroutines = new Dictionary<string, Coroutine>();
    private Material _runtimeSphereHoloPreviewMaterial;

    private static readonly int PropFadeAlpha = Shader.PropertyToID("_FadeAlpha");
    private static readonly int PropHologramBlend = Shader.PropertyToID("_HologramBlend");
    private static readonly int PropHologramColor = Shader.PropertyToID("_HologramColor");
    private static readonly int PropFadeGlowIntensity = Shader.PropertyToID("_FadeGlowIntensity");
    private static readonly int PropFadeGlowColor = Shader.PropertyToID("_FadeGlowColor");
    private static readonly int PropPowerProgress = Shader.PropertyToID("_PowerProgress");

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

        _mpb = new MaterialPropertyBlock();
    }

    private bool _isSubscribedToStationManager = false;

    private void OnEnable()
    {
        EnsureSubscribedToStationManager();
    }

    private void Start()
    {
        EnsureSubscribedToStationManager();
    }

    private void OnDisable()
    {
        UnsubscribeFromStationManager();
    }

    private void OnDestroy()
    {
        UnsubscribeFromStationManager();

        StopAllCoroutines();
        _runningPowerUpCoroutines.Clear();

        foreach (var kvp in _activePairs)
        {
            if (kvp.Value != null && kvp.Value.sphereUpgradeHoloShell != null)
            {
                DestroyObjectSafe(kvp.Value.sphereUpgradeHoloShell);
            }
        }
        _activePairs.Clear();

        if (_runtimeSphereHoloPreviewMaterial != null)
        {
            DestroyObjectSafe(_runtimeSphereHoloPreviewMaterial);
            _runtimeSphereHoloPreviewMaterial = null;
        }

        if (Instance == this) Instance = null;
    }

    private void EnsureSubscribedToStationManager()
    {
        if (_isSubscribedToStationManager) return;
        OrbitalStationManager mgr = OrbitalStationManager.Instance;
        if (mgr == null) return;

        mgr.OnConstructionStarted -= HandleConstructionStarted;
        mgr.OnConstructionStarted += HandleConstructionStarted;
        mgr.OnConstructionCompleted -= HandleConstructionCompleted;
        mgr.OnConstructionCompleted += HandleConstructionCompleted;
        _isSubscribedToStationManager = true;
    }

    private void UnsubscribeFromStationManager()
    {
        if (!_isSubscribedToStationManager) return;
        OrbitalStationManager mgr = FindFirstObjectByType<OrbitalStationManager>();
        if (mgr != null)
        {
            mgr.OnConstructionStarted -= HandleConstructionStarted;
            mgr.OnConstructionCompleted -= HandleConstructionCompleted;
        }
        _isSubscribedToStationManager = false;
    }

    private void HandleConstructionStarted(StationConstructionJob job)
    {
        if (job == null) return;
        PrepareVisualsForJob(job);

        if (AudioManager.Instance != null && constructionStartSFX != null)
        {
            AudioManager.Instance.PlaySFX(constructionStartSFX, AudioManager.SFXCategory.StationConstruction, 0.8f);
        }
    }

    private void HandleConstructionCompleted(StationPieceItem piece)
    {
        if (piece == null) return;

        if (AudioManager.Instance != null && constructionCompleteSFX != null)
        {
            AudioManager.Instance.PlaySFX(constructionCompleteSFX, AudioManager.SFXCategory.StationConstruction, 1.0f);
        }

        if (_activePairs.TryGetValue(piece.id, out var pair) && pair != null && pair.targetModel != null)
        {
            // Interrompe eventuale coroutine precedente su questo pezzo
            if (_runningPowerUpCoroutines.TryGetValue(piece.id, out var oldCoro) && oldCoro != null)
            {
                StopCoroutine(oldCoro);
            }

            if (pair.isSphereUpgradePreview)
            {
                var coro = StartCoroutine(AnimateSphereUpgradeFadeOut(pair, piece.id));
                _runningPowerUpCoroutines[piece.id] = coro;
            }
            else
            {
                // Avvia la transizione di accensione luci
                var coro = StartCoroutine(AnimateLightPowerUp(pair, piece.id));
                _runningPowerUpCoroutines[piece.id] = coro;
            }
        }
        else
        {
            ResetVisualsForPiece(piece.id);
        }
    }

    /// <summary>
    /// Coroutine che anima l'accensione progressiva delle luci al termine dei lavori.
    /// </summary>
    private IEnumerator AnimateLightPowerUp(ConstructionVisualPair pair, string pieceId)
    {
        if (pair == null || pair.targetModel == null)
        {
            ResetVisualsForPiece(pieceId);
            yield break;
        }

        // Il vecchio stadio (se presente) viene disattivato definitivamente
        if (pair.prevModel != null)
        {
            pair.prevModel.SetActive(false);
        }

        pair.targetModel.SetActive(true);

        float elapsed = 0f;
        float dur = Mathf.Max(0.1f, lightPowerUpDuration);

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float power = Mathf.SmoothStep(0f, 1f, t);

            if (pair.targetModel != null && pair.targetRenderers.Count > 0)
            {
                // Totalmente solido (alpha=1, no ologramma) con accensione luci
                ApplyVisualsToRenderers(pair.targetRenderers, alpha: 1.0f, hologramBlend: 0.0f, powerProgress: power);
                UpdateLights(pair.targetLights, pair.targetLightOriginalIntensities, alpha: 1.0f, power: power);
            }

            yield return null;
        }

        _runningPowerUpCoroutines.Remove(pieceId);
        ResetVisualsForPiece(pieceId);
    }

    private IEnumerator AnimateSphereUpgradeFadeOut(ConstructionVisualPair pair, string pieceId)
    {
        if (pieceId == "mod_astrolabe")
        {
            TheoryAstrolabeController astrolabe = FindFirstObjectByType<TheoryAstrolabeController>(FindObjectsInactive.Include);
            if (astrolabe != null)
            {
                astrolabe.ClearUpgradePreviewRing();
            }
        }

        if (pair == null || pair.sphereUpgradeHoloShell == null || pair.sphereUpgradeHoloRenderer == null)
        {
            _runningPowerUpCoroutines.Remove(pieceId);
            ResetVisualsForPiece(pieceId);
            yield break;
        }

        float elapsed = 0f;
        float dur = Mathf.Clamp(lightPowerUpDuration * 0.5f, 0.25f, 0.55f);

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float fade = Mathf.SmoothStep(1f, 0f, t);

            if (pair.sphereUpgradeHoloShell != null)
            {
                UpdateSphereUpgradeHoloShellVisuals(pair, pair.targetLevel, progress01: 1f, alphaMultiplier: fade);
            }
            yield return null;
        }

        _runningPowerUpCoroutines.Remove(pieceId);
        ResetVisualsForPiece(pieceId);
    }

    /// <summary>
    /// Riproduce la comparsa olografica e l'accensione luci per uno sblocco guidato
    /// (es. comparsa del Super Condensatore Liv. 1 al termine del primo flusso particellare),
    /// replicando fedelmente la sequenza visiva dell'acquisto da menu.
    /// </summary>
    public void PlayTutorialRevealAnimation(string pieceId, float holoDuration = 0.85f)
    {
        if (string.IsNullOrEmpty(pieceId)) return;

        if (_runningPowerUpCoroutines.TryGetValue(pieceId, out var oldCoro) && oldCoro != null)
        {
            StopCoroutine(oldCoro);
            _runningPowerUpCoroutines.Remove(pieceId);
        }

        var tempJob = new StationConstructionJob
        {
            pieceId = pieceId,
            targetLevel = 1,
            startTimestampUTC = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            startTimestampMsUTC = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            durationSeconds = Mathf.Max(0.2f, holoDuration)
        };

        PrepareVisualsForJob(tempJob);

        if (AudioManager.Instance != null && constructionStartSFX != null)
        {
            AudioManager.Instance.PlaySFX(constructionStartSFX, AudioManager.SFXCategory.StationConstruction, 0.8f);
        }

        if (_activePairs.TryGetValue(pieceId, out var pair) && pair != null && pair.targetModel != null)
        {
            var coro = StartCoroutine(AnimateTutorialRevealRoutine(pair, pieceId, Mathf.Max(0.2f, holoDuration)));
            _runningPowerUpCoroutines[pieceId] = coro;
        }
        else
        {
            ResetVisualsForPiece(pieceId);
        }
    }

    private IEnumerator AnimateTutorialRevealRoutine(ConstructionVisualPair pair, string pieceId, float holoDuration)
    {
        if (pair == null || pair.targetModel == null)
        {
            _runningPowerUpCoroutines.Remove(pieceId);
            ResetVisualsForPiece(pieceId);
            yield break;
        }

        pair.targetModel.SetActive(true);
        float startAlpha = !useDitheredHologramAlpha ? 1.0f : hologramStartAlpha;
        float elapsed = 0f;

        while (elapsed < holoDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / holoDuration);
            float alpha = Mathf.Lerp(startAlpha, 1.0f, t);
            float holoBlend = 1.0f - Mathf.SmoothStep(0f, 1f, t);

            if (pair.targetRenderers.Count > 0)
            {
                ApplyVisualsToRenderers(pair.targetRenderers, alpha: alpha, hologramBlend: holoBlend, powerProgress: 0f);
                UpdateLights(pair.targetLights, pair.targetLightOriginalIntensities, alpha: alpha, power: 0f);
            }

            yield return null;
        }

        if (AudioManager.Instance != null && constructionCompleteSFX != null)
        {
            AudioManager.Instance.PlaySFX(constructionCompleteSFX, AudioManager.SFXCategory.StationConstruction, 1.0f);
        }

        yield return StartCoroutine(AnimateLightPowerUp(pair, pieceId));
    }

    private void Update()
    {
        if (Input.GetKeyDown(debugTriggerKey))
        {
            StartDebugTestConstruction();
        }

        if (previewInInspector)
        {
            ApplyInspectorPreview(previewSlider);
        }
    }

    [ContextMenu("1. Avvia Costruzione Rapida Test (10 sec)")]
    public void StartDebugTestConstruction()
    {
        if (OrbitalStationManager.Instance == null)
        {
            Debug.LogWarning("[StationConstructionVisualController] OrbitalStationManager non trovato in scena.");
            return;
        }

        var testJob = new StationConstructionJob
        {
            pieceId = debugPieceId,
            targetLevel = debugTargetLevel,
            startTimestampUTC = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            startTimestampMsUTC = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            durationSeconds = debugTestDurationSeconds
        };

        // Rimuove eventuali job duplicati per lo stesso pezzo
        OrbitalStationManager.Instance.activeJobs.RemoveAll(j => j.pieceId == debugPieceId);
        OrbitalStationManager.Instance.activeJobs.Add(testJob);

        PrepareVisualsForJob(testJob);
        OrbitalStationManager.Instance.RefreshAllSlots();

        Debug.Log($"<color=cyan>[StationConstructionVisualController]</color> TEST OLOGRAMMA AVVIATO: Costruzione di '{debugPieceId}' al livello {debugTargetLevel} (Durata: {debugTestDurationSeconds}s).");
    }

    [ContextMenu("2. Aggiungi Risorse Debug (1e15 Energia + 1000 Iridio)")]
    public void AddDebugResources()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogWarning("[StationConstructionVisualController] GameManager non trovato.");
            return;
        }

        GameManager.Instance.AddEnergy(1e15);
        GameManager.Instance.AddPureIridium(1000);
        GameManager.Instance.SaveGame();
        if (OrbitalStationManager.Instance != null) OrbitalStationManager.Instance.RefreshAllSlots();
        Debug.Log("<color=green>[StationConstructionVisualController]</color> Risorse di test aggiunte con successo!");
    }

    [ContextMenu("3. Ferma Anteprima / Reset Shader")]
    public void StopInspectorPreview()
    {
        previewInInspector = false;
        ResetVisualsForPiece(debugPieceId);
    }

    private void ApplyInspectorPreview(float progress)
    {
        var dummyJob = new StationConstructionJob
        {
            pieceId = debugPieceId,
            targetLevel = debugTargetLevel,
            durationSeconds = 10f,
            startTimestampUTC = 0
        };

        if (!_activePairs.ContainsKey(debugPieceId))
        {
            PrepareVisualsForJob(dummyJob);
        }

        if (_activePairs.TryGetValue(debugPieceId, out var pair) && pair != null)
        {
            if (pair.isSphereUpgradePreview)
            {
                UpdateSphereUpgradeHoloShellVisuals(pair, debugTargetLevel, Mathf.Clamp01(progress));
                return;
            }

            // Dissolvenza progressiva lineare dell'ologramma verso la texture solida definitiva
            float effectiveStartAlpha = !useDitheredHologramAlpha
                ? 1.0f
                : (pair.prevModel != null ? Mathf.Min(hologramStartAlpha, 0.65f) : hologramStartAlpha);
            float targetHolo = Mathf.Lerp(1.0f, 0.0f, Mathf.Clamp01(progress));
            float targetAlpha = Mathf.Lerp(effectiveStartAlpha, 1.0f, Mathf.SmoothStep(0f, 1f, progress));
            float targetPower = progress >= 0.95f ? Mathf.Clamp01((progress - 0.95f) / 0.05f) : 0.0f;

            float prevAlpha = 0.0f;
            float prevPower = 0.0f;

            if (pair.prevModel != null)
            {
                float split = Mathf.Clamp(prevStageFadeStartFraction, 0.1f, 0.8f);
                if (progress < split)
                {
                    prevAlpha = 1.0f;
                    prevPower = 1.0f;
                }
                else
                {
                    float t = (progress - split) / (1.0f - split);
                    prevAlpha = Mathf.SmoothStep(1.0f, 0.0f, t);
                    prevPower = Mathf.SmoothStep(1.0f, 0.0f, t);
                }
            }

            if (pair.targetModel != null)
            {
                pair.targetModel.SetActive(true);
                ApplyVisualsToRenderers(pair.targetRenderers, alpha: targetAlpha, hologramBlend: targetHolo, powerProgress: targetPower);
                UpdateLights(pair.targetLights, pair.targetLightOriginalIntensities, alpha: targetAlpha, power: targetPower);
            }

            if (pair.prevModel != null)
            {
                pair.prevModel.SetActive(prevAlpha > 0.001f);
                ApplyVisualsToRenderers(pair.prevRenderers, alpha: prevAlpha, hologramBlend: 0.0f, powerProgress: prevPower);
                UpdateLights(pair.prevLights, pair.prevLightOriginalIntensities, alpha: prevAlpha, power: prevPower);
            }
        }
    }

    private void LateUpdate()
    {
        EnsureSubscribedToStationManager();
        if (OrbitalStationManager.Instance == null) return;
        var activeJobs = OrbitalStationManager.Instance.activeJobs;
        if (activeJobs == null || activeJobs.Count == 0) return;

        for (int i = 0; i < activeJobs.Count; i++)
        {
            var job = activeJobs[i];
            if (job != null && !job.IsCompleted)
            {
                UpdateJobVisuals(job);
            }
        }
    }

    /// <summary>
    /// Restituisce true se il pezzo ha una coroutine di accensione luci in corso.
    /// </summary>
    public bool IsPiecePoweringUp(string pieceId)
    {
        if (string.IsNullOrEmpty(pieceId) || !_runningPowerUpCoroutines.ContainsKey(pieceId)) return false;
        if (_activePairs.TryGetValue(pieceId, out var pair) && pair != null && pair.isSphereUpgradePreview)
        {
            return false;
        }
        return true;
    }

    /// <summary>
    /// Riallinea subito i visual 3D e i MaterialPropertyBlock dei cantieri attivi,
    /// utile dopo una sincronizzazione globale dei pezzi costruiti (es. transito Wormhole o caricamento).
    /// </summary>
    public void SyncActiveConstructionsImmediate()
    {
        EnsureSubscribedToStationManager();
        if (OrbitalStationManager.Instance == null) return;
        var activeJobs = OrbitalStationManager.Instance.activeJobs;
        if (activeJobs == null || activeJobs.Count == 0) return;

        for (int i = 0; i < activeJobs.Count; i++)
        {
            var job = activeJobs[i];
            if (job != null && !job.IsCompleted)
            {
                UpdateJobVisuals(job);
            }
        }
    }

    /// <summary>
    /// Prepara e memorizza nella cache i renderers del nuovo modello e dell'eventuale modello precedente.
    /// All'acquisto (t=0), il nuovo elemento compare SUBITO ma in veste di ologramma azzurro/ciano semitrasparente.
    /// </summary>
    private void PrepareVisualsForJob(StationConstructionJob job)
    {
        if (job == null) return;
        string pieceId = job.pieceId;

        // Se c'è una coroutine di accensione in corso su questo pezzo, la fermiamo
        if (_runningPowerUpCoroutines.TryGetValue(pieceId, out var oldCoro) && oldCoro != null)
        {
            StopCoroutine(oldCoro);
            _runningPowerUpCoroutines.Remove(pieceId);
        }

        var pair = new ConstructionVisualPair
        {
            pieceId = pieceId,
            targetLevel = Mathf.Max(1, job.targetLevel)
        };

        if (pieceId == "orbital_ring")
        {
            // Megastruttura Anello Orbitale (supporta sia la nuova modalità procedurale additiva 1..40,
            // sia i vecchi modelli snapshot Level_1..Level_8)
            var mega = OrbitalMegastructureManager.Instance;
            if (mega != null)
            {
                int targetStageIndex = job.targetLevel - 1;
                if (mega.IsProceduralAdditiveMode)
                {
                    GameObject deltaModel = mega.GetVisualModelForStage(targetStageIndex);
                    if (deltaModel != null)
                    {
                        pair.targetModel = deltaModel;
                        pair.prevModel = null; // Non spegne i segmenti già costruiti!
                        pair.isOverlayUpgradeOnSameModel = false;
                        // Posiziona subito i cantieri mobili sul fronte del cantiere in corso
                        mega.ProceduralRingController.ApplyStage(Mathf.Max(0, targetStageIndex));
                        int gantryPreviewCount = (job.targetLevel == OrbitalRingController.Ring1EndStage || job.targetLevel == OrbitalRingController.Ring2HullEndStage)
                            ? targetStageIndex
                            : job.targetLevel;
                        mega.ProceduralRingController.UpdateGantriesForStage(gantryPreviewCount);
                    }
                }
                else if (mega.constructionStages != null)
                {
                    GameObject target = mega.GetVisualModelForStage(targetStageIndex);
                    GameObject prev = targetStageIndex > 0
                        ? mega.GetVisualModelForStage(targetStageIndex - 1)
                        : null;

                    if (target != null)
                    {
                        pair.targetModel = target;
                        if (prev != target)
                        {
                            pair.prevModel = prev;
                            pair.isOverlayUpgradeOnSameModel = false;
                        }
                        else
                        {
                            pair.prevModel = null;
                            pair.isOverlayUpgradeOnSameModel = true;
                        }
                    }
                }
            }
        }
        else if (pieceId == "probe_dock")
        {
            // Dock Sonde Orbitale (3 Livelli)
            if (OrbitalDockManager.Instance != null && OrbitalDockManager.Instance.dockStages != null)
            {
                int targetStageIndex = job.targetLevel - 1; // 0..2
                var stages = OrbitalDockManager.Instance.dockStages;

                if (targetStageIndex >= 0 && targetStageIndex < stages.Count)
                {
                    pair.targetModel = stages[targetStageIndex].visualModel;
                    if (targetStageIndex > 0 && targetStageIndex - 1 < stages.Count)
                    {
                        pair.prevModel = stages[targetStageIndex - 1].visualModel;
                    }
                }
            }
        }
        else if (pieceId == "station_engines")
        {
            // Motori della Stazione Spaziale (3 Livelli)
            if (OrbitalEnginesManager.Instance != null && OrbitalEnginesManager.Instance.engineStages != null)
            {
                int targetStageIndex = job.targetLevel - 1; // 0..2
                var stages = OrbitalEnginesManager.Instance.engineStages;

                if (targetStageIndex >= 0 && targetStageIndex < stages.Count)
                {
                    pair.targetModel = stages[targetStageIndex].visualModel;
                    if (targetStageIndex > 0 && targetStageIndex - 1 < stages.Count)
                    {
                        pair.prevModel = stages[targetStageIndex - 1].visualModel;
                    }
                }
            }
        }
        else
        {
            bool isProceduralSphereModule = pieceId == "mod_vault" || pieceId == "mod_condenser" || pieceId == "mod_astrolabe";

            if (!isProceduralSphereModule)
            {
                // Modulo Funzionale della Stazione Spaziale
                var configs = FindObjectsByType<StationModuleConfig>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (configs != null)
                {
                    foreach (var cfg in configs)
                    {
                        if (cfg != null && cfg.GetModuleId() == pieceId)
                        {
                            if (cfg.visualModelsByLevel != null && job.targetLevel - 1 < cfg.visualModelsByLevel.Length)
                            {
                                pair.targetModel = cfg.visualModelsByLevel[job.targetLevel - 1];
                            }
                            if (pair.targetModel == null) pair.targetModel = cfg.visualModel;

                            if (job.targetLevel > 1 && cfg.visualModelsByLevel != null && job.targetLevel - 2 < cfg.visualModelsByLevel.Length)
                            {
                                pair.prevModel = cfg.visualModelsByLevel[job.targetLevel - 2];
                            }
                            if (pair.prevModel == pair.targetModel || (job.targetLevel > 1 && pair.prevModel == null && pair.targetModel != null))
                            {
                                pair.prevModel = null;
                                pair.isOverlayUpgradeOnSameModel = true;
                            }
                            break;
                        }
                    }
                }
            }

            if (pair.targetModel == null && pieceId == "mod_vault")
            {
                IridiumVaultController vault = FindFirstObjectByType<IridiumVaultController>(FindObjectsInactive.Include);
                if (vault != null)
                {
                    bool isAlreadyBuilt = OrbitalStationManager.IsIridiumVaultReady() || job.targetLevel > 1;
                    int activeBuiltLevel = job.targetLevel > 1 ? Mathf.Max(1, job.targetLevel - 1) : 1;
                    vault.ApplyStageLevel(activeBuiltLevel, instant: true);
                    vault.SetVaultVisible(true, isAlreadyBuilt);
                    pair.targetModel = vault.GetVaultVisualRoot();
                    if (isAlreadyBuilt && job.targetLevel > 1)
                    {
                        pair.isSphereUpgradePreview = true;
                    }
                    else if (isAlreadyBuilt)
                    {
                        pair.isOverlayUpgradeOnSameModel = true;
                    }
                }
            }
            else if (pair.targetModel == null && pieceId == "mod_condenser")
            {
                SuperCondenserController condenser = FindFirstObjectByType<SuperCondenserController>(FindObjectsInactive.Include);
                if (condenser != null)
                {
                    bool isAlreadyBuilt = OrbitalStationManager.IsSuperCondenserReady() || job.targetLevel > 1;
                    int activeBuiltLevel = job.targetLevel > 1 ? Mathf.Max(1, job.targetLevel - 1) : 1;
                    condenser.ApplyStageLevel(activeBuiltLevel, instant: true);
                    condenser.SetCondenserVisible(true, isAlreadyBuilt);
                    pair.targetModel = condenser.GetVisualRoot();
                    if (isAlreadyBuilt && job.targetLevel > 1)
                    {
                        pair.isSphereUpgradePreview = true;
                    }
                    else if (isAlreadyBuilt)
                    {
                        pair.isOverlayUpgradeOnSameModel = true;
                    }
                }
            }
            else if (pair.targetModel == null && pieceId == "mod_astrolabe")
            {
                TheoryAstrolabeController astrolabe = FindFirstObjectByType<TheoryAstrolabeController>(FindObjectsInactive.Include);
                if (astrolabe != null)
                {
                    bool isAlreadyBuilt = OrbitalStationManager.IsTheoryAstrolabeReady() || job.targetLevel > 1;
                    int activeBuiltLevel = job.targetLevel > 1 ? Mathf.Max(1, job.targetLevel - 1) : 1;
                    astrolabe.ApplyStageLevel(activeBuiltLevel, instant: true);
                    astrolabe.SetAstrolabeVisible(true, isAlreadyBuilt);
                    pair.targetModel = astrolabe.GetVisualRoot();
                    if (isAlreadyBuilt && job.targetLevel > 1)
                    {
                        pair.isSphereUpgradePreview = true;
                    }
                    else if (isAlreadyBuilt)
                    {
                        pair.isOverlayUpgradeOnSameModel = true;
                    }
                }
            }
        }

        // Raccoglie renderers e luci del nuovo modello
        if (pair.targetModel != null)
        {
            pair.targetModel.SetActive(true);
            pair.targetModel.GetComponentsInChildren(true, pair.targetRenderers);
            pair.targetModel.GetComponentsInChildren(true, pair.targetLights);

            pair.targetLightOriginalIntensities.Clear();
            for (int k = 0; k < pair.targetLights.Count; k++)
            {
                pair.targetLightOriginalIntensities.Add(pair.targetLights[k] != null ? pair.targetLights[k].intensity : 1f);
            }

            if (pair.isSphereUpgradePreview)
            {
                // Mantiene solida e operativa la sfera attuale di Livello N, creando il guscio olografico esterno al raggio N+1
                ApplyVisualsToRenderers(pair.targetRenderers, alpha: 1.0f, hologramBlend: 0.0f, powerProgress: 1.0f);
                UpdateLights(pair.targetLights, pair.targetLightOriginalIntensities, alpha: 1.0f, power: 1.0f);
                EnsureSphereUpgradeHoloShell(pair);
                UpdateSphereUpgradeHoloShellVisuals(pair, pair.targetLevel, progress01: 0f);
            }
            else
            {
                // COMPARE SUBITO all'acquisto: ologramma azzurro/ciano nitido a pixel pieni (o dithered se abilitato)
                float effectiveStartAlpha = !useDitheredHologramAlpha
                    ? 1.0f
                    : (pair.prevModel != null ? Mathf.Min(hologramStartAlpha, 0.65f) : hologramStartAlpha);
                float initialAlpha = pair.isOverlayUpgradeOnSameModel ? 1.0f : effectiveStartAlpha;
                ApplyVisualsToRenderers(pair.targetRenderers, alpha: initialAlpha, hologramBlend: 1.0f, powerProgress: pair.isOverlayUpgradeOnSameModel ? 0.4f : 0.0f);
                UpdateLights(pair.targetLights, pair.targetLightOriginalIntensities, alpha: initialAlpha, power: pair.isOverlayUpgradeOnSameModel ? 0.4f : 0.0f);
            }
        }

        // Raccoglie renderers e luci del vecchio modello (se presente durante un upgrade)
        if (pair.prevModel != null)
        {
            pair.prevModel.SetActive(true);
            pair.prevModel.GetComponentsInChildren(true, pair.prevRenderers);
            pair.prevModel.GetComponentsInChildren(true, pair.prevLights);

            pair.prevLightOriginalIntensities.Clear();
            for (int k = 0; k < pair.prevLights.Count; k++)
            {
                pair.prevLightOriginalIntensities.Add(pair.prevLights[k] != null ? pair.prevLights[k].intensity : 1f);
            }

            // Il vecchio modello è solido e standard (alpha 1, no ologramma, luci accese)
            ApplyVisualsToRenderers(pair.prevRenderers, alpha: 1.0f, hologramBlend: 0.0f, powerProgress: 1.0f);
            UpdateLights(pair.prevLights, pair.prevLightOriginalIntensities, alpha: 1.0f, power: 1.0f);
        }

        _activePairs[pieceId] = pair;
    }

    /// <summary>
    /// Aggiorna ogni frame la dissolvenza:
    /// - La nuova struttura compare subito come ologramma azzurro/ciano semitrasparente,
    ///   e dissolve progressivamente verso la texture solida grigio scuro standard.
    /// - Se c'è un modello precedente (upgrade), sfuma gradualmente fino a scomparire.
    /// - Le luci definitive della nuova struttura restano spente fino alla chiusura del cantiere.
    /// </summary>
    private void UpdateJobVisuals(StationConstructionJob job)
    {
        if (job == null) return;
        string pieceId = job.pieceId;

        if (!_activePairs.TryGetValue(pieceId, out var pair) || pair == null)
        {
            PrepareVisualsForJob(job);
            if (!_activePairs.TryGetValue(pieceId, out pair) || pair == null) return;
        }

        float p = job.GetProgressNormalized();

        if (pair.isSphereUpgradePreview)
        {
            pair.targetLevel = Mathf.Max(2, job.targetLevel);
            UpdateSphereUpgradeHoloShellVisuals(pair, pair.targetLevel, p);
            return;
        }

        // 1. Dissolvenza progressiva dall'ologramma ciano (p = 0) verso la texture solida definitiva (p = 1)
        float effectiveStartAlpha = !useDitheredHologramAlpha
            ? 1.0f
            : (pair.prevModel != null ? Mathf.Min(hologramStartAlpha, 0.65f) : hologramStartAlpha);
        float targetHolo = Mathf.Lerp(1.0f, 0.0f, Mathf.Clamp01(p));
        float targetAlpha = pair.isOverlayUpgradeOnSameModel
            ? 1.0f
            : Mathf.Lerp(effectiveStartAlpha, 1.0f, Mathf.SmoothStep(0f, 1f, p));
        float targetPower = pair.isOverlayUpgradeOnSameModel ? 0.4f : 0.0f;

        float prevAlpha = 0.0f;
        float prevPower = 0.0f;

        if (pair.prevModel != null)
        {
            // Se c'è un modello precedente (upgrade da livello N a N+1):
            // All'inizio il vecchio modello resta visibile sotto l'ologramma ciano.
            // A partire da prevStageFadeStartFraction (es. 35%), il vecchio modello sfuma gradualmente via.
            float split = Mathf.Clamp(prevStageFadeStartFraction, 0.1f, 0.8f);

            if (p < split)
            {
                prevAlpha = 1.0f;
                prevPower = 1.0f;
            }
            else
            {
                float t = (p - split) / (1.0f - split);
                prevAlpha = Mathf.SmoothStep(1.0f, 0.0f, t);
                prevPower = Mathf.SmoothStep(1.0f, 0.0f, t);
            }
        }

        if (pair.targetModel != null)
        {
            if (!pair.targetModel.activeSelf)
            {
                pair.targetModel.SetActive(true);
            }
            if (pair.targetRenderers.Count > 0)
            {
                ApplyVisualsToRenderers(pair.targetRenderers, alpha: targetAlpha, hologramBlend: targetHolo, powerProgress: targetPower);
                UpdateLights(pair.targetLights, pair.targetLightOriginalIntensities, alpha: targetAlpha, power: targetPower);
            }
        }

        if (pair.prevModel != null)
        {
            bool shouldPrevBeActive = prevAlpha > 0.001f;
            if (pair.prevModel.activeSelf != shouldPrevBeActive)
            {
                pair.prevModel.SetActive(shouldPrevBeActive);
            }
            if (pair.prevRenderers.Count > 0)
            {
                ApplyVisualsToRenderers(pair.prevRenderers, alpha: prevAlpha, hologramBlend: 0.0f, powerProgress: prevPower);
                UpdateLights(pair.prevLights, pair.prevLightOriginalIntensities, alpha: prevAlpha, power: prevPower);
            }
        }
    }

    /// <summary>
    /// Applica _FadeAlpha, _HologramBlend, _HologramColor e _PowerProgress via MaterialPropertyBlock.
    /// Non sovrascrive distruttivamente i materiali o le texture originali.
    /// </summary>
    private void ApplyVisualsToRenderers(List<Renderer> renderers, float alpha, float hologramBlend, float powerProgress = 1.0f)
    {
        if (renderers == null || _mpb == null) return;

        Color effectiveHoloColor = hologramColor.maxColorComponent >= 0.05f
            ? hologramColor
            : new Color(0.0f, 0.85f, 1.0f, 1.0f);

        for (int i = 0; i < renderers.Count; i++)
        {
            var r = renderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropFadeAlpha, alpha);
            _mpb.SetFloat(PropHologramBlend, hologramBlend);
            _mpb.SetColor(PropHologramColor, effectiveHoloColor);
            _mpb.SetFloat(PropFadeGlowIntensity, fadeGlowIntensity);
            _mpb.SetColor(PropFadeGlowColor, fadeGlowColor);
            _mpb.SetFloat(PropPowerProgress, powerProgress);

            r.SetPropertyBlock(_mpb);
        }
    }

    /// <summary>
    /// Aggiorna l'intensità e l'abilitazione delle componenti Light (se presenti).
    /// </summary>
    private void UpdateLights(List<Light> lights, List<float> origIntensities, float alpha, float power)
    {
        if (lights == null || origIntensities == null) return;
        float factor = alpha * power;

        for (int i = 0; i < lights.Count; i++)
        {
            var l = lights[i];
            if (l == null) continue;

            float orig = (i < origIntensities.Count) ? origIntensities[i] : 1f;
            l.intensity = orig * factor;
            l.enabled = factor > 0.001f;
        }
    }

    /// <summary>
    /// Resetta il MaterialPropertyBlock disattivando il vecchio modello e impostando il nuovo al 100% opaco e 100% illuminato.
    /// </summary>
    private void ResetVisualsForPiece(string pieceId)
    {
        if (_runningPowerUpCoroutines.TryGetValue(pieceId, out var coro) && coro != null)
        {
            StopCoroutine(coro);
            _runningPowerUpCoroutines.Remove(pieceId);
        }

        if (_activePairs.TryGetValue(pieceId, out var pair) && pair != null)
        {
            if (pair.sphereUpgradeHoloShell != null)
            {
                DestroyObjectSafe(pair.sphereUpgradeHoloShell);
                pair.sphereUpgradeHoloShell = null;
                pair.sphereUpgradeHoloRenderer = null;
            }

            if (pair.isSphereUpgradePreview)
            {
                if (pieceId == "mod_astrolabe")
                {
                    TheoryAstrolabeController astrolabe = FindFirstObjectByType<TheoryAstrolabeController>(FindObjectsInactive.Include);
                    if (astrolabe != null)
                    {
                        astrolabe.ClearUpgradePreviewRing();
                    }
                }
                _activePairs.Remove(pieceId);
                return;
            }

            if (pair.prevModel != null)
            {
                pair.prevModel.SetActive(false);
                ApplyVisualsToRenderers(pair.prevRenderers, alpha: 1.0f, hologramBlend: 0.0f, powerProgress: 1.0f);
                UpdateLights(pair.prevLights, pair.prevLightOriginalIntensities, alpha: 1.0f, power: 1.0f);
            }

            if (pair.targetModel != null)
            {
                pair.targetModel.SetActive(true);
                ApplyVisualsToRenderers(pair.targetRenderers, alpha: 1.0f, hologramBlend: 0.0f, powerProgress: 1.0f);
                UpdateLights(pair.targetLights, pair.targetLightOriginalIntensities, alpha: 1.0f, power: 1.0f);
            }

            if (pieceId == "orbital_ring" && OrbitalMegastructureManager.Instance != null && OrbitalMegastructureManager.Instance.IsProceduralAdditiveMode)
            {
                int built = Mathf.Max(0, OrbitalMegastructureManager.Instance.CurrentActiveStageIndex + 1);
                OrbitalMegastructureManager.Instance.ProceduralRingController.UpdateGantriesForStage(built);
            }
        }

        _activePairs.Remove(pieceId);
    }

    private void EnsureSphereUpgradeHoloShell(ConstructionVisualPair pair)
    {
        if (pair == null || pair.sphereUpgradeHoloShell != null) return;

        if (_runtimeSphereHoloPreviewMaterial == null)
        {
            Shader holoShellShader = Shader.Find("Aetheris/AstrolabeOuterShell");
            if (holoShellShader != null)
            {
                _runtimeSphereHoloPreviewMaterial = new Material(holoShellShader);
                _runtimeSphereHoloPreviewMaterial.name = "Mat_SphereUpgradeHoloPreview_Runtime";
                _runtimeSphereHoloPreviewMaterial.SetFloat("_RimPower", 2.0f);
                _runtimeSphereHoloPreviewMaterial.SetFloat("_RimAlpha", 0.85f);
                _runtimeSphereHoloPreviewMaterial.SetFloat("_CenterAlpha", 0.08f);
                _runtimeSphereHoloPreviewMaterial.SetFloat("_InnerGlowStrength", 0.90f);
                _runtimeSphereHoloPreviewMaterial.SetFloat("_ScanSpeed", 1.6f);
                _runtimeSphereHoloPreviewMaterial.SetFloat("_ScanStrength", 0.22f);
            }
        }

        GameObject shellGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shellGo.name = $"UpgradeHoloShell_{pair.pieceId}";
        Collider col = shellGo.GetComponent<Collider>();
        if (col != null) DestroyObjectSafe(col);

        MeshRenderer mr = shellGo.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (_runtimeSphereHoloPreviewMaterial != null)
            {
                mr.sharedMaterial = _runtimeSphereHoloPreviewMaterial;
            }
        }

        pair.sphereUpgradeHoloShell = shellGo;
        pair.sphereUpgradeHoloRenderer = mr;
    }

    private void UpdateSphereUpgradeHoloShellVisuals(ConstructionVisualPair pair, int targetLevel, float progress01, float alphaMultiplier = 1.0f)
    {
        if (pair == null) return;
        EnsureSphereUpgradeHoloShell(pair);

        Color effectiveHoloColor = hologramColor.maxColorComponent >= 0.05f
            ? hologramColor
            : new Color(0.0f, 0.85f, 1.0f, 1.0f);

        float targetRadius = OrbitalSphereScaleProfile.Instance.GetRadiusForLevel(Mathf.Max(2, targetLevel));
        Vector3 worldCenter = ResolveSphereWorldCenter(pair.pieceId, pair.targetModel);

        if (pair.sphereUpgradeHoloShell != null)
        {
            pair.sphereUpgradeHoloShell.transform.position = worldCenter;
            pair.sphereUpgradeHoloShell.transform.localScale = Vector3.one * (targetRadius * 2f);
            pair.sphereUpgradeHoloShell.transform.Rotate(Vector3.up, 12f * Time.deltaTime, Space.Self);
        }

        if (pair.sphereUpgradeHoloRenderer != null && _mpb != null)
        {
            float smoothP = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress01));
            float fadeAlpha = Mathf.Lerp(0.45f, 1.0f, smoothP) * Mathf.Clamp01(alphaMultiplier);
            float powerProgress = Mathf.Lerp(0.65f, 1.0f, smoothP);

            pair.sphereUpgradeHoloRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropFadeAlpha, fadeAlpha);
            _mpb.SetFloat(PropHologramBlend, 1.0f);
            _mpb.SetColor(PropHologramColor, effectiveHoloColor);
            _mpb.SetFloat(PropPowerProgress, powerProgress);
            _mpb.SetFloat(PropFadeGlowIntensity, fadeGlowIntensity);
            _mpb.SetColor(PropFadeGlowColor, fadeGlowColor);
            pair.sphereUpgradeHoloRenderer.SetPropertyBlock(_mpb);
        }

        if (pair.pieceId == "mod_astrolabe" && alphaMultiplier >= 0.99f)
        {
            TheoryAstrolabeController astrolabe = FindFirstObjectByType<TheoryAstrolabeController>(FindObjectsInactive.Include);
            if (astrolabe != null)
            {
                astrolabe.SetUpgradePreviewRing(targetLevel, progress01, effectiveHoloColor);
            }
        }
    }

    private static void DestroyObjectSafe(UnityEngine.Object obj)
    {
        if (obj == null) return;
        #if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            DestroyImmediate(obj);
            return;
        }
        #endif
        Destroy(obj);
    }

    private static Vector3 ResolveSphereWorldCenter(string pieceId, GameObject fallbackModel)
    {
        if (pieceId == "mod_vault")
        {
            IridiumVaultController vault = IridiumVaultController.Instance;
            if (vault != null) return vault.GetSphereWorldCenter();
        }
        else if (pieceId == "mod_condenser")
        {
            SuperCondenserController condenser = SuperCondenserController.Instance;
            if (condenser != null) return condenser.GetSphereWorldCenter();
        }
        else if (pieceId == "mod_astrolabe")
        {
            TheoryAstrolabeController astrolabe = TheoryAstrolabeController.Instance;
            if (astrolabe != null) return astrolabe.GetSphereWorldCenter();
        }

        return fallbackModel != null ? fallbackModel.transform.position : Vector3.zero;
    }
}
