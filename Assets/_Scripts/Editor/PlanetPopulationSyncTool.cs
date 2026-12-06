#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tool per Unity Editor per copiare e sincronizzare con 1 click tutte le impostazioni
/// visive, colori, connessioni, shader ed urbanizzazione di PlanetPopulationVisuals
/// dalla scena principale (Scene_planet1) a tutte le altre scene planetarie del progetto.
/// </summary>
public class PlanetPopulationSyncTool : EditorWindow
{
    private const string DEFAULT_SOURCE_SCENE = "Assets/Scenes/Scene_planet1.unity";

    [System.Serializable]
    public class TargetSceneItem
    {
        public string scenePath;
        public string sceneName;
        public bool isSelected = true;
    }

    [System.Serializable]
    public class PlanetVisualSettingsSnapshot
    {
        public float surfaceRadius;
        public float baseLightSize;
        public int maxLights;
        public bool useThermodynamicSpectrum;

        public float centralHubScale;
        public float regionalHubScale;
        public float minBranchAngle;
        public float networkLoopChance;

        public float cityBaseSize;
        public Color cityBaseColor;
        public float cityPlanetColorBlend;
        public float cityAlbedoMinBrightness;
        public float citySpawnChance;
        public int guaranteedCityCount;
        public float citySizeMultiplier;

        public Color idleColor;
        public float idleIntensity;
        public Color maxPowerColor;
        public float maxPowerIntensity;
        public float energyBoostSizeMultiplier;

        public Color cryogenicColor;
        public Color nominalColor;
        public Color overheatColor;
        public Color meltdownColor;

        public float firstNodeMaxLatitude;
        public float generalMaxLatitude;
        public float minDistance;
        public int maxSpawnAttempts;
        public float fadeDuration;
        public float clusterSpread;
        public float newHubChance;
        public int safeStartCount;

        public Color connectionNightColor;
        public Color connectionDayColor;
        public float connectionNightIntensity;
        public float connectionCoreIntensity;
        public float connectionPulseIntensity;
        public float maxConnectionDistance;
        public float lineThickness;
        public float arcHeight;
        public float randomHeightVariance;
        public int maxConnectionsPerNode;

        public bool enableCityDecals;
        public Texture2D biomeMask;
        public float landThreshold;
        public float oceanThreshold;
        public float cityCoastlineSafetyMargin;
        public bool adaptCitySizeNearCoast;

        public void CopyFrom(PlanetPopulationVisuals src)
        {
            enableCityDecals = src.enableCityDecals;
            biomeMask = src.biomeMask;
            landThreshold = src.landThreshold;
            oceanThreshold = src.oceanThreshold;
            cityCoastlineSafetyMargin = src.cityCoastlineSafetyMargin;
            adaptCitySizeNearCoast = src.adaptCitySizeNearCoast;

            surfaceRadius = src.surfaceRadius;
            baseLightSize = src.baseLightSize;
            maxLights = src.maxLights;
            useThermodynamicSpectrum = src.useThermodynamicSpectrum;
            centralHubScale = src.centralHubScale;
            regionalHubScale = src.regionalHubScale;
            minBranchAngle = src.minBranchAngle;
            networkLoopChance = src.networkLoopChance;
            cityBaseSize = src.cityBaseSize;
            cityBaseColor = src.cityBaseColor;
            cityPlanetColorBlend = src.cityPlanetColorBlend;
            cityAlbedoMinBrightness = src.cityAlbedoMinBrightness;
            citySpawnChance = src.citySpawnChance;
            guaranteedCityCount = src.guaranteedCityCount;
            citySizeMultiplier = src.citySizeMultiplier;
            idleColor = src.idleColor;
            idleIntensity = src.idleIntensity;
            maxPowerColor = src.maxPowerColor;
            maxPowerIntensity = src.maxPowerIntensity;
            energyBoostSizeMultiplier = src.energyBoostSizeMultiplier;
            cryogenicColor = src.cryogenicColor;
            nominalColor = src.nominalColor;
            overheatColor = src.overheatColor;
            meltdownColor = src.meltdownColor;
            firstNodeMaxLatitude = src.firstNodeMaxLatitude;
            generalMaxLatitude = src.generalMaxLatitude;
            minDistance = src.minDistance;
            maxSpawnAttempts = src.maxSpawnAttempts;
            fadeDuration = src.fadeDuration;
            clusterSpread = src.clusterSpread;
            newHubChance = src.newHubChance;
            safeStartCount = src.safeStartCount;
            connectionNightColor = src.connectionNightColor;
            connectionDayColor = src.connectionDayColor;
            connectionNightIntensity = src.connectionNightIntensity;
            connectionCoreIntensity = src.connectionCoreIntensity;
            connectionPulseIntensity = src.connectionPulseIntensity;
            maxConnectionDistance = src.maxConnectionDistance;
            lineThickness = src.lineThickness;
            arcHeight = src.arcHeight;
            randomHeightVariance = src.randomHeightVariance;
            maxConnectionsPerNode = src.maxConnectionsPerNode;
        }

