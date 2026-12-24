#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Tool per Unity Editor che configura in modo idempotente sul MainMixer:
/// 1. Effetto Lowpass Simple sul gruppo Music (trasparente a 22000 Hz nello stato normale).
/// 2. Snapshot "Wormhole" con taglio Lowpass caldo (420 Hz) sul solo bus Music, lasciando SFX e UI nitidi.
/// </summary>
public static class WormholeAudioMixerSetupTool
{
    public const string MAIN_MIXER_PATH = "Assets/MainMixer.mixer";
    public const string NORMAL_SNAPSHOT_NAME = "Snapshot";
    public const string WORMHOLE_SNAPSHOT_NAME = "Wormhole";
    public const float NORMAL_CUTOFF_HZ = 22000f;
    public const float WORMHOLE_CUTOFF_HZ = 420f;

    [InitializeOnLoadMethod]
    private static void AutoEnsureWormholeSnapshot()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (InspectMainMixerCutoff(out _, out float normalCutoff, out float wormholeCutoff, out _)
                && normalCutoff >= 20000f
                && wormholeCutoff > 0f && wormholeCutoff <= 1000f)
            {
                return;
            }

            if (ConfigureMainMixer(out string summary))
            {
                Debug.Log($"[WormholeAudioMixerSetupTool] Configurazione automatica completata: {summary}");
            }
            else
            {
                Debug.LogWarning($"[WormholeAudioMixerSetupTool] Configurazione automatica rimandata: {summary}");
            }
        };
    }

    [MenuItem("Space Game/Audio/Configura Snapshot Wormhole sul MainMixer")]
    public static void ConfigureMainMixerMenu()
    {
        if (ConfigureMainMixer(out string summary))
        {
            Debug.Log($"[WormholeAudioMixerSetupTool] {summary}");
        }
        else
        {
            Debug.LogError($"[WormholeAudioMixerSetupTool] {summary}");
        }
    }

    public static void ConfigureMainMixerBatch()
    {
        bool ok = ConfigureMainMixer(out string summary);
        Debug.Log($"[WormholeAudioMixerSetupTool] Result={ok} | {summary}");
        if (!ok)
        {
            EditorApplication.Exit(1);
        }
    }

    public static bool ConfigureMainMixer(out string summary)
    {
        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MAIN_MIXER_PATH);
        if (mixer == null)
        {
            summary = $"MainMixer non trovato in {MAIN_MIXER_PATH}.";
            return false;
        }

        Type mixerCtrlType = ResolveEditorType("UnityEditor.Audio.AudioMixerController");
        Type groupCtrlType = ResolveEditorType("UnityEditor.Audio.AudioMixerGroupController");
        Type effectCtrlType = ResolveEditorType("UnityEditor.Audio.AudioMixerEffectController");
        Type snapshotCtrlType = ResolveEditorType("UnityEditor.Audio.AudioMixerSnapshotController");
        Type effectDefsType = ResolveEditorType("UnityEditor.Audio.MixerEffectDefinitions");

        if (mixerCtrlType == null || groupCtrlType == null || effectCtrlType == null || snapshotCtrlType == null)
        {
            summary = "Tipi interni AudioMixerController non trovati in UnityEditor.";
            return false;
        }

        if (!mixerCtrlType.IsInstanceOfType(mixer))
        {
            summary = $"L'asset {MAIN_MIXER_PATH} non è un AudioMixerController ({mixer.GetType().FullName}).";
            return false;
        }

        // Trova il gruppo Music
        object musicGroup = FindGroupByName(mixer, mixerCtrlType, groupCtrlType, "Music");
        if (musicGroup == null)
        {
            summary = "Gruppo 'Music' non trovato in MainMixer.";
            return false;
        }

        // Trova o aggiungi l'effetto Lowpass Simple sul gruppo Music
        string chosenEffectName = "Lowpass Simple";
        object lowpassEffect = FindEffectOnGroup(musicGroup, groupCtrlType, effectCtrlType, "Lowpass Simple")
                            ?? FindEffectOnGroup(musicGroup, groupCtrlType, effectCtrlType, "Lowpass");

        if (lowpassEffect == null)
        {
            lowpassEffect = CreateLowpassEffectOnGroup(mixer, musicGroup, mixerCtrlType, groupCtrlType, effectCtrlType, effectDefsType, out chosenEffectName);
            if (lowpassEffect == null)
            {
                summary = "Impossibile creare l'effetto Lowpass Simple / Lowpass sul gruppo Music.";
                return false;
            }
        }
        else
        {
            PropertyInfo effNameProp = effectCtrlType.GetProperty("effectName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (effNameProp != null)
            {
                chosenEffectName = effNameProp.GetValue(lowpassEffect) as string ?? chosenEffectName;
            }
        }

        // Trova il nome del parametro di taglio (es. "Cutoff freq")
        string cutoffParamName = FindCutoffParameterName(lowpassEffect, effectCtrlType, effectDefsType);
        if (string.IsNullOrEmpty(cutoffParamName))
        {
            summary = $"Parametro cutoff non trovato per l'effetto '{chosenEffectName}'.";
            return false;
        }

        // Trova o crea gli snapshot "Snapshot" (normale) e "Wormhole"
        object normalSnapshot = FindSnapshotByName(mixer, mixerCtrlType, snapshotCtrlType, NORMAL_SNAPSHOT_NAME);
        if (normalSnapshot == null)
        {
            PropertyInfo startSnapProp = mixerCtrlType.GetProperty("startSnapshot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            normalSnapshot = startSnapProp != null ? startSnapProp.GetValue(mixer) : null;
        }
        if (normalSnapshot == null)
        {
            summary = $"Snapshot iniziale '{NORMAL_SNAPSHOT_NAME}' non trovato.";
            return false;
        }

        object wormholeSnapshot = FindSnapshotByName(mixer, mixerCtrlType, snapshotCtrlType, WORMHOLE_SNAPSHOT_NAME);
        if (wormholeSnapshot == null)
        {
            wormholeSnapshot = CreateSnapshot(mixer, mixerCtrlType, snapshotCtrlType, normalSnapshot, WORMHOLE_SNAPSHOT_NAME);
            if (wormholeSnapshot == null)
            {
                summary = $"Impossibile creare lo snapshot '{WORMHOLE_SNAPSHOT_NAME}'.";
                return false;
            }
        }

        // Applica i valori di Cutoff freq ai due snapshot
        bool setNormalOk = SetEffectParameterValueOnSnapshot(lowpassEffect, effectCtrlType, cutoffParamName, normalSnapshot, NORMAL_CUTOFF_HZ);
        bool setWormholeOk = SetEffectParameterValueOnSnapshot(lowpassEffect, effectCtrlType, cutoffParamName, wormholeSnapshot, WORMHOLE_CUTOFF_HZ);

        if (!setNormalOk || !setWormholeOk)
        {
            summary = $"Impossibile impostare '{cutoffParamName}' sugli snapshot (normal={setNormalOk}, wormhole={setWormholeOk}).";
            return false;
        }

        // Assicura che lo snapshot iniziale e corrente resti quello normale
        PropertyInfo startProp = mixerCtrlType.GetProperty("startSnapshot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        PropertyInfo targetProp = mixerCtrlType.GetProperty("TargetSnapshot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (startProp != null && startProp.CanWrite) startProp.SetValue(mixer, normalSnapshot);
        if (targetProp != null && targetProp.CanWrite) targetProp.SetValue(mixer, normalSnapshot);

        // Forza il refresh della cache interna GUID/snapshot dell'AudioMixer
        MethodInfo onChanged = mixerCtrlType.GetMethod("OnSubAssetChanged", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        onChanged?.Invoke(mixer, null);

        EditorUtility.SetDirty(mixer);
        EditorUtility.SetDirty((UnityEngine.Object)musicGroup);
        EditorUtility.SetDirty((UnityEngine.Object)lowpassEffect);
        EditorUtility.SetDirty((UnityEngine.Object)normalSnapshot);
        EditorUtility.SetDirty((UnityEngine.Object)wormholeSnapshot);

        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(MAIN_MIXER_PATH, ImportAssetOptions.ForceUpdate);

        // Verifica rileggendo i valori salvati
        bool readNormalOk = TryGetEffectParameterValueOnSnapshot(lowpassEffect, effectCtrlType, cutoffParamName, normalSnapshot, out float savedNormal);
        bool readWormholeOk = TryGetEffectParameterValueOnSnapshot(lowpassEffect, effectCtrlType, cutoffParamName, wormholeSnapshot, out float savedWormhole);

        summary = $"Configurato '{chosenEffectName}' ({cutoffParamName}) su Music: " +
                  $"{NORMAL_SNAPSHOT_NAME}={(readNormalOk ? savedNormal.ToString("F0") : "?")} Hz, " +
                  $"{WORMHOLE_SNAPSHOT_NAME}={(readWormholeOk ? savedWormhole.ToString("F0") : "?")} Hz.";
        return readNormalOk && readWormholeOk;
    }

    public static bool InspectMainMixerCutoff(out string effectName, out float normalCutoff, out float wormholeCutoff, out string error)
    {
        effectName = null;
        normalCutoff = -1f;
        wormholeCutoff = -1f;
        error = null;

        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MAIN_MIXER_PATH);
        if (mixer == null) { error = "MainMixer non trovato."; return false; }

        Type mixerCtrlType = ResolveEditorType("UnityEditor.Audio.AudioMixerController");
        Type groupCtrlType = ResolveEditorType("UnityEditor.Audio.AudioMixerGroupController");
        Type effectCtrlType = ResolveEditorType("UnityEditor.Audio.AudioMixerEffectController");
        Type snapshotCtrlType = ResolveEditorType("UnityEditor.Audio.AudioMixerSnapshotController");
        Type effectDefsType = ResolveEditorType("UnityEditor.Audio.MixerEffectDefinitions");

        object musicGroup = FindGroupByName(mixer, mixerCtrlType, groupCtrlType, "Music");
        if (musicGroup == null) { error = "Gruppo Music non trovato."; return false; }

        object lowpassEffect = FindEffectOnGroup(musicGroup, groupCtrlType, effectCtrlType, "Lowpass Simple")
                            ?? FindEffectOnGroup(musicGroup, groupCtrlType, effectCtrlType, "Lowpass");
        if (lowpassEffect == null) { error = "Effetto Lowpass mancante su Music."; return false; }

        PropertyInfo effNameProp = effectCtrlType.GetProperty("effectName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        effectName = effNameProp != null ? effNameProp.GetValue(lowpassEffect) as string : "Lowpass";

        string cutoffParamName = FindCutoffParameterName(lowpassEffect, effectCtrlType, effectDefsType);
        if (string.IsNullOrEmpty(cutoffParamName)) { error = "Parametro cutoff non trovato."; return false; }

        object normalSnapshot = FindSnapshotByName(mixer, mixerCtrlType, snapshotCtrlType, NORMAL_SNAPSHOT_NAME);
        object wormholeSnapshot = FindSnapshotByName(mixer, mixerCtrlType, snapshotCtrlType, WORMHOLE_SNAPSHOT_NAME);
        if (normalSnapshot == null || wormholeSnapshot == null)
        {
            error = $"Snapshot mancanti (normal={normalSnapshot != null}, wormhole={wormholeSnapshot != null}).";
            return false;
        }

        bool ok1 = TryGetEffectParameterValueOnSnapshot(lowpassEffect, effectCtrlType, cutoffParamName, normalSnapshot, out normalCutoff);
        bool ok2 = TryGetEffectParameterValueOnSnapshot(lowpassEffect, effectCtrlType, cutoffParamName, wormholeSnapshot, out wormholeCutoff);
        if (!ok1 || !ok2) { error = "Impossibile leggere i valori di cutoff dagli snapshot."; return false; }

        return true;
    }

    private static object FindGroupByName(object mixer, Type mixerCtrlType, Type groupCtrlType, string targetName)
    {
        MethodInfo getAllGroups = mixerCtrlType.GetMethod("GetAllAudioGroups", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (getAllGroups != null)
        {
            IEnumerable groups = getAllGroups.Invoke(mixer, null) as IEnumerable;
            if (groups != null)
            {
                foreach (object g in groups)
                {
                    if (g is UnityEngine.Object uo && string.Equals(uo.name, targetName, StringComparison.OrdinalIgnoreCase))
                        return g;
                }
            }
        }
        return null;
    }

    private static object FindEffectOnGroup(object group, Type groupCtrlType, Type effectCtrlType, string effectName)
    {
        PropertyInfo effectsProp = groupCtrlType.GetProperty("effects", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Array effects = effectsProp?.GetValue(group) as Array;
        if (effects == null) return null;

        PropertyInfo nameProp = effectCtrlType.GetProperty("effectName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (object eff in effects)
        {
            if (eff == null) continue;
            string name = nameProp?.GetValue(eff) as string;
            if (string.Equals(name, effectName, StringComparison.OrdinalIgnoreCase))
            {
                return eff;
            }
        }
        return null;
    }

    private static object CreateLowpassEffectOnGroup(
        object mixer,
        object group,
        Type mixerCtrlType,
        Type groupCtrlType,
        Type effectCtrlType,
        Type effectDefsType,
        out string createdName)
    {
        createdName = "Lowpass Simple";
        string[] candidateNames = { "Lowpass Simple", "Lowpass" };

        string selectedName = null;
        if (effectDefsType != null)
        {
            MethodInfo getNames = effectDefsType.GetMethod("GetEffectList", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (getNames != null)
            {
                string[] allNames = getNames.Invoke(null, null) as string[];
                if (allNames != null)
                {
                    for (int c = 0; c < candidateNames.Length && selectedName == null; c++)
                    {
                        for (int i = 0; i < allNames.Length; i++)
                        {
                            if (string.Equals(allNames[i], candidateNames[c], StringComparison.OrdinalIgnoreCase))
                            {
                                selectedName = allNames[i];
                                break;
                            }
                        }
                    }

                    if (selectedName == null)
                    {
                        Debug.LogWarning("[WormholeAudioMixerSetupTool] Effetti disponibili: " + string.Join(", ", allNames));
                    }
                }
            }
        }

        if (selectedName == null)
        {
            selectedName = "Lowpass Simple";
        }
        createdName = selectedName;

        // Costruisci AudioMixerEffectController(effectName)
        ConstructorInfo ctor = effectCtrlType.GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(string) },
            null);

        if (ctor == null)
        {
            Debug.LogError("[WormholeAudioMixerSetupTool] Costruttore AudioMixerEffectController(string) non trovato.");
            return null;
        }

        object effect = ctor.Invoke(new object[] { selectedName });
        if (effect == null) return null;

        // Aggiungi come sub-asset del mixer
        MethodInfo addAssetMethod = mixerCtrlType.GetMethod(
            "AddAssetToAsset",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (addAssetMethod != null)
        {
            addAssetMethod.Invoke(null, new object[] { effect, mixer });
        }
        else
        {
            AssetDatabase.AddObjectToAsset((UnityEngine.Object)effect, (UnityEngine.Object)mixer);
        }

        // Inizializza i GUID interni prima dell'inserimento nello stack effetti
        MethodInfo prealloc = effectCtrlType.GetMethod("PreallocateGUIDs", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        prealloc?.Invoke(effect, null);

        // Inserisci PRIMA di Attenuation (ultimo elemento di default nei gruppi Unity)
        PropertyInfo effectsProp = groupCtrlType.GetProperty("effects", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Array existing = effectsProp?.GetValue(group) as Array;
        int count = existing != null ? existing.Length : 0;

        MethodInfo insertEffect = groupCtrlType.GetMethod("InsertEffect", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (insertEffect != null)
        {
            insertEffect.Invoke(group, new object[] { effect, 0 });
        }
        else
        {
            // Fallback manuale sull'array effects
            Array updated = Array.CreateInstance(effectCtrlType, count + 1);
            updated.SetValue(effect, 0);
            if (existing != null)
            {
                Array.Copy(existing, 0, updated, 1, count);
            }
            effectsProp?.SetValue(group, updated);
        }

        return effect;
    }

    private static string FindCutoffParameterName(object effect, Type effectCtrlType, Type effectDefsType)
    {
        if (effectDefsType != null)
        {
            PropertyInfo nameProp = effectCtrlType.GetProperty("effectName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            string effName = nameProp?.GetValue(effect) as string;

            MethodInfo getParams = effectDefsType.GetMethod(
                "GetEffectParameters",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(string) },
                null);

            if (getParams != null && !string.IsNullOrEmpty(effName))
            {
                Array paramDefs = getParams.Invoke(null, new object[] { effName }) as Array;
                if (paramDefs != null)
                {
                    foreach (object p in paramDefs)
                    {
                        FieldInfo nField = p.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        PropertyInfo nProp = nField == null ? p.GetType().GetProperty("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
                        string pName = nField != null ? nField.GetValue(p) as string : nProp?.GetValue(p) as string;
                        if (!string.IsNullOrEmpty(pName) && pName.IndexOf("cutoff", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return pName;
                        }
                    }
                }
            }
        }

        return "Cutoff freq";
    }

    private static object FindSnapshotByName(object mixer, Type mixerCtrlType, Type snapshotCtrlType, string targetName)
    {
        PropertyInfo snapsProp = mixerCtrlType.GetProperty("snapshots", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Array snaps = snapsProp?.GetValue(mixer) as Array;
        if (snaps == null) return null;

        foreach (object s in snaps)
        {
            if (s is UnityEngine.Object uo && string.Equals(uo.name, targetName, StringComparison.OrdinalIgnoreCase))
                return s;
        }
        return null;
    }

    private static object CreateSnapshot(object mixer, Type mixerCtrlType, Type snapshotCtrlType, object templateSnapshot, string newName)
    {
        // Metodo ufficiale Unity 6: CloneNewSnapshotFromTarget(bool copyFloatValues)
        PropertyInfo targetProp = mixerCtrlType.GetProperty("TargetSnapshot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        MethodInfo cloneMethod = mixerCtrlType.GetMethod(
            "CloneNewSnapshotFromTarget",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(bool) },
            null);

        if (cloneMethod != null)
        {
            if (targetProp != null && targetProp.CanWrite && templateSnapshot != null)
            {
                targetProp.SetValue(mixer, templateSnapshot);
            }
            object beforeTarget = targetProp?.GetValue(mixer);
            cloneMethod.Invoke(mixer, new object[] { true });

            PropertyInfo snapsPropAfter = mixerCtrlType.GetProperty("snapshots", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Array snapsAfter = snapsPropAfter?.GetValue(mixer) as Array;
            if (snapsAfter != null && snapsAfter.Length > 0)
            {
                object newest = snapsAfter.GetValue(snapsAfter.Length - 1);
                if (newest is UnityEngine.Object newestObj && newest != templateSnapshot && newest != beforeTarget)
                {
                    newestObj.name = newName;
                    return newest;
                }
                // Se è stato messo al centro o assegnato a TargetSnapshot, cerca per esclusione o TargetSnapshot
                object curTarget = targetProp?.GetValue(mixer);
                if (curTarget is UnityEngine.Object curObj && curTarget != templateSnapshot)
                {
                    curObj.name = newName;
                    return curTarget;
                }
            }
        }

        // Fallback: prova AddNewSnapshot(string) o costruttore diretto
        MethodInfo addNew = mixerCtrlType.GetMethod(
            "AddNewSnapshot",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(string) },
            null);

        if (addNew != null)
        {
            object created = addNew.Invoke(mixer, new object[] { newName });
            if (created != null) return created;
        }

        ConstructorInfo ctor = snapshotCtrlType.GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { mixerCtrlType },
            null);

        if (ctor == null)
        {
            Debug.LogError("[WormholeAudioMixerSetupTool] Nessun metodo trovato per creare un nuovo AudioMixerSnapshotController.");
            return null;
        }

        object snapshot = ctor.Invoke(new[] { mixer });
        if (snapshot is UnityEngine.Object snapObj)
        {
            snapObj.name = newName;
        }

        AssetDatabase.AddObjectToAsset((UnityEngine.Object)snapshot, (UnityEngine.Object)mixer);

        PropertyInfo snapsProp = mixerCtrlType.GetProperty("snapshots", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Array existing = snapsProp?.GetValue(mixer) as Array;
        int count = existing != null ? existing.Length : 0;
        Array updated = Array.CreateInstance(snapshotCtrlType, count + 1);
        if (existing != null) Array.Copy(existing, updated, count);
        updated.SetValue(snapshot, count);
        snapsProp?.SetValue(mixer, updated);

        return snapshot;
    }

    private static Type ResolveEditorType(string fullName)
    {
        Type t = typeof(Editor).Assembly.GetType(fullName);
        if (t != null) return t;
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            t = asm.GetType(fullName);
            if (t != null) return t;
        }
        return null;
    }

    private static bool SetEffectParameterValueOnSnapshot(object effect, Type effectCtrlType, string paramName, object snapshot, float value)
    {
        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MAIN_MIXER_PATH);
        MethodInfo[] methods = effectCtrlType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (MethodInfo m in methods)
        {
            if (m.Name != "SetValueForParameter") continue;
            ParameterInfo[] ps = m.GetParameters();
            if (ps.Length == 4 && ps[2].ParameterType == typeof(string) && ps[3].ParameterType == typeof(float))
            {
                m.Invoke(effect, new object[] { mixer, snapshot, paramName, value });
                return true;
            }
            if (ps.Length == 3 && ps[1].ParameterType == typeof(string) && ps[2].ParameterType == typeof(float))
            {
                m.Invoke(effect, new object[] { snapshot, paramName, value });
                return true;
            }
        }

        Debug.LogError("[WormholeAudioMixerSetupTool] Firma SetValueForParameter non trovata.");
        return false;
    }

    private static bool TryGetEffectParameterValueOnSnapshot(object effect, Type effectCtrlType, string paramName, object snapshot, out float value)
    {
        value = 0f;
        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MAIN_MIXER_PATH);
        MethodInfo[] methods = effectCtrlType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (MethodInfo m in methods)
        {
            if (m.Name != "GetValueForParameter") continue;
            ParameterInfo[] ps = m.GetParameters();
            if (ps.Length == 3 && ps[2].ParameterType == typeof(string))
            {
                object res = m.Invoke(effect, new object[] { mixer, snapshot, paramName });
                if (res is float f) { value = f; return true; }
            }
            if (ps.Length == 2 && ps[1].ParameterType == typeof(string))
            {
                object res = m.Invoke(effect, new object[] { snapshot, paramName });
                if (res is float f) { value = f; return true; }
            }
        }
        return false;
    }
}
#endif
