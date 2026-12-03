using UnityEngine;

/// <summary>
/// Generatore procedurale di audio cosmico e suoni a bassa frequenza.
/// Fornisce clip procedurali istantanei di altissima qualità per:
/// - Sub-Thump sordo (distruzione asteroidi nel vuoto)
/// - Void (Vento cosmico caldo e profondo / Deep space vacuum rumble)
/// - Hum (Synth analogico caldo solenne stile Interstellar)
/// - Choir (Cori eterei maestosi)
/// </summary>
public static class ProceduralSpaceAudio
{
    private static AudioClip _cachedSubThump;
    private static AudioClip _cachedVoid;
    private static AudioClip _cachedHum;
    private static AudioClip _cachedChoir;

    public static void ResetCache()
    {
        _cachedSubThump = null;
        _cachedVoid = null;
        _cachedHum = null;
        _cachedChoir = null;
    }

    /// <summary>
    /// Restituisce un impulso a bassa frequenza (sub-bass 75Hz -> 25Hz) con decadimento morbido.
    /// Simula l'impatto sordo trasmesso per conduzione solida nello scafo/sensori.
    /// </summary>
    public static AudioClip GetSubThumpClip()
    {
        if (_cachedSubThump != null) return _cachedSubThump;

        int sampleRate = 44100;
        float duration = 0.40f;
        int totalSamples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[totalSamples];

        float startFreq = 75f;
        float endFreq = 24f;
        float phase = 0f;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = (float)i / sampleRate;
            float normalizedT = (float)i / totalSamples;

            float attack = Mathf.Clamp01(t / 0.005f);
            float decay = Mathf.Exp(-8.5f * t);
            float envelope = attack * decay;

            float currentFreq = Mathf.Lerp(startFreq, endFreq, Mathf.Pow(normalizedT, 0.7f));
            phase += 2f * Mathf.PI * currentFreq / sampleRate;

            float sine = Mathf.Sin(phase);
            float sub2 = Mathf.Sin(phase * 0.5f) * 0.4f;
            float harmonic = Mathf.Sin(phase * 2f) * 0.15f;

            float sample = (sine + sub2 + harmonic) * envelope;
            sample = (float)System.Math.Tanh(sample * 1.4f);

            data[i] = sample * 0.9f;
        }

