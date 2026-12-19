// --- File: _Scripts/World/OrbitalRingSlotItem.cs ---
using UnityEngine;

/// <summary>
/// Contrassegna una sfera (o modulo orbitale) come elemento posizionato sul quadrante circolare
/// gestito da <see cref="OrbitalSphereRingLayout"/> sullo stesso piano dell'anello orbitale.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class OrbitalRingSlotItem : MonoBehaviour
{
    [Header("Posizione sul Quadrante Orbitale (Orologio)")]
    [Tooltip("Settore sul quadrante dell'orologio (es. 1..12 con 12 settori; 12 = Ore 12).")]
    [Min(1)]
    public int sector = 12;

    [Tooltip("Regolazione angolare fine opzionale in gradi rispetto al centro del settore scelto.")]
    [Range(-180f, 180f)]
    public float fineAngleOffsetDeg = 0f;

    [Tooltip("Scostamento radiale opzionale dal raggio comune del manager (0 = centro esattamente sulla circonferenza).")]
    public float radialOffset = 0f;

    [Tooltip("Scostamento perpendicolare opzionale rispetto al piano dell'anello (0 = esattamente sul piano).")]
    public float normalOffset = 0f;

    [Tooltip("Se attivo, riallinea automaticamente la posizione appena vengono modificati i parametri nell'Inspector.")]
    public bool autoApply = true;

    [Header("Sincronizzazione Stadi (Opzionale)")]
    [Tooltip("Se assegnato, copia automaticamente settore e offset da questo slot (es. per allineare Pad 1/2 tra Livello 1, 2 e 3 del Dock).")]
    public OrbitalRingSlotItem followSlot;

    private OrbitalSphereRingLayout _cachedLayout;

    /// <summary>Restituisce lo slot sorgente effettivo seguendo eventuale catena followSlot senza cicli.</summary>
    public OrbitalRingSlotItem ResolveEffectiveSlot()
    {
        OrbitalRingSlotItem current = this;
        for (int hop = 0; hop < 4 && current.followSlot != null && current.followSlot != this; hop++)
        {
            current = current.followSlot;
        }
        return current;
    }

    /// <summary>Restituisce il manager del layout circolare nella gerarchia padre.</summary>
    public OrbitalSphereRingLayout GetLayoutManager()
    {
        if (_cachedLayout == null || !transform.IsChildOf(_cachedLayout.transform))
        {
            _cachedLayout = GetComponentInParent<OrbitalSphereRingLayout>(true);
        }
        return _cachedLayout;
    }

    private void OnEnable()
    {
        if (autoApply)
        {
            ApplyNow();
        }
    }

    private void OnTransformParentChanged()
    {
        _cachedLayout = null;
        if (autoApply)
        {
            ApplyNow();
        }
    }

    private void OnValidate()
    {
        if (sector < 1) sector = 1;

        var layout = GetLayoutManager();
        if (layout != null && sector > layout.sectorCount)
        {
            sector = layout.NormalizeSector(sector);
        }

        if (autoApply)
        {
            ApplyNow();
        }
    }

    /// <summary>Applica subito la posizione calcolata sul piano dell'anello orbitale.</summary>
    [ContextMenu("Allinea Ora al Settore")]
    public void ApplyNow()
    {
        var layout = GetLayoutManager();
        if (layout != null)
        {
            layout.ApplyLayout();
        }
    }
}
