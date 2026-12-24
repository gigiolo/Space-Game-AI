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
    private static AudioClip _cachedWindChime;
    private static AudioClip _cachedResearchTintinnio;
    private static AudioClip _cachedSoftClick;
    private static AudioClip _cachedWormholeDrone;

    public static void ResetCache()
    {
        _cachedSubThump = null;
        _cachedVoid = null;
        _cachedHum = null;
        _cachedChoir = null;
        _cachedWindChime = null;
        _cachedResearchTintinnio = null;
        _cachedSoftClick = null;
        _cachedWormholeDrone = null;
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

    /// <summary>
    /// Genera un gong / campana tibetana profonda e meditativa (~4.8s, accordata a LA3 = 220 Hz).
    /// Pensata per essere attivata con probabilità controllata e cooldown di sicurezza (>= 6s)
    /// sui soli tasti di navigazione tra pannelli, garantendo zero sovrapposizioni.
    /// </summary>
    public static AudioClip GetWindChimeBaseClip()
    {
        if (_cachedWindChime != null) return _cachedWindChime;

        int sampleRate = 44100;
        float duration = 4.8f;
        int totalSamples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[totalSamples];

        float baseFreq = 220.0f; // LA3 - registro caldo, profondo e avvolgente da gong tibetano

        for (int i = 0; i < totalSamples; i++)
        {
            float t = (float)i / sampleRate;
            float normT = (float)i / totalSamples;

            // Attacco morbido ma percepibile (15ms) da batacchio in feltro
            float attack = Mathf.Clamp01(t / 0.015f);
            float bodyDecay = Mathf.Exp(-0.85f * t);
            float subDecay = Mathf.Exp(-1.10f * t);
            float harmonicDecay = Mathf.Exp(-1.55f * t);
            float strikeEnv = Mathf.Exp(-14.0f * t);

            // Dissolvenza finale negli ultimi ~0.7s con curva coseno per chiusura impercettibile
            float tailFade = normT > 0.85f ? 0.5f * (1f + Mathf.Cos(Mathf.PI * ((normT - 0.85f) / 0.15f))) : 1f;

            // Battimento organico lento tipico di campana tibetana / gong (~0.55 Hz)
            float bowlBeat = 0.88f + 0.12f * Mathf.Sin(2f * Mathf.PI * 0.55f * t);

            float subOctave = Mathf.Sin(2f * Mathf.PI * (baseFreq * 0.5f) * t) * 0.15f * subDecay;
            float fundamental = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.60f * bodyDecay * bowlBeat;
            float warmDetune = Mathf.Sin(2f * Mathf.PI * (baseFreq * 1.0018f) * t) * 0.16f * bodyDecay;
            float octave = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.0f) * t) * 0.17f * harmonicDecay;
            float gongPartial = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.756f) * t) * 0.08f * Mathf.Exp(-2.4f * t);
            float softStrike = Mathf.Sin(2f * Mathf.PI * (baseFreq * 3.0f) * t) * 0.05f * strikeEnv;

            float sample = (subOctave + fundamental + warmDetune + octave + gongPartial + softStrike) * attack * tailFade;
            data[i] = (float)System.Math.Tanh(sample * 1.15f) * 0.72f;
        }

        _cachedWindChime = AudioClip.Create("Procedural_UI_TibetanGong_A3", totalSamples, 1, sampleRate, false);
        _cachedWindChime.SetData(data, 0);
        return _cachedWindChime;
    }

    /// <summary>
    /// Genera un click UI semplice, morbido e pulito (35ms) come fallback quando un pulsante
    /// non ha un file clickSound dedicato.
    /// </summary>
    public static AudioClip GetSoftClickClip()
    {
        if (_cachedSoftClick != null) return _cachedSoftClick;

        int sampleRate = 44100;
        float duration = 0.035f;
        int totalSamples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[totalSamples];

        for (int i = 0; i < totalSamples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Clamp01(t / 0.0015f) * Mathf.Exp(-110f * t);
            float freq = Mathf.Lerp(900f, 380f, t / duration);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.45f;
        }

        _cachedSoftClick = AudioClip.Create("Procedural_UI_SoftClick", totalSamples, 1, sampleRate, false);
        _cachedSoftClick.SetData(data, 0);
        return _cachedSoftClick;
    }

    /// <summary>
    /// Genera un tintinnio breve, cristallino e definito (accordato a MI5 = 659.25 Hz) per acquisti/ricerche.
    /// Durata breve (0.28s) ideale per serie rapide di potenziamenti senza code invasive.
    /// </summary>
    public static AudioClip GetResearchTintinnioBaseClip()
    {
        if (_cachedResearchTintinnio != null) return _cachedResearchTintinnio;

        int sampleRate = 44100;
        float duration = 0.28f;
        int totalSamples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[totalSamples];

        float baseFreq = 659.25f; // MI5

        for (int i = 0; i < totalSamples; i++)
        {
            float t = (float)i / sampleRate;
            float normT = (float)i / totalSamples;

            float attack = Mathf.Clamp01(t / 0.002f);
            float decay = Mathf.Exp(-15.5f * t);
            float sparkleDecay = Mathf.Exp(-26.0f * t);
            float tailFade = normT > 0.85f ? Mathf.Clamp01((1f - normT) / 0.15f) : 1f;

            float f1 = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.60f * decay;
            float f2 = Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.0f) * t) * 0.28f * sparkleDecay;
            float f3 = Mathf.Sin(2f * Mathf.PI * (baseFreq * 3.0f) * t) * 0.12f * Mathf.Exp(-38.0f * t);

            float sample = (f1 + f2 + f3) * attack * tailFade;
            data[i] = (float)System.Math.Tanh(sample * 1.1f) * 0.62f;
        }

        _cachedResearchTintinnio = AudioClip.Create("Procedural_UI_Tintinnio_E5", totalSamples, 1, sampleRate, false);
        _cachedResearchTintinnio.SetData(data, 0);
        return _cachedResearchTintinnio;
    }

    /// <summary>
    /// Genera un loop continuo di drone relativistico per la traversata del Wormhole (~10s).
    /// Unisce un letto di rumore cosmico filtrato (udibile anche su altoparlanti smartphone)
    /// a una risonanza calda A1-E2-A2-E3 con lieve battimento gravitazionale.
    /// </summary>
    public static AudioClip GetWormholeDroneClip()
    {
        if (_cachedWormholeDrone != null) return _cachedWormholeDrone;

        int sampleRate = 44100;
        float duration = 10.0f;
        int N = Mathf.RoundToInt(sampleRate * duration);
        int fadeLen = Mathf.RoundToInt(sampleRate * 1.8f);
        int totalToGenerate = N + fadeLen;

        float[] raw = new float[totalToGenerate];
        System.Random rng = new System.Random(137);

        float b1 = 0f;
        float b2 = 0f;
        float lp1 = 0f;
        float lp2 = 0f;
        float cutoff = 280f;
        float alpha = 2f * Mathf.PI * cutoff / sampleRate;

        float[] freqs = new float[] { 55.0f, 82.41f, 110.0f, 164.81f, 220.0f };
        float[] weights = new float[] { 0.30f, 0.24f, 0.28f, 0.20f, 0.10f };

        for (int i = 0; i < totalToGenerate; i++)
        {
            float t = (float)i / sampleRate;

            // Letto cosmico filtrato (morbido, zero sibili)
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            b1 = (b1 + 0.022f * white) / 1.022f;
            b2 = (b2 + 0.022f * b1) / 1.022f;
            lp1 += alpha * (b2 - lp1);
            lp2 += alpha * (lp1 - lp2);

            float swirl = 0.82f + 0.18f * Mathf.Sin(2f * Mathf.PI * 0.10f * t);
            float harmonicSum = 0f;
            for (int k = 0; k < freqs.Length; k++)
            {
                float detune = 1f + 0.0028f * Mathf.Sin(2f * Mathf.PI * (0.15f + k * 0.07f) * t);
                harmonicSum += Mathf.Sin(2f * Mathf.PI * freqs[k] * detune * t) * weights[k];
            }

            // Seconda voce leggermente sfasata per apertura stereo-percepita e respiro gravitazionale
            float pulse = 0.90f + 0.10f * Mathf.Sin(2f * Mathf.PI * 0.25f * t + 0.9f);
            float sample = (lp2 * 10.5f + harmonicSum * 0.72f) * swirl * pulse;
            raw[i] = (float)System.Math.Tanh(sample * 1.15f) * 0.75f;
        }

        float[] data = new float[N];
        for (int i = 0; i < N; i++) data[i] = raw[i];
        for (int i = 0; i < fadeLen; i++)
        {
            float weight = (float)i / fadeLen;
            float s = 0.5f * (1f - Mathf.Cos(Mathf.PI * weight));
            data[i] = raw[N + i] * (1f - s) + raw[i] * s;
        }

        _cachedWormholeDrone = AudioClip.Create("Procedural_Wormhole_Drone", N, 1, sampleRate, false);
        _cachedWormholeDrone.SetData(data, 0);
        return _cachedWormholeDrone;
    }
}
