using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Gestore dell'Audio Adattivo a Layer (Void, Hum, Choir).
/// Modula dinamicamente il volume dei layer sonori in base alla percentuale
/// di completamento / colonizzazione del pianeta attuale.
/// Ispirato alla maestosità e desolazione cosmica di "Interstellar".
/// </summary>
public class AdaptiveAudioManager : MonoBehaviour
{
    public static AdaptiveAudioManager Instance { get; private set; }

    [Header("Routing & Diagnostica")]
    [Tooltip("Se disattivato (consigliato per test iniziali), invia il suono direttamente alle casse escludendo mute/attenuazioni dell'AudioMixer.")]
    [SerializeField] private bool routeThroughMixer = false;

    [Tooltip("Se attivo, mostra a schermo un piccolo pannello di controllo con i volumi e un pulsante per il test audio.")]
    [SerializeField] private bool showOnScreenDebug = false;

    [Tooltip("Abilita o disabilita i layer sintetizzati procedurali (Void, Hum, Choir). Disattivato per dare spazio esclusivo alla colonna sonora musicale.")]
    [SerializeField] private bool enableProceduralLayers = false;

    [Header("Audio Layers (Assegna file o lascia vuoto per sintesi procedurale)")]
    [Tooltip("Layer Void: Vento cosmico profondo.")]
    [SerializeField] private AudioClip voidClip;

    [Tooltip("Layer Hum: Synth analogico caldo solenne (A1 - E2 - A2 - E3).")]
    [SerializeField] private AudioClip humClip;

    [Tooltip("Layer Choir: Cori eterei / archi solenni aperti (stile Interstellar).")]
    [SerializeField] private AudioClip choirClip;

    [Header("Layer Master Balances")]
    [Tooltip("Volume massimo del layer Void.")]
    [Range(0f, 1f)] [SerializeField] private float voidMaxVolume = 0.85f;
    [Range(0.5f, 1.5f)] [SerializeField] private float voidPitch = 1.0f;

    [Tooltip("Volume massimo del layer Hum.")]
    [Range(0f, 1f)] [SerializeField] private float humMaxVolume = 0.85f;
    [Range(0.5f, 1.5f)] [SerializeField] private float humPitch = 1.0f;

    [Tooltip("Volume massimo del layer Choir.")]
    [Range(0f, 1f)] [SerializeField] private float choirMaxVolume = 0.90f;

    [Header("Volume Interpolation")]
    [Tooltip("Velocità di transizione dolce tra i volumi dei layer.")]
    [SerializeField] private float volumeFadeSpeed = 2.0f;

    [Header("Debug & Testing")]
    [Tooltip("Imposta tra 0 e 1 per testare in tempo reale il missaggio dall'Inspector. Metti a -1 per usare il progresso effettivo di gioco.")]
    [Range(-1f, 1f)] public float debugProgressOverride = -1f;

    // Sorgenti audio dedicate ai layer
    private AudioSource _voidSource;
    private AudioSource _humSource;
    private AudioSource _choirSource;

    private float _currentVoidVol = 0f;
    private float _currentHumVol = 0f;
    private float _currentChoirVol = 0f;

