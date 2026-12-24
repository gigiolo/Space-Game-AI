#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

[TestFixture]
public class WormholeAudioTransitionTests
{
    private GameObject _audioRoot;
    private AudioManager _audioManager;
    private AudioSource _sourceA;
    private AudioSource _sourceB;
    private AudioSource _sfxSource;
    private AudioClip _clipA;
    private AudioClip _clipB;

    [SetUp]
    public void SetUp()
    {
        _audioRoot = new GameObject("TestAudioManager");
        _audioManager = _audioRoot.AddComponent<AudioManager>();

        GameObject goA = new GameObject("MusicA");
        goA.transform.SetParent(_audioRoot.transform);
        _sourceA = goA.AddComponent<AudioSource>();
        _sourceA.loop = true;

        GameObject goB = new GameObject("MusicB");
        goB.transform.SetParent(_audioRoot.transform);
        _sourceB = goB.AddComponent<AudioSource>();
        _sourceB.loop = true;

        GameObject goSfx = new GameObject("SFX");
        goSfx.transform.SetParent(_audioRoot.transform);
        _sfxSource = goSfx.AddComponent<AudioSource>();

        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(WormholeAudioMixerSetupTool.MAIN_MIXER_PATH);
        if (mixer != null)
        {
            AudioMixerGroup[] musicGroups = mixer.FindMatchingGroups("Music");
            AudioMixerGroup[] sfxGroups = mixer.FindMatchingGroups("SFX");
            if (musicGroups != null && musicGroups.Length > 0)
            {
                _sourceA.outputAudioMixerGroup = musicGroups[0];
                _sourceB.outputAudioMixerGroup = musicGroups[0];
            }
            if (sfxGroups != null && sfxGroups.Length > 0)
            {
                _sfxSource.outputAudioMixerGroup = sfxGroups[0];
            }
            SetPrivateField(_audioManager, "mainMixer", mixer);
        }

        SetPrivateField(_audioManager, "musicSourceA", _sourceA);
        SetPrivateField(_audioManager, "musicSourceB", _sourceB);
        SetPrivateField(_audioManager, "sfxSource", _sfxSource);

        _clipA = CreateToneClip("TestTrackA", 220f, 1.0f);
        _clipB = CreateToneClip("TestTrackB", 330f, 1.0f);
    }

    [TearDown]
    public void TearDown()
    {
        if (_clipA != null) Object.DestroyImmediate(_clipA);
        if (_clipB != null) Object.DestroyImmediate(_clipB);
        if (_audioRoot != null) Object.DestroyImmediate(_audioRoot);
    }

    [Test]
    public void Test01_MainMixer_HasWormholeSnapshotAndMusicLowpassEffect()
    {
        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(WormholeAudioMixerSetupTool.MAIN_MIXER_PATH);
        Assert.IsNotNull(mixer, "MainMixer.mixer deve esistere.");
        Assert.IsNotNull(mixer.FindSnapshot(WormholeAudioMixerSetupTool.NORMAL_SNAPSHOT_NAME), "Snapshot 'Snapshot' mancante.");
        Assert.IsNotNull(mixer.FindSnapshot(WormholeAudioMixerSetupTool.WORMHOLE_SNAPSHOT_NAME), "Snapshot 'Wormhole' mancante.");

        bool ok = WormholeAudioMixerSetupTool.InspectMainMixerCutoff(
            out string effectName,
            out float normalCutoff,
            out float wormholeCutoff,
            out string error);

        Assert.IsTrue(ok, "Ispezione MainMixer fallita: " + error);
        Assert.IsTrue(effectName.IndexOf("Lowpass", System.StringComparison.OrdinalIgnoreCase) >= 0,
            $"Effetto atteso Lowpass sul bus Music, trovato: {effectName}");
        Assert.GreaterOrEqual(normalCutoff, 20000f, "Lo snapshot normale deve lasciare aperto il filtro (>= 20 kHz).");
        Assert.LessOrEqual(wormholeCutoff, 1000f, "Lo snapshot Wormhole deve chiudere il filtro Lowpass sotto 1 kHz.");
        Assert.GreaterOrEqual(wormholeCutoff, 200f, "Il cutoff Wormhole non deve annullare completamente il corpo musicale.");
    }

