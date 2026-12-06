using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using BreakInfinity;

public class ResearchSlotUI : MonoBehaviour
{
    [Header("Collegamenti UI")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI descText;
    public TextMeshProUGUI costText;
    public TextMeshProUGUI levelText; 
    public Button buyButton;
    public Slider progressBar;
    public Image iconImage;
    public Image costIcon;
    public Sprite energyIconSprite;

    [Header("Progress Bar")]
    public Image progressFillImage;
    public bool manageProgressColors = true;
    public Color progressColor = new Color(0.25f, 0.75f, 1f, 1f);
    public Color progressMaxColor = new Color(0.3f, 1f, 0.5f, 1f);
    
    [Header("Gestione Blocco")]
    public CanvasGroup mainCanvasGroup; 

    private ResearchItem _myData;
    private System.Action<ResearchItem> _buyAction;
    private Image _buttonBg; 

    private bool _isHolding = false;
    private float _nextBuyTime = 0f;
    private const float INITIAL_DELAY = 0.4f;
    private const float BUY_SPEED = 0.08f;

    // Cache per evitare dirtying continuo della UI e allocazioni GC durante lo scroll
    private BigDouble _cachedCost = -1;
    private bool _isMaxed = false;
    private bool _lastCanAfford = false;
    private int _lastLevel = -1;
    private static readonly Color DisabledButtonColor = new Color(0.25f, 0.25f, 0.25f, 1f);
    private static readonly Color DisabledTextColor = new Color(0.4f, 0.4f, 0.4f, 1f);

    public void Setup(ResearchItem item, System.Action<ResearchItem> onBuyClick)
    {
        _myData = item;
        _buyAction = onBuyClick;
        _buttonBg = buyButton.GetComponent<Image>();

        if (mainCanvasGroup == null) mainCanvasGroup = GetComponent<CanvasGroup>();

        if (titleText) 
        {
            titleText.text = item.title;
            titleText.raycastTarget = false;
        }
        if (descText) 
        {
            descText.text = item.description;
            descText.raycastTarget = false;
        }
        if (costText) costText.raycastTarget = false;
        if (levelText) levelText.raycastTarget = false;

        if (iconImage)
        {
            iconImage.raycastTarget = false;
            if (item.icon != null)
            {
                iconImage.sprite = item.icon;
                iconImage.type = Image.Type.Simple;
                iconImage.preserveAspect = true;
                iconImage.color = Color.white;
                iconImage.enabled = true;
            }
            else
            {
                iconImage.enabled = false;
            }
        }

        if (costIcon == null && buyButton != null)
        {
            Transform iconTr = buyButton.transform.Find("Cost_Icon");
            if (iconTr != null)
            {
                costIcon = iconTr.GetComponent<Image>();
            }
            else
            {
                foreach (var img in buyButton.GetComponentsInChildren<Image>(true))
                {
                    if (img != _buttonBg)
                    {
                        costIcon = img;
                        break;
                    }
                }
            }
        }

        if (costIcon != null)
        {
            costIcon.raycastTarget = false;
            if (costIcon.sprite == null)
            {
                costIcon.sprite = energyIconSprite != null ? energyIconSprite : Resources.Load<Sprite>("Icons/flash");
            }
        }

        if (progressBar != null && progressFillImage == null && progressBar.fillRect != null)
        {
            progressFillImage = progressBar.fillRect.GetComponent<Image>();
        }

        buyButton.onClick.RemoveAllListeners();
        SetupCustomButtonEvents();

        RefreshUI();
    }

    private void SetupCustomButtonEvents()
    {
        EventTrigger trigger = buyButton.gameObject.GetComponent<EventTrigger>();
        if (trigger == null) trigger = buyButton.gameObject.AddComponent<EventTrigger>();
        trigger.triggers.Clear();

        EventTrigger.Entry entryDown = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        entryDown.callback.AddListener((data) => { OnPointerDown(); });
        trigger.triggers.Add(entryDown);

        EventTrigger.Entry entryUp = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        entryUp.callback.AddListener((data) => { OnPointerUp(); });
        trigger.triggers.Add(entryUp);

        EventTrigger.Entry entryExit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        entryExit.callback.AddListener((data) => { OnPointerUp(); });
        trigger.triggers.Add(entryExit);
    }

    private void Awake()
    {
        // Disabilita Update() all'avvio per risparmiare 55 chiamate per frame durante lo scrolling
        enabled = false;
    }

    private void OnDisable()
    {
        _isHolding = false;
        enabled = false;
    }

    private void OnPointerDown()
    {
        if (!buyButton.interactable) return;
        _isHolding = true;
        enabled = true; // Attiva Update() solo durante la pressione
        TryBuy();
        _nextBuyTime = Time.time + INITIAL_DELAY;
    }

    private void OnPointerUp()
    {
        _isHolding = false;
        enabled = false; // Disattiva immediatamente Update() al rilascio
    }

    private void Update()
    {
        if (_isHolding && buyButton.interactable)
        {
            if (Time.time >= _nextBuyTime)
            {
                TryBuy();
                _nextBuyTime = Time.time + BUY_SPEED;
            }
        }
        else
        {
            _isHolding = false;
            enabled = false;
        }
    }

    private void TryBuy()
    {
        if (_myData.IsMaxed() || ResearchManager.Instance == null)
        {
            _isHolding = false;
            enabled = false;
            return;
        }
        
        // Verifica di sicurezza (sebbene il bottone sia invisibile, meglio lasciarlo)
        if (!ResearchManager.Instance.IsTierUnlocked(_myData.tier))
        {
            _isHolding = false;
            enabled = false;
            return;
        }

        if (GameManager.Instance.CurrentEnergy >= _myData.GetCost())
            _buyAction(_myData);
    }

    public void RefreshUI()
    {
        if (_myData == null || GameManager.Instance == null || ResearchManager.Instance == null) return;

        // --- 1. VERIFICA DELLO SBLOCCO TIER ---
        bool isTierUnlocked = ResearchManager.Instance.IsTierUnlocked(_myData.tier);

        if (gameObject.activeSelf != isTierUnlocked)
        {
            gameObject.SetActive(isTierUnlocked);
        }

        if (!isTierUnlocked) return;

        // --- 2. AGGIORNAMENTO DATI / LIVELLO ---
        _isMaxed = _myData.IsMaxed();
        _cachedCost = _myData.GetCost();
        bool canAfford = GameManager.Instance.CurrentEnergy >= _cachedCost;
        _lastCanAfford = canAfford;

        if (mainCanvasGroup != null && mainCanvasGroup.alpha != 1f) mainCanvasGroup.alpha = 1f;

        Color targetCostColor = canAfford ? Color.black : DisabledTextColor;

        if (costIcon != null)
        {
            if (_isMaxed)
            {
                if (costIcon.gameObject.activeSelf) costIcon.gameObject.SetActive(false);
            }
            else
            {
                if (!costIcon.gameObject.activeSelf) costIcon.gameObject.SetActive(true);
                if (costIcon.color != targetCostColor) costIcon.color = targetCostColor;
            }
        }

        if (costText != null) 
        {
            if (_isMaxed) 
            {
                if (costText.text != "MAX") costText.text = "MAX"; 
                if (costText.color != Color.black) costText.color = Color.black;
            } 
            else 
            {
                string targetCostText = FormatNumber(_cachedCost);
                if (costText.text != targetCostText) costText.text = targetCostText;

                if (costText.color != targetCostColor) costText.color = targetCostColor;
            }
        }
        
        if (buyButton != null)
        {
            bool shouldBeInteractable = !_isMaxed && canAfford;
            if (buyButton.interactable != shouldBeInteractable)
                buyButton.interactable = shouldBeInteractable;
            
            if (_buttonBg != null && GameManager.Instance.activeTheme != null)
            {
                Color targetCol = _isMaxed ? Color.gray : 
                                 (canAfford ? GameManager.Instance.activeTheme.primaryAction : DisabledButtonColor);
                if (_buttonBg.color != targetCol) _buttonBg.color = targetCol;
            }
        }

        if (progressBar != null)
        {
            bool hasMaxLevel = _myData.maxLevel > 0;
            if (progressBar.gameObject.activeSelf != hasMaxLevel)
                progressBar.gameObject.SetActive(hasMaxLevel);

            if (hasMaxLevel)
            {
                float targetProgress = Mathf.Clamp01((float)_myData.currentLevel / _myData.maxLevel);
                if (Mathf.Abs(progressBar.value - targetProgress) > 0.001f)
                    progressBar.value = targetProgress;

                if (manageProgressColors && progressFillImage != null)
                {
                    Color targetFillColor = _isMaxed ? progressMaxColor : progressColor;
                    if (progressFillImage.color != targetFillColor)
                        progressFillImage.color = targetFillColor;
                }
            }
        }

        if (levelText != null && _myData.currentLevel != _lastLevel)
        {
            _lastLevel = _myData.currentLevel;
            levelText.text = $"Level <color=white>{_myData.currentLevel}</color>/{_myData.maxLevel}";
        }
    }

    /// <summary>
    /// Aggiornamento ultra-leggero chiamato dal tick dell'economia.
    /// Non tocca mesh TMPro, non modifica testi, non ricalcola layout e non alloca memoria.
    /// </summary>
    public void RefreshAffordability(BigDouble currentEnergy)
    {
        if (!gameObject.activeSelf || _myData == null || _isMaxed) return;

        bool canAfford = currentEnergy >= _cachedCost;
        if (canAfford == _lastCanAfford) return; // Uscita istantanea se lo stato non cambia!

        _lastCanAfford = canAfford;

        if (buyButton != null && buyButton.interactable != canAfford)
        {
            buyButton.interactable = canAfford;
        }

        if (_buttonBg != null && GameManager.Instance != null && GameManager.Instance.activeTheme != null)
        {
            Color targetCol = canAfford ? GameManager.Instance.activeTheme.primaryAction : DisabledButtonColor;
            if (_buttonBg.color != targetCol) _buttonBg.color = targetCol;
        }

        Color targetCostColor = canAfford ? Color.black : DisabledTextColor;

        if (costIcon != null)
        {
            if (costIcon.color != targetCostColor) costIcon.color = targetCostColor;
        }

        if (costText != null)
        {
            if (costText.color != targetCostColor) costText.color = targetCostColor;
        }
    }

    private static readonly string[] Suffixes = { "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc" };

    /// <summary>
    /// Formatta il numero garantendo sempre 3 cifre significative (es. 1.23K, 12.3K, 123K).
    /// </summary>
    public static string FormatNumber(BigDouble number)
    {
        if (number <= 0) return "0";

        // Numeri inferiori a 1 (es. costi iniziali: 0.03, 0.12, 0.31, 0.63)
        if (number < 1)
        {
            if (number < 0.01) return number.ToString("F3");
            return number.ToString("F2");
        }

        // Numeri tra 1 e 999.5 (senza suffisso) con 3 cifre significative
        if (number < 999.5)
        {
            return FormatThreeDigits(number);
        }

        // Numeri con suffisso (K, M, B, T...) a 3 cifre significative
        long exp = (long)BigDouble.Log10(number);
        int tier = (int)(exp / 3);

        if (tier < Suffixes.Length)
        {
            BigDouble divisor = BigDouble.Pow(10, tier * 3);
            BigDouble scaled = number / divisor;

            // Arrotondamento verso il tier successivo se il valore scala a >= 999.5
            if (scaled >= 999.5)
            {
                scaled /= 1000;
                tier++;
                if (tier < Suffixes.Length)
                {
                    return FormatThreeDigits(scaled) + Suffixes[tier];
                }
            }
            else
            {
                return FormatThreeDigits(scaled) + Suffixes[tier];
            }
        }

        // Notazione scientifica a 3 cifre significative per numeri oltre i suffissi (es. 1.23e36)
        if (number.Mantissa >= 9.995)
        {
            return $"1.00e{number.Exponent + 1}";
        }
        return $"{number.Mantissa:F2}e{number.Exponent}";
    }

    public static string FormatThreeDigits(BigDouble val)
    {
        if (val < 9.995)
            return val.ToString("F2");
        if (val < 99.95)
            return val.ToString("F1");
        return val.ToString("F0");
    }
}