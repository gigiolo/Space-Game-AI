// --- File: _Scripts\UI\HolographicTetherUI.cs ---
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// Rappresenta un Tether Olografico minimale tra un avamposto e il suo bersaglio (o la frontiera).
/// Include micro-impulsi luminosi di particelle/dati leggeri che viaggiano lungo il vettore per dare vita alla mappa.
/// Ottimizzato per mobile (60 FPS, zero GC a runtime).
/// </summary>
[System.Obsolete("Componente 2D legacy: sostituito dal rendering della Mappa Olografica 3D.")]
public class HolographicTetherUI : MonoBehaviour
{
    private class PulseBlip
    {
        public RectTransform rect;
        public Image image;
        public float progress;
        public float speed;
    }

    [Header("Riferimenti Linea")]
    [SerializeField] private RectTransform lineRect;
    [SerializeField] private Image lineImage;

    [Header("Parametri Visivi")]
    public float lineWidth = 2f;
    public float blipSize = 6f;
    public int blipCount = 2;
    public float pulseSpeed = 0.45f; // Cicli per secondo lungo il vettore

    private Vector2 _startPos;
    private Vector2 _endPos;
    private float _distance;
    private float _angleDegrees;
    private bool _isInterTierRoute;
    private readonly List<PulseBlip> _blips = new List<PulseBlip>();

    private static Sprite _cachedCircleSprite;

    private void Awake()
    {
        EnsureComponents();
    }

    private void EnsureComponents()
    {
        if (lineRect == null) lineRect = GetComponent<RectTransform>();
        if (lineImage == null) lineImage = GetComponent<Image>();

        if (lineImage == null)
        {
            lineImage = gameObject.AddComponent<Image>();
        }
        lineImage.raycastTarget = false;

        if (_cachedCircleSprite == null)
        {
            _cachedCircleSprite = Resources.Load<Sprite>("Circle2");
            if (_cachedCircleSprite == null)
            {
                _cachedCircleSprite = GenerateSoftGlowCircleSprite();
            }
        }
    }

    public void Setup(Vector2 startPos, Vector2 endPos, Color tetherColor, bool isInterTier = false)
    {
        EnsureComponents();

        _startPos = startPos;
        _endPos = endPos;
        _isInterTierRoute = isInterTier;

        Vector2 diff = endPos - startPos;
        _distance = diff.magnitude;
        _angleDegrees = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

        // Configura la linea
        lineRect.pivot = new Vector2(0f, 0.5f);
        lineRect.anchorMin = new Vector2(0.5f, 0.5f);
        lineRect.anchorMax = new Vector2(0.5f, 0.5f);
        lineRect.anchoredPosition = startPos;
        lineRect.sizeDelta = new Vector2(_distance, lineWidth);
        lineRect.localRotation = Quaternion.Euler(0f, 0f, _angleDegrees);

        // Colore linea con alpha calibrato per estetica Zen
        Color c = tetherColor;
        c.a = isInterTier ? 0.28f : 0.48f;
        lineImage.color = c;

        // Inizializza o aggiorna i blip luminosi
        EnsureBlips(tetherColor);
    }

    private void EnsureBlips(Color tetherColor)
    {
        while (_blips.Count < blipCount)
        {
            int index = _blips.Count;
            GameObject blipObj = new GameObject($"Blip_{index}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            blipObj.transform.SetParent(transform, false);

            RectTransform rt = blipObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(blipSize * 1.5f, blipSize);

            Image img = blipObj.GetComponent<Image>();
            img.sprite = _cachedCircleSprite;
            img.raycastTarget = false;

            PulseBlip blip = new PulseBlip
            {
                rect = rt,
                image = img,
                progress = (float)index / blipCount,
                speed = pulseSpeed
            };

            _blips.Add(blip);
        }

        // Configura colori dei blip con bagliore neon
        Color blipColor = Color.Lerp(tetherColor, Color.white, 0.45f);
        for (int i = 0; i < _blips.Count; i++)
        {
            if (_blips[i] != null && _blips[i].image != null)
            {
                _blips[i].image.color = blipColor;
                _blips[i].rect.gameObject.SetActive(true);
            }
        }
    }

    public void Tick(float deltaTime)
    {
        if (_distance <= 0.001f || _blips.Count == 0) return;

        for (int i = 0; i < _blips.Count; i++)
        {
            var blip = _blips[i];
            if (blip == null || blip.rect == null) continue;

            blip.progress += blip.speed * deltaTime;
            if (blip.progress >= 1f)
            {
                blip.progress -= 1f;
            }

            float p = blip.progress;
            float x = p * _distance;
            blip.rect.anchoredPosition = new Vector2(x, 0f);

            // Calcolo curva morbida di dissolvenza: sfuma dolcemente in partenza e arrivo
            float alphaFactor = 1f;
            if (p < 0.15f)
            {
                alphaFactor = p / 0.15f;
            }
            else if (p > 0.85f)
            {
                alphaFactor = (1f - p) / 0.15f;
            }

            if (_isInterTierRoute && p > 0.6f)
            {
                // Verso la frontiera sfuma progressivamente verso l'ignoto cosmico
                alphaFactor *= Mathf.Clamp01((1f - p) / 0.4f);
            }

            if (blip.image != null)
            {
                Color c = blip.image.color;
                c.a = Mathf.Clamp01(alphaFactor * 0.95f);
                blip.image.color = c;
            }
        }
    }

    public void SetVisible(bool isVisible)
    {
        gameObject.SetActive(isVisible);
    }

    /// <summary>
    /// Genera a runtime uno sprite circolare a gradiente morbido (soft glow) senza dipendenze da file.
    /// </summary>
    private static Sprite GenerateSoftGlowCircleSprite()
    {
        int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxDist = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                float t = Mathf.Clamp01(dist / maxDist);
                float alpha = Mathf.SmoothStep(1f, 0f, t);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
