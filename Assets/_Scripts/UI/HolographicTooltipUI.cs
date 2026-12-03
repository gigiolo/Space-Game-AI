// --- File: _Scripts\UI\HolographicTooltipUI.cs ---
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Componente UI dedicato per il Prefab dell'etichetta olografica 3D (Holographic Tooltip).
/// Espone i riferimenti diretti a pannello, maschera, icona, testi e pulsante,
/// permettendo la massima personalizzazione visiva nel Prefab dell'Editor Unity.
/// </summary>
public class HolographicTooltipUI : MonoBehaviour
{
    [Header("Riferimenti Contenitore & Maschera")]
    [Tooltip("Rettangolo principale del pannello.")]
    public RectTransform panelRect;
    [Tooltip("Gruppo trasparenza per l'animazione di fade in/out.")]
    public CanvasGroup canvasGroup;
    [Tooltip("Maschera per l'effetto wipe/srotolamento scanline.")]
    public RectMask2D mask;

    [Header("Grafica & Cornici")]
    [Tooltip("Immagine di sfondo scura del pannello.")]
    public Image backgroundImage;
    [Tooltip("Cornice / bordo neon luminoso.")]
    public Image neonBorderImage;
    [Tooltip("Icona identificativa del corpo celeste.")]
    public Image typeIconImage;

    [Header("Testi")]
    [Tooltip("Nome principale del settore / pianeta.")]
    public TextMeshProUGUI targetNameText;
    [Tooltip("Sottotitolo descrittivo opzionale (es. 'CORPO CELESTE').")]
    public TextMeshProUGUI subTitleText;

    [Header("Interazione")]
    [Tooltip("Pulsante cliccabile della targhetta per aprire la scheda dettagli.")]
    public Button actionButton;

    private void Awake()
    {
        if (panelRect == null) panelRect = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (mask == null) mask = GetComponent<RectMask2D>();
        if (backgroundImage == null) backgroundImage = GetComponent<Image>();
        if (actionButton == null) actionButton = GetComponent<Button>();
    }
}
