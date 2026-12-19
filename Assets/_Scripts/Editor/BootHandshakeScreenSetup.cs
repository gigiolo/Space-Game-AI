#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Editor utility per creare il Prefab di BootHandshakeScreen (con Fase 1 Fading + Fase 2 Focus Circle Blur)
/// e applicarlo in blocco a tutte le scene dei pianeti (Scene_planet1..N) o nella scena attiva.
/// </summary>
public static class BootHandshakeScreenSetup
{
    public const string PREFAB_PATH = "Assets/Prefabs_UI/BootHandshakeScreenPrefab.prefab";
    public const string CORE_SYSTEMS_PATH = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
    public const string ORBITRON_FONT_GUID = "54b1d5fb33cf8cd46be58c19d3af12ab"; // Orbitron-Regular SDF
    public const string FOCUS_MATERIAL_PATH = "Assets/Materials_Shader/M_CircularFocusMask.mat";
    public const string SCENES_DIR = "Assets/Scenes";

    [MenuItem("Tools/UI/1. Crea o Aggiorna Prefab BootHandshakeScreen", priority = 100)]
    public static GameObject CreateOrUpdatePrefab()
    {
        if (File.Exists(PREFAB_PATH))
        {
            if (!EditorUtility.DisplayDialog("Attenzione: Sovrascrittura Prefab",
                $"Il prefab {PREFAB_PATH} esiste già. Vuoi davvero sovrascriverlo rigenerandolo da codice (annullando modifiche manuali)?",
                "Sovrascrivi", "Annulla"))
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
            }
        }
        // 1. Root Canvas Overlay
        GameObject root = new GameObject("BootHandshakeScreen");
        RectTransform rootRect = root.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 999;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();

        // 2. FASE 2: BlurOverlay (RawImage con materiale maschera circolare a lente)
        // Posizionato come PRIMO figlio così viene renderizzato SOTTO la schermata nera
        GameObject blurObj = new GameObject("BlurOverlay_Phase2");
        blurObj.transform.SetParent(root.transform, false);
        RectTransform blurRect = blurObj.AddComponent<RectTransform>();
        blurRect.anchorMin = Vector2.zero;
        blurRect.anchorMax = Vector2.one;
        blurRect.offsetMin = Vector2.zero;
        blurRect.offsetMax = Vector2.zero;

        RawImage blurRawImage = blurObj.AddComponent<RawImage>();
        blurRawImage.raycastTarget = false;
        Material focusMat = AssetDatabase.LoadAssetAtPath<Material>(FOCUS_MATERIAL_PATH);
        if (focusMat != null)
        {
            blurRawImage.material = focusMat;
        }

