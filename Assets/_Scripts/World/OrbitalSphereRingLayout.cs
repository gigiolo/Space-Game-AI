// --- File: _Scripts/World/OrbitalSphereRingLayout.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestisce la posizione orbitale di tutte le sfere figlie lungo una circonferenza
/// centrata sul centro dell'anello orbitale (e quindi del pianeta), sullo stesso piano
/// locale dell'anello (piano XZ locale) e suddivisa in settori numerati come il quadrante
/// di un orologio (1..N, default 12).
///
/// Poiché le sfere restano figlie di AAA_Orbital_Structures, ruotano automaticamente
/// alla stessa velocità dell'anello, mantengono la distanza esatta indipendentemente dalla
/// propria scala e seguono la stazione anche durante il transito Wormhole.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class OrbitalSphereRingLayout : MonoBehaviour
{
    [Header("Configurazione Circonferenza (Piano Anello)")]
    [Tooltip("Raggio della circonferenza su cui si trovano i centri delle sfere (in unità locali dell'anello).")]
    [Min(0.05f)]
    public float ringRadius = 1.65f;

    [Tooltip("Numero di settori del quadrante (12 = classico quadrante dell'orologio).")]
    [Range(2, 36)]
    public int sectorCount = 12;

    [Tooltip("Angolo di riferimento in gradi delle 'Ore 12' sul piano locale dell'anello (0° = asse +Z locale).")]
    [Range(-180f, 180f)]
    public float twelveOClockAngleOffsetDeg = 0f;

    [Tooltip("Se attivo, i settori 1..N avanzano in senso orario guardando il piano dell'anello dall'alto (+Y locale).")]
    public bool clockwise = true;

    [Tooltip("Eventuale scostamento comune perpendicolare al piano dell'anello (0 = esattamente sul piano).")]
    public float planeNormalOffset = 0f;

    [Header("Gizmos Editor (Scene View)")]
    [Tooltip("Mostra sempre nella Scene View la circonferenza e i settori dell'orologio anche quando l'oggetto non è selezionato.")]
    public bool alwaysShowGizmos = true;

    [Tooltip("Mostra i numeri dei settori (1..N) nella Scene View.")]
    public bool showSectorLabels = true;

    public Color ringGizmoColor = new Color(0.25f, 0.90f, 1.0f, 0.75f);
    public Color twelveOClockColor = new Color(0.35f, 1.0f, 0.55f, 0.95f);
    public Color occupiedSlotColor = new Color(1.0f, 0.78f, 0.20f, 0.95f);

    private readonly List<OrbitalRingSlotItem> _slotCache = new List<OrbitalRingSlotItem>();

    private void OnEnable()
    {
        ApplyLayout();
    }

    private void Start()
    {
        ApplyLayout();
    }

    private void OnValidate()
    {
        if (ringRadius < 0.05f) ringRadius = 0.05f;
        if (sectorCount < 2) sectorCount = 2;
        ApplyLayout();
    }

    private void LateUpdate()
    {
        ApplyLayout();
    }

    /// <summary>
    /// Normalizza un numero di settore nell'intervallo [1..sectorCount] in stile quadrante orologio.
    /// (Es. con 12 settori: 12 -> 12, 0 -> 12, 13 -> 1).
    /// </summary>
    public int NormalizeSector(int sector)
    {
        int count = Mathf.Max(2, sectorCount);
        if (sector <= 0) return count;
        return ((sector - 1) % count) + 1;
    }

    /// <summary>
    /// Restituisce l'angolo in gradi sul piano locale XZ dell'anello per il settore richiesto.
    /// 0° corrisponde alle Ore 12 (+Z locale quando twelveOClockAngleOffsetDeg = 0).
    /// </summary>
    public float GetAngleDegreesForSector(int sector, float fineAngleOffsetDeg = 0f)
    {
        int count = Mathf.Max(2, sectorCount);
        int normalized = NormalizeSector(sector);
        int stepsFromTwelve = normalized % count; // sectorCount (es. 12) -> 0 step = Ore 12
        float direction = clockwise ? 1f : -1f;
        return twelveOClockAngleOffsetDeg + (direction * stepsFromTwelve * (360f / count)) + fineAngleOffsetDeg;
    }

    /// <summary>
    /// Calcola la posizione locale esatta sul piano XZ dell'anello orbitale.
    /// </summary>
    public Vector3 GetLocalPositionForSlot(int sector, float fineAngleOffsetDeg = 0f, float radialOffset = 0f, float normalOffset = 0f)
    {
        float angleRad = GetAngleDegreesForSector(sector, fineAngleOffsetDeg) * Mathf.Deg2Rad;
        float effectiveRadius = Mathf.Max(0.01f, ringRadius + radialOffset);
        return new Vector3(
            Mathf.Sin(angleRad) * effectiveRadius,
            planeNormalOffset + normalOffset,
            Mathf.Cos(angleRad) * effectiveRadius
        );
    }

    /// <summary>
    /// Restituisce tutte le sfere registrate nella gerarchia di questo anello.
    /// </summary>
    public IReadOnlyList<OrbitalRingSlotItem> GetRegisteredSlots()
    {
        _slotCache.Clear();
        GetComponentsInChildren(true, _slotCache);
        return _slotCache;
    }

    /// <summary>
    /// Aggiorna la posizione di tutte le sfere figlie dotate di <see cref="OrbitalRingSlotItem"/>.
    /// </summary>
    [ContextMenu("Allinea Tutte le Sfere Ora")]
    public void ApplyLayout()
    {
        ApplyLayout(false);
    }

    public void ApplyLayout(bool allowOutsideScene)
    {
        if (!allowOutsideScene && !gameObject.scene.IsValid()) return;

        _slotCache.Clear();
        GetComponentsInChildren(true, _slotCache);

        for (int i = 0; i < _slotCache.Count; i++)
        {
            OrbitalRingSlotItem item = _slotCache[i];
            if (item == null || !item.autoApply) continue;
            ApplySlotInternal(item);
        }
    }

    /// <summary>
    /// Aggiorna la posizione di una singola sfera sul piano dell'anello.
    /// </summary>
    public void ApplySlot(OrbitalRingSlotItem item, bool allowOutsideScene = false)
    {
        if (item == null || (!allowOutsideScene && !gameObject.scene.IsValid())) return;
        ApplySlotInternal(item);
    }

    private void ApplySlotInternal(OrbitalRingSlotItem item)
    {
        OrbitalRingSlotItem source = item.ResolveEffectiveSlot();
        Vector3 targetLocalPos = GetLocalPositionForSlot(
            source.sector,
            source.fineAngleOffsetDeg,
            source.radialOffset,
            source.normalOffset
        );

        Transform itemTf = item.transform;
        if (itemTf.parent == transform)
        {
            if ((itemTf.localPosition - targetLocalPos).sqrMagnitude > 1e-10f)
            {
                itemTf.localPosition = targetLocalPos;
            }
        }
        else if (itemTf.parent != null)
        {
            Vector3 targetWorldPos = transform.TransformPoint(targetLocalPos);
            Vector3 targetParentLocalPos = itemTf.parent.InverseTransformPoint(targetWorldPos);
            if ((itemTf.localPosition - targetParentLocalPos).sqrMagnitude > 1e-10f)
            {
                itemTf.localPosition = targetParentLocalPos;
            }
        }
        else
        {
            Vector3 targetWorldPos = transform.TransformPoint(targetLocalPos);
            if ((itemTf.position - targetWorldPos).sqrMagnitude > 1e-10f)
            {
                itemTf.position = targetWorldPos;
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (!alwaysShowGizmos) return;
        DrawRingGizmos();
    }

    private void OnDrawGizmosSelected()
    {
        DrawRingGizmos();
    }

    private void DrawRingGizmos()
    {
        Matrix4x4 prevMatrix = Gizmos.matrix;
        Color prevColor = Gizmos.color;

        Gizmos.matrix = transform.localToWorldMatrix;

        int count = Mathf.Max(2, sectorCount);
        float y = planeNormalOffset;
        float r = Mathf.Max(0.05f, ringRadius);

        // 1. Disegna la circonferenza sul piano locale XZ dell'anello
        Gizmos.color = ringGizmoColor;
        const int circleSegments = 72;
        Vector3 prevPoint = new Vector3(0f, y, r);
        for (int i = 1; i <= circleSegments; i++)
        {
            float a = (i / (float)circleSegments) * Mathf.PI * 2f;
            Vector3 nextPoint = new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
            Gizmos.DrawLine(prevPoint, nextPoint);
            prevPoint = nextPoint;
        }

        // 2. Disegna i raggi dei settori (ore 1..N)
        Vector3 center = new Vector3(0f, y, 0f);
        for (int s = 1; s <= count; s++)
        {
            bool isTwelve = (s == count);
            Gizmos.color = isTwelve ? twelveOClockColor : new Color(ringGizmoColor.r, ringGizmoColor.g, ringGizmoColor.b, ringGizmoColor.a * 0.45f);
            Vector3 rimPoint = GetLocalPositionForSlot(s);
            Vector3 innerPoint = Vector3.Lerp(center, rimPoint, isTwelve ? 0.4f : 0.78f);
            Gizmos.DrawLine(innerPoint, rimPoint);
        }

        // 3. Evidenzia i centri delle sfere/dock attualmente collegati
        _slotCache.Clear();
        GetComponentsInChildren(true, _slotCache);
        Gizmos.color = occupiedSlotColor;
        for (int i = 0; i < _slotCache.Count; i++)
        {
            OrbitalRingSlotItem item = _slotCache[i];
            if (item == null || item.followSlot != null) continue;
            Vector3 slotPos = GetLocalPositionForSlot(item.sector, item.fineAngleOffsetDeg, item.radialOffset, item.normalOffset);
            Gizmos.DrawLine(center, slotPos);
            Gizmos.DrawWireSphere(slotPos, 0.08f);
        }

        Gizmos.matrix = prevMatrix;
        Gizmos.color = prevColor;

#if UNITY_EDITOR
        if (showSectorLabels)
        {
            GUIStyle labelStyle = new GUIStyle(UnityEditor.EditorStyles.boldLabel);
            labelStyle.alignment = TextAnchor.MiddleCenter;
            labelStyle.fontSize = 11;

            float labelRadius = r + Mathf.Max(0.14f, r * 0.08f);
            for (int s = 1; s <= count; s++)
            {
                float angleRad = GetAngleDegreesForSector(s) * Mathf.Deg2Rad;
                Vector3 localLabelPos = new Vector3(
                    Mathf.Sin(angleRad) * labelRadius,
                    y,
                    Mathf.Cos(angleRad) * labelRadius
                );
                Vector3 worldLabelPos = transform.TransformPoint(localLabelPos);
                labelStyle.normal.textColor = (s == count) ? twelveOClockColor : ringGizmoColor;
                UnityEditor.Handles.Label(worldLabelPos, s.ToString(), labelStyle);
            }
        }
#endif
    }
}
