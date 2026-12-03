// --- File: _Scripts\UI\TargetNodeUI.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

[System.Obsolete("Componente 2D legacy: sostituito dal rendering della Mappa Olografica 3D.")]
public class TargetNodeUI : MonoBehaviour
{
    [Header("Riferimenti UI")]
    [SerializeField] private Button nodeButton;
    [SerializeField] private Image targetIcon;
    [SerializeField] private Image radialProgressRing;
    [SerializeField] private TextMeshProUGUI progressPercentageText;
    [SerializeField] private RectTransform connectorLineRect;
    [SerializeField] private GameObject completedGlowEffect;

    [Header("Parametri Matematici di Posizionamento")]
    [Tooltip("Se true, adatta automaticamente il raggio alla fascia attuale in modo da riempire tutto il pannello libero")]
    public bool useTierRelativeScaling = true;

    [Tooltip("Raggio minimo dal centro (appena fuori dal pianeta centrale)")]
    public float minRadius = 100f;

    [Tooltip("Raggio massimo dal centro (occupa lo spazio libero del pannello senza toccare i bordi)")]
    public float maxRadius = 350f;

    [Header("Parametri Manuali / Assoluti (usati se useTierRelativeScaling = false)")]
    public float baseRadius = 120f;
    public float distanceScaleMultiplier = 250f;

    [Header("Orientamento Visivo & Ologramma 3D")]
    [Tooltip("Se true, mantiene il testo, l'icona e gli anelli del nodo sempre dritti (billboard frontale) anche se la mappa 3D olografica ruota o si inclina.")]
    public bool keepUpright = true;

    [Tooltip("Se true, simula profondità prospettica olografica variando leggermente scala e luminosità in base all'angolo 3D.")]
    public bool applyHolographicDepth = true;

    public SectorTargetSO SectorData { get; private set; }

    private float _textVerticalDist = 50f;
    private bool _hasCalculatedOffset = false;
    private Vector3 _baseScale = Vector3.one;

    private void Awake()
    {
        CacheTextOffset();
        _baseScale = transform.localScale;
        if (progressPercentageText != null) progressPercentageText.raycastTarget = false;
        if (radialProgressRing != null) radialProgressRing.raycastTarget = false;
        if (targetIcon != null) targetIcon.raycastTarget = false;
    }

    private void CacheTextOffset()
    {
        if (_hasCalculatedOffset) return;
        if (progressPercentageText != null)
        {
            _textVerticalDist = Mathf.Abs(progressPercentageText.rectTransform.anchoredPosition.y);
            if (_textVerticalDist < 10f) _textVerticalDist = 50f;
            _hasCalculatedOffset = true;
        }
    }

    private void LateUpdate()
    {
        if (!keepUpright) return;

        // Mantiene tutti gli elementi grafici del nodo perfettamente orizzontali e privi di distorsioni prospettiche
        if (targetIcon != null)
        {
            targetIcon.transform.rotation = Quaternion.identity;
        }

        if (radialProgressRing != null)
        {
            radialProgressRing.transform.rotation = Quaternion.identity;
        }

        if (completedGlowEffect != null)
        {
            completedGlowEffect.transform.rotation = Quaternion.identity;
        }

        if (progressPercentageText != null)
        {
            CacheTextOffset();
            progressPercentageText.transform.rotation = Quaternion.identity;
            progressPercentageText.rectTransform.position = transform.position + new Vector3(0f, -_textVerticalDist * transform.lossyScale.y, 0f);
        }

        // Effetto Profondità Olografica Zen: i nodi sullo sfondo dell'ellisse appaiono leggermente più compatti e discreti
        if (applyHolographicDepth && transform.parent != null)
        {
            Vector3 localP = transform.localPosition;
            // Se localP.y > 0 il nodo si trova nella parte superiore/posteriore del disco olografico inclinato
            float depthFactor = Mathf.Clamp(localP.y / 350f, -1f, 1f);
            float scaleMult = Mathf.Lerp(1.05f, 0.92f, (depthFactor + 1f) * 0.5f);
            transform.localScale = _baseScale * scaleMult;
        }
    }

