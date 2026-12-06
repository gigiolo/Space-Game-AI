using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;
using System.Collections.Generic;

public class ColorInvertEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [Header("Riferimenti UI")]
    public Image backgroundFill;
    public Image iconGraphic;

    [Header("Impostazioni Animazione")]
    public float duration = 0.1f;

    private Color _colorColored = Color.cyan; 
    private Color _colorDark = Color.black;    

    private Coroutine _currentRoutine;
    private AttentionPulseEffect _pulseEffect; 
    private bool _isPressed = false; 
    private bool _isInitialized = false;
    private readonly HashSet<int> _activePointerIds = new HashSet<int>();

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Start()
    {
        EnsureInitialized();
    }

    public void EnsureInitialized()
    {
        if (_isInitialized) return;

        if (backgroundFill == null) 
            backgroundFill = transform.Find("Background")?.GetComponent<Image>();
        
        if (iconGraphic == null) 
            iconGraphic = transform.Find("Icon_Img")?.GetComponent<Image>();

        if (backgroundFill == null || iconGraphic == null)
        {
            if (backgroundFill == null)
            {
                foreach (var img in GetComponentsInChildren<Image>())
                {
                    if (img.gameObject.name.ToLower().Contains("background") || img.gameObject.name.ToLower().Contains("bg"))
                    {
                        backgroundFill = img;
                        break;
                    }
                }
            }
            if (iconGraphic == null)
            {
                foreach (var img in GetComponentsInChildren<Image>())
                {
                    if (img != backgroundFill && img.gameObject != gameObject)
                    {
                        iconGraphic = img;
                        break;
                    }
                }
            }
        }

        if (backgroundFill == null || iconGraphic == null)
        {
            Debug.LogError($"[ColorInvertEffect] Mancano i riferimenti su {gameObject.name}!");
            enabled = false;
            return;
        }

        _colorColored = iconGraphic.color;

        // Se lo sfondo ha alpha quasi zero o non impostato, forziamo il nero puro (0,0,0,1)
        if (backgroundFill.color.a < 0.1f)
        {
            _colorDark = Color.black;
            backgroundFill.color = Color.black;
        }
        else
        {
            _colorDark = backgroundFill.color;
            _colorDark.a = 1f; // Non permettere mai alpha trasparente per il fondo scuro
        }

        // Cerca lo script AttentionPulseEffect sullo stesso bottone
        _pulseEffect = GetComponent<AttentionPulseEffect>();
        _isInitialized = true;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        EnsureInitialized();
        if (eventData != null) _activePointerIds.Add(eventData.pointerId);
        if (_isPressed) return;
        _isPressed = true;
        
        // 1. Diciamo all'animazione di pulsazione di bloccarsi e resettare i colori
        if (_pulseEffect != null) _pulseEffect.Suppress(true);

        if (_currentRoutine != null) StopCoroutine(_currentRoutine);
        
        // 2. Avviamo la nostra animazione di click
        _currentRoutine = StartCoroutine(AnimateColors(_colorColored, _colorDark));
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData != null) _activePointerIds.Remove(eventData.pointerId);
        if (_isPressed && _activePointerIds.Count == 0) RestoreColors();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (eventData != null) _activePointerIds.Remove(eventData.pointerId);
        if (_isPressed && _activePointerIds.Count == 0) RestoreColors();
    }

    private void RestoreColors()
    {
        _isPressed = false;
        if (_currentRoutine != null) StopCoroutine(_currentRoutine);
        
        // Avviamo l'animazione di ritorno e passiamo 'true' per dire che alla fine deve riattivare la pulsazione
        _currentRoutine = StartCoroutine(AnimateColors(_colorDark, _colorColored, true));
    }

    private IEnumerator AnimateColors(Color targetBgColor, Color targetIconColor, bool isRestoring = false)
    {
        float timer = 0f;
        Color startBg = backgroundFill.color;
        Color startIcon = iconGraphic.color;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime; 
            float t = Mathf.Clamp01(timer / duration);

            backgroundFill.color = Color.Lerp(startBg, targetBgColor, t);
            iconGraphic.color = Color.Lerp(startIcon, targetIconColor, t);

            yield return null;
        }

        backgroundFill.color = targetBgColor;
        iconGraphic.color = targetIconColor;

        _currentRoutine = null;

        // Se abbiamo finito di ripristinare il bottone, lasciamo che la pulsazione riprenda
        if (isRestoring && _pulseEffect != null)
        {
            _pulseEffect.Suppress(false);
        }
    }
    
    public void RefreshBaseColors()
    {
        if (backgroundFill != null)
        {
            if (backgroundFill.color.a < 0.1f)
            {
                _colorDark = Color.black;
            }
            else
            {
                _colorDark = backgroundFill.color;
                _colorDark.a = 1f;
            }
        }
        if (iconGraphic != null) _colorColored = iconGraphic.color;
    }

    // --- FAILSAFE: Rete di sicurezza ---
    // Se il bottone viene nascosto/disattivato all'improvviso, lo resettiamo con la forza.
    private void OnDisable()
    {
        _isPressed = false;
        if (_currentRoutine != null)
        {
            StopCoroutine(_currentRoutine);
            _currentRoutine = null;
        }
        
        _colorDark.a = 1f;
        if (backgroundFill != null) backgroundFill.color = _colorDark;
        if (iconGraphic != null) iconGraphic.color = _colorColored;
        
        if (_pulseEffect != null) _pulseEffect.Suppress(false);
    }
}