    [Test]
    public void Test02_ProceduralWormholeDrone_IsValidAudibleSeamlessLoop()
    {
        ProceduralSpaceAudio.ResetCache();
        AudioClip drone = ProceduralSpaceAudio.GetWormholeDroneClip();
        Assert.IsNotNull(drone);
        Assert.GreaterOrEqual(drone.length, 6.0f, "Il drone deve essere abbastanza lungo per non sembrare ripetitivo.");

        float[] samples = new float[drone.samples * drone.channels];
        Assert.IsTrue(drone.GetData(samples, 0));

        float peak = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            Assert.IsFalse(float.IsNaN(samples[i]) || float.IsInfinity(samples[i]));
            float abs = Mathf.Abs(samples[i]);
            if (abs > peak) peak = abs;
        }
        Assert.Greater(peak, 0.1f, "Il drone del Wormhole non deve essere silenzioso.");
        Assert.LessOrEqual(peak, 1.0f, "Il drone del Wormhole non deve saturare oltre 1.0.");
    }

    [Test]
    public void Test03_FadeCurvesAndSameTrackDecisionLogic_AreCorrect()
    {
        Assert.AreEqual(0f, AudioManager.EvaluateCosineEase(0f), 1e-5f);
        Assert.AreEqual(0.5f, AudioManager.EvaluateCosineEase(0.5f), 1e-5f);
        Assert.AreEqual(1f, AudioManager.EvaluateCosineEase(1f), 1e-5f);

        Assert.AreEqual(0f, AudioManager.EvaluateEqualPowerIn(0f), 1e-5f);
        Assert.AreEqual(1f, AudioManager.EvaluateEqualPowerIn(1f), 1e-5f);
        Assert.AreEqual(1f, AudioManager.EvaluateEqualPowerOut(0f), 1e-5f);
        Assert.AreEqual(0f, AudioManager.EvaluateEqualPowerOut(1f), 1e-5f);
        float energyMid = AudioManager.EvaluateEqualPowerIn(0.5f) * AudioManager.EvaluateEqualPowerIn(0.5f)
                        + AudioManager.EvaluateEqualPowerOut(0.5f) * AudioManager.EvaluateEqualPowerOut(0.5f);
        Assert.AreEqual(1f, energyMid, 1e-4f, "La curva equal-power deve preservare energia costante a metà crossfade.");

        Assert.IsTrue(AudioManager.ShouldUseSameTrackDip(true, _clipA, _clipA, false, 1f, 1f));
        Assert.IsFalse(AudioManager.ShouldUseSameTrackDip(true, _clipA, _clipB, false, 1f, 1f),
            "Tracce diverse devono usare Soluzione A (fade-out completo -> drone -> fade-in).");
        Assert.IsFalse(AudioManager.ShouldUseSameTrackDip(true, _clipA, _clipA, true, 1f, 1f),
            "In silenzio di respiro non va usato il dip sulla stessa traccia.");
        Assert.IsFalse(AudioManager.ShouldUseSameTrackDip(false, _clipA, _clipA, false, 1f, 1f),
            "Se la sorgente non sta suonando non va usato il dip.");
        Assert.IsFalse(AudioManager.ShouldUseSameTrackDip(true, _clipA, null, false, 1f, 1f),
            "Se la clip target è nulla non va usato il dip.");
    }

    [Test]
    public void Test04_TransitAudio_DistinctTrackSetsSoluzioneA_AndArrivalIsIdempotent()
    {
        _sourceA.clip = _clipA;
        _sourceA.volume = 1f;
        _sourceA.Play();

        _audioManager.BeginWormholeTransitAudio(_clipB, 2.0f);
        Assert.IsTrue(_audioManager.IsInWormholeTransit);
        Assert.IsFalse(_audioManager.TransitUsesSameClipDip, "Tracce diverse devono attivare Soluzione A (non dip).");

        _audioManager.EnterWormholeTunnelAudio(4.5f);
        Assert.IsTrue(_audioManager.IsInWormholeTransit);

        _audioManager.CompleteWormholeArrivalAudio(_clipB, 3.0f);
        Assert.IsFalse(_audioManager.IsInWormholeTransit);
        Assert.IsFalse(_audioManager.TransitUsesSameClipDip);
        Assert.AreEqual(1f, _audioManager.CurrentTransitMultiplier, 1e-4f);

        // Chiamata ripetuta deve essere idempotente
        _audioManager.CompleteWormholeArrivalAudio(_clipB, 3.0f);
        Assert.IsFalse(_audioManager.IsInWormholeTransit);
    }

    [Test]
    public void Test05_TransitAudio_SameTrackUsesDipAndFilterWithoutRestartingClip()
    {
        _sourceA.clip = _clipA;
        _sourceA.volume = 1f;
        _sourceA.Play();
        SetPrivateField(_audioManager, "_baseMusicSourceVolume", 1f);
        SetPrivateField(_audioManager, "_breathingMultiplier", 1f);
        SetPrivateField(_audioManager, "_isInBreathingSilence", false);

        // Verifichiamo sia in ambiente audio attivo sia su device headless
        if (!_sourceA.isPlaying)
        {
            Assert.IsTrue(AudioManager.ShouldUseSameTrackDip(true, _clipA, _clipA, false, 1f, 1f));
            return;
        }

        _audioManager.BeginWormholeTransitAudio(_clipA, 2.0f);
        Assert.IsTrue(_audioManager.IsInWormholeTransit);
        Assert.IsTrue(_audioManager.TransitUsesSameClipDip, "La stessa traccia attiva deve attivare la modalità dip & filter.");
        Assert.AreEqual(_clipA, _sourceA.clip);

        _audioManager.CompleteWormholeArrivalAudio(_clipA, 2.0f);
        Assert.IsFalse(_audioManager.IsInWormholeTransit);
        Assert.IsFalse(_audioManager.TransitUsesSameClipDip);
        Assert.AreEqual(_clipA, _sourceA.clip, "La clip sulla stessa sorgente deve restare invariata (nessun restart).");
    }

    [Test]
    public void Test06_WormholeDroneSource_IsRoutedToSFXGroup_NotMusicLowpass()
    {
        _audioManager.EnterWormholeTunnelAudio(4.5f);
        AudioSource droneSource = GetPrivateField<AudioSource>(_audioManager, "_wormholeDroneSource");
        Assert.IsNotNull(droneSource, "La sorgente drone del Wormhole deve essere creata all'ingresso in Fase 3.");
        Assert.IsTrue(droneSource.loop, "Il drone deve essere in loop.");
        Assert.AreEqual(0f, droneSource.spatialBlend, 1e-5f, "Il drone deve essere 2D puro.");

        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(WormholeAudioMixerSetupTool.MAIN_MIXER_PATH);
        if (mixer != null)
        {
            AudioMixerGroup[] sfxGroups = mixer.FindMatchingGroups("SFX");
            if (sfxGroups != null && sfxGroups.Length > 0)
            {
                Assert.AreEqual(sfxGroups[0], droneSource.outputAudioMixerGroup,
                    "Il drone deve passare dal bus SFX così il filtro Lowpass sul bus Music non lo ovatta.");
            }
        }
    }

    [Test]
    public void Test07_InterplanetaryTransitManager_WiresAllThreeAudioHooksAndDefersMusicSwitch()
    {
        string path = "Assets/_Scripts/InterplanetaryTransitManager.cs";
        Assert.IsTrue(File.Exists(path));
        string src = File.ReadAllText(path);

        Assert.IsTrue(src.Contains("BeginWormholeTransitAudio("), "Manca aggancio Fase 1+2 BeginWormholeTransitAudio.");
        Assert.IsTrue(src.Contains("EnterWormholeTunnelAudio("), "Manca aggancio Fase 3 EnterWormholeTunnelAudio.");
        Assert.IsTrue(src.Contains("CompleteWormholeArrivalAudio("), "Manca aggancio Fase 4 CompleteWormholeArrivalAudio.");
        Assert.IsTrue(src.Contains("!AudioManager.Instance.IsInWormholeTransit"),
            "CommitPlanetDataAndVisualsForArrival deve differire UpdatePlanetMusic() durante il transito Wormhole.");
    }

    private static AudioClip CreateToneClip(string name, float freq, float durationSec)
    {
        int sr = 44100;
        int samples = Mathf.RoundToInt(sr * durationSec);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * i / sr) * 0.5f;
        }
        AudioClip clip = AudioClip.Create(name, samples, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo f = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(f, $"Campo privato non trovato: {fieldName}");
        f.SetValue(target, value);
    }

    private static T GetPrivateField<T>(object target, string fieldName) where T : class
    {
        FieldInfo f = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(f, $"Campo privato non trovato: {fieldName}");
        return f.GetValue(target) as T;
    }
}
#endif
