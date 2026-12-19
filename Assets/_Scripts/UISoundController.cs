using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[RequireComponent(typeof(EventTrigger))]
public class UISoundController : MonoBehaviour, IPointerClickHandler
{
    public enum UISoundCategory
    {
        Auto,               // Rileva automaticamente: Tintinnio negli upgrade, Gong probabilistico sui tasti navigazione pannelli, Click semplice per i tasti interni
        PanelNavigation,    // Tasto navigazione pannelli (click + probabilità 25% di gong tibetano dopo cooldown 6s)
        SimpleClick,        // Solo click semplice (tasti interni ai pannelli)
        ResearchTintinnio,  // Tintinnio breve e definito per acquisti/ricerche
        TibetanGongAlways,  // Forza sempre il gong pentatonico
        CustomClip          // Usa esplicitamente clickSound assegnato nell'Inspector
    }

    [Header("Zen Sound Category")]
    [SerializeField] private UISoundCategory soundCategory = UISoundCategory.Auto;

    [Header("Audio Clips (Fallback / Custom)")]
    public AudioClip clickSound;
    public AudioClip hoverSound; // Opzionale

    [Header("Settings")]
    [Range(0f, 1f)] public float volume = 1f;
    [Range(0f, 0.2f)] public float pitchRandom = 0.05f;

    private Button _cachedButton;
    private bool _isResearchHoldSlot = false;
    private bool _isUpgradeSlot = false;
    private bool _isPanelNavigationButton = false;

    private void Awake()
    {
        _cachedButton = GetComponent<Button>();
        _isResearchHoldSlot = GetComponentInParent<ResearchSlotUI>() != null;
        _isUpgradeSlot = _isResearchHoldSlot
            || GetComponentInParent<SpaceshipSlotUI>() != null
            || GetComponentInParent<StationPieceSlotUI>() != null;

        _isPanelNavigationButton = !_isUpgradeSlot && DetectPanelNavigationButton();
    }

    private void Start()
    {
        // Setup automatico degli eventi hover se manca
        SetupEventTrigger();
    }

    private bool DetectPanelNavigationButton()
    {
        // Esclude i Toggle e i pulsanti di chiusura / info interni
        if (GetComponent<Toggle>() != null) return false;
        string lowerName = gameObject.name.ToLowerInvariant();
        if (lowerName.Contains("close") || lowerName == "btn_info") return false;

        // È un tasto di navigazione principale se risiede nella Bottom_Panel o nella Top_Panel
        // (e non all'interno di una Window interna o TierSelectorBar)
        bool inNavContainer = false;
        Transform current = transform.parent;
        while (current != null)
        {
            string pName = current.name;
            if (pName == "Window" || pName == "Content_Area" || pName == "TierSelectorBar")
            {
                return false;
            }
            if (pName == "Bottom_Panel" || pName == "Top_Panel")
            {
                inNavContainer = true;
                break;
            }
            current = current.parent;
        }

        return inNavContainer;
    }

    private void SetupEventTrigger()
    {
        // Solo se vogliamo il suono hover
        if (hoverSound == null) return;

        EventTrigger trigger = GetComponent<EventTrigger>();
        if (trigger == null) return;

        EventTrigger.Entry entry = new EventTrigger.Entry();
        entry.eventID = EventTriggerType.PointerEnter;
        entry.callback.AddListener((data) => { PlayHover(); });
        trigger.triggers.Add(entry);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;

        // Non riprodurre suoni su bottoni disabilitati
        if (_cachedButton != null && !_cachedButton.IsInteractable()) return;

        // Per ResearchSlotUI (che gestisce hold-to-buy via PointerDown/Update), il tintinnio viene
        // attivato da ResearchManager.OnBuyResearch solo quando l'acquisto va effettivamente a buon fine.
        if (soundCategory == UISoundCategory.Auto && _isResearchHoldSlot) return;

        PlayClick();
    }

    public void PlayClick()
    {
        if (AudioManager.Instance == null) return;

        UISoundCategory resolved = ResolveCategory();
        switch (resolved)
        {
            case UISoundCategory.PanelNavigation:
                AudioManager.Instance.PlayPanelNavigationClick(clickSound, volume, pitchRandom);
                break;

            case UISoundCategory.SimpleClick:
                AudioManager.Instance.PlaySimpleMenuClick(clickSound, volume, pitchRandom);
                break;

            case UISoundCategory.TibetanGongAlways:
                AudioManager.Instance.PlayMenuWindChime(volume);
                break;

            case UISoundCategory.ResearchTintinnio:
                AudioManager.Instance.PlayResearchTintinnio(volume);
                break;

            case UISoundCategory.CustomClip:
            default:
                if (clickSound != null)
                {
                    AudioManager.Instance.PlaySFX(clickSound, volume, pitchRandom);
                }
                break;
        }
    }

    private UISoundCategory ResolveCategory()
    {
        if (soundCategory != UISoundCategory.Auto) return soundCategory;
        if (_isUpgradeSlot) return UISoundCategory.ResearchTintinnio;
        return _isPanelNavigationButton ? UISoundCategory.PanelNavigation : UISoundCategory.SimpleClick;
    }

    public void PlayHover()
    {
        if (AudioManager.Instance != null && hoverSound != null)
            AudioManager.Instance.PlaySFX(hoverSound, volume * 0.5f, pitchRandom);
    }
}
