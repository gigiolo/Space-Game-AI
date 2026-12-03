// --- File: _Scripts\UI\RadarProbeUI.cs ---
using UnityEngine;
using UnityEngine.UI;

[System.Obsolete("Componente 2D legacy: sostituito dal rendering della Mappa Olografica 3D.")]
public class RadarProbeUI : MonoBehaviour
{
    [Header("Riferimenti Grafici")]
    [SerializeField] private Image probeImage;
    [SerializeField] private Image glowImage;
    [SerializeField] private RectTransform rectTransform;

    public int SlotIndex { get; private set; }
    public string SectorId { get; private set; }

    private void Awake()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
    }

    public void InitializeReferences(Image iconImg, Image glowImg, RectTransform rt)
    {
        probeImage = iconImg;
        glowImage = glowImg;
        rectTransform = rt != null ? rt : GetComponent<RectTransform>();
    }

    public void Setup(int slotIndex, string sectorId, Sprite probeSprite, Vector2 size, Color probeColor, bool showGlow)
    {
        SlotIndex = slotIndex;
        SectorId = sectorId;

        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        rectTransform.sizeDelta = size;

        if (probeImage != null)
        {
            if (probeSprite != null) probeImage.sprite = probeSprite;
            probeImage.color = probeColor;
            probeImage.raycastTarget = false;
        }

        if (glowImage != null)
        {
            glowImage.gameObject.SetActive(showGlow);
            glowImage.color = new Color(probeColor.r, probeColor.g, probeColor.b, 0.45f);
            glowImage.raycastTarget = false;
        }
    }

    public void UpdateFlight(Vector2 targetPos, float progress, bool orientAlongPath, float rotationOffset)
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform == null) return;

        Vector2 currentPos;
        float angle;

        if (progress <= 0.5f)
        {
            // Viaggio di Andata: dal centro (Pianeta) verso il nodo del settore
            float t = progress / 0.5f;
            currentPos = Vector2.Lerp(Vector2.zero, targetPos, t);
            angle = Mathf.Atan2(targetPos.y, targetPos.x) * Mathf.Rad2Deg;
        }
        else
        {
            // Viaggio di Ritorno: dal settore verso il centro (Pianeta)
            float t = (progress - 0.5f) / 0.5f;
            currentPos = Vector2.Lerp(targetPos, Vector2.zero, t);
            angle = Mathf.Atan2(-targetPos.y, -targetPos.x) * Mathf.Rad2Deg;
        }

        rectTransform.anchoredPosition = currentPos;

        if (orientAlongPath)
        {
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle + rotationOffset);
        }

        // Effetto pulsazione scia / propulsore
        if (glowImage != null && glowImage.gameObject.activeSelf)
        {
            float pulse = 0.35f + Mathf.PingPong(Time.unscaledTime * 3f, 0.35f);
            Color c = glowImage.color;
            c.a = pulse;
            glowImage.color = c;
        }
    }
}

