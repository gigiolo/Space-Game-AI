using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class NotificationPopup : MonoBehaviour
{
    [Header("UI References")]
    public GameObject panel;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI descriptionText;
    public Image rewardIcon;
    public Button claimButton;
    public TextMeshProUGUI actionButtonText;
    public Button closeButton;

    private NotificationData _currentData;
    public NotificationData CurrentData => _currentData;
    public bool IsOpen => panel != null && panel.activeSelf;
    public bool IsClosing
    {
        get
        {
            if (panel == null) return false;
            UIPopupEffect effect = panel.GetComponent<UIPopupEffect>();
            return effect != null && effect.IsClosing;
        }
    }

    private void Awake()
    {
        if (closeButton == null && panel != null)
        {
            Transform found = panel.transform.Find("BTN_Close");
            if (found == null) found = panel.transform.Find("Visuals/Header/BTN_Close");
            if (found != null) closeButton = found.GetComponent<Button>();
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.RemoveListener(OnDismiss);
            closeButton.onClick.AddListener(OnDismiss);
        }
    }

    public void Show(NotificationData data)
    {
        _currentData = data;

        // Imposta testi e grafica
        if (titleText) titleText.text = data.title;
        if (descriptionText) descriptionText.text = data.description;
        if (rewardIcon)
        {
            Sprite popupIcon = data.icon;
            if (popupIcon == null && NotificationManager.Instance != null)
            {
                popupIcon = NotificationManager.Instance.GetCategoryIcon(data.category);
            }
            if (popupIcon != null) rewardIcon.sprite = popupIcon;
        }

        // Setup testo del bottone d'azione
        if (actionButtonText == null && claimButton != null)
        {
            actionButtonText = claimButton.GetComponentInChildren<TextMeshProUGUI>();
        }

        if (actionButtonText != null)
        {
            actionButtonText.text = !string.IsNullOrEmpty(data.buttonText) ? data.buttonText : "Riscuoti";
        }

        // Setup bottone recluta
        if (claimButton)
        {
            claimButton.onClick.RemoveAllListeners();
            claimButton.onClick.AddListener(OnClaim);
        }

        // Apertura semplice e istantanea
        if (panel != null)
        {
            panel.SetActive(true);
        }
    }

    void OnClaim()
    {
        NotificationData claimedData = _currentData;
        _currentData = null;
        Close();
        claimedData?.onClaimAction?.Invoke();
    }

    void OnDismiss()
    {
        NotificationData dismissedData = _currentData;
        _currentData = null;
        Close();
        dismissedData?.onDismissAction?.Invoke();
    }

    public void Close()
    {
        // Chiusura con effetto o istantanea
        if (panel != null)
        {
            UIPopupEffect effect = panel.GetComponent<UIPopupEffect>();
            if (effect != null && effect.isActiveAndEnabled && !effect.IsClosing)
            {
                effect.Close();
            }
            else if (effect == null || !effect.isActiveAndEnabled)
            {
                if (effect != null) effect.CloseImmediate();
                else panel.SetActive(false);
            }
        }
    }

    public void CloseImmediate()
    {
        _currentData = null;
        if (panel != null)
        {
            UIPopupEffect effect = panel.GetComponent<UIPopupEffect>();
            if (effect != null)
            {
                effect.CloseImmediate();
            }
            else
            {
                panel.SetActive(false);
            }
        }
    }
}