        // 3. FASE 1: Schermo nero (Background con CanvasGroup per il fading)
        GameObject bgObj = new GameObject("BlackScreen_Phase1");
        bgObj.transform.SetParent(root.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        Image bgImage = bgObj.AddComponent<Image>();
        bgImage.color = new Color32(11, 14, 20, 255); // #0B0E14 grigio scafo hard sci-fi
        bgImage.raycastTarget = true;

        CanvasGroup blackScreenCanvasGroup = bgObj.AddComponent<CanvasGroup>();
        blackScreenCanvasGroup.alpha = 1f;
        blackScreenCanvasGroup.interactable = true;
        blackScreenCanvasGroup.blocksRaycasts = true;

        // 4. Telemetry Text Centrale (opzionale, tenuto nel codice per usi futuri)
        GameObject textObj = new GameObject("TelemetryText");
        textObj.transform.SetParent(bgObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = new Vector2(900, 280);

        TextMeshProUGUI tmpText = textObj.AddComponent<TextMeshProUGUI>();
        string fontPath = AssetDatabase.GUIDToAssetPath(ORBITRON_FONT_GUID);
        if (!string.IsNullOrEmpty(fontPath))
        {
            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
            if (fontAsset != null)
            {
                tmpText.font = fontAsset;
            }
        }

        tmpText.fontSize = 24f;
        tmpText.alignment = TextAlignmentOptions.Center;
        tmpText.color = new Color32(100, 225, 255, 255); // Ciano tenue #64E1FF
        tmpText.characterSpacing = 15f;
        tmpText.lineSpacing = 25f;
        tmpText.text = "[UPLINK // RE-ESTABLISHED]\nCALIBRATING ORBITAL TELEMETRY...";
        tmpText.textWrappingMode = TextWrappingModes.Normal;
        tmpText.raycastTarget = false;
        textObj.SetActive(false); // Disattivato di default come da richiesta

        // 5. Configurazione Controller BootHandshakeScreen
        BootHandshakeScreen controller = root.AddComponent<BootHandshakeScreen>();
        
        SerializedObject so = new SerializedObject(controller);
        
        // Riferimenti UI e Fase 1
        so.FindProperty("canvasGroup").objectReferenceValue = blackScreenCanvasGroup;
        so.FindProperty("rootToDisable").objectReferenceValue = root;
        so.FindProperty("telemetryText").objectReferenceValue = tmpText;
        so.FindProperty("showTelemetryText").boolValue = false;
        so.FindProperty("holdDuration").floatValue = 0.25f;
        so.FindProperty("fadeDuration").floatValue = 0.35f;
        so.FindProperty("telemetryMessage").stringValue = "[UPLINK // RE-ESTABLISHED]\nCALIBRATING ORBITAL TELEMETRY...";

        // Riferimenti Fase 2 Focus Circle Blur
        so.FindProperty("enablePhase2FocusCircle").boolValue = true;
        so.FindProperty("blurOverlayRawImage").objectReferenceValue = blurRawImage;
        if (focusMat != null)
        {
            so.FindProperty("focusMaskMaterial").objectReferenceValue = focusMat;
        }
        so.FindProperty("circleExpandDuration").floatValue = 0.45f;
        so.FindProperty("circleStartDelay").floatValue = 0.15f;
        so.FindProperty("blurIntensity").floatValue = 2.5f;
        so.FindProperty("downsampleFactor").intValue = 4;
        so.FindProperty("feather").floatValue = 0.04f;
        so.FindProperty("focusRingColor").colorValue = new Color(0.39f, 0.88f, 1f, 0.85f);
        so.FindProperty("focusRingWidth").floatValue = 0.008f;

        so.ApplyModifiedPropertiesWithoutUndo();

        // Salva Prefab
        string dir = Path.GetDirectoryName(PREFAB_PATH);
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
        Object.DestroyImmediate(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=cyan>[BootHandshakeScreenSetup]</color> Prefab generato con successo in {PREFAB_PATH}!");
        return savedPrefab;
    }

    [MenuItem("Tools/UI/2. Applica BootHandshake a TUTTI i Pianeti (Tutte le Scene)", priority = 101)]
    public static void ApplyBootHandshakeToAllPlanetScenes()
    {
        // 1. Assicura che il prefab aggiornato esista
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
        if (prefabAsset == null)
        {
            prefabAsset = CreateOrUpdatePrefab();
        }

        // 2. Pulisce eventuali istanze dentro Core_Systems.prefab per evitare doppioni
        CleanFromCoreSystems();

        // 3. Salva la scena corrente aperta e ricordane il percorso
        Scene originalScene = EditorSceneManager.GetActiveScene();
        string originalScenePath = originalScene.path;
        if (originalScene.isDirty)
        {
            EditorSceneManager.SaveScene(originalScene);
        }

        // 4. Trova tutte le scene dei pianeti in Assets/Scenes
        string[] sceneGuids = AssetDatabase.FindAssets("Scene_planet", new[] { SCENES_DIR });
        List<string> planetScenePaths = new List<string>();

        foreach (string guid in sceneGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".unity") && Path.GetFileName(path).StartsWith("Scene_planet"))
            {
                planetScenePaths.Add(path);
            }
        }

        if (planetScenePaths.Count == 0)
        {
            // Fallback con directory standard
            string[] directFiles = Directory.GetFiles(SCENES_DIR, "Scene_planet*.unity");
            foreach (string file in directFiles)
            {
                planetScenePaths.Add(file.Replace("\\", "/"));
            }
        }

        planetScenePaths.Sort();

        if (planetScenePaths.Count == 0)
        {
            Debug.LogError($"[BootHandshakeScreenSetup] Nessuna scena 'Scene_planet*.unity' trovata in {SCENES_DIR}!");
            return;
        }

        int updatedCount = 0;

        try
        {
            for (int i = 0; i < planetScenePaths.Count; i++)
            {
                string scenePath = planetScenePaths[i];
                string sceneName = Path.GetFileNameWithoutExtension(scenePath);

                EditorUtility.DisplayProgressBar("Configurazione BootHandshake Multi-Pianeta",
                    $"Aggiornamento {sceneName} ({i + 1}/{planetScenePaths.Count})...",
                    (float)i / planetScenePaths.Count);

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

                // Rimuove eventuali istanze precedenti per sostituirle con il prefab pulito
                BootHandshakeScreen[] existing = Object.FindObjectsByType<BootHandshakeScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var s in existing)
                {
                    Object.DestroyImmediate(s.gameObject);
                }

                // Istanzia il prefab aggiornato alla root della scena
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, scene);
                instance.name = "BootHandshakeScreen";
                instance.transform.SetAsLastSibling();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                updatedCount++;
                Debug.Log($"<color=green>[BootHandshakeScreenSetup]</color> BootHandshake applicato con successo a: {sceneName}");
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();

            // Riapre la scena originariamente aperta
            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        EditorUtility.DisplayDialog("BootHandshake Multi-Pianeta",
            $"Operazione completata!\n\nL'animazione a 2 fasi di BootHandshake è stata integrata con successo in tutte le {updatedCount} scene dei pianeti.",
            "OK");
    }

