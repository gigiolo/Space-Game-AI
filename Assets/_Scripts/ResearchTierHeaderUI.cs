using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ResearchTierHeaderUI : MonoBehaviour
{
    [Header("Riferimenti UI")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private CanvasGroup canvasGroup; // Per sfumare il colore se è bloccato

    [Header("Icone Stato")]
    [SerializeField] private Image statusIcon; 
    [SerializeField] private Sprite unlockedIcon; 
    [SerializeField] private Sprite lockedIcon; 

    [Header("Colori Icona")]
    // Esporre i colori nell'Inspector è una best practice: 
    // permette ai game designer di cambiare le tonalità senza toccare il codice!
    [SerializeField] private Color unlockedColor = Color.white; 
    [SerializeField] private Color lockedColor = Color.red; 

    // Salviamo l'indice del tier per quando facciamo il refresh
    public int TierIndex { get; private set; } 

    private int _lastMissingUpgrades = -999;
    private int _lastUnlockedState = -1; // -1: non init, 0: locked, 1: unlocked
    private bool _isCustomHeader = false;

    public void SetupCustom(string title, string status = "")
    {
        _isCustomHeader = true;
        TierIndex = -1;
        if (titleText != null)
        {
            titleText.text = title;
            titleText.raycastTarget = false;
        }
        if (statusText != null)
        {
            statusText.text = status;
            statusText.raycastTarget = false;
        }
        if (statusIcon != null)
        {
            statusIcon.gameObject.SetActive(false);
        }
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }
        gameObject.SetActive(true);
    }

    public void Setup(int tier)
    {
        _isCustomHeader = false;
        TierIndex = tier;
        if (titleText != null) 
        {
            titleText.text = $"Livello di conoscenza {tier}";
            titleText.raycastTarget = false;
        }
        if (statusText != null) statusText.raycastTarget = false;
        if (statusIcon != null) statusIcon.raycastTarget = false;

        RefreshUI();
    }

    public void RefreshUI()
    {
        if (_isCustomHeader) return;
        if (ResearchManager.Instance == null) return;

        // --- 1. LOGICA DI VISIBILITA' ---
        int highestUnlocked = ResearchManager.Instance.GetHighestUnlockedTier();
        
        // Magia: Questo Header deve esistere solo se il suo indice è <= al massimo sbloccato + 1.
        bool shouldBeVisible = TierIndex <= highestUnlocked + 1;

        if (gameObject.activeSelf != shouldBeVisible)
        {
            gameObject.SetActive(shouldBeVisible);
        }

        // Se lo abbiamo appena spento, inutile consumare CPU
        if (!shouldBeVisible) return;

        // --- 2. AGGIORNAMENTO TESTI, ICONE E COLORI ---
        bool isUnlocked = ResearchManager.Instance.IsTierUnlocked(TierIndex);
        int missingUpgrades = isUnlocked ? 0 : ResearchManager.Instance.UpgradesNeededForTier(TierIndex);
        int currentState = isUnlocked ? 1 : 0;

        if (currentState != _lastUnlockedState || missingUpgrades != _lastMissingUpgrades)
        {
            _lastUnlockedState = currentState;
            _lastMissingUpgrades = missingUpgrades;

            if (isUnlocked)
            {
                // SBLOCCATO
                if (statusText != null && statusText.text != "") statusText.text = ""; 
                
                if (statusIcon != null)
                {
                    if (statusIcon.sprite != unlockedIcon) statusIcon.sprite = unlockedIcon;
                    if (statusIcon.color != unlockedColor) statusIcon.color = unlockedColor;
                    if (!statusIcon.gameObject.activeSelf) statusIcon.gameObject.SetActive(true); 
                }

                if (canvasGroup != null && canvasGroup.alpha != 1f)
                    canvasGroup.alpha = 1f;
            }
            else
            {
                // BLOCCATO
                string missingStr = $"<color=red>{missingUpgrades} potenziamenti necessari</color>";
                if (statusText != null && statusText.text != missingStr) statusText.text = missingStr;
                
                if (statusIcon != null)
                {
                    if (statusIcon.sprite != lockedIcon) statusIcon.sprite = lockedIcon;
                    if (statusIcon.color != lockedColor) statusIcon.color = lockedColor;
                    if (!statusIcon.gameObject.activeSelf) statusIcon.gameObject.SetActive(true); 
                }

                if (canvasGroup != null && canvasGroup.alpha != 0.6f)
                    canvasGroup.alpha = 0.6f;
            }
        }
    }
}