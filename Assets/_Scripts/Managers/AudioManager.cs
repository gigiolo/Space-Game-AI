using UnityEngine;
using UnityEngine.Audio;
using System.Collections;
using System.Collections.Generic;

public class AudioManager : MonoBehaviour
{
    public enum SFXCategory
    {
        General,
        MenuClick,
        TibetanGong,
        ResearchTintinnio,
        AsteroidSubThump,
        EnergyTap,
        StationConstruction,
        ObjectiveBell,
        LaunchAndSystem
    }

    public static AudioManager Instance { get; private set; }

    [Header("Mixer Reference")]
    [Tooltip("Assegna qui il MainMixer creato nel progetto.")]
    [SerializeField] private AudioMixer mainMixer;
    public AudioMixer MainMixer => mainMixer;

    [Header("Audio Sources")]
    [Tooltip("Sorgente dedicata alla musica (Loop).")]
    [SerializeField] private AudioSource musicSourceA;
    [SerializeField] private AudioSource musicSourceB; // Per il cross-fade
    
    [Tooltip("Sorgente per effetti sonori 2D (UI, Click).")]
    [SerializeField] private AudioSource sfxSource;

    [Header("Defaults")]
    [SerializeField] private float defaultCrossfadeDuration = 2.0f;

    [Header("Music Breathing Cycle (Musica -> Silenzio -> Musica)")]
    [Tooltip("Se attivo, la musica suona per qualche minuto poi sfuma lentamente a 0 lasciando solo suoni UI e sistema per un po', prima di ripartire.")]
    [SerializeField] private bool enableMusicBreathingCycle = true;
    [Tooltip("Durata in secondi della fase di musica attiva prima che inizi a sfumare (es. 180s = 3 minuti).")]
    [SerializeField] private float musicPlayDuration = 180f;
    [Tooltip("Durata in secondi della dissolvenza lenta verso il silenzio.")]
    [SerializeField] private float musicFadeOutDuration = 10f;
    [Tooltip("Durata in secondi della pausa di silenzio musicale (restano attivi UI chimes e SFX).")]
    [SerializeField] private float silenceBreathingDuration = 60f;
    [Tooltip("Durata in secondi del rientro dolce della musica dopo la pausa.")]
    [SerializeField] private float musicFadeInDuration = 6f;

    [Header("Bilanciamento Volumi SFX (Master Multipliers)")]
    [Tooltip("Volume globale per tutti i click semplici di menu e bottoni interni.")]
    [Range(0f, 1.5f)] [SerializeField] private float menuClickVolume = 0.55f;
    [Tooltip("Volume del gong tibetano / campana pentatonica (tasti navigazione pannelli).")]
    [Range(0f, 1.5f)] [SerializeField] private float windChimeVolume = 0.22f;
    [Tooltip("Volume del tintinnio breve per ricerche e potenziamenti.")]
    [Range(0f, 1.5f)] [SerializeField] private float researchTintinnioVolume = 0.90f;
    [Tooltip("Volume del Sub-Thump sordo all'impatto di un asteroide.")]
    [Range(0f, 1.5f)] [SerializeField] private float asteroidSubThumpVolume = 0.75f;
    [Tooltip("Volume del suono di click/tap per la generazione manuale di energia.")]
    [Range(0f, 1.5f)] [SerializeField] private float energyTapVolume = 0.60f;
    [Tooltip("Volume degli effetti di avvio e completamento costruzione stazione orbitale.")]
    [Range(0f, 1.5f)] [SerializeField] private float stationConstructionVolume = 0.75f;
    [Tooltip("Volume della campana al completamento degli obiettivi tutorial.")]
    [Range(0f, 1.5f)] [SerializeField] private float objectiveBellVolume = 0.65f;
    [Tooltip("Volume degli effetti di sistema, lancio razzo e popup offline.")]
    [Range(0f, 1.5f)] [SerializeField] private float launchAndSystemVolume = 0.80f;

    [Header("UI Zen Audio (Navigazione Gong & Ricerche)")]
    [Tooltip("Se attivo, sui tasti di navigazione pannelli c'è una probabilità di attivare il gong tibetano pentatonico rispettando un cooldown minimo.")]
    [SerializeField] private bool enableZenUISounds = true;
    [Tooltip("Click semplice di default se il singolo pulsante non ha una clip assegnata.")]
    [SerializeField] private AudioClip defaultMenuClickClip;
    [Tooltip("Tempo minimo in secondi tra l'inizio di un gong e il successivo (es. 6s per un gong da ~5s, evita qualsiasi sovrapposizione).")]
    [Min(0.5f)] [SerializeField] private float gongCooldownSeconds = 6.0f;
    [Tooltip("Probabilità (0-1) che un tasto di navigazione tra pannelli attivi il gong una volta trascorso il cooldown (0.25 = 25%).")]
    [Range(0f, 1f)] [SerializeField] private float gongTriggerProbability = 0.25f;
    [Tooltip("Se attivo, mantiene comunque un click soffuso sotto al gong per garantire reattività tattile immediata.")]
    [SerializeField] private bool layerSoftClickUnderGong = true;
    [Tooltip("Clip base opzionale per il gong / campana tibetana (se vuoto usa sintesi procedurale ~4.8s LA3).")]
    [SerializeField] private AudioClip menuWindChimeClip;
    [Tooltip("Clip base opzionale per il tintinnio breve delle ricerche (se vuoto usa sintesi procedurale MI5).")]
    [SerializeField] private AudioClip researchTintinnioClip;
    [Tooltip("Numero massimo di voci simultanee per le campanelle UI (evita impasti durante click rapidi).")]
    [Range(2, 8)] [SerializeField] private int maxChimePolyphony = 4;

    [Header("Vacuum Space Impact (Asteroid) & Haptics")]
    [Tooltip("Clip audio per il Sub-Thump sordo dell'asteroide (se vuoto, usa sintesi procedurale).")]
    [SerializeField] private AudioClip asteroidSubThumpClip;
    [Tooltip("Volume minimo della musica/layer durante il ducking (0 = muto assoluto, 0.04 = -28dB)")]
    [SerializeField] [Range(0f, 0.4f)] private float asteroidDuckVolume = 0.04f;
    [Tooltip("Tempo di mantenimento del vuoto di silenzio (secondi)")]
    [SerializeField] private float asteroidDuckHoldDuration = 0.35f;
    [Tooltip("Tempo di dissolvenza per ritornare al volume normale (secondi)")]
    [SerializeField] private float asteroidDuckRecoveryDuration = 0.65f;
    [Tooltip("Abilita il feedback aptico su dispositivi mobili.")]
    [SerializeField] private bool enableHaptics = true;

