using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class AttentionPulseEffect : MonoBehaviour
{
    [Header("Riferimenti Grafici")]
    [Tooltip("L'immagine di sfondo (attualmente nera/scura).")]
    public Image backgroundImage;

    [Tooltip("L'immagine dell'icona (attualmente colorata).")]
    public Image iconImage;

    [Header("Configurazione Animazione")]
    [Tooltip("Quante volte deve invertire i colori in una sequenza (es. 3).")]
    public int pulseCount = 3;

    [Tooltip("Quanto tempo passa tra una sequenza e l'altra (es. 5 secondi).")]
    public float intervalDelay = 5.0f;

    [Tooltip("Quanto dura un singolo flash (Andata e Ritorno).")]
    public float singleFlashDuration = 0.3f;

    [Header("Correzione Colori")]
    [Tooltip("Se VERO, usa sempre il Nero Puro (0,0,0) come colore scuro, ignorando eventuali tinte grigie del bottone.")]
    public bool forcePureBlack = true;

    // Stato interno
    private bool _shouldAnimate = false;
    private bool _isSuppressed = false;
    private Coroutine _animationRoutine;
    private bool _isInitialized = false;
    
    // Colori originali
    private Color _colorDark = Color.black;   // Inizializzato a nero puro (alpha 1) di sicurezza
    private Color _colorTheme = Color.white;  // Colore dell'icona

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

        if (backgroundImage == null)
        {
            Transform bgChild = transform.Find("Background");
            if (bgChild != null) backgroundImage = bgChild.GetComponent<Image>();
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();
        }
        
        if (iconImage == null)
        {
            Transform iconChild = transform.Find("Icon_Img");
            if (iconChild != null) iconImage = iconChild.GetComponent<Image>();
            if (iconImage == null)
            {
                foreach (var img in GetComponentsInChildren<Image>())
                {
                    if (img != backgroundImage && img.gameObject != gameObject)
                    {
                        iconImage = img;
                        break;
                    }
                }
            }
        }

        if (backgroundImage != null) 
        {
            if (forcePureBlack || backgroundImage.color.a < 0.1f)
            {
                _colorDark = Color.black;
            }
            else
            {
                _colorDark = backgroundImage.color;
                _colorDark.a = 1f; // Garantisce che non sia mai trasparente
            }
        }
        else
        {
            _colorDark = Color.black;
        }

        if (iconImage != null)
        {
            _colorTheme = iconImage.color;
        }

        _isInitialized = true;
    }

    public void RefreshBaseColors()
    {
        EnsureInitialized();
        if (iconImage != null)
        {
            _colorTheme = iconImage.color;
        }
        if (backgroundImage != null)
        {
            if (forcePureBlack || backgroundImage.color.a < 0.1f)
            {
                _colorDark = Color.black;
            }
            else
            {
                _colorDark = backgroundImage.color;
                _colorDark.a = 1f;
            }
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        _animationRoutine = null;
        _isSuppressed = false;
        ResetColors();
    }

    public void SetActive(bool isActive)
    {
        EnsureInitialized();

        if (_shouldAnimate == isActive) return; 

        _shouldAnimate = isActive;

        if (_shouldAnimate)
        {
            if (_animationRoutine == null && gameObject.activeInHierarchy)
            {
                if (iconImage) _colorTheme = iconImage.color;
                _animationRoutine = StartCoroutine(PulseRoutine());
            }
        }
        else
        {
            if (_animationRoutine != null)
            {
                StopCoroutine(_animationRoutine);
                _animationRoutine = null;
            }
            StopAllCoroutines();
            ResetColors();
        }
    }

    // --- Metodo per sospendere visivamente la pulsazione durante l'interazione ---
    public void Suppress(bool suppress)
    {
        EnsureInitialized();
        _isSuppressed = suppress;
        if (suppress)
        {
            ResetColors();
        }
    }

    private void ResetColors()
    {
        if (!_isInitialized) EnsureInitialized();

        _colorDark.a = 1f;
        if (backgroundImage) backgroundImage.color = _colorDark;
        if (iconImage) iconImage.color = _colorTheme;
    }

    private IEnumerator PulseRoutine()
    {
        while (_shouldAnimate)
        {
            for (int i = 0; i < pulseCount; i++)
            {
                if (!_shouldAnimate) break;
                yield return SingleFlash();
            }

            if (!_isSuppressed) ResetColors();

            yield return new WaitForSeconds(intervalDelay);
        }
    }

    private IEnumerator SingleFlash()
    {
        float halfDuration = singleFlashDuration / 2f;
        float timer = 0f;

        // FASE 1: Inversione
        while (timer < halfDuration)
        {
            if (!_shouldAnimate || _isSuppressed)
            {
                ResetColors();
                yield break;
            }

            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / halfDuration);

            if (backgroundImage) backgroundImage.color = Color.Lerp(_colorDark, _colorTheme, t);
            if (iconImage) iconImage.color = Color.Lerp(_colorTheme, _colorDark, t);

            yield return null;
        }

        // FASE 2: Ritorno
        timer = 0f;
        while (timer < halfDuration)
        {
            if (!_shouldAnimate || _isSuppressed)
            {
                ResetColors();
                yield break;
            }

            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / halfDuration);

            if (backgroundImage) backgroundImage.color = Color.Lerp(_colorTheme, _colorDark, t);
            if (iconImage) iconImage.color = Color.Lerp(_colorDark, _colorTheme, t);

            yield return null;
        }

        if (!_isSuppressed) ResetColors();
    }
}