    [MenuItem("Tools/UI/3. Rimuovi BootHandshake da TUTTI i Pianeti", priority = 102)]
    public static void RemoveBootHandshakeFromAllPlanetScenes()
    {
        if (!EditorUtility.DisplayDialog("Conferma Rimozione",
            "Vuoi davvero rimuovere BootHandshake da tutte le scene dei pianeti?", "Sì, Rimuovi", "Annulla"))
        {
            return;
        }

        Scene originalScene = EditorSceneManager.GetActiveScene();
        string originalScenePath = originalScene.path;
        if (originalScene.isDirty) EditorSceneManager.SaveScene(originalScene);

        string[] directFiles = Directory.GetFiles(SCENES_DIR, "Scene_planet*.unity");
        int removedCount = 0;

        try
        {
            for (int i = 0; i < directFiles.Length; i++)
            {
                string scenePath = directFiles[i].Replace("\\", "/");
                EditorUtility.DisplayProgressBar("Rimozione BootHandshake", $"Pulizia {Path.GetFileName(scenePath)}...", (float)i / directFiles.Length);

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                BootHandshakeScreen[] existing = Object.FindObjectsByType<BootHandshakeScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                
                if (existing.Length > 0)
                {
                    foreach (var s in existing) Object.DestroyImmediate(s.gameObject);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    removedCount++;
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        Debug.Log($"<color=yellow>[BootHandshakeScreenSetup]</color> Rimosso BootHandshake da {removedCount} scene.");
    }

    [MenuItem("Tools/UI/4. Aggiungi BootHandshake alla Sola Scena Attiva", priority = 103)]
    public static void AddBootHandshakeToActiveScene()
    {
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
        if (prefabAsset == null)
        {
            prefabAsset = CreateOrUpdatePrefab();
        }

        BootHandshakeScreen inScene = Object.FindFirstObjectByType<BootHandshakeScreen>();
        if (inScene != null)
        {
            Selection.activeGameObject = inScene.gameObject;
            Debug.LogWarning("[BootHandshakeScreenSetup] Un componente BootHandshakeScreen è già presente nella scena attiva!");
            return;
        }

        GameObject sceneInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
        sceneInstance.name = "BootHandshakeScreen";
        Undo.RegisterCreatedObjectUndo(sceneInstance, "Create BootHandshakeScreen");
        Selection.activeGameObject = sceneInstance;
        Debug.Log("<color=green>[BootHandshakeScreenSetup]</color> BootHandshakeScreen aggiunto alla scena attiva!");
    }

    /// <summary>
    /// Pulisce eventuali istanze rimaste dentro Core_Systems.prefab per garantire che
    /// ogni scena gestisca in modo pulito e indipendente la propria schermata di boot.
    /// </summary>
    private static void CleanFromCoreSystems()
    {
        if (!File.Exists(CORE_SYSTEMS_PATH)) return;

        GameObject coreRoot = PrefabUtility.LoadPrefabContents(CORE_SYSTEMS_PATH);
        if (coreRoot == null) return;

        try
        {
            BootHandshakeScreen existing = coreRoot.GetComponentInChildren<BootHandshakeScreen>(true);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
                PrefabUtility.SaveAsPrefabAsset(coreRoot, CORE_SYSTEMS_PATH);
                Debug.Log("<color=cyan>[BootHandshakeScreenSetup]</color> Rimosso BootHandshake interno da Core_Systems.prefab (ora gestito a livello di singola scena).");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(coreRoot);
        }
    }
}
#endif