    public void Setup(SectorTargetSO data, int currentScans, Action<SectorTargetSO> onNodeClicked, SectorProgressSaveData progress = null)
    {
        SectorData = data;
        if (data == null) return;

        if (progress == null && DroneManager.Instance != null)
        {
            progress = DroneManager.Instance.GetSectorProgress(data.id);
        }

        // 1. Calcolo posizione polare nel Canvas
        float angleRad = data.orbitAngleDegrees * Mathf.Deg2Rad;
        
        float finalRadius;
        if (useTierRelativeScaling)
        {
            // Range di distanza in AL per ciascun livello di zoom / fascia
            float minTierDist = 0.01f;
            float maxTierDist = 0.10f;
            switch (data.tierDistanceLevel)
            {
                case 1: minTierDist = 0.01f; maxTierDist = 0.10f; break;
                case 2: minTierDist = 0.10f; maxTierDist = 0.50f; break;
                case 3: minTierDist = 0.50f; maxTierDist = 2.00f; break;
                case 4: minTierDist = 2.00f; maxTierDist = 5.00f; break;
                case 5: minTierDist = 5.00f; maxTierDist = 40.0f; break;
                default: minTierDist = 0.01f; maxTierDist = Mathf.Max(40.0f, data.distanceLightYears * 1.2f); break;
            }

            float t = Mathf.InverseLerp(minTierDist, maxTierDist, data.distanceLightYears);
            finalRadius = Mathf.Lerp(minRadius, maxRadius, t);
        }
        else
        {
            finalRadius = baseRadius + (data.distanceLightYears * distanceScaleMultiplier);
        }

        Vector2 localPos = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad)) * finalRadius;

        RectTransform myRect = GetComponent<RectTransform>();
        if (myRect != null)
        {
            myRect.anchoredPosition = localPos;
        }

        // 2. Configurazione segmento di collegamento verso il centro
        if (connectorLineRect != null)
        {
            // Se connectorLineRect è figlio del nodo (a localPos), la sua origine deve partire a -localPos per arrivare al centro (0,0)
            // Se è invece posizionato direttamente nell'origine dei nodi (nodesParent), la posizione è Vector2.zero
            if (connectorLineRect.parent == transform)
            {
                connectorLineRect.anchoredPosition = -localPos;
            }
            else
            {
                connectorLineRect.anchoredPosition = Vector2.zero;
            }

            connectorLineRect.pivot = new Vector2(0f, 0.5f);
            connectorLineRect.sizeDelta = new Vector2(finalRadius, 2.5f);
            connectorLineRect.localRotation = Quaternion.Euler(0f, 0f, data.orbitAngleDegrees);
        }

        // 3. Determinazione dello Stato: Inesplorato, In Scansione, Scansionato (In Colonizzazione), o Avamposto
        bool isColonized = progress != null && progress.isColonized;
        bool isScanned = (progress != null && progress.isCompleted) || currentScans >= data.requiredScans;
        int colProbes = progress != null ? progress.currentColonizationProbes : 0;
        int reqColProbes = data.GetEffectiveRequiredColonizationProbes();

        float scanPct = Mathf.Clamp01((float)currentScans / Mathf.Max(1, data.requiredScans));
        float colPct = Mathf.Clamp01((float)colProbes / Mathf.Max(1, reqColProbes));

        Color nodeColor;
        string statusText;
        float ringFill;

        if (isColonized)
        {
            // --- STATO 3: AVAMPOSTO OPERATIVO ---
            if (data.celestialType == SectorCelestialType.RemoteStar)
            {
                if (progress != null && progress.isWormholeOpen)
                {
                    nodeColor = new Color(0f, 1f, 1f, 1f); // Ciano Elettrico / Wormhole
                    statusText = "WORMHOLE";
                }
                else
                {
                    nodeColor = new Color(1f, 0.65f, 0.1f, 1f); // Arancio Solare / Dyson
                    statusText = progress != null && progress.dysonSphereProgress > 0 
                        ? $"DYSON {progress.dysonSphereProgress:F0}%" 
                        : "STELLA";
                }
            }
            else if (data.celestialType == SectorCelestialType.Singularity)
            {
                nodeColor = new Color(0.75f, 0.35f, 1f, 1f); // Viola Gravitazionale
                statusText = "SINGOLARITÀ";
            }
            else
            {
                nodeColor = new Color(0f, 1f, 0.65f, 1f); // Smeraldo Neon
                statusText = "COLONIA";
            }
            ringFill = 1f;
            if (completedGlowEffect != null) completedGlowEffect.SetActive(true);
        }
        else if (isScanned)
        {
            // --- STATO 2: SCANSIONATO (Fase di Colonizzazione) ---
            if (data.celestialType == SectorCelestialType.Singularity)
            {
                nodeColor = new Color(0.75f, 0.35f, 1f, 1f); // Viola Gravitazionale
                statusText = "POZZO GRAV.";
                ringFill = colProbes > 0 ? colPct : 1f;
            }
            else
            {
                nodeColor = new Color(1f, 0.84f, 0.1f, 1f); // Oro
                if (colProbes > 0)
                {
                    statusText = $"COLONIA {colProbes}/{reqColProbes}";
                    ringFill = colPct;
                }
                else
                {
                    statusText = "MAPPATO";
                    ringFill = 1f;
                }
            }
            if (completedGlowEffect != null) completedGlowEffect.SetActive(true);
        }
        else if (scanPct > 0f)
        {
            // --- STATO 1: IN SCANSIONE ---
            nodeColor = new Color(0f, 0.95f, 1f, 1f); // Ciano
            statusText = $"{(int)(scanPct * 100)}%";
            ringFill = scanPct;
            if (completedGlowEffect != null) completedGlowEffect.SetActive(false);
        }
        else
        {
            // --- STATO 0: INESPLORATO ---
            nodeColor = new Color(0.55f, 0.55f, 0.6f, 0.7f); // Grigio siderale
            statusText = "0%";
            ringFill = 0f;
            if (completedGlowEffect != null) completedGlowEffect.SetActive(false);
        }

        if (radialProgressRing != null)
        {
            radialProgressRing.type = Image.Type.Filled;
            radialProgressRing.fillMethod = Image.FillMethod.Radial360;
            radialProgressRing.fillOrigin = (int)Image.Origin360.Top;
            radialProgressRing.fillClockwise = true;
            radialProgressRing.fillAmount = ringFill;
            radialProgressRing.color = nodeColor;
        }

        if (progressPercentageText != null)
        {
            progressPercentageText.text = statusText;
            progressPercentageText.color = (isColonized || isScanned) ? nodeColor : (scanPct > 0 ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.8f));
        }

        if (targetIcon != null)
        {
            if (data.icon != null) targetIcon.sprite = data.icon;
            targetIcon.color = (isColonized || isScanned || scanPct > 0f) ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.7f);
        }

        if (connectorLineRect != null)
        {
            Image lineImg = connectorLineRect.GetComponent<Image>();
            if (lineImg != null)
            {
                lineImg.color = isColonized 
                    ? new Color(0f, 1f, 0.65f, 0.5f) 
                    : (isScanned 
                        ? new Color(1f, 0.84f, 0f, 0.45f) 
                        : (scanPct > 0f ? new Color(0f, 1f, 1f, 0.35f) : new Color(1f, 1f, 1f, 0.12f)));
            }
        }

        // 5. Assegnazione evento click sul nodo
        if (nodeButton != null)
        {
            nodeButton.onClick.RemoveAllListeners();
            nodeButton.onClick.AddListener(() => onNodeClicked?.Invoke(data));
        }
    }
}

