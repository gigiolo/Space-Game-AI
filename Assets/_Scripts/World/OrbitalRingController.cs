// --- File: _Scripts/World/OrbitalRingController.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestisce la costruzione incrementale a 40 stadi dell'Anello Orbitale procedurale:
/// - Stadi 1-18:  Anello 1 (18 segmenti da 20°), crescita a tenaglia centrata a Ore 2 (60°) fino a Ore 8 (240°).
/// - Stadi 19-24: Anello 2 Scafo (6 settori da 60°, r ≈ 2.18 esterno alle sfere), crescita a tenaglia da Ore 2.
/// - Stadi 25-30: Anello 2 Bobine/Plasma (6 settori da 60°).
/// - Stadi 31-36: Anello 2 Vele/Radiatori verticali + accenti viola (6 settori da 60°).
/// - Stadi 37-40: Anello 3 di campo energetico semi-trasparente (4 archi da 90°, r ≈ 2.38).
///
/// Include 2 cantieri mobili riutilizzabili sull'Anello 1 (stadi 1-17) e 2 sull'Anello 2 (stadi 19-23),
/// più contro-rotazione lenta indipendente dell'insieme Anello 2 + Anello 3.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class OrbitalRingController : MonoBehaviour
{
    public const int TotalStages = 40;
    public const int Ring1Count = 18;
    public const int Ring2HullCount = 6;
    public const int Ring2CoilsCount = 6;
    public const int Ring2VanesCount = 6;
    public const int Ring3FieldCount = 4;

    public const int Ring1EndStage = 18;
    public const int Ring2HullStartStage = 19;
    public const int Ring2HullEndStage = 24;
    public const int Ring2CoilsStartStage = 25;
    public const int Ring2CoilsEndStage = 30;
    public const int Ring2VanesStartStage = 31;
    public const int Ring2VanesEndStage = 36;
    public const int Ring3FieldStartStage = 37;
    public const int Ring3FieldEndStage = 40;

    [Header("Configurazione Crescita a Tenaglia")]
    [Tooltip("Angolo centrale di partenza in gradi (0° = Ore 12/+Z, 60° = Ore 2).")]
    [Range(-180f, 180f)]
    [SerializeField] private float startAnchorAngleDeg = 60f;

    [Header("Gerarchia Anelli")]
    [SerializeField] private Transform ring1Root;
    [SerializeField] private Transform outerAssemblyRoot;
    [SerializeField] private Transform ring2HullRoot;
    [SerializeField] private Transform ring2CoilsRoot;
    [SerializeField] private Transform ring2VanesRoot;
    [SerializeField] private Transform ring3FieldRoot;

    [Header("Cantieri Mobili (2 per Anello)")]
    [SerializeField] private Transform ring1GantryRight;
    [SerializeField] private Transform ring1GantryLeft;
    [SerializeField] private Transform ring2GantryRight;
    [SerializeField] private Transform ring2GantryLeft;

    [Header("Catalogo 40 Pezzi Delta (0..39 = Stadi 1..40)")]
    [SerializeField] private List<GameObject> stageObjects = new List<GameObject>(TotalStages);

    [Header("Contro-Rotazione Indipendente Anello 2 + 3")]
    [Tooltip("Velocità locale attorno a +Y (gradi/s). AAA_Orbital_Structures orbita a ~+2°/s, quindi -2.6°/s genera una leggera contro-rotazione (-0.6°/s nel mondo).")]
    [SerializeField] private float outerLocalSpinDegPerSec = -2.6f;
    [SerializeField] private bool spinInPlayMode = true;

    [Header("Anteprima Editor (Non altera il salvataggio)")]
    [Tooltip("Abilita per testare al volo la costruzione nella Scene View trascinando lo slider sottostante.")]
    [SerializeField] private bool previewInEditor = false;
    [Range(0, TotalStages)]
    [SerializeField] private int previewStageCount = 0;

    private int _currentStageCount = 0; // 0 = nessuno, 1..40 = stadi costruiti
    public int CurrentStageCount => _currentStageCount;
    public int StageObjectCount => stageObjects != null ? stageObjects.Count : 0;

    public float StartAnchorAngleDeg => startAnchorAngleDeg;

    /// <summary>
    /// Calcola l'angolo iniziale (in gradi orari da Ore 12/+Z) dello stepIndex-esimo pezzo
    /// secondo la crescita a tenaglia simmetrica centrata su anchorDeg.
    /// </summary>
    public static float GetPincerStartAngle(int stepIndex, int totalSteps, float anchorDeg)
    {
        float arc = 360f / Mathf.Max(1, totalSteps);
        if (stepIndex <= 0)
        {
            return anchorDeg - arc * 0.5f;
        }

        int k = (stepIndex + 1) / 2;
        if ((stepIndex & 1) == 1)
        {
            // Lato destro (senso orario)
            return anchorDeg + (k - 0.5f) * arc;
        }

        // Lato sinistro (senso antiorario)
        return anchorDeg - (k + 0.5f) * arc;
    }

    /// <summary>
    /// Calcola gli angoli dei 2 fronti aperti (destro e sinistro) dopo builtCount pezzi.
    /// </summary>
    public static void GetPincerFrontAngles(int builtCount, int totalSteps, float anchorDeg, out float rightEdgeDeg, out float leftEdgeDeg)
    {
        float arc = 360f / Mathf.Max(1, totalSteps);
        int clamped = Mathf.Clamp(builtCount, 1, Mathf.Max(1, totalSteps - 1));
        int rightCount = clamped / 2;
        int leftCount = (clamped - 1) / 2;

        rightEdgeDeg = anchorDeg + (0.5f + rightCount) * arc;
        leftEdgeDeg = anchorDeg - (0.5f + leftCount) * arc;
    }

    public void ConfigureHierarchy(
        Transform innerRoot,
        Transform outerRoot,
        Transform hull2Root,
        Transform coils2Root,
        Transform vanes2Root,
        Transform field3Root,
        Transform r1GantryRight,
        Transform r1GantryLeft,
        Transform r2GantryRight,
        Transform r2GantryLeft,
        List<GameObject> orderedStages,
        float anchorDeg = 60f)
    {
        ring1Root = innerRoot;
        outerAssemblyRoot = outerRoot;
        ring2HullRoot = hull2Root;
        ring2CoilsRoot = coils2Root;
        ring2VanesRoot = vanes2Root;
        ring3FieldRoot = field3Root;
        ring1GantryRight = r1GantryRight;
        ring1GantryLeft = r1GantryLeft;
        ring2GantryRight = r2GantryRight;
        ring2GantryLeft = r2GantryLeft;
        startAnchorAngleDeg = anchorDeg;

        stageObjects = orderedStages != null ? new List<GameObject>(orderedStages) : new List<GameObject>();
    }

    /// <summary>
    /// Restituisce il GameObject delta per lo stadio 0-based (0..39).
    /// </summary>
    public GameObject GetStageObject(int stageIndexZeroBased)
    {
        if (stageObjects == null || stageIndexZeroBased < 0 || stageIndexZeroBased >= stageObjects.Count)
            return null;
        return stageObjects[stageIndexZeroBased];
    }

    private void OnEnable()
    {
        if (!Application.isPlaying && previewInEditor)
        {
            ApplyStage(previewStageCount);
        }
    }

    private void OnValidate()
    {
        if (!Application.isPlaying && previewInEditor)
        {
            ApplyStage(previewStageCount);
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (!spinInPlayMode || outerAssemblyRoot == null) return;
        if (_currentStageCount < Ring2HullStartStage) return;
        if (Mathf.Abs(outerLocalSpinDegPerSec) < 0.001f) return;

        outerAssemblyRoot.Rotate(Vector3.up, outerLocalSpinDegPerSec * Time.deltaTime, Space.Self);
    }

    /// <summary>
    /// Attiva cumulativamente i primi stageCount pezzi (0..40) e aggiorna la posizione dei 4 cantieri mobili.
    /// </summary>
    public void ApplyStage(int stageCount)
    {
        int clamped = Mathf.Clamp(stageCount, 0, stageObjects != null ? stageObjects.Count : TotalStages);
        _currentStageCount = clamped;

        if (stageObjects != null)
        {
            for (int i = 0; i < stageObjects.Count; i++)
            {
                GameObject go = stageObjects[i];
                if (go == null) continue;
                bool shouldBeActive = i < clamped;
                if (go.activeSelf != shouldBeActive)
                {
                    go.SetActive(shouldBeActive);
                }
            }
        }

        UpdateGantriesForStage(clamped);
    }

    /// <summary>
    /// Riposiziona i cantieri mobili in base allo stadio corrente (incluso eventuale cantiere in corso).
    /// </summary>
    public void UpdateGantriesForStage(int builtStageCount)
    {
        // --- Cantieri mobili Anello 1 (visibili per stadi 1..17; spariscono al 18/40) ---
        // Le mesh destra/sinistra sono speculari: entrambe si ancorano esattamente al bordo finito
        // e proiettano i tralicci sfalsati nel vuoto davanti a sé.
        bool showRing1Gantries = builtStageCount >= 1 && builtStageCount < Ring1EndStage;
        if (showRing1Gantries)
        {
            GetPincerFrontAngles(builtStageCount, Ring1Count, startAnchorAngleDeg, out float rightEdge, out float leftEdge);
            PositionGantry(ring1GantryRight, rightEdge, true);
            PositionGantry(ring1GantryLeft, leftEdge, true);
        }
        else
        {
            PositionGantry(ring1GantryRight, 0f, false);
            PositionGantry(ring1GantryLeft, 0f, false);
        }

        // --- Cantieri mobili Anello 2 (visibili per stadi 19..23; spariscono al 24/40) ---
        int ring2Built = builtStageCount - Ring1EndStage;
        bool showRing2Gantries = ring2Built >= 1 && ring2Built < Ring2HullCount;
        if (showRing2Gantries)
        {
            GetPincerFrontAngles(ring2Built, Ring2HullCount, startAnchorAngleDeg, out float rightEdge, out float leftEdge);
            PositionGantry(ring2GantryRight, rightEdge, true);
            PositionGantry(ring2GantryLeft, leftEdge, true);
        }
        else
        {
            PositionGantry(ring2GantryRight, 0f, false);
            PositionGantry(ring2GantryLeft, 0f, false);
        }
    }

    /// <summary>
    /// Restituisce l'oggetto radice dell'Anello 2+3 per eventuali effetti o riferimenti esterni.
    /// </summary>
    public Transform OuterAssemblyRoot => outerAssemblyRoot;

    private static void PositionGantry(Transform gantry, float angleDeg, bool active)
    {
        if (gantry == null) return;
        if (gantry.gameObject.activeSelf != active)
        {
            gantry.gameObject.SetActive(active);
        }
        if (!active) return;

        gantry.localPosition = Vector3.zero;
        gantry.localRotation = Quaternion.Euler(0f, angleDeg, 0f);
    }
}