        public void ApplyTo(PlanetPopulationVisuals dst, bool copyColors, bool copyEnergy, bool copyConnections, bool copyCity, bool copyHierarchy)
        {
            if (copyHierarchy)
            {
                dst.enableCityDecals = enableCityDecals;
                dst.biomeMask = biomeMask;
                dst.landThreshold = landThreshold;
                dst.oceanThreshold = oceanThreshold;
                dst.cityCoastlineSafetyMargin = cityCoastlineSafetyMargin;
                dst.adaptCitySizeNearCoast = adaptCitySizeNearCoast;
                dst.UpdateSortingOrdersAndVisibility();
                dst.InitBiomeMask();

                dst.surfaceRadius = surfaceRadius;
                dst.baseLightSize = baseLightSize;
                dst.maxLights = maxLights;
                dst.centralHubScale = centralHubScale;
                dst.regionalHubScale = regionalHubScale;
                dst.firstNodeMaxLatitude = firstNodeMaxLatitude;
                dst.generalMaxLatitude = generalMaxLatitude;
                dst.minDistance = minDistance;
                dst.maxSpawnAttempts = maxSpawnAttempts;
                dst.fadeDuration = fadeDuration;
                dst.clusterSpread = clusterSpread;
                dst.newHubChance = newHubChance;
                dst.safeStartCount = safeStartCount;
            }

            if (copyColors)
            {
                dst.useThermodynamicSpectrum = useThermodynamicSpectrum;
                dst.idleColor = idleColor;
                dst.idleIntensity = idleIntensity;
                dst.cryogenicColor = cryogenicColor;
                dst.nominalColor = nominalColor;
                dst.overheatColor = overheatColor;
                dst.meltdownColor = meltdownColor;
            }

            if (copyEnergy)
            {
                dst.maxPowerColor = maxPowerColor;
                dst.maxPowerIntensity = maxPowerIntensity;
                dst.energyBoostSizeMultiplier = energyBoostSizeMultiplier;
            }

            if (copyCity)
            {
                dst.cityBaseSize = cityBaseSize;
                dst.cityBaseColor = cityBaseColor;
                dst.cityPlanetColorBlend = cityPlanetColorBlend;
                dst.cityAlbedoMinBrightness = cityAlbedoMinBrightness;
                dst.citySpawnChance = citySpawnChance;
                dst.guaranteedCityCount = guaranteedCityCount;
                dst.citySizeMultiplier = citySizeMultiplier;
            }

            if (copyConnections)
            {
                dst.minBranchAngle = minBranchAngle;
                dst.networkLoopChance = networkLoopChance;
                dst.connectionNightColor = connectionNightColor;
                dst.connectionDayColor = connectionDayColor;
                dst.connectionNightIntensity = connectionNightIntensity;
                dst.connectionCoreIntensity = connectionCoreIntensity;
                dst.connectionPulseIntensity = connectionPulseIntensity;
                dst.maxConnectionDistance = maxConnectionDistance;
                dst.lineThickness = lineThickness;
                dst.arcHeight = arcHeight;
                dst.randomHeightVariance = randomHeightVariance;
                dst.maxConnectionsPerNode = maxConnectionsPerNode;
            }

            // Preservazione / auto-risoluzione dei riferimenti di scena locali se nulli
            if (dst.sunLight == null)
            {
                var light = Object.FindFirstObjectByType<Light>();
                if (light != null && light.type == LightType.Directional) dst.sunLight = light.transform;
            }
        }
    }

