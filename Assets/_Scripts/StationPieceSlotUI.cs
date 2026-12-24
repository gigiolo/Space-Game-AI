// --- File: _Scripts\StationPieceSlotUI.cs ---
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using BreakInfinity;

public class StationPieceSlotUI : MonoBehaviour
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
    public Image buttonBg;
    public Sprite energyIconSprite;
    public Sprite iridiumIconSprite;

    private StationPieceItem _myData;
    private System.Action<StationPieceItem> _buyAction;

    private bool _isInitialized = false;
    private bool _lastCanAfford = false;
    private BigDouble _cachedCost = -1;

    private static Sprite _cachedFlashSprite;
    private static Sprite _cachedIridiumSprite;
    private static readonly Color DisabledButtonColor = new Color(0.25f, 0.25f, 0.25f, 1f);
    private static readonly Color DisabledTextColor = new Color(0.4f, 0.4f, 0.4f, 1f);
    private static readonly Color ColorCompleted = new Color(0.3f, 1f, 0.5f, 1f);       // Verde brillante
    private static readonly Color ColorLocked = new Color(0.55f, 0.55f, 0.6f, 1f);      // Grigio bloccato

    public void Setup(StationPieceItem piece, System.Action<StationPieceItem> onBuyClick)
    {
        _myData = piece;
        _buyAction = onBuyClick;

        AutoBindComponents();

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(OnButtonClicked);
        }

        RefreshUI();
    }

    private void AutoBindComponents()
    {
        if (_isInitialized) return;

        // Eredita direttamente dai riferimenti già collegati nel prefab ResearchSlotUI
        var researchSlot = GetComponent<ResearchSlotUI>();
        if (researchSlot != null)
        {
            if (titleText == null) titleText = researchSlot.titleText;
            if (descText == null) descText = researchSlot.descText;
            if (costText == null) costText = researchSlot.costText;
            if (levelText == null) levelText = researchSlot.levelText;
            if (progressBar == null) progressBar = researchSlot.progressBar;
            if (iconImage == null) iconImage = researchSlot.iconImage;
            if (costIcon == null) costIcon = researchSlot.costIcon;
            if (buyButton == null) buyButton = researchSlot.buyButton;
            if (energyIconSprite == null) energyIconSprite = researchSlot.energyIconSprite;
        }

        if (titleText == null) titleText = transform.Find("TextContainer/Name")?.GetComponent<TextMeshProUGUI>();
        if (descText == null) descText = transform.Find("TextContainer/Description")?.GetComponent<TextMeshProUGUI>();
        if (levelText == null) levelText = transform.Find("TextContainer/LevelText")?.GetComponent<TextMeshProUGUI>();
        if (iconImage == null) iconImage = transform.Find("Icon_Img")?.GetComponent<Image>();
        if (buyButton == null) buyButton = transform.Find("Buy_Button")?.GetComponent<Button>();
        if (buyButton != null)
        {
            if (costText == null) costText = buyButton.transform.Find("Text (TMP)")?.GetComponent<TextMeshProUGUI>();
            if (buttonBg == null) buttonBg = buyButton.GetComponent<Image>();

            if (costIcon == null)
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
                        if (img != buttonBg)
                        {
                            costIcon = img;
                            break;
                        }
                    }
                }
            }
        }

        if (titleText != null) titleText.raycastTarget = false;
        if (descText != null) descText.raycastTarget = false;
        if (costText != null) costText.raycastTarget = false;
        if (costIcon != null) costIcon.raycastTarget = false;
        if (levelText != null) levelText.raycastTarget = false;
        if (iconImage != null) iconImage.raycastTarget = false;

        _isInitialized = true;
    }

    private void OnButtonClicked()
    {
        if (_myData == null) return;
        _buyAction?.Invoke(_myData);
    }

    public void RefreshUI()
    {
        if (_myData == null || GameManager.Instance == null || OrbitalStationManager.Instance == null) return;
        AutoBindComponents();

        bool isUnlocked = _myData.IsUnlocked(OrbitalStationManager.Instance);
        bool isMaxed = _myData.IsMaxed();

        // 1. Titolo e Bonus sintetico della struttura
        if (titleText != null) titleText.text = _myData.title;
        if (descText != null) descText.text = GetConciseBonusText();

        // 2. Icona dinamica per lo stadio corrente (es. orbital_ring, probe_dock o satellite)
        if (iconImage != null)
        {
            string iconToLoad = _myData.GetCurrentIconName();
            if (_myData.category == StationPieceCategory.OrbitalRing && (string.IsNullOrEmpty(iconToLoad) || iconToLoad == "saturn" || iconToLoad == "iridium"))
            {
                iconToLoad = "orbital_ring";
            }
            else if (_myData.category == StationPieceCategory.ProbeDock && (string.IsNullOrEmpty(iconToLoad) || iconToLoad == "spaceship" || iconToLoad == "iridium"))
            {
                iconToLoad = "probe_dock";
            }
            else if (_myData.category == StationPieceCategory.StationEngines && (string.IsNullOrEmpty(iconToLoad) || iconToLoad == "saturn" || iconToLoad == "iridium"))
            {
                iconToLoad = "Engine_Icons/engine_ring_t1";
            }
            else if (string.IsNullOrEmpty(iconToLoad))
            {
                iconToLoad = "satellite";
            }

            Sprite loadedSprite = Resources.Load<Sprite>($"Icons/{iconToLoad}");
            if (loadedSprite == null)
            {
                loadedSprite = Resources.Load<Sprite>($"Icons/Engine_Icons/{iconToLoad}");
            }
            if (loadedSprite == null)
            {
                Texture2D tex = Resources.Load<Texture2D>($"Icons/{iconToLoad}");
                if (tex == null) tex = Resources.Load<Texture2D>($"Icons/Engine_Icons/{iconToLoad}");
                if (tex != null)
                {
                    loadedSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }

            if (loadedSprite != null)
            {
                iconImage.sprite = loadedSprite;
                iconImage.type = Image.Type.Simple;
                iconImage.preserveAspect = true;
                iconImage.enabled = true;
                iconImage.color = Color.white;
            }
            else
            {
                iconImage.enabled = false;
            }
        }

        // 3. Stato BLOCCATO (Prerequisito non ancora acquistato)
        if (!isUnlocked)
        {
            string prereqTitle = _myData.GetPrerequisiteTitle(OrbitalStationManager.Instance);
            if (levelText != null) levelText.text = $"<color=#888888>BLOCCATO (Richiede: {prereqTitle})</color>";
            if (costIcon != null && costIcon.gameObject.activeSelf) costIcon.gameObject.SetActive(false);
            if (costText != null)
            {
                costText.text = "BLOCCATO";
                costText.color = DisabledTextColor;
            }
            if (buyButton != null) buyButton.interactable = false;
            if (buttonBg != null) buttonBg.color = DisabledButtonColor;
            if (progressBar != null) progressBar.value = 0f;
            return;
        }

        // 4. Stato COMPLETATO / MAX
        if (isMaxed)
        {
            if (levelText != null)
            {
                string unitLabel = _myData.category == StationPieceCategory.OrbitalRing ? "Stadio" : "Livello";
                levelText.text = $"<color=#00FF99>{unitLabel} {_myData.currentLevel}/{_myData.maxLevel} (COMPLETATO)</color>";
            }

            if (costIcon != null && costIcon.gameObject.activeSelf)
                costIcon.gameObject.SetActive(false);

            if (costText != null)
            {
                costText.text = (_myData.category == StationPieceCategory.OrbitalRing || _myData.category == StationPieceCategory.ProbeDock || _myData.category == StationPieceCategory.StationEngines) ? "COMPLETATO" : "MAX";
                costText.color = Color.black;
            }

            if (buyButton != null) buyButton.interactable = false;
            if (buttonBg != null) buttonBg.color = Color.gray;
            if (progressBar != null) progressBar.value = 1f;
            return;
        }

        // 5. Stato IN COSTRUZIONE / CANTIERE ATTIVO
        if (OrbitalStationManager.Instance.IsPieceUnderConstruction(_myData.id))
        {
            var job = OrbitalStationManager.Instance.GetActiveJob(_myData.id);
            if (job != null)
            {
                UpdateConstructionUI(job);
                return;
            }
        }

        // 6. Stato DA ACQUISTARE / POTENZIARE
        _cachedCost = _myData.GetCost();
        bool canAfford = CheckCanAfford(_cachedCost);
        _lastCanAfford = canAfford;

        Color targetCostColor = canAfford ? Color.black : DisabledTextColor;

        if (levelText != null)
        {
            string unitLabel = _myData.category == StationPieceCategory.OrbitalRing ? "Stadio" : "Livello";
            levelText.text = $"{unitLabel} {_myData.currentLevel}/{_myData.maxLevel}";
        }

        if (costIcon != null)
        {
            if (!costIcon.gameObject.activeSelf) costIcon.gameObject.SetActive(true);

            var curr = _myData.GetCurrency();
            if (curr == StationPieceCurrency.Energy)
            {
                if (_cachedFlashSprite == null) _cachedFlashSprite = energyIconSprite != null ? energyIconSprite : Resources.Load<Sprite>("Icons/flash");
                if (costIcon.sprite != _cachedFlashSprite) costIcon.sprite = _cachedFlashSprite;
            }
            else
            {
                if (_cachedIridiumSprite == null) _cachedIridiumSprite = iridiumIconSprite != null ? iridiumIconSprite : Resources.Load<Sprite>("Icons/iridium");
                if (costIcon.sprite != _cachedIridiumSprite) costIcon.sprite = _cachedIridiumSprite;
            }

            if (costIcon.color != targetCostColor) costIcon.color = targetCostColor;
        }

        if (costText != null)
        {
            string targetCostText = ResearchSlotUI.FormatNumber(_cachedCost);
            if (costText.text != targetCostText) costText.text = targetCostText;
            if (costText.color != targetCostColor) costText.color = targetCostColor;
        }

        if (buyButton != null)
        {
            if (buyButton.interactable != canAfford) buyButton.interactable = canAfford;
        }

        if (buttonBg != null && GameManager.Instance != null && GameManager.Instance.activeTheme != null)
        {
            Color targetCol = canAfford ? GameManager.Instance.activeTheme.primaryAction : DisabledButtonColor;
            if (buttonBg.color != targetCol) buttonBg.color = targetCol;
        }

        if (progressBar != null)
        {
            if (_myData.maxLevel > 1)
                progressBar.value = (float)_myData.currentLevel / _myData.maxLevel;
            else
                progressBar.value = 0f;
        }
    }

    private void Update()
    {
        if (_myData == null || OrbitalStationManager.Instance == null) return;
        if (OrbitalStationManager.Instance.IsPieceUnderConstruction(_myData.id))
        {
            var job = OrbitalStationManager.Instance.GetActiveJob(_myData.id);
            if (job != null)
            {
                UpdateConstructionUI(job);
            }
        }
    }

    private void UpdateConstructionUI(StationConstructionJob job)
    {
        if (job == null) return;
        float progress = job.GetProgressNormalized();
        float remSec = job.GetRemainingSeconds();
        System.TimeSpan span = System.TimeSpan.FromSeconds(remSec);
        string timeStr = (span.TotalHours >= 1) 
            ? $"{(int)span.TotalHours:D2}:{span.Minutes:D2}:{span.Seconds:D2}" 
            : $"{span.Minutes:D2}:{span.Seconds:D2}";

        if (levelText != null)
        {
            levelText.text = $"<color=#00E5FF>IN CANTIERE ({Mathf.RoundToInt(progress * 100f)}%)</color>";
        }

        if (progressBar != null)
        {
            progressBar.value = progress;
        }

        if (costIcon != null && costIcon.gameObject.activeSelf)
        {
            costIcon.gameObject.SetActive(false);
        }

        if (costText != null)
        {
            costText.text = timeStr;
            costText.color = new Color(0.2f, 0.9f, 1f, 1f);
        }

        // Cantiere in corso: non accelerabile con Iridio, il giocatore deve attendere la fine del cantiere
        if (buyButton != null)
        {
            buyButton.interactable = false;
        }

        if (buttonBg != null)
        {
            buttonBg.color = DisabledButtonColor;
        }
    }

    /// <summary>
    /// Chiamato ad ogni tick dell'economia per aggiornare rapidamente interactable e colore costo
    /// senza rigenerare stringhe o mesh se lo stato di disponibilità non è cambiato.
    /// </summary>
    public void RefreshAffordability()
    {
        if (_myData == null || _myData.IsMaxed() || GameManager.Instance == null) return;
        if (!_myData.IsUnlocked(OrbitalStationManager.Instance)) return;
        if (OrbitalStationManager.Instance.IsPieceUnderConstruction(_myData.id)) return; // Gestito in Update()

        bool canAfford = CheckCanAfford(_cachedCost);
        if (canAfford != _lastCanAfford)
        {
            _lastCanAfford = canAfford;
            Color targetCostColor = canAfford ? Color.black : DisabledTextColor;

            if (buyButton != null && buyButton.interactable != canAfford)
                buyButton.interactable = canAfford;

            if (costText != null && costText.color != targetCostColor)
                costText.color = targetCostColor;

            if (costIcon != null && costIcon.color != targetCostColor)
                costIcon.color = targetCostColor;

            if (buttonBg != null && GameManager.Instance.activeTheme != null)
            {
                Color targetCol = canAfford ? GameManager.Instance.activeTheme.primaryAction : DisabledButtonColor;
                if (buttonBg.color != targetCol) buttonBg.color = targetCol;
            }
        }
    }

    private string GetConciseBonusText()
    {
        if (_myData == null) return string.Empty;

        int effectiveLevel = _myData.currentLevel > 0 ? _myData.currentLevel : 1;

        switch (_myData.category)
        {
            case StationPieceCategory.OrbitalRing:
            {
                if (_myData.currentLevel > 0 && StationBonuses.Instance != null)
                {
                    double mult = StationBonuses.Instance.GetOrbitalRingMultiplier();
                    if (mult < 10.0)
                    {
                        double pct = System.Math.Round((mult - 1.0) * 100.0, 1);
                        return $"Produzione & Logistica +{pct:0.#}%";
                    }
                    return $"Produzione & Logistica x{ResearchSlotUI.FormatNumber(mult)}";
                }
                double seg1 = StationBonuses.GetRingTierSegmentMultiplier(0);
                double pct1 = System.Math.Round((seg1 - 1.0) * 100.0, 1);
                return $"Produzione & Logistica +{pct1:0.#}%";
            }
            case StationPieceCategory.ProbeDock:
                return $"Sonde {effectiveLevel}/3 | Durata voli -{effectiveLevel * 5}%";
            case StationPieceCategory.StationModule:
                switch (_myData.id)
                {
                    case "mod_vault":
                        return $"Resa Iridio +{effectiveLevel * 25}%";
                    case "mod_logistics":
                        return $"Durata voli sonde -{effectiveLevel * 5}%";
                    case "mod_comm":
                        return $"Slot sonde +{effectiveLevel}";
                    case "mod_lab":
                        return $"Produzione di energia +{effectiveLevel * 25}%";
                    case "mod_solar":
                        return $"Raffreddamento +{effectiveLevel * 15}%";
                    case "mod_condenser":
                        return $"Capacità offline +{effectiveLevel * 25}% | Raffreddamento +{effectiveLevel * 0.0005f:0.0000}/s";
                    case "mod_astrolabe":
                        return $"Slot Teorie Fisiche: {effectiveLevel}/5";
                }
                break;
        }

        return _myData.GetCurrentDescription();
    }

    private bool CheckCanAfford(BigDouble cost)
    {
        if (_myData == null || GameManager.Instance == null) return false;
        if (_myData.GetCurrency() == StationPieceCurrency.Energy)
            return GameManager.Instance.CurrentEnergy >= cost;
        else
            return GameManager.Instance.PureIridium >= cost;
    }
}
