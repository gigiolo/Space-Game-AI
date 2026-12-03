// --- File: _Scripts\Data\ProbeFlightEventSO.cs ---
using UnityEngine;

[CreateAssetMenu(fileName = "NewProbeFlightEvent", menuName = "Aetheris/Probe Flight Event")]
public class ProbeFlightEventSO : ScriptableObject
{
    [Header("Identità Evento")]
    [Tooltip("Identificativo univoco dell'evento")]
    public string eventId;

    [Tooltip("Nome visualizzato nel log di bordo")]
    public string eventTitle;

    [TextArea(3, 6)]
    [Tooltip("Descrizione scientifica dell'evento per il log di telemetria")]
    public string logDescription;

    [Header("Modificatori di Volo e Ricompense")]
    [Tooltip("Moltiplicatore durata residua (es. 0.7f riduce del 30%, 1.2f la allunga del 20%)")]
    public float durationMultiplier = 1.0f;

    [Tooltip("Moltiplicatore della quantità di Iridio estratto (es. 1.5f aumenta del 50%)")]
    public float iridiumMultiplier = 1.0f;

    [Tooltip("Avanzamenti percentuali/scansioni bonus verso il completamento (100%) del settore")]
    public int bonusScanSteps = 0;

    [Header("Parametri di Estrazione Casuale")]
    [Tooltip("Peso relativo per l'estrazione pesata (es. 1.0f base, valori più bassi indicano rarità)")]
    public float probabilityWeight = 1.0f;

    [Header("Visual (Opzionale)")]
    [Tooltip("Icona sobria per telemetria dello slot")]
    public Sprite eventIcon;
}