    private string _sourceScenePath = DEFAULT_SOURCE_SCENE;
    private List<TargetSceneItem> _targetScenes = new List<TargetSceneItem>();
    private Vector2 _scrollPos;

    // Selettori categorie
    private bool _copyColors = true;
    private bool _copyEnergy = true;
    private bool _copyConnections = true;
    private bool _copyCity = true;
    private bool _copyHierarchy = true;

    [MenuItem("Tools/Space Game/Sincronizza Planet Population Settings...")]
    public static void OpenWindow()
    {
        PlanetPopulationSyncTool window = GetWindow<PlanetPopulationSyncTool>("Sync Population Settings");
        window.minSize = new Vector2(480, 520);
        window.RefreshScenesList();
        window.Show();
    }

    [MenuItem("Tools/Space Game/Sincronizzazione Rapida (Scene 1 -> Tutte le Altre)")]
    public static void QuickSyncAll()
    {
        if (!EditorUtility.DisplayDialog("Sincronizzazione Rapida",
            "Vuoi copiare tutti i parametri di PlanetPopulationVisuals da Scene_planet1 a TUTTE le altre scene planetarie (Scene_planet2 .. Scene_planet6)?\n\nI riferimenti locali di scena (Sole, Particle System) saranno preservati.",
            "Sì, Sincronizza Tutto", "Annulla"))
        {
            return;
        }

        ExecuteSync(DEFAULT_SOURCE_SCENE, null, true, true, true, true, true);
    }

    private void OnEnable()
    {
        RefreshScenesList();
    }

