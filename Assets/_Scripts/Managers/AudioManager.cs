using UnityEngine;
using UnityEngine.Audio;
using System.Collections;
using System.Collections.Generic;

public class AudioManager : MonoBehaviour
{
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

    // Internal State
    private bool _isUsingSourceA = true;
    private const string MIXER_MASTER = "MasterVol";
    private const string MIXER_MUSIC = "MusicVol";
    private const string MIXER_SFX = "SFXVol";

    // Ducking State
    public float CurrentDuckMultiplier { get; private set; } = 1.0f;
    private Coroutine _duckCoroutine;
    private float _baseMusicSourceVolume = 1.0f;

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
    }

    private void Start()
    {
        LoadVolumeSettings();
    }

    // --- MUSIC SYSTEM (Con Crossfade & Stop) ---
    public void StopMusic(float fadeDuration = 0f)
    {
        if (fadeDuration <= 0f)
        {
            if (musicSourceA != null) { musicSourceA.Stop(); musicSourceA.clip = null; }
            if (musicSourceB != null) { musicSourceB.Stop(); musicSourceB.clip = null; }
        }
        else
        {
            StartCoroutine(FadeOutMusicRoutine(fadeDuration));
        }
    }

    private IEnumerator FadeOutMusicRoutine(float duration)
    {
        float timer = 0f;
        float startVolA = musicSourceA != null ? musicSourceA.volume : 0f;
        float startVolB = musicSourceB != null ? musicSourceB.volume : 0f;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float t = timer / duration;
            if (musicSourceA != null) musicSourceA.volume = Mathf.Lerp(startVolA, 0f, t);
            if (musicSourceB != null) musicSourceB.volume = Mathf.Lerp(startVolB, 0f, t);
            yield return null;
        }

        if (musicSourceA != null) { musicSourceA.Stop(); musicSourceA.clip = null; }
        if (musicSourceB != null) { musicSourceB.Stop(); musicSourceB.clip = null; }
    }

    public void PlayMusic(AudioClip newClip, float fadeDuration = -1f)
    {
        if (newClip == null) return;

        float duration = fadeDuration < 0 ? defaultCrossfadeDuration : fadeDuration;
        
        // Determina quale sorgente è attiva e quale è libera
        AudioSource activeSource = _isUsingSourceA ? musicSourceA : musicSourceB;
        AudioSource newSource = _isUsingSourceA ? musicSourceB : musicSourceA;

        // Se la stessa canzone sta già suonando, non fare nulla
        if (activeSource.clip == newClip && activeSource.isPlaying) return;

        StartCoroutine(CrossfadeRoutine(activeSource, newSource, newClip, duration));
        _isUsingSourceA = !_isUsingSourceA;
    }

    private IEnumerator CrossfadeRoutine(AudioSource fadingOut, AudioSource fadingIn, AudioClip newClip, float duration)
    {
        fadingIn.clip = newClip;
        fadingIn.volume = 0f;
        fadingIn.Play();

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime; // Funziona anche in pausa
            float t = timer / duration;

            _baseMusicSourceVolume = Mathf.Lerp(0f, 1f, t);
            fadingIn.volume = _baseMusicSourceVolume * CurrentDuckMultiplier;
            fadingOut.volume = Mathf.Lerp(1f, 0f, t) * CurrentDuckMultiplier;

            yield return null;
        }

        _baseMusicSourceVolume = 1f;
        fadingIn.volume = 1f * CurrentDuckMultiplier;
        fadingOut.volume = 0f;
        fadingOut.Stop();
    }

    // --- SFX SYSTEM ---
    public void PlaySFX(AudioClip clip, float volumeScale = 1f, float pitchVariance = 0f)
    {
        if (clip == null) return;

        // Piccola variazione di pitch per evitare l'effetto "mitragliatrice" robotica
        if (pitchVariance > 0)
        {
            sfxSource.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
        }
        else
        {
            sfxSource.pitch = 1f;
        }

        sfxSource.PlayOneShot(clip, volumeScale);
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
            PlaySFX(clip, 1.0f, 0.04f);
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
        AudioSource activeSource = _isUsingSourceA ? musicSourceA : musicSourceB;
        if (activeSource != null && activeSource.isPlaying)
        {
            activeSource.volume = _baseMusicSourceVolume * CurrentDuckMultiplier;
        }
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
        
        mainMixer.SetFloat(parameterName, db);
        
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