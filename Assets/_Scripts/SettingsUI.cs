// --- File: _Scripts\SettingsUI.cs ---
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SettingsUI : MonoBehaviour
{
    [Header("Riferimenti Pannello")]
    [Tooltip("Il pannello principale da attivare/disattivare")]
    [SerializeField] private GameObject menuPanel;

    [Header("Riferimenti Interruttori (Toggles)")]
    [SerializeField] private Toggle musicToggle;
    [SerializeField] private Toggle sfxToggle;
    [SerializeField] private Toggle notificationsToggle;
    [Tooltip("Interruttore ON/OFF per la modalità Low Quality (30 FPS, grafica ottimizzata per tablet/entry-level)")]
    [SerializeField] private Toggle lowQualityToggle;
    [Tooltip("Interruttore ON/OFF per i suggerimenti guida del tutorial")]
    [SerializeField] private Toggle tutorialHintsToggle;
    [Tooltip("Pulsante opzionale per ripristinare tutte le guide contestuali")]
    [SerializeField] private Button resetTutorialHintsButton;

    [Header("Lingua (Opzionale)")]
    [Tooltip("Toggle opzionale lingua: ON = Italiano, OFF = English")]
    [SerializeField] private Toggle languageToggle;
    [Tooltip("Pulsante opzionale per alternare rapidamente tra IT ed EN")]
    [SerializeField] private Button languageButton;
    [Tooltip("Testo opzionale che mostra la lingua corrente (es. Italiano / English)")]
    [SerializeField] private TMP_Text languageLabelText;

    private bool _isOpenedByClick = false;

    private void Start()
    {
        // --- 1. SETUP PANNELLO MENU ---
        if (menuPanel != null)
        {
            // Spegniamo il pannello all'avvio, ma solo se non è stato appena aperto dal bottone
            if (!_isOpenedByClick) menuPanel.SetActive(false);
            
            // Registriamo il menu nel sistema globale per far funzionare le chiusure automatiche
            if (UIManager.Instance != null) UIManager.Instance.RegisterMenu(menuPanel);
        }

        // --- 2. CARICAMENTO DEGLI STATI SALVATI ---
        bool isMusicOn = PlayerPrefs.GetInt("Setting_Music", 1) == 1;
        bool isSfxOn = PlayerPrefs.GetInt("Setting_SFX", 1) == 1;
        bool isNotifOn = PlayerPrefs.GetInt("Setting_Notifications", 1) == 1;
        bool isLowQualityOn = QualityManager.IsLowQuality;

        // Auto-collegamento per lowQualityToggle se l'utente lo ha aggiunto nella gerarchia senza assegnare lo slot
        if (lowQualityToggle == null && menuPanel != null)
        {
            var toggles = menuPanel.GetComponentsInChildren<Toggle>(true);
            foreach (var t in toggles)
            {
                if (t != musicToggle && t != sfxToggle && t != notificationsToggle)
                {
                    string n = t.gameObject.name.ToLower();
                    if (n.Contains("low") || n.Contains("quality"))
                    {
                        lowQualityToggle = t;
                        break;
                    }
                }
            }
        }

        // --- 3. IMPOSTAZIONE GRAFICA INIZIALE ---
        if (musicToggle) musicToggle.SetIsOnWithoutNotify(isMusicOn);
        if (sfxToggle) sfxToggle.SetIsOnWithoutNotify(isSfxOn);
        if (notificationsToggle) notificationsToggle.SetIsOnWithoutNotify(isNotifOn);
        if (lowQualityToggle) lowQualityToggle.SetIsOnWithoutNotify(isLowQualityOn);

        // --- 4. ASSEGNAZIONE DEGLI EVENTI ---
        if (musicToggle) musicToggle.onValueChanged.AddListener(OnMusicToggled);
        if (sfxToggle) sfxToggle.onValueChanged.AddListener(OnSFXToggled);
        if (notificationsToggle) notificationsToggle.onValueChanged.AddListener(OnNotificationsToggled);
        if (lowQualityToggle) lowQualityToggle.onValueChanged.AddListener(OnLowQualityToggled);

        // --- 5. GESTIONE SUGGERIMENTI TUTORIAL ---
        bool isHintsOn = GameManager.Instance != null ? GameManager.Instance.AreTutorialHintsEnabled : (PlayerPrefs.GetInt("Setting_TutorialHints", 1) == 1);
        if (tutorialHintsToggle)
        {
            tutorialHintsToggle.SetIsOnWithoutNotify(isHintsOn);
            tutorialHintsToggle.onValueChanged.AddListener(OnTutorialHintsToggled);
        }
        if (resetTutorialHintsButton)
        {
            resetTutorialHintsButton.onClick.AddListener(OnResetTutorialHintsClicked);
        }

        // --- 6. GESTIONE LINGUA (IT/EN) ---
        if (languageToggle)
        {
            languageToggle.SetIsOnWithoutNotify(LocalizationManager.IsItalian);
            languageToggle.onValueChanged.AddListener(OnLanguageToggled);
        }
        if (languageButton)
        {
            languageButton.onClick.AddListener(OnToggleLanguageClicked);
        }
        RefreshLanguageUI(LocalizationManager.CurrentLanguage);
    }

    private void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += RefreshLanguageUI;
        RefreshLanguageUI(LocalizationManager.CurrentLanguage);
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= RefreshLanguageUI;
    }

    // --- LOGICA APERTURA / CHIUSURA MENU ---
    public void ToggleMenu()
    {
        if (menuPanel == null) return;
        
        _isOpenedByClick = true;
        bool opening = !menuPanel.activeSelf;

        if (opening)
        {
            // Chiude tutti gli altri menu aperti
            if (UIManager.Instance != null) UIManager.Instance.CloseAllMenusExcept(menuPanel);
            
            menuPanel.SetActive(true);
            
            // Blocca la rotazione della telecamera mentre il menu è aperto
            PlanetOrbitCamera.IsInputBlocked = true; 
        }
        else
        {
            // Cerca l'animazione di chiusura, se presente
            UIPopupEffect effect = menuPanel.GetComponent<UIPopupEffect>();
            if (effect != null) effect.Close();
            else menuPanel.SetActive(false);
            
            // Sblocca la telecamera
            PlanetOrbitCamera.IsInputBlocked = false;
        }
    }

    // --- METODI CHIAMATI QUANDO SI CLICCANO I TOGGLE ---
    private void OnMusicToggled(bool isOn)
    {
        PlayerPrefs.SetInt("Setting_Music", isOn ? 1 : 0);
        PlayerPrefs.Save();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetMusicVolume(isOn ? 1f : 0.0001f);
        }
    }

    private void OnSFXToggled(bool isOn)
    {
        PlayerPrefs.SetInt("Setting_SFX", isOn ? 1 : 0);
        PlayerPrefs.Save();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetSFXVolume(isOn ? 1f : 0.0001f);
        }
    }

    private void OnNotificationsToggled(bool isOn)
    {
        PlayerPrefs.SetInt("Setting_Notifications", isOn ? 1 : 0);
        PlayerPrefs.Save();

        if (!isOn && LocalNotificationController.Instance != null)
        {
            LocalNotificationController.Instance.CancelAllNotifications();
            Debug.Log("[Settings] Tutte le notifiche in attesa sono state cancellate.");
        }
    }

    private void OnLowQualityToggled(bool isOn)
    {
        if (QualityManager.Instance != null)
        {
            QualityManager.Instance.SetLowQuality(isOn);
        }
        else
        {
            QualityManager.ApplyQualitySettings(isOn);
        }

        Debug.Log($"[Settings] Modalità Low Quality impostata su: {isOn}");
    }

    public void OnTutorialHintsToggled(bool isOn)
    {
        PlayerPrefs.SetInt("Setting_TutorialHints", isOn ? 1 : 0);
        PlayerPrefs.Save();
        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.SetHintsEnabled(isOn);
        }
        else if (GameManager.Instance != null)
        {
            GameManager.Instance.AreTutorialHintsEnabled = isOn;
            GameManager.Instance.SaveGame();
        }
        Debug.Log($"[Settings] Suggerimenti tutorial {(isOn ? "Attivati" : "Disattivati")}");
    }

    public void OnResetTutorialHintsClicked()
    {
        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.ResetContextualTutorials();
        }
    }

    public void OnLanguageToggled(bool isItalian)
    {
        LocalizationManager.SetLanguage(isItalian ? LocalizationManager.LangItalian : LocalizationManager.LangEnglish);
        Debug.Log($"[Settings] Lingua impostata su: {LocalizationManager.CurrentLanguage}");
    }

    public void OnToggleLanguageClicked()
    {
        LocalizationManager.ToggleLanguage();
        Debug.Log($"[Settings] Lingua impostata su: {LocalizationManager.CurrentLanguage}");
    }

    public void SetLanguageItalian()
    {
        LocalizationManager.SetLanguage(LocalizationManager.LangItalian);
    }

    public void SetLanguageEnglish()
    {
        LocalizationManager.SetLanguage(LocalizationManager.LangEnglish);
    }

    private void RefreshLanguageUI(string languageCode)
    {
        if (languageToggle)
        {
            languageToggle.SetIsOnWithoutNotify(languageCode == LocalizationManager.LangItalian);
        }
        if (languageLabelText)
        {
            languageLabelText.text = LocalizationManager.Get(
                "ui.settings.language_name",
                languageCode == LocalizationManager.LangItalian ? "Italiano" : "English");
        }
    }
}