    public void RefreshScenesList()
    {
        _targetScenes.Clear();
        string[] allSceneGuids = AssetDatabase.FindAssets("t:Scene Scene_planet", new string[] { "Assets/Scenes" });

        foreach (string guid in allSceneGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) continue;

            if (path.Equals(_sourceScenePath, System.StringComparison.OrdinalIgnoreCase))
                continue;

            _targetScenes.Add(new TargetSceneItem
            {
                scenePath = path,
                sceneName = Path.GetFileNameWithoutExtension(path),
                isSelected = true
            });
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SINCRONIZZATORE PLANET POPULATION VISUALS", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Unity NON sincronizza automaticamente i parametri dei componenti tra scene diverse. " +
            "Questo strumento ti permette di calibrare l'aspetto su Scene_planet1 e applicarlo istantaneamente con un click a tutti gli altri pianeti, preservando i riferimenti locali di scena.",
            MessageType.Info);

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("1. Scena Sorgente (Origine dei Parametri)", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        _sourceScenePath = EditorGUILayout.TextField("Path Scena:", _sourceScenePath);
        if (GUILayout.Button("Usa Attiva", GUILayout.Width(85)))
        {
            Scene active = EditorSceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(active.path))
            {
                _sourceScenePath = active.path;
                RefreshScenesList();
            }
        }
        if (GUILayout.Button("Reset Scene 1", GUILayout.Width(95)))
        {
            _sourceScenePath = DEFAULT_SOURCE_SCENE;
            RefreshScenesList();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("2. Categorie da Sincronizzare", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        _copyColors = EditorGUILayout.ToggleLeft("Colori Base & Spettro Termico (Cryo, Nominal, Overheat, Meltdown, Idle)", _copyColors);
        _copyEnergy = EditorGUILayout.ToggleLeft("Feedback Energy Button (MaxPowerColor, MaxPowerIntensity, BoostScale)", _copyEnergy);
        _copyConnections = EditorGUILayout.ToggleLeft("Connessioni (Spessore, Archi, Angoli, Intensità notte/core/onde)", _copyConnections);
        _copyCity = EditorGUILayout.ToggleLeft("Basi Urbane (Dimensioni, Moltiplicatore, Chance, Colore)", _copyCity);
        _copyHierarchy = EditorGUILayout.ToggleLeft("Gerarchia & Colonizzazione (Hub Scale, Base Light Size, Latitudini, Spread)", _copyHierarchy);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(10);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"3. Scene Destinatari ({_targetScenes.Count} rilevate):", EditorStyles.boldLabel);
        if (GUILayout.Button("Tutte", EditorStyles.miniButtonLeft, GUILayout.Width(60)))
        {
            foreach (var item in _targetScenes) item.isSelected = true;
        }
        if (GUILayout.Button("Nessuna", EditorStyles.miniButtonRight, GUILayout.Width(60)))
        {
            foreach (var item in _targetScenes) item.isSelected = false;
        }
        EditorGUILayout.EndHorizontal();

        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.Height(130));
        foreach (var item in _targetScenes)
        {
            EditorGUILayout.BeginHorizontal();
            item.isSelected = EditorGUILayout.Toggle(item.isSelected, GUILayout.Width(25));
            EditorGUILayout.LabelField(item.sceneName, EditorStyles.boldLabel, GUILayout.Width(130));
            EditorGUILayout.LabelField(item.scenePath, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(12);
        GUI.backgroundColor = new Color(0.3f, 0.85f, 0.4f, 1f);
        if (GUILayout.Button("APPLICA IMPOSTAZIONI SULLE SCENE SELEZIONATE", GUILayout.Height(42)))
        {
            List<string> selectedPaths = new List<string>();
            foreach (var item in _targetScenes)
            {
                if (item.isSelected) selectedPaths.Add(item.scenePath);
            }

            if (selectedPaths.Count == 0)
            {
                EditorUtility.DisplayDialog("Attenzione", "Nessuna scena selezionata per la sincronizzazione.", "OK");
                return;
            }

            ExecuteSync(_sourceScenePath, selectedPaths, _copyColors, _copyEnergy, _copyConnections, _copyCity, _copyHierarchy);
        }
        GUI.backgroundColor = Color.white;
    }

    public static void ExecuteSync(string sourceScenePath, List<string> targetScenePaths, bool copyColors, bool copyEnergy, bool copyConnections, bool copyCity, bool copyHierarchy)
    {
        if (!File.Exists(sourceScenePath))
        {
            EditorUtility.DisplayDialog("Errore Scena Sorgente", $"Il file della scena sorgente non esiste:\n{sourceScenePath}", "OK");
            return;
        }

        // 1. Chiedi di salvare modifiche pendenti
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string originalActiveScenePath = EditorSceneManager.GetActiveScene().path;

        try
        {
            // 2. Leggi le impostazioni dalla scena sorgente
            PlanetVisualSettingsSnapshot snapshot = new PlanetVisualSettingsSnapshot();
            bool sourceReadSuccess = false;

            if (originalActiveScenePath.Equals(sourceScenePath, System.StringComparison.OrdinalIgnoreCase))
            {
                PlanetPopulationVisuals srcComp = Object.FindFirstObjectByType<PlanetPopulationVisuals>();
                if (srcComp != null)
                {
                    snapshot.CopyFrom(srcComp);
                    sourceReadSuccess = true;
                }
            }
            else
            {
                Scene srcScene = EditorSceneManager.OpenScene(sourceScenePath, OpenSceneMode.Single);
                PlanetPopulationVisuals srcComp = Object.FindFirstObjectByType<PlanetPopulationVisuals>();
                if (srcComp != null)
                {
                    snapshot.CopyFrom(srcComp);
                    sourceReadSuccess = true;
                }
            }

            if (!sourceReadSuccess)
            {
                EditorUtility.DisplayDialog("Errore", $"Impossibile trovare il componente PlanetPopulationVisuals nella scena sorgente: {sourceScenePath}", "OK");
                if (!string.IsNullOrEmpty(originalActiveScenePath))
                    EditorSceneManager.OpenScene(originalActiveScenePath, OpenSceneMode.Single);
                return;
            }

            // 3. Risolvi le scene destinatarie se non passate esplicitamente
            if (targetScenePaths == null || targetScenePaths.Count == 0)
            {
                targetScenePaths = new List<string>();
                string[] guids = AssetDatabase.FindAssets("t:Scene Scene_planet", new string[] { "Assets/Scenes" });
                foreach (string guid in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.IsNullOrEmpty(p) && !p.Equals(sourceScenePath, System.StringComparison.OrdinalIgnoreCase))
                        targetScenePaths.Add(p);
                }
            }

            int syncedCount = 0;
            List<string> updatedNames = new List<string>();

            // 4. Itera e applica a ciascuna scena destinataria
            for (int i = 0; i < targetScenePaths.Count; i++)
            {
                string path = targetScenePaths[i];
                string sceneName = Path.GetFileNameWithoutExtension(path);
                EditorUtility.DisplayProgressBar("Sincronizzazione PlanetPopulationVisuals", $"Applicazione su {sceneName}...", (float)i / targetScenePaths.Count);

                Scene targetScene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                PlanetPopulationVisuals targetComp = Object.FindFirstObjectByType<PlanetPopulationVisuals>();

                if (targetComp != null)
                {
                    Undo.RecordObject(targetComp, "Sync Planet Population Settings");
                    snapshot.ApplyTo(targetComp, copyColors, copyEnergy, copyConnections, copyCity, copyHierarchy);

                    EditorUtility.SetDirty(targetComp);
                    EditorSceneManager.MarkSceneDirty(targetScene);
                    EditorSceneManager.SaveScene(targetScene);

                    syncedCount++;
                    updatedNames.Add(sceneName);
                    Debug.Log($"<color=green>[PlanetPopulationSyncTool]</color> Parametri sincronizzati con successo su: <b>{sceneName}</b>");
                }
                else
                {
                    Debug.LogWarning($"<color=yellow>[PlanetPopulationSyncTool]</color> Nessun componente PlanetPopulationVisuals trovato in: {sceneName}");
                }
            }

            EditorUtility.ClearProgressBar();

            // 5. Riapri la scena originaria da cui l'utente è partito
            if (!string.IsNullOrEmpty(originalActiveScenePath) && File.Exists(originalActiveScenePath))
            {
                EditorSceneManager.OpenScene(originalActiveScenePath, OpenSceneMode.Single);
            }

            string resultMsg = $"Sincronizzazione completata con successo!\n\nOrigine: {Path.GetFileNameWithoutExtension(sourceScenePath)}\nScene aggiornate ({syncedCount}):\n- " + string.Join("\n- ", updatedNames);
            EditorUtility.DisplayDialog("Sincronizzazione Terminata", resultMsg, "Ottimo!");
        }
        catch (System.Exception ex)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogError($"[PlanetPopulationSyncTool] Errore durante la sincronizzazione: {ex}");
            EditorUtility.DisplayDialog("Errore Sincronizzazione", $"Si è verificato un errore:\n{ex.Message}", "OK");

            if (!string.IsNullOrEmpty(originalActiveScenePath) && File.Exists(originalActiveScenePath))
            {
                EditorSceneManager.OpenScene(originalActiveScenePath, OpenSceneMode.Single);
            }
        }
    }
}
#endif
