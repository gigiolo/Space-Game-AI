// --- File: _Scripts\Data\SectorConditionSO.cs ---
using UnityEngine;

[CreateAssetMenu(fileName = "NewSectorCondition", menuName = "Aetheris/Sector Condition")]
public class SectorConditionSO : ScriptableObject
{
    [Header("Identità Condizione Spaziale")]
    [Tooltip("ID univoco per tracciamento deterministico")]
    public string conditionId;

    [Tooltip("Nome pubblico visualizzato nell'interfaccia pre-lancio")]
    public string conditionName = "Condizioni Nominali";

    [TextArea(2, 5)]
    [Tooltip("Descrizione scientifica e telemetrica del meteo di settore")]
    public string telemetryDescription;

    [Header("Modificatori Ambientali")]
    [Tooltip("Moltiplicatore tempo di volo (> 1.0f allunga il volo, < 1.0f lo accorcia)")]
    public float durationMultiplier = 1.0f;

    [Tooltip("Moltiplicatore resa Iridio raccolto")]
    public float iridiumMultiplier = 1.0f;

    [Tooltip("Moltiplicatore avanzamento scansione del settore")]
    public float scanProgressMultiplier = 1.0f;

    [Header("Feedback Visivo")]
    [Tooltip("Colore tematico per evidenziare lo stato della condizione nel radar e popup")]
    public Color statusColor = Color.cyan;

    [Tooltip("Icona opzionale per la condizione")]
    public Sprite conditionIcon;
}

