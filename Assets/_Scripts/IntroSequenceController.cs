using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class IntroSequenceController : MonoBehaviour
{
    [Header("UI References")]
    public CanvasGroup blackScreen;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI introText;

    [Header("Reparenting Logic")]
    public RectTransform energyButtonRect;

    [Header("Hierarchy Targets")]
    public RectTransform fakeBottomPanel;
    public RectTransform realBottomPanel;
    public RectTransform placeholderInRealPanel;

    [Header("Generative AI Text Settings (Legacy)")]
    public float charFadeDuration = 0.3f;
    public float typingDelay = 0.04f;
    public float punctuationPause = 0.2f;
    public float hesitationChance = 0.2f;
    public float hesitationDuration = 0.3f;

    [Header("Cursor Settings")]
    public string cursorSymbol = "|";
    public float cursorBlinkSpeed = 0.3f;

    [Header("Timing Sequenza (Legacy)")]
    public float titleFadeInDuration = 2.0f;
    public float stayTime = 2.0f;
    public float fadeOutTime = 1.0f;
    public float delayBetweenTexts = 0.5f;

    [Header("Cinematic Camera")]
    public float cameraFocusOffset = 15f;
    public float cameraRotationDuration = 1.5f;

    [Header("--- REGIA CINEMATICA INTERSTELLAR ---")]
    [Tooltip("Attiva la direzione cinematica (~12s): orbita dal lato in ombra verso il terminatore, tracking del titolo, audio procedurale e tap-to-skip.")]
    [SerializeField] private bool useInterstellarDirection = true;

    [Tooltip("Se attivo, utilizza il copy narrativo cinematico invece del testo segnaposto presente nel prefab.")]
    [SerializeField] private bool overrideIntroCopy = true;

    [TextArea(3, 6)]
    [SerializeField] private string cinematicIntroCopy = "3045 d.C.\n\nEndiora è rimasta in silenzio per secoli.\nUn solo emettitore risponde ancora.";

    [Tooltip("Simbolo del cursore in modalità cinematica (se vuoto usa Cursor Symbol).")]
    [SerializeField] private string cinematicCursorSymbol = "▌";

    [Header("Tracking Tipografico Titolo")]
    [SerializeField] private bool enableTitleTracking = true;
    [SerializeField] private float titleStartTracking = 28f;
    [SerializeField] private float titleEndTracking = 10f;

    [Header("Ritmo Sequenza Cinematica (~12s)")]
    [SerializeField] private float introStartDelay = 0.25f;
    [SerializeField] private float cinematicTitleFadeIn = 1.6f;
    [SerializeField] private float cinematicTitleHold = 1.9f;
    [SerializeField] private float cinematicTitleFadeOut = 1.25f;
    [Tooltip("Anticipo con cui inizia il testo narrativo rispetto alla chiusura del titolo.")]
    [SerializeField] private float cinematicTextOverlap = 0.45f;
    [SerializeField] private float cinematicTypingDelay = 0.032f;
    [SerializeField] private float cinematicCharFadeDuration = 0.24f;
    [SerializeField] private float cinematicPunctuationPause = 0.22f;
    [SerializeField] private float cinematicNewlinePause = 0.30f;
    [SerializeField] private float cinematicIntroHold = 1.75f;
    [SerializeField] private float cinematicIntroFadeOut = 1.25f;
    [SerializeField] private float cinematicFinalRevealDuration = 1.2f;
    [Tooltip("Secondi di anticipo rispetto alla fine della dissolvenza per avviare l'emersione del primo pulsante tutorial.")]
    [SerializeField] private float tutorialHandOffLead = 0.65f;

    [Header("Sipario Luminosità (Alpha del nero)")]
    [Range(0f, 1f)] [SerializeField] private float curtainAlphaDuringTitle = 0.56f;
    [Range(0f, 1f)] [SerializeField] private float curtainAlphaDuringText = 0.24f;

    [Header("Orbita Camera di Apertura")]
    [SerializeField] private bool enableIntroCameraOrbit = true;
    [Tooltip("Offset rispetto al lato notturno perfetto per lasciar intravedere subito una falce di luce sul bordo del pianeta.")]
    [SerializeField] private float shadowLimbOffsetDegrees = 18f;
    [Tooltip("Angolo minimo di rotazione garantito anche se il sole è vicino alla camera di default.")]
    [SerializeField] private float minIntroOrbitArcDegrees = 75f;
    [Tooltip("Arretramento iniziale della camera (dolly-in morbido verso distance standard).")]
    [SerializeField] private float introDollyBackOffset = 2.0f;
    [Tooltip("Inclinazione verticale iniziale aggiuntiva rispetto a startVerticalAngle.")]
    [SerializeField] private float introPitchStartOffset = -8f;

    [Header("Audio Procedurale & Aptica Intro")]
    [SerializeField] private bool enableProceduralIntroAudio = true;
    [Range(0f, 1f)] [SerializeField] private float voidPeakVolume = 0.20f;
    [Range(0f, 1f)] [SerializeField] private float humPeakVolume = 0.16f;
    [Range(0f, 1f)] [SerializeField] private float wakePulseVolume = 0.22f;
    [SerializeField] private bool enableWakeHapticPulse = true;

    [Header("Skip / Accelerazione")]
    [SerializeField] private bool allowTapToSkip = true;
    [SerializeField] private float skipGracePeriod = 0.6f;
    [SerializeField] private float skipFadeDuration = 0.55f;
    [SerializeField] private bool showSkipHint = true;
    [SerializeField] private string skipHintLabel = "Tocca per saltare";

    // Stato runtime
    private TMP_TextInfo _currentTextInfo;
    private Image _blackScreenImage;
    private Color _blackScreenBaseColor = Color.black;
    private PlanetOrbitCamera _orbitCam;
    private Coroutine _introCoroutine;
    private Coroutine _cameraOrbitCoroutine;
    private Coroutine _audioFadeCoroutine;
    private IntroTapReceiver _tapReceiver;
    private TextMeshProUGUI _skipHintText;

    private AudioSource _voidSource;
    private AudioSource _humSource;
    private AudioSource _pulseSource;

    private bool _hasCameraOrbitLock;
    private bool _introEnding;
    private bool _introFinished;
    private bool _tutorialStarted;
    private bool _firstInputSubscribed;
    private bool _isTypingText;
    private bool _completeTypingRequested;
    private bool _skipRequested;

    private float _introStartUnscaledTime;
    private float _originalTitleTracking;
    private bool _titleTrackingCaptured;

    private float _orbitStartH;
    private float _orbitStartV;
    private float _orbitStartDist;
    private float _orbitEndH;
    private float _orbitEndV;
    private float _orbitEndDist;
    private float _orbitDeltaH;

    private void Start()
    {
        bool shouldBypass = false;

        if (GameManager.Instance != null)
        {
            if (!GameManager.Instance.IsFirstSession || GameManager.Instance.IsIntroCompleted || GameManager.Instance.EmitterCount > 0)
            {
                shouldBypass = true;
            }
        }

        if (!shouldBypass)
        {
            SaveData save = SaveManager.Load();
            if (save != null)
            {
                if (!save.isFirstSession || save.isIntroCompleted || save.isTutorialCompleted || save.emitterCount > 0 || (!string.IsNullOrEmpty(save.lifetimeEarnings) && save.lifetimeEarnings != "0"))
                {
                    shouldBypass = true;
                    if (GameManager.Instance != null)
                    {
                        GameManager.Instance.IsFirstSession = false;
                        GameManager.Instance.IsIntroCompleted = true;
                    }
                }
            }
        }

        if (shouldBypass)
        {
            BypassIntroImmediately();
            return;
        }

        SetupIntroState();
        _introStartUnscaledTime = Time.unscaledTime;

        if (useInterstellarDirection)
        {
            _introCoroutine = StartCoroutine(InterstellarIntroRoutine());
        }
        else
        {
            _introCoroutine = StartCoroutine(LegacyIntroRoutine());
        }
    }

    private void BypassIntroImmediately()
    {
        if (blackScreen != null)
        {
            _blackScreenImage = blackScreen.GetComponent<Image>();
            if (_blackScreenImage != null)
            {
                _blackScreenBaseColor = _blackScreenImage.color;
                Color c = _blackScreenBaseColor;
                c.a = 0f;
                _blackScreenImage.color = c;
            }
            blackScreen.alpha = 0f;
            blackScreen.blocksRaycasts = false;
            blackScreen.gameObject.SetActive(false);
        }

        if (titleText != null) titleText.gameObject.SetActive(false);
        if (introText != null) introText.gameObject.SetActive(false);

        ReparentButtonNow();
        if (fakeBottomPanel != null) fakeBottomPanel.gameObject.SetActive(false);
        if (UIManager.Instance != null) UIManager.Instance.SetHUDVisibility(true, 0f);

        Destroy(gameObject);
    }

    private void SetupIntroState()
    {
        if (blackScreen != null)
        {
            blackScreen.gameObject.SetActive(true);
            blackScreen.alpha = 1f;
            blackScreen.blocksRaycasts = true;
            _blackScreenImage = blackScreen.GetComponent<Image>();
            if (_blackScreenImage != null)
            {
                _blackScreenBaseColor = _blackScreenImage.color;
                SetCurtainAlpha(1f);
            }
        }

        if (titleText != null)
        {
            titleText.gameObject.SetActive(true);
            titleText.alpha = 0f;
            _originalTitleTracking = titleText.characterSpacing;
            _titleTrackingCaptured = true;
            if (useInterstellarDirection && enableTitleTracking)
            {
                titleText.characterSpacing = titleStartTracking;
            }
        }

        if (introText != null)
        {
            introText.gameObject.SetActive(true);
            introText.alpha = 0f;
        }

        // L'HUD padre resta visibile così TutorialManager gestisce la dissolvenza dei singoli elementi.
        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetHUDVisibility(true, 0f);
        }

        if (fakeBottomPanel != null) fakeBottomPanel.gameObject.SetActive(true);
    }

    #region Direction 2: Cinematica Interstellar
    private IEnumerator InterstellarIntroRoutine()
    {
        string textContent = GetResolvedIntroCopy();
        string activeCursor = string.IsNullOrEmpty(cinematicCursorSymbol) ? cursorSymbol : cinematicCursorSymbol;
        float estimatedTypingDuration = EstimateTypingDuration(textContent, cinematicTypingDelay, cinematicPunctuationPause, cinematicNewlinePause);

        // Durata complessiva stimata della sequenza per sincronizzare camera, sipario e audio
        float titlePhaseEnd = introStartDelay + cinematicTitleFadeIn + cinematicTitleHold + cinematicTitleFadeOut;
        float textStartTime = Mathf.Max(introStartDelay + cinematicTitleFadeIn, titlePhaseEnd - cinematicTextOverlap);
        float textEndTime = textStartTime + estimatedTypingDuration + cinematicIntroHold + cinematicIntroFadeOut;
        float totalTimeline = Mathf.Max(titlePhaseEnd, textEndTime) + cinematicFinalRevealDuration;
        float orbitDuration = Mathf.Max(4.0f, totalTimeline - 0.3f);

        SetupSkipControls();
        SetupIntroAudio();
        BeginIntroCameraOrbit();

        if (_cameraOrbitCoroutine != null) StopCoroutine(_cameraOrbitCoroutine);
        _cameraOrbitCoroutine = StartCoroutine(CameraOrbitRoutine(orbitDuration));

        // 1. Breve silenzio iniziale + apertura morbida del sipario sul lato in ombra di Endiora
        yield return StartCoroutine(WaitUnscaledOrSkip(introStartDelay));
        if (_skipRequested)
        {
            yield return StartCoroutine(QuickSkipRoutine());
            yield break;
        }

        // 2. Titolo "Aetheris" con tracking animato, swell sonoro Hum e sipario 1.0 -> curtainAlphaDuringTitle
        if (titleText != null)
        {
            yield return StartCoroutine(FadeTextAndCurtainRoutine(
                titleText,
                0f, 1f,
                titleStartTracking, titleEndTracking,
                1f, curtainAlphaDuringTitle,
                cinematicTitleFadeIn));
            if (_skipRequested)
            {
                yield return StartCoroutine(QuickSkipRoutine());
                yield break;
            }

            yield return StartCoroutine(WaitUnscaledOrSkip(cinematicTitleHold));
            if (_skipRequested)
            {
                yield return StartCoroutine(QuickSkipRoutine());
                yield break;
            }

            // Avvia fade-out del titolo sovrapponendo parzialmente la comparsa del testo narrativo
            float preOverlapFade = Mathf.Max(0.1f, cinematicTitleFadeOut - cinematicTextOverlap);
            StartCoroutine(FadeTitleOutRoutine(cinematicTitleFadeOut));
            StartCoroutine(FadeCurtainRoutine(curtainAlphaDuringTitle, curtainAlphaDuringText, cinematicTitleFadeOut + 0.6f));
            yield return StartCoroutine(WaitUnscaledOrSkip(preOverlapFade));
            if (_skipRequested)
            {
                yield return StartCoroutine(QuickSkipRoutine());
                yield break;
            }
        }
        else
        {
            yield return StartCoroutine(FadeCurtainRoutine(1f, curtainAlphaDuringText, 1.4f));
            if (_skipRequested)
            {
                yield return StartCoroutine(QuickSkipRoutine());
                yield break;
            }
        }

        // 3. Testo narrativo con risonanza di risveglio + micro-impulso aptico
        if (introText != null && !string.IsNullOrEmpty(textContent))
        {
            TriggerWakePulse();
            introText.alpha = 1f;

            yield return StartCoroutine(TypewriterOptimized(
                introText,
                textContent,
                activeCursor,
                cinematicTypingDelay,
                cinematicCharFadeDuration,
                cinematicPunctuationPause,
                cinematicNewlinePause,
                useUnscaledTime: true));

            if (_skipRequested)
            {
                yield return StartCoroutine(QuickSkipRoutine());
                yield break;
            }

            yield return StartCoroutine(BlinkCursorUnscaled(introText, cinematicIntroHold));
            if (_skipRequested)
            {
                yield return StartCoroutine(QuickSkipRoutine());
                yield break;
            }

            yield return StartCoroutine(FadeTextAlphaUnscaled(introText, 1f, 0f, cinematicIntroFadeOut));
            if (_skipRequested)
            {
                yield return StartCoroutine(QuickSkipRoutine());
                yield break;
            }
        }

        // 4. Apertura finale completa del sipario e dissolvenza audio intro
        _introEnding = true;
        FadeOutIntroAudio(cinematicFinalRevealDuration);
        FadeOutSkipHint(0.35f);

        float revealStartAlpha = GetCurtainAlpha();
        float preHandOffWait = Mathf.Max(0f, cinematicFinalRevealDuration - tutorialHandOffLead);

        if (blackScreen != null && cinematicFinalRevealDuration > 0.01f)
        {
            StartCoroutine(FadeCurtainFinalRoutine(revealStartAlpha, 0f, cinematicFinalRevealDuration));
        }

        if (preHandOffWait > 0f)
        {
            yield return new WaitForSecondsRealtime(preHandOffWait);
        }

        if (blackScreen != null)
        {
            blackScreen.blocksRaycasts = false;
        }

        HandOffToTutorial();

        float remainingReveal = Mathf.Max(0f, cinematicFinalRevealDuration - preHandOffWait);
        if (remainingReveal > 0f)
        {
            yield return new WaitForSecondsRealtime(remainingReveal);
        }

        // Attesa completamento orbita camera se ancora negli ultimi decimi di secondo
        if (_cameraOrbitCoroutine != null)
        {
            yield return _cameraOrbitCoroutine;
        }

        CompleteIntroVisuals();
    }

    private IEnumerator FadeTextAndCurtainRoutine(
        TextMeshProUGUI text,
        float alphaStart,
        float alphaEnd,
        float trackingStart,
        float trackingEnd,
        float curtainStart,
        float curtainEnd,
        float duration)
    {
        if (duration <= 0.01f)
        {
            if (text != null)
            {
                text.alpha = alphaEnd;
                if (enableTitleTracking) text.characterSpacing = trackingEnd;
            }
            SetCurtainAlpha(curtainEnd);
            yield break;
        }

        float timer = 0f;
        if (text != null)
        {
            text.alpha = alphaStart;
            if (enableTitleTracking) text.characterSpacing = trackingStart;
        }
        SetCurtainAlpha(curtainStart);

        while (timer < duration && !_skipRequested)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float ease = EvaluateSmoothSineEase(t);

            if (text != null)
            {
                text.alpha = Mathf.Lerp(alphaStart, alphaEnd, ease);
                if (enableTitleTracking)
                {
                    text.characterSpacing = Mathf.Lerp(trackingStart, trackingEnd, EvaluateCubicEaseOut(t));
                }
            }

            SetCurtainAlpha(Mathf.Lerp(curtainStart, curtainEnd, ease));

            yield return null;
        }

        if (!_skipRequested)
        {
            if (text != null)
            {
                text.alpha = alphaEnd;
                if (enableTitleTracking) text.characterSpacing = trackingEnd;
            }
            SetCurtainAlpha(curtainEnd);
        }
    }

    private IEnumerator FadeTitleOutRoutine(float duration)
    {
        if (titleText == null) yield break;
        float startAlpha = titleText.alpha;
        float startTracking = titleText.characterSpacing;
        float targetTracking = enableTitleTracking ? titleEndTracking - 3f : startTracking;

        float timer = 0f;
        while (timer < duration && !_skipRequested && !_introFinished)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float ease = EvaluateSmoothSineEase(t);

            if (titleText != null)
            {
                titleText.alpha = Mathf.Lerp(startAlpha, 0f, ease);
                if (enableTitleTracking)
                {
                    titleText.characterSpacing = Mathf.Lerp(startTracking, targetTracking, ease);
                }
            }
            yield return null;
        }

        if (!_skipRequested && titleText != null)
        {
            titleText.alpha = 0f;
        }
    }

    private IEnumerator FadeCurtainRoutine(float startAlpha, float endAlpha, float duration)
    {
        if (blackScreen == null || duration <= 0.01f)
        {
            SetCurtainAlpha(endAlpha);
            yield break;
        }

        float timer = 0f;
        while (timer < duration && !_skipRequested && !_introEnding && !_introFinished)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float ease = EvaluateSmoothSineEase(t);
            SetCurtainAlpha(Mathf.Lerp(startAlpha, endAlpha, ease));
            yield return null;
        }
    }

    private IEnumerator FadeCurtainFinalRoutine(float startAlpha, float endAlpha, float duration)
    {
        if (blackScreen == null || duration <= 0.01f)
        {
            SetCurtainAlpha(endAlpha);
            yield break;
        }

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            SetCurtainAlpha(Mathf.Lerp(startAlpha, endAlpha, EvaluateSmoothSineEase(t)));
            yield return null;
        }
        SetCurtainAlpha(endAlpha);
    }

    private float GetCurtainAlpha()
    {
        if (_blackScreenImage != null) return _blackScreenImage.color.a;
        return blackScreen != null ? blackScreen.alpha : 0f;
    }

    private void SetCurtainAlpha(float alpha)
    {
        float clamped = Mathf.Clamp01(alpha);
        if (_blackScreenImage != null)
        {
            Color c = _blackScreenBaseColor;
            c.a = clamped;
            _blackScreenImage.color = c;
            if (blackScreen != null) blackScreen.alpha = 1f;
        }
        else if (blackScreen != null)
        {
            blackScreen.alpha = clamped;
        }
    }

    private IEnumerator QuickSkipRoutine()
    {
        if (_introEnding || _introFinished) yield break;
        _introEnding = true;

        FadeOutIntroAudio(skipFadeDuration);
        FadeOutSkipHint(0.18f);

        if (_cameraOrbitCoroutine != null)
        {
            StopCoroutine(_cameraOrbitCoroutine);
            _cameraOrbitCoroutine = null;
        }

        float titleStart = titleText != null ? titleText.alpha : 0f;
        float introStart = introText != null ? introText.alpha : 0f;
        float curtainStart = GetCurtainAlpha();

        float camStartH = _orbitCam != null ? _orbitCam.CurrentAngleH : _orbitEndH;
        float camStartV = _orbitCam != null ? _orbitCam.CurrentAngleV : _orbitEndV;
        float camStartDist = _orbitCam != null ? _orbitCam.CurrentDistance : _orbitEndDist;
        float camDeltaH = Mathf.DeltaAngle(camStartH, _orbitEndH);

        float timer = 0f;
        float duration = Mathf.Max(0.15f, skipFadeDuration);
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float ease = EvaluateCubicEaseOut(t);

            if (titleText != null) titleText.alpha = Mathf.Lerp(titleStart, 0f, ease);
            if (introText != null) introText.alpha = Mathf.Lerp(introStart, 0f, ease);
            SetCurtainAlpha(Mathf.Lerp(curtainStart, 0f, ease));

            if (_hasCameraOrbitLock && _orbitCam != null)
            {
                float h = camStartH + camDeltaH * ease;
                float v = Mathf.Lerp(camStartV, _orbitEndV, ease);
                float d = Mathf.Lerp(camStartDist, _orbitEndDist, ease);
                _orbitCam.ApplyOrbitalPoseImmediate(h, v, d);
            }

            yield return null;
        }

        if (_hasCameraOrbitLock && _orbitCam != null)
        {
            _orbitCam.ApplyOrbitalPoseImmediate(_orbitEndH, _orbitEndV, _orbitEndDist);
        }

        if (blackScreen != null)
        {
            blackScreen.alpha = 0f;
            blackScreen.blocksRaycasts = false;
        }

        HandOffToTutorial();
        CompleteIntroVisuals();
    }

    private void CompleteIntroVisuals()
    {
        if (_introFinished) return;
        _introFinished = true;

        if (titleText != null)
        {
            titleText.alpha = 0f;
            if (_titleTrackingCaptured)
            {
                titleText.characterSpacing = _originalTitleTracking;
            }
            titleText.gameObject.SetActive(false);
        }

        if (introText != null)
        {
            introText.alpha = 0f;
            introText.gameObject.SetActive(false);
        }

        if (blackScreen != null)
        {
            SetCurtainAlpha(0f);
            blackScreen.alpha = 0f;
            blackScreen.blocksRaycasts = false;
            blackScreen.gameObject.SetActive(false);
        }

        RemoveSkipControls();
        ReleaseCameraOrbitControl(syncFromTransform: true);
    }

    private void HandOffToTutorial()
    {
        if (_tutorialStarted) return;
        _tutorialStarted = true;

        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.StartTutorialSequence();
        }

        if (GameManager.Instance != null && !_firstInputSubscribed)
        {
            _firstInputSubscribed = true;
            GameManager.Instance.OnFirstInput += OnFirstInteraction;
        }
    }
    #endregion

    #region Legacy Direction Fallback
    private IEnumerator LegacyIntroRoutine()
    {
        yield return new WaitForSecondsRealtime(0.5f);

        if (titleText != null)
        {
            yield return StartCoroutine(FadeTextAlphaUnscaled(titleText, 0f, 1f, titleFadeInDuration));
            yield return new WaitForSecondsRealtime(stayTime);
            yield return StartCoroutine(FadeTextAlphaUnscaled(titleText, 1f, 0f, fadeOutTime));
        }

        yield return new WaitForSecondsRealtime(delayBetweenTexts);

        if (introText != null)
        {
            string originalIntro = introText.text;
            introText.alpha = 1f;

            yield return StartCoroutine(TypewriterOptimized(
                introText,
                originalIntro,
                cursorSymbol,
                typingDelay,
                charFadeDuration,
                punctuationPause,
                punctuationPause * 0.5f,
                useUnscaledTime: true));
            yield return StartCoroutine(BlinkCursorUnscaled(introText, stayTime));
            yield return StartCoroutine(FadeTextAlphaUnscaled(introText, 1f, 0f, fadeOutTime));
        }

        if (blackScreen != null)
        {
            StartCoroutine(FadeCanvasGroupUnscaled(blackScreen, 1f, 0f, 2.0f));
        }

        yield return new WaitForSecondsRealtime(1.5f);
        if (blackScreen != null) blackScreen.blocksRaycasts = false;

        HandOffToTutorial();
    }
    #endregion

    #region Camera Orbit Choreography
    private void BeginIntroCameraOrbit()
    {
        if (!enableIntroCameraOrbit) return;

        _orbitCam = PlanetOrbitCamera.Instance;
        if (_orbitCam == null) _orbitCam = FindFirstObjectByType<PlanetOrbitCamera>();
        if (_orbitCam == null || _orbitCam.CurrentTarget == null) return;

        _orbitEndH = _orbitCam.startAngle;
        _orbitEndV = Mathf.Clamp(_orbitCam.startVerticalAngle, -_orbitCam.maxVerticalAngleSouth, _orbitCam.maxVerticalAngleNorth);
        _orbitEndDist = Mathf.Clamp(_orbitCam.distance, _orbitCam.minDistance, _orbitCam.maxDistance);

        bool hasSun = _orbitCam.TryGetShadowSideAngleH(out float shadowAngleH);
        float candidateStartH = hasSun ? (shadowAngleH + shadowLimbOffsetDegrees) : (_orbitEndH - minIntroOrbitArcDegrees);
        float delta = Mathf.DeltaAngle(candidateStartH, _orbitEndH);

        // Garantisce sempre una spazzata orbitale significativa verso l'emisfero illuminato
        if (Mathf.Abs(delta) < minIntroOrbitArcDegrees)
        {
            float sign = delta >= 0f ? 1f : -1f;
            if (Mathf.Abs(delta) < 0.01f) sign = 1f;
            candidateStartH = _orbitEndH - (sign * minIntroOrbitArcDegrees);
            delta = Mathf.DeltaAngle(candidateStartH, _orbitEndH);
        }

        _orbitStartH = candidateStartH;
        _orbitDeltaH = delta;
        _orbitStartV = Mathf.Clamp(_orbitEndV + introPitchStartOffset, -_orbitCam.maxVerticalAngleSouth, _orbitCam.maxVerticalAngleNorth);
        _orbitStartDist = Mathf.Min(_orbitEndDist + introDollyBackOffset, _orbitCam.maxDistance + 1.2f);

        _orbitCam.BeginExternalCinematic();
        _hasCameraOrbitLock = true;
        _orbitCam.ApplyOrbitalPoseImmediate(_orbitStartH, _orbitStartV, _orbitStartDist);
    }

    private IEnumerator CameraOrbitRoutine(float duration)
    {
        if (!_hasCameraOrbitLock || _orbitCam == null || duration <= 0.01f) yield break;

        float timer = 0f;
        while (timer < duration && !_skipRequested)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float ease = EvaluateSmoothSineEase(t);

            float currentH = _orbitStartH + _orbitDeltaH * ease;
            float currentV = Mathf.Lerp(_orbitStartV, _orbitEndV, ease);
            float currentDist = Mathf.Lerp(_orbitStartDist, _orbitEndDist, EvaluateCubicEaseOut(t));

            _orbitCam.ApplyOrbitalPoseImmediate(currentH, currentV, currentDist);
            yield return null;
        }

        if (!_skipRequested && _hasCameraOrbitLock && _orbitCam != null)
        {
            _orbitCam.ApplyOrbitalPoseImmediate(_orbitEndH, _orbitEndV, _orbitEndDist);
        }

        _cameraOrbitCoroutine = null;
    }

    private void ReleaseCameraOrbitControl(bool syncFromTransform)
    {
        if (!_hasCameraOrbitLock) return;
        _hasCameraOrbitLock = false;

        if (_orbitCam != null)
        {
            _orbitCam.EndExternalCinematic(syncFromCurrentTransform: syncFromTransform);
        }
    }
    #endregion

    #region Procedural Audio & Haptics
    private void SetupIntroAudio()
    {
        if (!enableProceduralIntroAudio) return;

        AudioMixerGroup sfxGroup = ResolveSfxMixerGroup();

        _voidSource = CreateIntroAudioSource("IntroVoidSource", ProceduralSpaceAudio.GetVoidClip(), loop: true, sfxGroup);
        _humSource = CreateIntroAudioSource("IntroHumSource", ProceduralSpaceAudio.GetHumClip(), loop: true, sfxGroup);
        _pulseSource = CreateIntroAudioSource("IntroPulseSource", ProceduralSpaceAudio.GetSubThumpClip(), loop: false, sfxGroup);

        if (_voidSource != null) _voidSource.Play();
        if (_humSource != null) _humSource.Play();

        if (_audioFadeCoroutine != null) StopCoroutine(_audioFadeCoroutine);
        _audioFadeCoroutine = StartCoroutine(IntroAudioEnvelopeRoutine());
    }

    private AudioMixerGroup ResolveSfxMixerGroup()
    {
        if (AudioManager.Instance == null || AudioManager.Instance.MainMixer == null) return null;
        AudioMixerGroup[] groups = AudioManager.Instance.MainMixer.FindMatchingGroups("SFX");
        if (groups != null && groups.Length > 0) return groups[0];
        return null;
    }

    private AudioSource CreateIntroAudioSource(string sourceName, AudioClip clip, bool loop, AudioMixerGroup mixerGroup)
    {
        if (clip == null) return null;

        GameObject go = new GameObject(sourceName);
        go.transform.SetParent(transform, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = loop;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = 0f;
        if (mixerGroup != null) src.outputAudioMixerGroup = mixerGroup;
        return src;
    }

    private IEnumerator IntroAudioEnvelopeRoutine()
    {
        float timer = 0f;
        float humDelay = introStartDelay;
        float humFadeIn = Mathf.Max(0.4f, cinematicTitleFadeIn * 1.15f);
        float voidFadeIn = 1.0f;

        while (!_introEnding && !_introFinished)
        {
            timer += Time.unscaledDeltaTime;

            if (_voidSource != null)
            {
                float vt = Mathf.Clamp01(timer / voidFadeIn);
                _voidSource.volume = EvaluateSmoothSineEase(vt) * voidPeakVolume;
            }

            if (_humSource != null)
            {
                float ht = Mathf.Clamp01((timer - humDelay) / humFadeIn);
                _humSource.volume = EvaluateSmoothSineEase(ht) * humPeakVolume;
            }

            yield return null;
        }
    }

    private void TriggerWakePulse()
    {
        if (enableProceduralIntroAudio && _pulseSource != null && _pulseSource.clip != null)
        {
            _pulseSource.volume = wakePulseVolume;
            _pulseSource.Play();
        }

        if (enableWakeHapticPulse)
        {
            HapticFeedbackHelper.TriggerImpactPulse(28, 120);
        }
    }

    private void FadeOutIntroAudio(float duration)
    {
        if (_audioFadeCoroutine != null)
        {
            StopCoroutine(_audioFadeCoroutine);
            _audioFadeCoroutine = null;
        }

        if (_voidSource == null && _humSource == null) return;
        _audioFadeCoroutine = StartCoroutine(FadeOutIntroAudioRoutine(duration));
    }

    private IEnumerator FadeOutIntroAudioRoutine(float duration)
    {
        float startVoid = _voidSource != null ? _voidSource.volume : 0f;
        float startHum = _humSource != null ? _humSource.volume : 0f;
        float timer = 0f;
        float safeDuration = Mathf.Max(0.15f, duration);

        while (timer < safeDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / safeDuration);
            float inv = 1f - EvaluateSmoothSineEase(t);

            if (_voidSource != null) _voidSource.volume = startVoid * inv;
            if (_humSource != null) _humSource.volume = startHum * inv;
            yield return null;
        }

        CleanupIntroAudio();
        _audioFadeCoroutine = null;
    }

    private void CleanupIntroAudio()
    {
        if (_voidSource != null)
        {
            _voidSource.Stop();
            Destroy(_voidSource.gameObject);
            _voidSource = null;
        }
        if (_humSource != null)
        {
            _humSource.Stop();
            Destroy(_humSource.gameObject);
            _humSource = null;
        }
        if (_pulseSource != null)
        {
            _pulseSource.Stop();
            Destroy(_pulseSource.gameObject);
            _pulseSource = null;
        }
    }
    #endregion

    #region Skip / Tap Handling
    private void SetupSkipControls()
    {
        if (!allowTapToSkip || blackScreen == null) return;

        _tapReceiver = blackScreen.GetComponent<IntroTapReceiver>();
        if (_tapReceiver == null)
        {
            _tapReceiver = blackScreen.gameObject.AddComponent<IntroTapReceiver>();
        }
        _tapReceiver.Initialize(OnIntroScreenTapped);

        if (showSkipHint && _skipHintText == null)
        {
            CreateSkipHintLabel();
        }
    }

    private void CreateSkipHintLabel()
    {
        if (blackScreen == null || introText == null) return;

        Transform parent = blackScreen.transform.parent != null ? blackScreen.transform.parent : blackScreen.transform;
        GameObject hintGO = new GameObject("IntroSkipHint");
        hintGO.transform.SetParent(parent, false);
        hintGO.transform.SetAsLastSibling();

        RectTransform rect = hintGO.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 110f);
        rect.sizeDelta = new Vector2(420f, 40f);

        _skipHintText = hintGO.AddComponent<TextMeshProUGUI>();
        _skipHintText.text = skipHintLabel;
        _skipHintText.font = introText.font;
        _skipHintText.fontSize = 20f;
        _skipHintText.characterSpacing = 6f;
        _skipHintText.alignment = TextAlignmentOptions.Center;
        _skipHintText.raycastTarget = false;
        _skipHintText.color = new Color(0.75f, 0.88f, 1f, 0.36f);
    }

    private void FadeOutSkipHint(float duration)
    {
        if (_skipHintText == null) return;
        StartCoroutine(FadeTextAlphaUnscaled(_skipHintText, _skipHintText.alpha, 0f, duration));
    }

    private void RemoveSkipControls()
    {
        if (_tapReceiver != null)
        {
            Destroy(_tapReceiver);
            _tapReceiver = null;
        }

        if (_skipHintText != null)
        {
            Destroy(_skipHintText.gameObject);
            _skipHintText = null;
        }
    }

    private void OnIntroScreenTapped()
    {
        if (!allowTapToSkip || _introEnding || _introFinished) return;
        if (Time.unscaledTime - _introStartUnscaledTime < skipGracePeriod) return;

        if (_isTypingText && !_completeTypingRequested)
        {
            _completeTypingRequested = true;
            return;
        }

        _skipRequested = true;
    }

    private sealed class IntroTapReceiver : MonoBehaviour, IPointerClickHandler
    {
        private System.Action _onTap;

        public void Initialize(System.Action onTap)
        {
            _onTap = onTap;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            _onTap?.Invoke();
        }
    }
    #endregion

    #region Optimized Typewriter (1 UpdateVertexData / frame)
    private string GetResolvedIntroCopy()
    {
        if (overrideIntroCopy && !string.IsNullOrEmpty(cinematicIntroCopy))
        {
            return cinematicIntroCopy;
        }
        return introText != null ? introText.text : string.Empty;
    }

    private float EstimateTypingDuration(string content, float charDelay, float punctPause, float newlinePause)
    {
        if (string.IsNullOrEmpty(content)) return 0f;
        float total = 0f;
        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];
            total += charDelay;
            if (c == '\n')
            {
                total += newlinePause;
            }
            else if (IsSingleSentencePunctuation(content, i))
            {
                total += punctPause;
            }
            else if (c == ',' || c == ';')
            {
                total += punctPause * 0.5f;
            }
        }
        return total;
    }

    private bool IsSingleSentencePunctuation(string content, int index)
    {
        char c = content[index];
        if (c == '?' || c == '!' || c == ':') return true;
        if (c != '.') return false;

        // Evita la pausa tripla sui puntini di sospensione ("...") mettendo la pausa solo sull'ultimo punto.
        bool nextIsDot = (index + 1 < content.Length) && content[index + 1] == '.';
        return !nextIsDot;
    }

    private IEnumerator TypewriterOptimized(
        TextMeshProUGUI targetText,
        string content,
        string activeCursor,
        float charDelay,
        float fadeDur,
        float punctPause,
        float newlinePause,
        bool useUnscaledTime)
    {
        _isTypingText = true;
        _completeTypingRequested = false;

        targetText.text = content + activeCursor;
        targetText.ForceMeshUpdate();

        _currentTextInfo = targetText.textInfo;
        int totalChars = _currentTextInfo.characterCount;
        int contentLen = Mathf.Min(content.Length, Mathf.Max(0, totalChars - activeCursor.Length));

        for (int i = 0; i < totalChars; i++)
        {
            SetCharAlpha(targetText, i, 0);
        }
        targetText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);

        float[] charStartTime = new float[contentLen];
        for (int i = 0; i < contentLen; i++) charStartTime[i] = -1f;

        int nextCharIndex = 0;
        float elapsed = 0f;
        float nextRevealTime = 0f;
        float safeFade = Mathf.Max(0.01f, fadeDur);

        while (!_skipRequested)
        {
            if (_completeTypingRequested)
            {
                for (int i = 0; i < contentLen; i++)
                {
                    SetCharAlpha(targetText, i, 255);
                }
                targetText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
                break;
            }

            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            elapsed += dt;
            bool meshDirty = false;

            while (nextCharIndex < contentLen && elapsed >= nextRevealTime)
            {
                charStartTime[nextCharIndex] = elapsed;

                char c = content[nextCharIndex];
                float delay = charDelay;
                if (c == '\n')
                {
                    delay += newlinePause;
                }
                else if (IsSingleSentencePunctuation(content, nextCharIndex))
                {
                    delay += punctPause;
                }
                else if (c == ',' || c == ';')
                {
                    delay += punctPause * 0.5f;
                }
                else if (!useInterstellarDirection && c == ' ' && Random.value < hesitationChance)
                {
                    delay += hesitationDuration;
                }

                nextRevealTime = elapsed + delay;
                nextCharIndex++;
                meshDirty = true;
            }

            bool anyStillFading = false;
            for (int i = 0; i < nextCharIndex; i++)
            {
                float started = charStartTime[i];
                if (started < 0f) continue;

                float age = elapsed - started;
                if (age < safeFade)
                {
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(age / safeFade) * 255f);
                    SetCharAlpha(targetText, i, a);
                    anyStillFading = true;
                    meshDirty = true;
                }
                else if (age - dt < safeFade)
                {
                    SetCharAlpha(targetText, i, 255);
                    meshDirty = true;
                }
            }

            if (meshDirty)
            {
                targetText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            }

            if (nextCharIndex >= contentLen && !anyStillFading)
            {
                break;
            }

            yield return null;
        }

        _isTypingText = false;
        _completeTypingRequested = false;
    }

    private IEnumerator BlinkCursorUnscaled(TextMeshProUGUI targetText, float duration)
    {
        if (targetText == null || targetText.textInfo.characterCount == 0) yield break;

        int cursorIndex = targetText.textInfo.characterCount - 1;
        float elapsed = 0f;
        float blinkTimer = 0f;
        bool isVisible = true;
        float speed = Mathf.Max(0.08f, cursorBlinkSpeed);

        SetCharAlpha(targetText, cursorIndex, 255);
        targetText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);

        while (elapsed < duration && !_skipRequested)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            blinkTimer += dt;
            if (blinkTimer >= speed)
            {
                blinkTimer -= speed;
                isVisible = !isVisible;
                SetCharAlpha(targetText, cursorIndex, isVisible ? (byte)255 : (byte)0);
                targetText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            }
            yield return null;
        }

        SetCharAlpha(targetText, cursorIndex, 0);
        targetText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }

    private void SetCharAlpha(TextMeshProUGUI txt, int charIndex, byte alpha)
    {
        if (charIndex < 0 || charIndex >= txt.textInfo.characterCount) return;
        TMP_CharacterInfo cInfo = txt.textInfo.characterInfo[charIndex];
        if (!cInfo.isVisible) return;
        int materialIndex = cInfo.materialReferenceIndex;
        int vertexIndex = cInfo.vertexIndex;
        Color32[] vertexColors = txt.textInfo.meshInfo[materialIndex].colors32;
        for (int i = 0; i < 4; i++)
        {
            Color32 baseColor = vertexColors[vertexIndex + i];
            baseColor.a = alpha;
            vertexColors[vertexIndex + i] = baseColor;
        }
    }
    #endregion

    #region First Input & Reparenting
    private void OnFirstInteraction()
    {
        if (GameManager.Instance != null && _firstInputSubscribed)
        {
            _firstInputSubscribed = false;
            GameManager.Instance.OnFirstInput -= OnFirstInteraction;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.IsFirstSession = false;
            GameManager.Instance.IsIntroCompleted = true;
            GameManager.Instance.SaveGame();
        }

        if (_introCoroutine != null)
        {
            StopCoroutine(_introCoroutine);
            _introCoroutine = null;
        }
        if (_cameraOrbitCoroutine != null)
        {
            StopCoroutine(_cameraOrbitCoroutine);
            _cameraOrbitCoroutine = null;
        }

        CleanupIntroAudio();
        CompleteIntroVisuals();
        ReparentButtonNow();

        StartCoroutine(FocusCameraOnFirstEmitter());
        Destroy(gameObject, 2.0f);
    }

    private IEnumerator FocusCameraOnFirstEmitter()
    {
        yield return new WaitForEndOfFrame();
        var visuals = FindFirstObjectByType<PlanetPopulationVisuals>();
        var orbitCam = FindFirstObjectByType<PlanetOrbitCamera>();

        if (orbitCam != null && orbitCam.IsExternalCinematic)
        {
            orbitCam.EndExternalCinematic(syncFromCurrentTransform: true);
        }

        if (visuals != null && orbitCam != null)
        {
            Vector3 targetPos = visuals.GetLastAddedWorldPosition();
            if (targetPos != Vector3.zero)
            {
                orbitCam.AnimateToLookAt(targetPos, cameraFocusOffset, cameraRotationDuration, null);
            }
        }
    }

    private void ReparentButtonNow()
    {
        if (energyButtonRect == null || realBottomPanel == null || placeholderInRealPanel == null) return;
        int targetIndex = placeholderInRealPanel.GetSiblingIndex();
        energyButtonRect.SetParent(realBottomPanel);
        energyButtonRect.SetSiblingIndex(targetIndex);
        energyButtonRect.localScale = Vector3.one;
        energyButtonRect.localPosition = Vector3.zero;
        Destroy(placeholderInRealPanel.gameObject);
        if (fakeBottomPanel != null) fakeBottomPanel.gameObject.SetActive(false);
        LayoutRebuilder.ForceRebuildLayoutImmediate(realBottomPanel);
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null && _firstInputSubscribed)
        {
            _firstInputSubscribed = false;
            GameManager.Instance.OnFirstInput -= OnFirstInteraction;
        }

        ReleaseCameraOrbitControl(syncFromTransform: true);
        CleanupIntroAudio();
        RemoveSkipControls();
    }
    #endregion

    #region Timing & Easing Helpers
    private IEnumerator WaitUnscaledOrSkip(float duration)
    {
        float timer = 0f;
        while (timer < duration && !_skipRequested)
        {
            timer += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator FadeTextAlphaUnscaled(TextMeshProUGUI text, float start, float end, float duration)
    {
        if (text == null) yield break;
        if (duration <= 0.01f)
        {
            text.alpha = end;
            yield break;
        }

        float timer = 0f;
        text.alpha = start;
        while (timer < duration && !_skipRequested)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            text.alpha = Mathf.Lerp(start, end, EvaluateSmoothSineEase(t));
            yield return null;
        }
        if (!_skipRequested || text == _skipHintText)
        {
            text.alpha = end;
        }
    }

    private IEnumerator FadeCanvasGroupUnscaled(CanvasGroup cg, float start, float end, float duration)
    {
        if (cg == null) yield break;
        if (duration <= 0.01f)
        {
            cg.alpha = end;
            yield break;
        }

        float timer = 0f;
        cg.alpha = start;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            cg.alpha = Mathf.Lerp(start, end, EvaluateSmoothSineEase(t));
            yield return null;
        }
        cg.alpha = end;
    }

    private static float EvaluateSmoothSineEase(float t)
    {
        float clamped = Mathf.Clamp01(t);
        return 0.5f * (1f - Mathf.Cos(Mathf.PI * clamped));
    }

    private static float EvaluateCubicEaseOut(float t)
    {
        float inv = 1f - Mathf.Clamp01(t);
        return 1f - (inv * inv * inv);
    }
    #endregion
}
