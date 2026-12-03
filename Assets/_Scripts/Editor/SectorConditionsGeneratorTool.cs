#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SectorConditionsGeneratorTool
{
    private const string CONDITIONS_PATH = "Assets/Resources/SectorConditions";

    public struct ConditionSetup
    {
        public string assetName;
        public string conditionId;
        public string conditionName;
        public string telemetryDescription;
        public float durationMultiplier;
        public float iridiumMultiplier;
        public float scanProgressMultiplier;
        public Color statusColor;
    }

    private static readonly ConditionSetup[] DefaultConditions = new ConditionSetup[]
    {
        new ConditionSetup
        {
            assetName = "Condition_Nominal",
            conditionId = "condition_nominal",
            conditionName = "Condizioni Nominali",
            telemetryDescription = "Settore libero da perturbazioni ioniche o gravitazionali significative. Parametri di volo e raccolta standard.",
            durationMultiplier = 1.0f,
            iridiumMultiplier = 1.0f,
            scanProgressMultiplier = 1.0f,
            statusColor = Color.cyan
        },
        new ConditionSetup
        {
            assetName = "Condition_SolarStorm",
            conditionId = "condition_solar_storm",
            conditionName = "Vento Solare Intenso",
            telemetryDescription = "Flusso energetico ad alto plasma. Forte resistenza alla propulsione ionica, ma eccitazione superficiale dei minerali che incrementa la resa estrattiva.",
            durationMultiplier = 1.25f,
            iridiumMultiplier = 1.40f,
            scanProgressMultiplier = 1.0f,
            statusColor = new Color(1f, 0.6f, 0f)
        },
        new ConditionSetup
        {
            assetName = "Condition_CleanCorridor",
            conditionId = "condition_clean_corridor",
            conditionName = "Corridoio Inerziale Pulito",
            telemetryDescription = "Assenza totale di polveri e vuoto quantistico ideale. I propulsori della sonda operano alla massima efficienza cinetica, riducendo i tempi di volo.",
            durationMultiplier = 0.75f,
            iridiumMultiplier = 1.0f,
            scanProgressMultiplier = 1.0f,
            statusColor = new Color(0f, 1f, 0.5f)
        },
        new ConditionSetup
        {
            assetName = "Condition_MicrometeoriteCloud",
            conditionId = "condition_micrometeorite_cloud",
            conditionName = "Nube di Micrometeoriti",
            telemetryDescription = "Alta densita di detriti cometari ricchi di platino. Velocita limitata per sicurezza scudi, ma altissima resa di Iridio disperso nei filtri magnetici.",
            durationMultiplier = 1.30f,
            iridiumMultiplier = 1.60f,
            scanProgressMultiplier = 1.0f,
            statusColor = new Color(1f, 0.35f, 0.35f)
        },
        new ConditionSetup
        {
            assetName = "Condition_MagneticResonance",
            conditionId = "condition_magnetic_resonance",
            conditionName = "Risonanza Spettrografica",
            telemetryDescription = "Campi magnetici convergenti amplificano i sensori topografici a scansione radar, raddoppiando l'avanzamento cartografico del settore verso il 100%.",
            durationMultiplier = 0.90f,
            iridiumMultiplier = 1.15f,
            scanProgressMultiplier = 2.0f,
            statusColor = new Color(0.8f, 0.35f, 1f)
        }
    };

    [MenuItem("Aetheris/Condizioni Meteo/Rigenera Condizioni Spaziali Preconfigurate")]
    public static void GenerateDefaultSectorConditions()
    {
        if (!Directory.Exists(CONDITIONS_PATH))
        {
            Directory.CreateDirectory(CONDITIONS_PATH);
            AssetDatabase.Refresh();
        }

        List<SectorConditionSO> created = new List<SectorConditionSO>();

        foreach (var data in DefaultConditions)
        {
            string fullPath = $"{CONDITIONS_PATH}/{data.assetName}.asset";
            SectorConditionSO asset = AssetDatabase.LoadAssetAtPath<SectorConditionSO>(fullPath);

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<SectorConditionSO>();
                AssetDatabase.CreateAsset(asset, fullPath);
            }

            asset.conditionId = data.conditionId;
            asset.conditionName = data.conditionName;
            asset.telemetryDescription = data.telemetryDescription;
            asset.durationMultiplier = data.durationMultiplier;
            asset.iridiumMultiplier = data.iridiumMultiplier;
            asset.scanProgressMultiplier = data.scanProgressMultiplier;
            asset.statusColor = data.statusColor;

            EditorUtility.SetDirty(asset);
            created.Add(asset);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Se nella scena è presente SectorConditionManager, sincronizziamo la lista
        SectorConditionManager sceneManager = Object.FindFirstObjectByType<SectorConditionManager>();
        if (sceneManager != null)
        {
            SerializedObject so = new SerializedObject(sceneManager);
            SerializedProperty prop = so.FindProperty("availableConditions");
            if (prop != null)
            {
                prop.ClearArray();
                for (int i = 0; i < created.Count; i++)
                {
                    prop.InsertArrayElementAtIndex(i);
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = created[i];
                }
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(sceneManager);
            }
        }

        Debug.Log($"[SectorConditionsGeneratorTool] {created.Count} condizioni meteo di settore generate e salvate in {CONDITIONS_PATH}!");
    }
}
#endif

