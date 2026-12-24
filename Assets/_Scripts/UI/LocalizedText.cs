// --- File: _Scripts/UI/LocalizedText.cs ---
using TMPro;
using UnityEngine;

/// <summary>
/// Aggiorna esclusivamente la proprietà .text di un TMP_Text in base alla lingua attiva.
/// Non modifica RectTransform, ancoraggi, margini, dimensioni o font size.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    [SerializeField] private string localizationKey;
    [Tooltip("Se attivo, trasforma la stringa tradotta in maiuscolo.")]
    [SerializeField] private bool uppercase = false;

    private TMP_Text _textComponent;
    private string _originalFallback;
    private bool _hasCapturedFallback = false;

    private void Awake()
    {
        CacheComponent();
    }

    private void OnEnable()
    {
        CacheComponent();
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        Refresh();
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    public void SetKey(string newKey)
    {
        localizationKey = newKey;
        Refresh();
    }

    public void Refresh()
    {
        CacheComponent();
        if (_textComponent == null || string.IsNullOrEmpty(localizationKey)) return;

        string resolved = LocalizationManager.Get(localizationKey, _originalFallback);
        if (string.IsNullOrEmpty(resolved)) return;

        _textComponent.text = uppercase ? resolved.ToUpperInvariant() : resolved;
    }

    private void HandleLanguageChanged(string _)
    {
        Refresh();
    }

    private void CacheComponent()
    {
        if (_textComponent == null)
        {
            _textComponent = GetComponent<TMP_Text>();
        }

        if (!_hasCapturedFallback && _textComponent != null)
        {
            _originalFallback = _textComponent.text;
            _hasCapturedFallback = true;
        }
    }
}
