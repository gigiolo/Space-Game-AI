// --- File: _Scripts\Managers\SectorConditionManager.cs ---
using UnityEngine;
using System;
using System.Collections.Generic;

public class SectorConditionManager : MonoBehaviour
{
    public static SectorConditionManager Instance { get; private set; }

    [Header("Database Condizioni")]
    [Tooltip("Elenco di tutte le condizioni spaziali disponibili per la rotazione deterministica")]
    [SerializeField] private List<SectorConditionSO> availableConditions = new List<SectorConditionSO>();
    public List<SectorConditionSO> AvailableConditions => availableConditions;

    [Header("Configurazione Rotazione")]
    [Tooltip("Durata in minuti di ciascuna finestra temporale deterministica (clock UTC)")]
    [SerializeField] private int rotationWindowMinutes = 45;
    public int RotationWindowMinutes => rotationWindowMinutes;

    private SectorConditionSO _fallbackNominal;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        InitializeConditions();
    }

    private void InitializeConditions()
    {
        if (availableConditions == null || availableConditions.Count == 0)
        {
            SectorConditionSO[] loaded = Resources.LoadAll<SectorConditionSO>("SectorConditions");
            if (loaded != null && loaded.Length > 0)
            {
                availableConditions = new List<SectorConditionSO>(loaded);
            }
        }

        if (_fallbackNominal == null)
        {
            _fallbackNominal = ScriptableObject.CreateInstance<SectorConditionSO>();
            _fallbackNominal.conditionId = "condition_nominal";
            _fallbackNominal.conditionName = "Condizioni Nominali";
            _fallbackNominal.telemetryDescription = "Spazio interplanetario calmo. Nessuna perturbazione gravitazionale, ionica o meteorica rilevata lungo la rotta.";
            _fallbackNominal.durationMultiplier = 1.0f;
            _fallbackNominal.iridiumMultiplier = 1.0f;
            _fallbackNominal.scanProgressMultiplier = 1.0f;
            _fallbackNominal.statusColor = Color.cyan;
        }
    }

    /// <summary>
    /// Calcola e restituisce deterministicamente la condizione attiva per il settore specificato.
    /// Il risultato dipende solo dall'ID del settore e dalla finestra oraria UTC corrente.
    /// </summary>
    public SectorConditionSO GetActiveCondition(string sectorId)
    {
        if (string.IsNullOrEmpty(sectorId)) return GetNominalCondition();

        if (availableConditions == null || availableConditions.Count == 0)
        {
            InitializeConditions();
            if (availableConditions == null || availableConditions.Count == 0)
            {
                return GetNominalCondition();
            }
        }

        long windowSeconds = Mathf.Max(60, rotationWindowMinutes * 60);
        long timeBucket = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / windowSeconds;

        // Seed deterministico e costante tra diverse sessioni per la medesima finestra oraria
        int seed = (sectorId.GetHashCode() ^ timeBucket.GetHashCode());
        System.Random prng = new System.Random(seed);

        int index = prng.Next(0, availableConditions.Count);
        return availableConditions[index];
    }

    /// <summary>
    /// Calcola i secondi rimanenti prima del prossimo cambio di finestra temporale.
    /// </summary>
    public long GetSecondsUntilNextRotation()
    {
        long windowSeconds = Mathf.Max(60, rotationWindowMinutes * 60);
        long currentSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long nextRotationSeconds = ((currentSeconds / windowSeconds) + 1) * windowSeconds;
        long remaining = nextRotationSeconds - currentSeconds;
        return Math.Max(0, remaining);
    }

    /// <summary>
    /// Restituisce la stringa formattata del countdown fino alla prossima rotazione delle condizioni.
    /// </summary>
    public string FormatTimeRemaining()
    {
        long sec = GetSecondsUntilNextRotation();
        TimeSpan span = TimeSpan.FromSeconds(sec);
        if (span.TotalHours >= 1)
        {
            return $"{(int)span.TotalHours:D2}:{span.Minutes:D2}:{span.Seconds:D2}";
        }
        return $"{span.Minutes:D2}:{span.Seconds:D2}";
    }

    public SectorConditionSO GetConditionById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (availableConditions != null)
        {
            var match = availableConditions.Find(c => c != null && c.conditionId == id);
            if (match != null) return match;
        }
        return null;
    }

    public SectorConditionSO GetNominalCondition()
    {
        if (_fallbackNominal == null) InitializeConditions();
        return _fallbackNominal;
    }
}

