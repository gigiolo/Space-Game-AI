using UnityEngine;
using UnityEngine.UI;
using System.Collections;

[RequireComponent(typeof(LayoutElement))]
public class NotificationButtonUI : MonoBehaviour
{
    [Header("UI References")]
    public Image iconImage;
    public Image ringImage;
    public Button myButton;
    public GameObject adsBadge;

    [Header("Animation Settings")]
    public float popInDuration = 0.4f;
    public float popOutDuration = 0.3f; // Prova ad aumentare a 0.4 o 0.5 se vuoi vederle salire più lentamente
    public float peakScale = 1.2f;

    private NotificationData _data;
    private bool _isExiting = false;
    private LayoutElement _layoutElement;
    private float _originalHeight;

    public NotificationData Data => _data;
    public bool IsExiting => _isExiting;

    private void Awake()
    {
        EnsureReferences();
    }

    public void EnsureReferences()
    {
        if (iconImage == null)
        {
            Transform t = transform.Find("Icon_Img");
            if (t != null) iconImage = t.GetComponent<Image>();
            if (iconImage == null)
            {
                foreach (var img in GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject != gameObject && !img.name.ToLower().Contains("ring") && !img.name.ToLower().Contains("bg") && !img.name.ToLower().Contains("background"))
                    {
                        iconImage = img;
                        break;
                    }
                }
            }
        }

        if (ringImage == null)
        {
            Transform t = transform.Find("Ring");
            if (t != null) ringImage = t.GetComponent<Image>();
            if (ringImage == null)
            {
                foreach (var img in GetComponentsInChildren<Image>(true))
                {
                    if (img.name.ToLower().Contains("ring"))
                    {
                        ringImage = img;
                        break;
                    }
                }
            }
        }

        if (myButton == null)
        {
            myButton = GetComponent<Button>();
        }

        if (adsBadge == null)
        {
            Transform t = transform.Find("AdsBadge");
            if (t != null) adsBadge = t.gameObject;
        }
    }

    public void Dismiss()
    {
        if (_isExiting) return;
        _isExiting = true;
        if (myButton != null) myButton.interactable = false;
        StopAllCoroutines();
        StartCoroutine(PopOutAndDestroyRoutine());
    }

    public void Setup(NotificationData data)
    {
        _data = data;
        EnsureReferences();

        NotificationCategoryStyle style = NotificationManager.Instance != null 
            ? NotificationManager.Instance.GetCategoryStyle(data.category) 
            : null;

        // 1. Icona specifica della notifica / categoria
        Sprite finalIcon = data.icon;
        if (finalIcon == null && style != null)
        {
            finalIcon = style.defaultIcon;
        }
        if (finalIcon == null && NotificationManager.Instance != null)
        {
            finalIcon = NotificationManager.Instance.GetCategoryIcon(data.category);
        }

        if (iconImage != null && finalIcon != null)
        {
            iconImage.sprite = finalIcon;
            data.icon = finalIcon;
        }

        if (adsBadge != null) adsBadge.SetActive(data.isAds);

        // 2. Colori dell'anello e dell'icona per categoria (default viola attuale #BC13FE)
        Color targetRingColor = data.customRingColor ?? (style != null ? style.ringColor : NotificationManager.DEFAULT_PURPLE);
        Color targetIconColor = data.customIconColor ?? (style != null ? style.iconColor : NotificationManager.DEFAULT_PURPLE);

        if (ringImage != null)
        {
            ringImage.color = targetRingColor;
            var themed = ringImage.GetComponent<ThemedUIElement>();
            if (themed != null) Destroy(themed);
        }

        if (iconImage != null)
        {
            iconImage.color = targetIconColor;
            var themed = iconImage.GetComponent<ThemedUIElement>();
            if (themed != null) Destroy(themed);
        }

        // 3. Aggiorna effetti dinamici al click e pulse con i nuovi colori
        var invertEffect = GetComponent<ColorInvertEffect>();
        if (invertEffect != null)
        {
            invertEffect.RefreshBaseColors();
        }

        var pulseEffect = GetComponent<AttentionPulseEffect>();
        if (pulseEffect != null)
        {
            pulseEffect.RefreshBaseColors();
        }

        myButton.onClick.RemoveAllListeners();
        myButton.onClick.AddListener(OnClick);

        // --- SETUP LAYOUT ---
        _layoutElement = GetComponent<LayoutElement>();
        
        // Disabilitiamo l'espansione flessibile per evitare comportamenti strani
        _layoutElement.flexibleHeight = 0;
        _layoutElement.flexibleWidth = 0;

        // Recuperiamo l'altezza dal RectTransform (es. 100px)
        _originalHeight = GetComponent<RectTransform>().rect.height; 
        
        // Impostiamo l'altezza fissa iniziale
        _layoutElement.preferredHeight = _originalHeight;
        _layoutElement.minHeight = _originalHeight;

        // Reset stato
        _isExiting = false;
        myButton.interactable = true;
        
        // Partiamo invisibili (Scala 0) ma occupando spazio (Height 100)
        transform.localScale = Vector3.zero; 
        
        StartCoroutine(PopInRoutine());
    }

    // --- ENTRATA (Solo Scala) ---
    private IEnumerator PopInRoutine()
    {
        float timer = 0f;
        float expandDuration = popInDuration * 0.6f; 
        
        while (timer < expandDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, timer / expandDuration);
            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, Vector3.one * peakScale, t);
            yield return null;
        }

        timer = 0f;
        float shrinkDuration = popInDuration * 0.4f;
        while (timer < shrinkDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, timer / shrinkDuration);
            transform.localScale = Vector3.Lerp(Vector3.one * peakScale, Vector3.one, t);
            yield return null;
        }
        transform.localScale = Vector3.one;
    }

    // --- USCITA (Riavvolgimento Animazione Entrata + Altezza Layout) ---
    private IEnumerator PopOutAndDestroyRoutine()
    {
        float timer = 0f;
        Vector3 startScale = transform.localScale;

        // Fase 1: Riavvolgimento verso peakScale (1.0 -> 1.2) per ricreare specularmente l'effetto elastico di entrata
        float expandDuration = popOutDuration * 0.35f;
        while (timer < expandDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, timer / expandDuration);
            transform.localScale = Vector3.Lerp(startScale, Vector3.one * peakScale, t);
            yield return null;
        }

        // Fase 2: Ritiro completo verso lo zero con contrazione dell'altezza nel layout
        timer = 0f;
        float shrinkDuration = popOutDuration * 0.65f;
        Vector3 currentPeak = transform.localScale;

        while (timer < shrinkDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0, 1, timer / shrinkDuration);

            // 1. Riduciamo la scala a zero (esatto rewind)
            transform.localScale = Vector3.Lerp(currentPeak, Vector3.zero, t);

            // 2. Riduciamo lo spazio fisico occupato nel container
            float currentHeight = Mathf.Lerp(_originalHeight, 0, t);
            _layoutElement.preferredHeight = currentHeight;
            _layoutElement.minHeight = currentHeight;

            yield return null;
        }

        // Assicuriamoci di essere a zero alla fine
        transform.localScale = Vector3.zero;
        _layoutElement.preferredHeight = 0;
        _layoutElement.minHeight = 0;
        
        Destroy(gameObject);
    }

    void OnClick()
    {
        if (_isExiting) return;
        _isExiting = true;
        myButton.interactable = false;

        NotificationManager.Instance.OpenPopup(_data);
        StopAllCoroutines();
        StartCoroutine(PopOutAndDestroyRoutine());
    }
}