    [Header("Wormhole Transit Audio")]
    [Tooltip("Snapshot normale del MainMixer (se vuoto cerca 'Snapshot').")]
    [SerializeField] private AudioMixerSnapshot normalSnapshot;
    [Tooltip("Snapshot Wormhole con Lowpass sul bus Music (se vuoto cerca 'Wormhole').")]
    [SerializeField] private AudioMixerSnapshot wormholeSnapshot;
    [Tooltip("Se attivo, applica il filtro Lowpass sul bus Music tramite snapshot durante il passaggio nel Wormhole.")]
    [SerializeField] private bool enableWormholeLowpass = true;
    [Tooltip("Clip opzionale per il drone/letto sonoro durante la Fase 3 nel tunnel (se vuoto usa sintesi procedurale).")]
    [SerializeField] private AudioClip wormholeDroneClip;
    [Tooltip("Volume massimo del drone del Wormhole (mantenuto sottile sotto agli effetti).")]
    [Range(0f, 1f)] [SerializeField] private float wormholeDroneMaxVolume = 0.28f;
    [Tooltip("Volume minimo della musica in Fase 3 quando il pianeta successivo condivide la stessa traccia (dip & filter).")]
    [Range(0f, 0.5f)] [SerializeField] private float sameTrackDipVolume = 0.18f;
    [Tooltip("Durata del fade-in della colonna sonora all'apertura della Fase 4 / nuovo pianeta.")]
    [Min(0.2f)] [SerializeField] private float arrivalFadeInDuration = 3.2f;
    [Tooltip("Durata del fade-in del drone del Wormhole all'ingresso della Fase 3.")]
    [Min(0.2f)] [SerializeField] private float wormholeDroneFadeInDuration = 1.2f;
    [Tooltip("Durata del fade-out del drone del Wormhole all'uscita in Fase 4.")]
    [Min(0.2f)] [SerializeField] private float wormholeDroneFadeOutDuration = 2.2f;
    [Tooltip("Durata della riapertura del filtro Lowpass (ritorno allo snapshot normale) in Fase 4.")]
    [Min(0.2f)] [SerializeField] private float wormholeFilterRestoreDuration = 2.8f;

    // Internal Music State
    private bool _isUsingSourceA = true;
    private const string MIXER_MASTER = "MasterVol";
    private const string MIXER_MUSIC = "MusicVol";
    private const string MIXER_SFX = "SFXVol";
    private const string NORMAL_SNAPSHOT_NAME = "Snapshot";
    private const string WORMHOLE_SNAPSHOT_NAME = "Wormhole";

    // Volume Composition: _baseMusicSourceVolume * _breathingMultiplier * CurrentDuckMultiplier * _transitMultiplier
    public float CurrentDuckMultiplier { get; private set; } = 1.0f;
    public bool IsInWormholeTransit => _isInWormholeTransit;
    public bool TransitUsesSameClipDip => _transitUsesSameClipDip;
    public float CurrentTransitMultiplier => _transitMultiplier;
    public float CurrentWormholeDroneVolume => _wormholeDroneSource != null ? _wormholeDroneSource.volume : 0f;
    public bool IsInBreathingSilence => _isInBreathingSilence;
    public float BaseMusicSourceVolume => _baseMusicSourceVolume;

    private float _baseMusicSourceVolume = 1.0f;
    private float _breathingMultiplier = 1.0f;
    private float _transitMultiplier = 1.0f;
    private bool _isInBreathingSilence = false;
    private bool _isInWormholeTransit = false;
    private bool _transitUsesSameClipDip = false;
    private AudioSource _wormholeDroneSource;

    private Coroutine _duckCoroutine;
    private Coroutine _crossfadeCoroutine;
    private Coroutine _fadeOutCoroutine;
    private Coroutine _breathingCoroutine;
    private Coroutine _quickFadeInCoroutine;
    private Coroutine _transitMusicCoroutine;
    private Coroutine _droneCoroutine;

    // UI Zen Chimes Pool & Pentatonic State (Scala Pentatonica Minore: 0, 3, 5, 7, 10, 12 semitoni)
    private static readonly int[] PentatonicSemitones = { 0, 3, 5, 7, 10, 12 };
    private readonly List<AudioSource> _chimeVoices = new List<AudioSource>();
    private int _nextChimeVoiceIndex = 0;

    private int _lastMenuChimeIndex = -1;
    private float _lastGongStartTime = -100f;
    private float _lastMenuClickTime = -10f;

    private int _researchStepIndex = 0;
    private float _lastResearchChimeTime = -10f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // Non serve DontDestroyOnLoad perché fa parte del prefab persistente Core_Systems

        // Inizializza automaticamente AdaptiveAudioManager se non presente nel componente
        if (AdaptiveAudioManager.Instance == null)
        {
            AdaptiveAudioManager adaptive = GetComponent<AdaptiveAudioManager>();
            if (adaptive == null)
            {
                gameObject.AddComponent<AdaptiveAudioManager>();
            }
        }