        _cachedSubThump = AudioClip.Create("Procedural_SubThump", totalSamples, 1, sampleRate, false);
        _cachedSubThump.SetData(data, 0);
        return _cachedSubThump;
    }

    /// <summary>
    /// Genera un loop continuo del vuoto siderale ("Void"):
    /// Vento cosmico profondo, caldo e privo di asprezze (taglio a 220 Hz con risonanze a 90 Hz e 135 Hz).
    /// </summary>
    public static AudioClip GetVoidClip()
    {
        if (_cachedVoid != null) return _cachedVoid;

        int sampleRate = 44100;
        float duration = 8.0f;
        int N = Mathf.RoundToInt(sampleRate * duration);
        int fadeLen = Mathf.RoundToInt(sampleRate * 1.5f); // 1.5 secondi di crossfade
        int totalToGenerate = N + fadeLen;

        float[] raw = new float[totalToGenerate];
        System.Random rng = new System.Random(42);

        float b1 = 0f;
        float b2 = 0f;
        float lp1 = 0f;
        float lp2 = 0f;
        float cutoff = 220f;
        float alpha = 2f * Mathf.PI * cutoff / sampleRate;

        for (int i = 0; i < totalToGenerate; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Doppia integrazione stocastica (Rumore marrone / rosso profondo)
            b1 = (b1 + 0.025f * white) / 1.025f;
            b2 = (b2 + 0.025f * b1) / 1.025f;

            // Filtro passa-basso a 2 poli (elimina ogni asprezza sopra i 400Hz)
            lp1 += alpha * (b2 - lp1);
            lp2 += alpha * (lp1 - lp2);

            float t = (float)i / sampleRate;
            float breath = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.125f * t);

            // Risonanze calde udibili su tutti gli altoparlanti
            float tone = Mathf.Sin(2f * Mathf.PI * 90f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 135f * t) * 0.20f;
            float sample = (lp2 * 14.0f + tone) * breath;

            raw[i] = (float)System.Math.Tanh(sample * 1.2f) * 0.80f;
        }

        float[] data = new float[N];
        for (int i = 0; i < N; i++) data[i] = raw[i];
        for (int i = 0; i < fadeLen; i++)
        {
            float weight = (float)i / fadeLen;
            float s = 0.5f * (1f - Mathf.Cos(Mathf.PI * weight));
            data[i] = raw[N + i] * (1f - s) + raw[i] * s;
        }

        _cachedVoid = AudioClip.Create("Procedural_Void_DeepRumble", N, 1, sampleRate, false);
        _cachedVoid.SetData(data, 0);
        return _cachedVoid;
    }

    /// <summary>
    /// Genera un loop continuo di ronzio synth analogico caldo (A1, E2, A2, E3, A3).
    /// Ispirato alla maestosità organica di Interstellar.
    /// </summary>
    public static AudioClip GetHumClip()
    {
        if (_cachedHum != null) return _cachedHum;

        int sampleRate = 44100;
        float duration = 8.0f;
        int N = Mathf.RoundToInt(sampleRate * duration);
        int fadeLen = Mathf.RoundToInt(sampleRate * 1.5f);
        int totalToGenerate = N + fadeLen;
        float[] raw = new float[totalToGenerate];

        // Accordo aperto solenne: A1 (55Hz), E2 (82.5Hz), A2 (110Hz), E3 (165Hz), A3 (220Hz)
        float[] chord = new float[] { 55.0f, 82.5f, 110.0f, 165.0f, 220.0f };
        float[] weights = new float[] { 0.35f, 0.25f, 0.30f, 0.20f, 0.15f };

        for (int i = 0; i < totalToGenerate; i++)
        {
            float t = (float)i / sampleRate;
            float lfo = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 0.20f * t);
            float sum = 0f;

            for (int k = 0; k < chord.Length; k++)
            {
                float chorus = 1f + 0.002f * Mathf.Sin(2f * Mathf.PI * (0.4f + k * 0.1f) * t);
                sum += Mathf.Sin(2f * Mathf.PI * chord[k] * chorus * t) * weights[k];
            }

            raw[i] = (float)System.Math.Tanh(sum * 1.3f) * 0.75f * lfo;
        }

        float[] data = new float[N];
        for (int i = 0; i < N; i++) data[i] = raw[i];
        for (int i = 0; i < fadeLen; i++)
        {
            float weight = (float)i / fadeLen;
            float s = 0.5f * (1f - Mathf.Cos(Mathf.PI * weight));
            data[i] = raw[N + i] * (1f - s) + raw[i] * s;
        }

        _cachedHum = AudioClip.Create("Procedural_Hum_WarmSynth", N, 1, sampleRate, false);
        _cachedHum.SetData(data, 0);
        return _cachedHum;
    }

    /// <summary>
    /// Genera un loop continuo di archi/coro etereo su accordo aperto (A - E - C#).
    /// </summary>
    public static AudioClip GetChoirClip()
    {
        if (_cachedChoir != null) return _cachedChoir;

        int sampleRate = 44100;
        float duration = 8.0f;
        int N = Mathf.RoundToInt(sampleRate * duration);
        int fadeLen = Mathf.RoundToInt(sampleRate * 1.5f);
        int totalToGenerate = N + fadeLen;
        float[] raw = new float[totalToGenerate];

        // Accordo aperto etereo: A2 (110Hz), E3 (164.81Hz), A3 (220Hz), C#4 (277.18Hz), E4 (329.63Hz)
        float[] chord = new float[] { 110.0f, 164.81f, 220.0f, 277.18f, 329.63f };
        float[] weights = new float[] { 0.35f, 0.28f, 0.22f, 0.18f, 0.14f };

        for (int i = 0; i < totalToGenerate; i++)
        {
            float t = (float)i / sampleRate;
            float breathLFO = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 0.18f * t);
            float sum = 0f;

            for (int k = 0; k < chord.Length; k++)
            {
                float vibrato = 1f + 0.003f * Mathf.Sin(2f * Mathf.PI * (4.5f + k * 0.3f) * t);
                sum += Mathf.Sin(2f * Mathf.PI * chord[k] * vibrato * t) * weights[k];
            }

            raw[i] = (float)System.Math.Tanh(sum * 1.2f) * 0.70f * breathLFO;
        }

        float[] data = new float[N];
        for (int i = 0; i < N; i++) data[i] = raw[i];
        for (int i = 0; i < fadeLen; i++)
        {
            float weight = (float)i / fadeLen;
            float s = 0.5f * (1f - Mathf.Cos(Mathf.PI * weight));
            data[i] = raw[N + i] * (1f - s) + raw[i] * s;
        }

        _cachedChoir = AudioClip.Create("Procedural_Choir_EtherealPad", N, 1, sampleRate, false);
        _cachedChoir.SetData(data, 0);
        return _cachedChoir;
    }
}
