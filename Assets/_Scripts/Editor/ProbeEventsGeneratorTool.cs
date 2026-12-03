#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ProbeEventsGeneratorTool
{
    private const string EVENTS_PATH = "Assets/Resources/ProbeFlightEvents";

    public struct ProbeEventSetup
    {
        public string assetName;
        public string eventId;
        public string eventTitle;
        public string logDescription;
        public float durationMultiplier;
        public float iridiumMultiplier;
        public int bonusScanSteps;
        public float probabilityWeight;
    }

    private static readonly ProbeEventSetup[] DefaultEvents = new ProbeEventSetup[]
    {
        new ProbeEventSetup
        {
            assetName = "ProbeEvent_GravitationalSlingshot",
            eventId = "event_slingshot",
            eventTitle = "Fionda Gravitazionale Inerziale",
            logDescription = "La sonda ha intercettato un gradiente gravitazionale favorevole lungo il perielio. L'effetto fionda ha accelerato la traiettoria orbitale, comprimendo i tempi di transito previsti.",
            durationMultiplier = 0.70f,
            iridiumMultiplier = 1.0f,
            bonusScanSteps = 0,
            probabilityWeight = 1.2f
        },
        new ProbeEventSetup
        {
            assetName = "ProbeEvent_DenseMetalVein",
            eventId = "event_dense_vein",
            eventTitle = "Vena Metallifera ad Alta Concentrazione",
            logDescription = "I sensori di prossimita hanno rilevato un affioramento ad altissima densita di metalli del gruppo del platino. Le trivellazioni d'estrazione automatizzate hanno garantito un rendimento di Iridio ampiamente superiore ai parametri nominali.",
            durationMultiplier = 1.0f,
            iridiumMultiplier = 1.6f,
            bonusScanSteps = 0,
            probabilityWeight = 1.0f
        },
        new ProbeEventSetup
        {
            assetName = "ProbeEvent_SolarWindStorm",
            eventId = "event_solar_wind",
            eventTitle = "Fronte di Vento Solare e Tempesta Ionica",
            logDescription = "Una violenta emissione di massa coronale ha saturato i deflettori di prua. Per preservare l'integrita dei circuiti logici, l'elaboratore ha orientato i pannelli e ridotto la spinta dei micropropulsori, allungando i tempi di rientro.",
            durationMultiplier = 1.25f,
            iridiumMultiplier = 1.0f,
            bonusScanSteps = 0,
            probabilityWeight = 0.9f
        },
        new ProbeEventSetup
        {
            assetName = "ProbeEvent_DebrisFieldCollection",
            eventId = "event_debris_field",
            eventTitle = "Nube di Detriti Risonanti",
            logDescription = "La sonda ha attraversato un anello di frammenti asteroidali ricchi di metalli pesanti. Il sistema di filtraggio a campo magnetico ha accumulato prezioso Iridio supplementare subendo un modesto attrito cinetico.",
            durationMultiplier = 1.15f,
            iridiumMultiplier = 1.4f,
            bonusScanSteps = 0,
            probabilityWeight = 0.8f
        },
        new ProbeEventSetup
        {
            assetName = "ProbeEvent_SubspaceRadioRefraction",
            eventId = "event_radio_refraction",
            eventTitle = "Rifrazione Radio Sub-Spaziale",
            logDescription = "Una distorsione nello spettro elettromagnetico causata da micro-lenti gravitazionali ha amplificato i sensori radar ad apertura sintetica. La mappa topografica del settore ha acquisito un set completo di dati orografici anticipati.",
            durationMultiplier = 0.85f,
            iridiumMultiplier = 1.1f,
            bonusScanSteps = 1,
            probabilityWeight = 0.6f
        }
    };

    [MenuItem("Aetheris/Sonde/Genera Eventi Volo Preconfigurati")]
    public static void GenerateDefaultProbeFlightEvents()
    {
        if (!Directory.Exists(EVENTS_PATH))
        {
            Directory.CreateDirectory(EVENTS_PATH);
            AssetDatabase.Refresh();
        }

        List<ProbeFlightEventSO> createdEvents = new List<ProbeFlightEventSO>();

        foreach (var data in DefaultEvents)
        {
            string fullPath = $"{EVENTS_PATH}/{data.assetName}.asset";
            ProbeFlightEventSO asset = AssetDatabase.LoadAssetAtPath<ProbeFlightEventSO>(fullPath);

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<ProbeFlightEventSO>();
                AssetDatabase.CreateAsset(asset, fullPath);
            }

            asset.eventId = data.eventId;
            asset.eventTitle = data.eventTitle;
            asset.logDescription = data.logDescription;
            asset.durationMultiplier = data.durationMultiplier;
            asset.iridiumMultiplier = data.iridiumMultiplier;
            asset.bonusScanSteps = data.bonusScanSteps;
            asset.probabilityWeight = data.probabilityWeight;

            EditorUtility.SetDirty(asset);
            createdEvents.Add(asset);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Se nella scena è presente DroneManager, sincronizziamo la lista
        DroneManager sceneManager = Object.FindFirstObjectByType<DroneManager>();
        if (sceneManager != null)
        {
            SerializedObject so = new SerializedObject(sceneManager);
            SerializedProperty prop = so.FindProperty("availableFlightEvents");
            if (prop != null)
            {
                prop.ClearArray();
                for (int i = 0; i < createdEvents.Count; i++)
                {
                    prop.InsertArrayElementAtIndex(i);
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = createdEvents[i];
                }
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(sceneManager);
            }
        }

        Debug.Log($"[ProbeEventsGeneratorTool] {createdEvents.Count} eventi casuali di volo generati e salvati in {EVENTS_PATH}!");
    }
}
#endif