        EnsureChimePool();
        EnsureMixerSnapshots();
    }

    private void Start()
    {
        LoadVolumeSettings();
    }

    // --- CURVE & DECISION HELPERS ---
    public static float EvaluateCosineEase(float t)
    {
        float clamped = Mathf.Clamp01(t);
        return 0.5f * (1f - Mathf.Cos(Mathf.PI * clamped));
    }

    public static float EvaluateEqualPowerIn(float t)
    {
        return Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
    }

    public static float EvaluateEqualPowerOut(float t)
    {
        return Mathf.Cos(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
    }

    public static bool ShouldUseSameTrackDip(
        bool departureSourcePlaying,
        AudioClip departureClip,
        AudioClip targetClip,
        bool isInBreathingSilence,
        float breathingMultiplier,
        float baseVolume)
    {
        if (!departureSourcePlaying || departureClip == null || targetClip == null) return false;
        if (isInBreathingSilence || breathingMultiplier <= 0.05f || baseVolume <= 0.02f) return false;
        return departureClip == targetClip;
    }

    private void EnsureMixerSnapshots()
    {
        if (mainMixer == null) return;
        if (normalSnapshot == null) normalSnapshot = mainMixer.FindSnapshot(NORMAL_SNAPSHOT_NAME);
        if (wormholeSnapshot == null) wormholeSnapshot = mainMixer.FindSnapshot(WORMHOLE_SNAPSHOT_NAME);
    }

    private void TransitionToMixerSnapshot(AudioMixerSnapshot snapshot, float duration)
    {
        if (!enableWormholeLowpass || snapshot == null) return;
        snapshot.TransitionTo(Mathf.Max(0.01f, duration));
    }

    private void EnsureWormholeDroneSource()
    {
        if (_wormholeDroneSource != null) return;

        GameObject droneObj = new GameObject("WormholeDroneSource");
        droneObj.transform.SetParent(transform, false);
        _wormholeDroneSource = droneObj.AddComponent<AudioSource>();
        _wormholeDroneSource.playOnAwake = false;
        _wormholeDroneSource.loop = true;
        _wormholeDroneSource.spatialBlend = 0f;
        _wormholeDroneSource.volume = 0f;

        AudioMixerGroup sfxGroup = sfxSource != null ? sfxSource.outputAudioMixerGroup : null;
        if (sfxGroup == null && mainMixer != null)
        {
            AudioMixerGroup[] groups = mainMixer.FindMatchingGroups("SFX");
            if (groups != null && groups.Length > 0) sfxGroup = groups[0];
        }
        if (sfxGroup != null) _wormholeDroneSource.outputAudioMixerGroup = sfxGroup;
    }

    // --- MUSIC SYSTEM (Con Crossfade, Stop & Breathing Cycle) ---
    public void StopMusic(float fadeDuration = 0f)
    {
        StopBreathingCycle();

        if (_crossfadeCoroutine != null)
        {
            StopCoroutine(_crossfadeCoroutine);
            _crossfadeCoroutine = null;
        }
        if (_fadeOutCoroutine != null)
        {
            StopCoroutine(_fadeOutCoroutine);
            _fadeOutCoroutine = null;
        }
        if (_quickFadeInCoroutine != null)
        {
            StopCoroutine(_quickFadeInCoroutine);
            _quickFadeInCoroutine = null;
        }

        if (fadeDuration <= 0f)
        {
            _baseMusicSourceVolume = 0f;
            if (musicSourceA != null) { musicSourceA.volume = 0f; musicSourceA.Stop(); musicSourceA.clip = null; }
            if (musicSourceB != null) { musicSourceB.volume = 0f; musicSourceB.Stop(); musicSourceB.clip = null; }
        }
        else
        {
            _fadeOutCoroutine = StartCoroutine(FadeOutMusicRoutine(fadeDuration));
        }
    }

    private IEnumerator FadeOutMusicRoutine(float duration)
    {
        float timer = 0f;
        float startBase = _baseMusicSourceVolume;
        float startEnv = Mathf.Max(0.0001f, _breathingMultiplier * CurrentDuckMultiplier * _transitMultiplier);
        float normA = musicSourceA != null ? Mathf.Clamp01(musicSourceA.volume / startEnv) : 0f;
        float normB = musicSourceB != null ? Mathf.Clamp01(musicSourceB.volume / startEnv) : 0f;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float t = duration > 0f ? Mathf.Clamp01(timer / duration) : 1f;
            float invEase = 1f - EvaluateCosineEase(t);

            _baseMusicSourceVolume = startBase * invEase;
            float env = _breathingMultiplier * CurrentDuckMultiplier * _transitMultiplier;
            if (musicSourceA != null) musicSourceA.volume = normA * invEase * env;
            if (musicSourceB != null) musicSourceB.volume = normB * invEase * env;
            yield return null;
        }

        _baseMusicSourceVolume = 0f;
        if (musicSourceA != null) { musicSourceA.volume = 0f; musicSourceA.Stop(); musicSourceA.clip = null; }
        if (musicSourceB != null) { musicSourceB.volume = 0f; musicSourceB.Stop(); musicSourceB.clip = null; }
        _fadeOutCoroutine = null;
    }

    public void PlayMusic(AudioClip newClip, float fadeDuration = -1f, bool restartCycle = true)
    {
        if (newClip == null) return;

        float duration = fadeDuration < 0 ? defaultCrossfadeDuration : fadeDuration;

        if (_fadeOutCoroutine != null)
        {
            StopCoroutine(_fadeOutCoroutine);
            _fadeOutCoroutine = null;
        }

        AudioSource activeSource = _isUsingSourceA ? musicSourceA : musicSourceB;
        AudioSource newSource = _isUsingSourceA ? musicSourceB : musicSourceA;

        // Se lo stesso brano è già attivo: se era in pausa silenziosa e restartCycle=true, risveglialo
        if (activeSource != null && activeSource.clip == newClip && (activeSource.isPlaying || _isInBreathingSilence))
        {
            if (restartCycle && (_isInBreathingSilence || _breathingMultiplier < 0.99f))
            {
                WakeUpMusicFromSilence(activeSource, fadeDuration >= 0f ? duration : -1f);
            }
            return;
        }

        if (_crossfadeCoroutine != null)
        {
            StopCoroutine(_crossfadeCoroutine);
            _crossfadeCoroutine = null;
        }
        if (_quickFadeInCoroutine != null)
        {
            StopCoroutine(_quickFadeInCoroutine);
            _quickFadeInCoroutine = null;
        }

        _isInBreathingSilence = false;
        _breathingMultiplier = 1.0f;
        _crossfadeCoroutine = StartCoroutine(CrossfadeRoutine(activeSource, newSource, newClip, duration));
        _isUsingSourceA = !_isUsingSourceA;

        if (enableMusicBreathingCycle && restartCycle)
        {
            StartBreathingCycle();
        }
    }

    private void WakeUpMusicFromSilence(AudioSource activeSource, float customFadeDuration = -1f)
    {
        StopBreathingCycle();
        if (_quickFadeInCoroutine != null)
        {
            StopCoroutine(_quickFadeInCoroutine);
            _quickFadeInCoroutine = null;
        }

        _isInBreathingSilence = false;
        if (_baseMusicSourceVolume < 0.01f) _baseMusicSourceVolume = 1f;

        if (activeSource != null)
        {
            activeSource.UnPause();
            if (!activeSource.isPlaying) activeSource.Play();
        }

        float fadeDur = customFadeDuration >= 0f
            ? customFadeDuration
            : Mathf.Min(defaultCrossfadeDuration, musicFadeInDuration);
        _quickFadeInCoroutine = StartCoroutine(QuickFadeInBreathingRoutine(fadeDur));
        if (enableMusicBreathingCycle)
        {
            StartBreathingCycle();
        }
    }

    private IEnumerator QuickFadeInBreathingRoutine(float duration)
    {
        float startVal = _breathingMultiplier;
        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float t = duration > 0f ? Mathf.Clamp01(timer / duration) : 1f;
            float smooth = EvaluateCosineEase(t);
            _breathingMultiplier = Mathf.Lerp(startVal, 1f, smooth);
            ApplyMusicVolume();
            yield return null;
        }
        _breathingMultiplier = 1f;
        ApplyMusicVolume();
        _quickFadeInCoroutine = null;
    }

    private IEnumerator CrossfadeRoutine(AudioSource fadingOut, AudioSource fadingIn, AudioClip newClip, float duration)
    {
        if (fadingIn == null)
        {
            _crossfadeCoroutine = null;
            yield break;
        }

        bool hasAudibleOut = fadingOut != null && fadingOut != fadingIn && fadingOut.clip != null && fadingOut.isPlaying && fadingOut.volume > 0.001f;
        float startOutBase = hasAudibleOut ? Mathf.Max(0f, fadingOut.volume) : 0f;

        fadingIn.clip = newClip;
        fadingIn.volume = 0f;
        fadingIn.Play();

        if (duration <= 0f)
        {
            _baseMusicSourceVolume = 1f;
            fadingIn.volume = _baseMusicSourceVolume * _breathingMultiplier * CurrentDuckMultiplier * _transitMultiplier;
            if (fadingOut != null && fadingOut != fadingIn)
            {
                fadingOut.volume = 0f;
                fadingOut.Stop();
                fadingOut.clip = null;
            }
            _crossfadeCoroutine = null;
            yield break;
        }

        float startEnv = Mathf.Max(0.0001f, _breathingMultiplier * CurrentDuckMultiplier * _transitMultiplier);
        float normalizedStartOut = hasAudibleOut ? Mathf.Clamp01(startOutBase / startEnv) : 0f;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime; // Funziona anche in pausa
            float t = Mathf.Clamp01(timer / duration);
            float env = _breathingMultiplier * CurrentDuckMultiplier * _transitMultiplier;

            float inCurve = hasAudibleOut ? EvaluateEqualPowerIn(t) : EvaluateCosineEase(t);
            _baseMusicSourceVolume = inCurve;
            fadingIn.volume = _baseMusicSourceVolume * env;

            if (hasAudibleOut)
            {
                fadingOut.volume = normalizedStartOut * EvaluateEqualPowerOut(t) * env;
            }

            yield return null;
        }

        _baseMusicSourceVolume = 1f;
        fadingIn.volume = _baseMusicSourceVolume * _breathingMultiplier * CurrentDuckMultiplier * _transitMultiplier;
        if (fadingOut != null && fadingOut != fadingIn)
        {
            fadingOut.volume = 0f;
            fadingOut.Stop();
            fadingOut.clip = null;
        }
        _crossfadeCoroutine = null;
    }

    // --- WORMHOLE TRANSIT AUDIO (Fade-out Fase 1+2 + Lowpass + Drone Fase 3 + Fade-in Fase 4 / Dip & Filter) ---
    /// <summary>
    /// Avvia la transizione audio in uscita all'apertura del Wormhole (Fase 1+2).
    /// Se il pianeta successivo condivide la stessa traccia e la musica è udibile, applica "dip &amp; filter"
    /// senza interrompere o riavviare il brano; altrimenti esegue un fade-out morbido fino a 0 (Soluzione A).
    /// </summary>
    public void BeginWormholeTransitAudio(AudioClip targetPlanetClip, float fadeOutDuration)
    {
        EnsureMixerSnapshots();
        StopBreathingCycle();

        if (_fadeOutCoroutine != null)
        {
            StopCoroutine(_fadeOutCoroutine);
            _fadeOutCoroutine = null;
        }
        if (_crossfadeCoroutine != null)
        {
            StopCoroutine(_crossfadeCoroutine);
            _crossfadeCoroutine = null;
        }
        if (_quickFadeInCoroutine != null)
        {
            StopCoroutine(_quickFadeInCoroutine);
            _quickFadeInCoroutine = null;
        }
        if (_transitMusicCoroutine != null)
        {
            StopCoroutine(_transitMusicCoroutine);
            _transitMusicCoroutine = null;
        }

        AudioSource activeSource = GetActiveMusicSource();
        AudioClip departureClip = activeSource != null ? activeSource.clip : null;
        bool sourcePlaying = activeSource != null && activeSource.isPlaying;

        _isInWormholeTransit = true;
        _transitUsesSameClipDip = ShouldUseSameTrackDip(
            sourcePlaying,
            departureClip,
            targetPlanetClip,
            _isInBreathingSilence,
            _breathingMultiplier,
            _baseMusicSourceVolume);

        // Precarica in background la traccia di destinazione su mobile per evitare micro-scatti in Fase 4
        if (!_transitUsesSameClipDip && targetPlanetClip != null && targetPlanetClip.loadState == AudioDataLoadState.Unloaded)
        {
            targetPlanetClip.LoadAudioData();
        }

        float dur = Mathf.Max(0.4f, fadeOutDuration);
        TransitionToMixerSnapshot(wormholeSnapshot, dur);

        float targetMultiplier = _transitUsesSameClipDip ? Mathf.Clamp(sameTrackDipVolume, 0f, 0.5f) : 0f;
        _transitMusicCoroutine = StartCoroutine(WormholeTransitVolumeRoutine(
            targetMultiplier,
            dur,
            stopSourcesAtEnd: !_transitUsesSameClipDip,
            restartBreathingOnComplete: false));
    }

    /// <summary>
    /// Attiva il drone sottile della gola relativistica all'ingresso della Fase 3.
    /// </summary>
    public void EnterWormholeTunnelAudio(float tunnelDuration)
    {
        EnsureMixerSnapshots();
        if (enableWormholeLowpass && wormholeSnapshot != null)
        {
            wormholeSnapshot.TransitionTo(0.25f);
        }

        float droneFadeIn = Mathf.Min(wormholeDroneFadeInDuration, Mathf.Max(0.35f, tunnelDuration * 0.35f));
        StartWormholeDrone(droneFadeIn);
    }

    /// <summary>
    /// Completa la transizione all'apertura della Fase 4 (comparsa del nuovo pianeta 3D):
    /// riapre lo snapshot normale (Lowpass -&gt; 22 kHz), sfuma il drone e avvia il fade-in
    /// della nuova traccia (o risale dolcemente in caso di dip &amp; filter sulla stessa clip).
    /// </summary>
    public void CompleteWormholeArrivalAudio(AudioClip arrivalPlanetClip, float fadeInDuration = -1f)
    {
        if (!_isInWormholeTransit) return;

        EnsureMixerSnapshots();
        float resolvedFadeIn = fadeInDuration >= 0f ? Mathf.Max(0.1f, fadeInDuration) : arrivalFadeInDuration;
        float filterRestoreDur = Mathf.Max(resolvedFadeIn, wormholeFilterRestoreDuration);

        bool wasSameClipDip = _transitUsesSameClipDip;
        _isInWormholeTransit = false;
        _transitUsesSameClipDip = false;

        if (_transitMusicCoroutine != null)
        {
            StopCoroutine(_transitMusicCoroutine);
            _transitMusicCoroutine = null;
        }

        TransitionToMixerSnapshot(normalSnapshot, filterRestoreDur);
        StopWormholeDrone(Mathf.Max(0.25f, wormholeDroneFadeOutDuration));

        AudioSource activeSource = GetActiveMusicSource();
        if (wasSameClipDip && arrivalPlanetClip != null && activeSource != null && activeSource.clip == arrivalPlanetClip)
        {
            _isInBreathingSilence = false;
            if (!activeSource.isPlaying)
            {
                activeSource.UnPause();
                if (!activeSource.isPlaying) activeSource.Play();
            }
            if (_baseMusicSourceVolume < 0.01f) _baseMusicSourceVolume = 1f;

            _transitMusicCoroutine = StartCoroutine(WormholeTransitVolumeRoutine(
                1.0f,
                resolvedFadeIn,
                stopSourcesAtEnd: false,
                restartBreathingOnComplete: enableMusicBreathingCycle));
            return;
        }

        // Soluzione A: brano distinto (oppure ripartenza pulita dopo silenzio di respiro)
        _transitMultiplier = 1.0f;
        if (arrivalPlanetClip != null)
        {
            if (activeSource != null && activeSource.clip == arrivalPlanetClip && _isInBreathingSilence)
            {
                WakeUpMusicFromSilence(activeSource, resolvedFadeIn);
            }
            else
            {
                _baseMusicSourceVolume = 0f;
                PlayMusic(arrivalPlanetClip, resolvedFadeIn, restartCycle: true);
            }
        }
        else
        {
            StopMusic(Mathf.Min(0.5f, resolvedFadeIn));
        }
    }

    private IEnumerator WormholeTransitVolumeRoutine(
        float targetMultiplier,
        float duration,
        bool stopSourcesAtEnd,
        bool restartBreathingOnComplete)
    {
        float startMult = _transitMultiplier;
        AudioSource activeSource = GetActiveMusicSource();
        AudioSource inactiveSource = activeSource == musicSourceA ? musicSourceB : musicSourceA;
        bool hasInactivePlaying = inactiveSource != null && inactiveSource.isPlaying && inactiveSource.volume > 0.0001f;
        float inactiveStartVol = hasInactivePlaying ? inactiveSource.volume : 0f;

        float timer = 0f;

        if (duration <= 0f)
        {
            _transitMultiplier = targetMultiplier;
            ApplyMusicVolume();
            if (hasInactivePlaying)
            {
                inactiveSource.volume = 0f;
                inactiveSource.Stop();
                inactiveSource.clip = null;
            }
        }
        else
        {
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / duration);
                float ease = EvaluateCosineEase(t);
                _transitMultiplier = Mathf.Lerp(startMult, targetMultiplier, ease);
                ApplyMusicVolume();

                // Se un vecchio crossfade era ancora in corso, spegne gradualmente la sorgente inattiva senza salti
                if (hasInactivePlaying)
                {
                    inactiveSource.volume = inactiveStartVol * (1f - ease);
                }
                yield return null;
            }
            _transitMultiplier = targetMultiplier;
            ApplyMusicVolume();
            if (hasInactivePlaying)
            {
                inactiveSource.volume = 0f;
                inactiveSource.Stop();
                inactiveSource.clip = null;
            }
        }

        if (stopSourcesAtEnd)
        {
            _baseMusicSourceVolume = 0f;
            _isInBreathingSilence = false;
            if (musicSourceA != null) { musicSourceA.volume = 0f; musicSourceA.Stop(); musicSourceA.clip = null; }
            if (musicSourceB != null) { musicSourceB.volume = 0f; musicSourceB.Stop(); musicSourceB.clip = null; }
        }

        _transitMusicCoroutine = null;

        if (restartBreathingOnComplete && enableMusicBreathingCycle)
        {
            StartBreathingCycle();
        }
    }

    private void StartWormholeDrone(float fadeInDuration)
    {
        EnsureWormholeDroneSource();
        if (_wormholeDroneSource == null) return;

        AudioClip clip = wormholeDroneClip != null ? wormholeDroneClip : ProceduralSpaceAudio.GetWormholeDroneClip();
        if (clip == null) return;

        if (_wormholeDroneSource.clip != clip)
        {
            _wormholeDroneSource.clip = clip;
        }
        if (!_wormholeDroneSource.isPlaying)
        {
            _wormholeDroneSource.volume = 0f;
            _wormholeDroneSource.Play();
        }

        if (_droneCoroutine != null)
        {
            StopCoroutine(_droneCoroutine);
        }
        _droneCoroutine = StartCoroutine(FadeWormholeDroneRoutine(wormholeDroneMaxVolume, fadeInDuration, stopAtEnd: false));
    }

    private void StopWormholeDrone(float fadeOutDuration)
    {
        if (_wormholeDroneSource == null) return;
        if (_droneCoroutine != null)
        {
            StopCoroutine(_droneCoroutine);
            _droneCoroutine = null;
        }
        if (!_wormholeDroneSource.isPlaying && _wormholeDroneSource.volume <= 0.0001f) return;

        _droneCoroutine = StartCoroutine(FadeWormholeDroneRoutine(0f, fadeOutDuration, stopAtEnd: true));
    }

    private IEnumerator FadeWormholeDroneRoutine(float targetVolume, float duration, bool stopAtEnd)
    {
        float startVol = _wormholeDroneSource != null ? _wormholeDroneSource.volume : 0f;
        float timer = 0f;

        if (duration <= 0f)
        {
            if (_wormholeDroneSource != null) _wormholeDroneSource.volume = targetVolume;
        }
        else
        {
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / duration);
                if (_wormholeDroneSource != null)
                {
                    _wormholeDroneSource.volume = Mathf.Lerp(startVol, targetVolume, EvaluateCosineEase(t));
                }
                yield return null;
            }
            if (_wormholeDroneSource != null) _wormholeDroneSource.volume = targetVolume;
        }

        if (stopAtEnd && _wormholeDroneSource != null)
        {
            _wormholeDroneSource.volume = 0f;
            _wormholeDroneSource.Stop();
        }

        _droneCoroutine = null;
    }

    public void SetMusicBreathingCycleEnabled(bool enabled)
    {
        enableMusicBreathingCycle = enabled;
        if (!enabled)
        {
            StopBreathingCycle();
            AudioSource activeSource = GetActiveMusicSource();
            if (_isInBreathingSilence && activeSource != null)
            {
                activeSource.UnPause();
                if (!activeSource.isPlaying && activeSource.clip != null) activeSource.Play();
            }
            _isInBreathingSilence = false;
            _breathingMultiplier = 1.0f;
            ApplyMusicVolume();
        }
        else
        {
            AudioSource activeSource = GetActiveMusicSource();
            if (activeSource != null && activeSource.clip != null && _breathingCoroutine == null)
            {
                StartBreathingCycle();
            }
        }
    }

    private void StartBreathingCycle()
    {
        StopBreathingCycle();
        _breathingCoroutine = StartCoroutine(MusicBreathingCycleRoutine());
    }

    private void StopBreathingCycle()
    {
        if (_breathingCoroutine != null)
        {
            StopCoroutine(_breathingCoroutine);
            _breathingCoroutine = null;
        }
    }

    private IEnumerator MusicBreathingCycleRoutine()
    {
        while (enableMusicBreathingCycle)
        {
            // 1. Fase musicale attiva (qualche minuto di ascolto continuo)
            _isInBreathingSilence = false;
            _breathingMultiplier = 1.0f;
            ApplyMusicVolume();

            float playTimer = 0f;
            while (playTimer < musicPlayDuration)
            {
                playTimer += Time.unscaledDeltaTime;
                yield return null;
            }

            // 2. Dissolvenza lenta e naturale verso 0
            float fadeOutDur = Mathf.Max(0.5f, musicFadeOutDuration);
            float fadeTimer = 0f;
            while (fadeTimer < fadeOutDur)
            {
                fadeTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(fadeTimer / fadeOutDur);
                // Curva coseno morbida (1 -> 0)
                _breathingMultiplier = 0.5f * (1f + Mathf.Cos(Mathf.PI * t));
                ApplyMusicVolume();
                yield return null;
            }

            _breathingMultiplier = 0f;
            ApplyMusicVolume();
            _isInBreathingSilence = true;

            // Mette in pausa lo stream audio durante la quiete per risparmiare batteria su mobile
            AudioSource activeSource = GetActiveMusicSource();
            if (activeSource != null && activeSource.isPlaying)
            {
                activeSource.Pause();
            }

            // 3. Pausa di respiro: restano solo campanelle eoliche UI, tintinnii e suoni di sistema
            float silenceTimer = 0f;
            while (silenceTimer < silenceBreathingDuration)
            {
                silenceTimer += Time.unscaledDeltaTime;
                yield return null;
            }

            // 4. Rientro dolce della colonna sonora
            _isInBreathingSilence = false;
            activeSource = GetActiveMusicSource();
            if (activeSource != null && activeSource.clip != null)
            {
                activeSource.UnPause();
                if (!activeSource.isPlaying) activeSource.Play();
            }

            float fadeInDur = Mathf.Max(0.5f, musicFadeInDuration);
            fadeTimer = 0f;
            while (fadeTimer < fadeInDur)
            {
                fadeTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(fadeTimer / fadeInDur);
                _breathingMultiplier = 0.5f * (1f - Mathf.Cos(Mathf.PI * t));
                ApplyMusicVolume();
                yield return null;
            }

            _breathingMultiplier = 1.0f;
            ApplyMusicVolume();
        }

        _breathingCoroutine = null;
    }

    private AudioSource GetActiveMusicSource()
    {
        return _isUsingSourceA ? musicSourceA : musicSourceB;
    }

    private void ApplyMusicVolume()
    {
        // Durante un crossfade o fade-out attivo, la coroutine gestisce entrambe le sorgenti
        if (_crossfadeCoroutine != null || _fadeOutCoroutine != null) return;

        AudioSource activeSource = GetActiveMusicSource();
        if (activeSource != null)
        {
            activeSource.volume = _baseMusicSourceVolume * _breathingMultiplier * CurrentDuckMultiplier * _transitMultiplier;
        }
    }

    // --- UI ZEN CHIMES (Campanelle Eoliche Pentatoniche & Tintinnii Ricerche) ---
    private void EnsureChimePool()
    {
        int targetCount = Mathf.Clamp(maxChimePolyphony, 2, 8);
        AudioMixerGroup sfxGroup = sfxSource != null ? sfxSource.outputAudioMixerGroup : null;

        while (_chimeVoices.Count < targetCount)
        {
            GameObject voiceObj = new GameObject($"UIChimeVoice_{_chimeVoices.Count}");
            voiceObj.transform.SetParent(transform, false);
            AudioSource src = voiceObj.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f; // 2D UI puro
            if (sfxGroup != null) src.outputAudioMixerGroup = sfxGroup;
            _chimeVoices.Add(src);
        }
    }

    /// <summary>
    /// Riproduce un click UI semplice e discreto (usato per i bottoni interni ai pannelli o come fallback).
    /// </summary>
    public void PlaySimpleMenuClick(AudioClip simpleClickClip, float volumeScale = 1f, float pitchVariance = 0.05f)
    {
        float now = Time.unscaledTime;
        if (now - _lastMenuClickTime < 0.03f) return;
        _lastMenuClickTime = now;

        AudioClip clickToPlay = simpleClickClip != null
            ? simpleClickClip
            : (defaultMenuClickClip != null ? defaultMenuClickClip : ProceduralSpaceAudio.GetSoftClickClip());

        PlaySFX(clickToPlay, SFXCategory.MenuClick, volumeScale, pitchVariance);
    }

    /// <summary>
    /// Riproduce il suono dei tasti di navigazione tra pannelli principali:
    /// se sono trascorsi almeno `gongCooldownSeconds` (es. 6s) dall'ultimo gong,
    /// attiva il gong tibetano pentatonico con probabilità `gongTriggerProbability` (es. 25%).
    /// </summary>
    public void PlayPanelNavigationClick(AudioClip simpleClickClip, float volumeScale = 1f, float pitchVariance = 0.05f)
    {
        float now = Time.unscaledTime;
        if (now - _lastMenuClickTime < 0.03f) return;
        _lastMenuClickTime = now;

        bool cooldownElapsed = (now - _lastGongStartTime) >= gongCooldownSeconds;
        if (enableZenUISounds && cooldownElapsed && Random.value <= gongTriggerProbability)
        {
            PlayMenuWindChime(volumeScale);

            if (layerSoftClickUnderGong)
            {
                AudioClip clickToPlay = simpleClickClip != null
                    ? simpleClickClip
                    : (defaultMenuClickClip != null ? defaultMenuClickClip : ProceduralSpaceAudio.GetSoftClickClip());
                PlaySFX(clickToPlay, SFXCategory.MenuClick, volumeScale * 0.35f, pitchVariance);
            }
            return;
        }

        AudioClip normalClick = simpleClickClip != null
            ? simpleClickClip
            : (defaultMenuClickClip != null ? defaultMenuClickClip : ProceduralSpaceAudio.GetSoftClickClip());

        PlaySFX(normalClick, SFXCategory.MenuClick, volumeScale, pitchVariance);
    }

    /// <summary>
    /// Riproduce una nota di gong / campana tibetana su scala pentatonica (mai due note uguali di seguito)
    /// e aggiorna il cooldown globale anti-sovrapposizione.
    /// </summary>
    public void PlayMenuWindChime(float volumeScale = 1f)
    {
        if (!enableZenUISounds) return;

        AudioClip clip = menuWindChimeClip != null ? menuWindChimeClip : ProceduralSpaceAudio.GetWindChimeBaseClip();
        if (clip == null) return;

        float now = Time.unscaledTime;
        if (now - _lastGongStartTime < 0.05f) return;

        int noteIndex = Random.Range(0, PentatonicSemitones.Length);
        if (noteIndex == _lastMenuChimeIndex)
        {
            noteIndex = (noteIndex + Random.Range(1, PentatonicSemitones.Length)) % PentatonicSemitones.Length;
        }

        _lastMenuChimeIndex = noteIndex;
        _lastGongStartTime = now;

        float pitch = Mathf.Pow(2f, PentatonicSemitones[_lastMenuChimeIndex] / 12f);
        // Micro-variazione organica (+/- 0.5%)
        pitch *= 1f + Random.Range(-0.005f, 0.005f);

        PlayPooledChime(clip, windChimeVolume * volumeScale, pitch);
    }

    /// <summary>
    /// Riproduce un tintinnio breve, cristallino e definito per ricerche e potenziamenti.
    /// In serie rapida sale leggermente lungo la scala pentatonica per trasmettere progresso.
    /// </summary>
    public void PlayResearchTintinnio(float volumeScale = 1f)
    {
        if (!enableZenUISounds) return;

        AudioClip clip = researchTintinnioClip != null ? researchTintinnioClip : ProceduralSpaceAudio.GetResearchTintinnioBaseClip();
        if (clip == null) return;

        float now = Time.unscaledTime;
        // Micro-throttle per tenere pulito il suono durante hold-to-buy molto rapidi
        if (now - _lastResearchChimeTime < 0.045f) return;

        if (now - _lastResearchChimeTime <= 0.45f)
        {
            _researchStepIndex = Mathf.Min(_researchStepIndex + 1, PentatonicSemitones.Length - 1);
        }
        else if (now - _lastResearchChimeTime > 0.85f)
        {
            _researchStepIndex = 0;
        }
        else
        {
            _researchStepIndex = (_researchStepIndex + 1) % 3;
        }

        _lastResearchChimeTime = now;

        float pitch = Mathf.Pow(2f, PentatonicSemitones[_researchStepIndex] / 12f);
        pitch *= 1f + Random.Range(-0.01f, 0.01f);

        PlayPooledChime(clip, researchTintinnioVolume * volumeScale, pitch);
    }

    private void PlayPooledChime(AudioClip clip, float volume, float pitch)
    {
        EnsureChimePool();
        if (_chimeVoices.Count == 0) return;

        // Cerca una voce libera prima di riciclare la più vecchia (Voice Limiting)
        AudioSource chosen = null;
        for (int i = 0; i < _chimeVoices.Count; i++)
        {
            int idx = (_nextChimeVoiceIndex + i) % _chimeVoices.Count;
            if (!_chimeVoices[idx].isPlaying)
            {
                chosen = _chimeVoices[idx];
                _nextChimeVoiceIndex = (idx + 1) % _chimeVoices.Count;
                break;
            }
        }

        if (chosen == null)
        {
            chosen = _chimeVoices[_nextChimeVoiceIndex];
            _nextChimeVoiceIndex = (_nextChimeVoiceIndex + 1) % _chimeVoices.Count;
            chosen.Stop();
        }

        if (sfxSource != null && chosen.outputAudioMixerGroup != sfxSource.outputAudioMixerGroup)
        {
            chosen.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
        }

        chosen.clip = clip;
        chosen.pitch = pitch;
        chosen.volume = Mathf.Clamp01(volume);
        chosen.Play();
    }

    // --- SFX SYSTEM ---
    public float GetCategoryVolumeMultiplier(SFXCategory category)
    {
        switch (category)
        {
            case SFXCategory.MenuClick: return menuClickVolume;
            case SFXCategory.TibetanGong: return windChimeVolume;
            case SFXCategory.ResearchTintinnio: return researchTintinnioVolume;
            case SFXCategory.AsteroidSubThump: return asteroidSubThumpVolume;
            case SFXCategory.EnergyTap: return energyTapVolume;
            case SFXCategory.StationConstruction: return stationConstructionVolume;
            case SFXCategory.ObjectiveBell: return objectiveBellVolume;
            case SFXCategory.LaunchAndSystem: return launchAndSystemVolume;
            case SFXCategory.General:
            default:
                return 1f;
        }
    }

    public void PlaySFX(AudioClip clip, SFXCategory category, float volumeScale = 1f, float pitchVariance = 0f)
    {
        float effectiveVolume = Mathf.Max(0f, volumeScale * GetCategoryVolumeMultiplier(category));
        PlaySFX(clip, effectiveVolume, pitchVariance);
    }

    public void PlaySFX(AudioClip clip, float volumeScale = 1f, float pitchVariance = 0f)
    {
        if (clip == null || sfxSource == null) return;

        // Piccola variazione di pitch per evitare l'effetto "mitragliatrice" robotica
        if (pitchVariance > 0)
        {
            sfxSource.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
        }
        else
        {
            sfxSource.pitch = 1f;
        }

        sfxSource.PlayOneShot(clip, Mathf.Max(0f, volumeScale));
    }

    // --- VACUUM OF SPACE & ASTEROID AUDIO SYSTEM ---
    /// <summary>
    /// Attiva l'effetto di impatto cosmico per gli asteroidi:
    /// 1. Sub-Thump a bassissima frequenza (nessun boom atmosferico nel vuoto).
    /// 2. Audio Ducking improvviso (il silenzio del vuoto spaziale assorbe il suono).
    /// 3. Vibrazione aptica mirata su mobile.
    /// </summary>
    public void TriggerAsteroidImpact()
    {
        // 1. Sub-Thump sordo (conduzione solida dello scafo)
        PlaySubThump();

        // 2. Audio Ducking improvviso (silenzio cosmico)
        if (_duckCoroutine != null) StopCoroutine(_duckCoroutine);
        _duckCoroutine = StartCoroutine(AsteroidDuckingRoutine());

        // 3. Feedback aptico secco su mobile
        if (enableHaptics)
        {
            HapticFeedbackHelper.TriggerImpactPulse(40, 180);
        }
    }

    private void PlaySubThump()
    {
        AudioClip clip = asteroidSubThumpClip != null ? asteroidSubThumpClip : ProceduralSpaceAudio.GetSubThumpClip();
        if (clip != null)
        {
            PlaySFX(clip, SFXCategory.AsteroidSubThump, 1.0f, 0.04f);
        }
    }

    private IEnumerator AsteroidDuckingRoutine()
    {
        CurrentDuckMultiplier = asteroidDuckVolume;
        ApplyDuckToActiveMusic();

        // Pausa di silenzio / sospensione nel vuoto
        float timer = 0f;
        while (timer < asteroidDuckHoldDuration)
        {
            timer += Time.unscaledDeltaTime;
            yield return null;
        }

        // Dissolvenza morbida di recupero
        timer = 0f;
        while (timer < asteroidDuckRecoveryDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = timer / asteroidDuckRecoveryDuration;
            CurrentDuckMultiplier = Mathf.Lerp(asteroidDuckVolume, 1.0f, t);
            ApplyDuckToActiveMusic();
            yield return null;
        }

        CurrentDuckMultiplier = 1.0f;
        ApplyDuckToActiveMusic();
        _duckCoroutine = null;
    }

    private void ApplyDuckToActiveMusic()
    {
        ApplyMusicVolume();
    }

    // --- VOLUME CONTROL (Logaritmico per AudioMixer) ---
    public void SetMasterVolume(float sliderValue)
    {
        SetMixerVolume(MIXER_MASTER, sliderValue);
    }
    public void SetMusicVolume(float sliderValue) => SetMixerVolume(MIXER_MUSIC, sliderValue);
    public void SetSFXVolume(float sliderValue) => SetMixerVolume(MIXER_SFX, sliderValue);

    private void SetMixerVolume(string parameterName, float sliderValue)
    {
        // Convertiamo slider (0.0001 a 1) in Decibel (-80 a 0)
        // Log10(0.0001) * 20 = -80db (Mute)
        // Log10(1) * 20 = 0db (Max)
        float value = Mathf.Max(sliderValue, 0.0001f);
        float db = Mathf.Log10(value) * 20;
        
        if (mainMixer != null)
        {
            mainMixer.SetFloat(parameterName, db);
        }
        
        // Salviamo subito le preferenze
        PlayerPrefs.SetFloat(parameterName, sliderValue);
        PlayerPrefs.Save();
    }

    public float GetVolumeSetting(string parameterName)
    {
        return PlayerPrefs.GetFloat(parameterName, 0.75f); // Default 75%
    }

    private void LoadVolumeSettings()
    {
        SetMasterVolume(GetVolumeSetting(MIXER_MASTER));
        SetMusicVolume(GetVolumeSetting(MIXER_MUSIC));
        SetSFXVolume(GetVolumeSetting(MIXER_SFX));
    }
}