    private bool _isInitialized = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this); // Distrugge solo questo script duplicato, MAI l'intero GameObject AudioManager!
            return;
        }
        Instance = this;

        // Assicura che l'ascoltatore audio globale di Unity sia attivo e a volume pieno
        AudioListener.pause = false;
        if (AudioListener.volume < 0.1f) AudioListener.volume = 1.0f;
    }

    private void Start()
    {
        InitializeLayers();
    }

    public void InitializeLayers()
    {
        if (_isInitialized) return;

        if (!enableProceduralLayers)
        {
            _isInitialized = true;
            return;
        }

        ProceduralSpaceAudio.ResetCache();

        // Se i clip non sono assegnati nell'Inspector, usa la sintesi procedurale
        if (voidClip == null) voidClip = ProceduralSpaceAudio.GetVoidClip();
        if (humClip == null) humClip = ProceduralSpaceAudio.GetHumClip();
        if (choirClip == null) choirClip = ProceduralSpaceAudio.GetChoirClip();

        AudioMixerGroup musicGroup = routeThroughMixer ? GetMusicMixerGroup() : null;

        _voidSource = CreateLayerSource("Layer_Void", voidClip, musicGroup);
        _humSource = CreateLayerSource("Layer_Hum", humClip, musicGroup);
        _choirSource = CreateLayerSource("Layer_Choir", choirClip, musicGroup);

        // Applica subito i volumi per udire il suono fin dal primissimo frame
        float initialProgress = GetEffectiveProgress();
        float targetVoid = Mathf.Lerp(1.0f, 0.45f, initialProgress);
        float targetHum = Mathf.Lerp(0.55f, 1.0f, Mathf.Clamp01(initialProgress / 0.25f));

        _currentVoidVol = targetVoid * voidMaxVolume;
        _currentHumVol = targetHum * humMaxVolume;
        _currentChoirVol = 0f;

        if (_voidSource != null)
        {
            _voidSource.volume = _currentVoidVol;
            _voidSource.pitch = voidPitch;
            _voidSource.Play();
        }
        if (_humSource != null)
        {
            _humSource.volume = _currentHumVol;
            _humSource.pitch = humPitch;
            _humSource.Play();
        }
        if (_choirSource != null)
        {
            _choirSource.volume = _currentChoirVol;
            _choirSource.Play();
        }

        _isInitialized = true;

        // Diagnostica di controllo nella Console
        AudioListener listener = FindAnyObjectByType<AudioListener>();
        string listenerStatus = listener != null && listener.enabled ? "PRESENTE & ATTIVO" : "<color=red>MANCANTE O DISABILITATO</color>";
        Debug.Log($"<color=cyan>[AdaptiveAudioManager]</color> Audio avviato! Listener: {listenerStatus} | Global Vol: {AudioListener.volume:F2} | Void={_currentVoidVol:F2} | Hum={_currentHumVol:F2} (Mixer: {(musicGroup != null ? musicGroup.name : "Diretto")})");
    }

    private AudioSource CreateLayerSource(string name, AudioClip clip, AudioMixerGroup group)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(transform, false);

        AudioSource source = child.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.volume = 0f;
        source.spatialBlend = 0f; // 2D puro
        if (group != null) source.outputAudioMixerGroup = group;

        return source;
    }

    private AudioMixerGroup GetMusicMixerGroup()
    {
        if (AudioManager.Instance != null && AudioManager.Instance.MainMixer != null)
        {
            AudioMixerGroup[] groups = AudioManager.Instance.MainMixer.FindMatchingGroups("Music");
            if (groups != null && groups.Length > 0) return groups[0];
            
            AudioMixerGroup[] master = AudioManager.Instance.MainMixer.FindMatchingGroups("Master");
            if (master != null && master.Length > 0) return master[0];
        }
        return null;
    }

    private void Update()
    {
        if (!_isInitialized || !enableProceduralLayers) return;

        // Verifica di sicurezza audio listener
        if (AudioListener.pause) AudioListener.pause = false;
        if (AudioListener.volume < 0.1f) AudioListener.volume = 1.0f;

        float progress = GetEffectiveProgress();
        UpdateLayerVolumes(progress);
    }

    public float GetEffectiveProgress()
    {
        if (debugProgressOverride >= 0f) return Mathf.Clamp01(debugProgressOverride);

        if (PlanetManager.Instance != null)
        {
            return PlanetManager.Instance.GetPlanetColonizationProgress();
        }

        if (GameManager.Instance != null && GameManager.Instance.EmitterCap > 0)
        {
            return Mathf.Clamp01((float)GameManager.Instance.EmitterCount / GameManager.Instance.EmitterCap);
        }

        return 0f;
    }

    private void UpdateLayerVolumes(float progress)
    {
        // 1. Curve
        float targetVoid = Mathf.Lerp(1.0f, 0.45f, progress);
        float targetHum = Mathf.Lerp(0.55f, 1.0f, Mathf.Clamp01(progress / 0.25f));
        if (progress > 0.65f)
        {
            targetHum = Mathf.Lerp(1.0f, 0.65f, (progress - 0.65f) / 0.35f);
        }

        float targetChoir = 0f;
        if (progress > 0.40f)
        {
            float choirFactor = (progress - 0.40f) / 0.60f;
            targetChoir = choirFactor * choirFactor;
        }

        // 2. Ducking
        float duckMultiplier = AudioManager.Instance != null ? AudioManager.Instance.CurrentDuckMultiplier : 1.0f;

        // 3. Interpolazione
        float dt = Time.unscaledDeltaTime;
        _currentVoidVol = Mathf.Lerp(_currentVoidVol, targetVoid * voidMaxVolume * duckMultiplier, dt * volumeFadeSpeed);
        _currentHumVol = Mathf.Lerp(_currentHumVol, targetHum * humMaxVolume * duckMultiplier, dt * volumeFadeSpeed);
        _currentChoirVol = Mathf.Lerp(_currentChoirVol, targetChoir * choirMaxVolume * duckMultiplier, dt * volumeFadeSpeed);

        if (_voidSource != null)
        {
            _voidSource.volume = _currentVoidVol;
            _voidSource.pitch = voidPitch;
        }
        if (_humSource != null)
        {
            _humSource.volume = _currentHumVol;
            _humSource.pitch = humPitch;
        }
        if (_choirSource != null)
        {
            _choirSource.volume = _currentChoirVol;
        }
    }

    private void OnGUI()
    {
        if (!showOnScreenDebug) return;

        GUI.color = Color.white;
        GUILayout.BeginArea(new Rect(10, 10, 320, 140), GUI.skin.box);
        GUILayout.Label("<b>--- SPACE INC AUDIO DEBUG ---</b>");
        GUILayout.Label($"Void Vol: {_currentVoidVol:F2} | Hum Vol: {_currentHumVol:F2}");
        GUILayout.Label($"AudioListener Vol: {AudioListener.volume:F2} | Mute GameView?");

        if (GUILayout.Button("Pulsante Test Suono (Beep 440Hz)"))
        {
            PlayImmediateTestBeep();
        }

        GUILayout.EndArea();
    }

    public void PlayImmediateTestBeep()
    {
        // Genera un beep chiaro di 0.3s a 440Hz (Nota LA) per testare istantaneamente le casse
        int rate = 44100;
        int count = (int)(rate * 0.3f);
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float env = 1f - (float)i / count;
            samples[i] = Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.6f * env;
        }
        AudioClip beep = AudioClip.Create("TestBeep", count, 1, rate, false);
        beep.SetData(samples, 0);

        AudioSource.PlayClipAtPoint(beep, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 1.0f);
        Debug.Log("<color=yellow>[AudioTest]</color> Beep di test inviato direttamente alle casse!");
    }
}
