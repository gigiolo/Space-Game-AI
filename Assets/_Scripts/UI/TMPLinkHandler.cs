// --- File: _Scripts\UI\TMPLinkHandler.cs ---
using System;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

/// <summary>
/// Rende cliccabili i link presenti in un componente TextMeshPro (<link="https://...">testo</link>).
/// Se abilitato, converte automaticamente anche eventuali URL semplici (es. www.esempio.com o https://...)
/// in link TMP cliccabili e sottolineati.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class TMPLinkHandler : MonoBehaviour, IPointerClickHandler
{
    private static readonly Regex ExistingLinkRegex =
        new Regex(@"(<link\b[^>]*>.*?</link>)", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex PlainUrlRegex =
        new Regex(@"(?<url>(?:https?://|www\.)[^\s<>""']+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [Header("--- LINK AUTOMATICI ---")]
    [Tooltip("Se true, converte automaticamente eventuali URL (http/https/www) privi di tag <link> in link cliccabili.")]
    [SerializeField] private bool autoLinkPlainUrls = true;

    [Tooltip("Sottolinea automaticamente gli URL convertiti.")]
    [SerializeField] private bool underlineAutoLinks = true;

    [Tooltip("Applica un colore personalizzato agli URL convertiti.")]
    [SerializeField] private bool tintAutoLinks = true;

    [SerializeField] private Color autoLinkColor = new Color(0.36f, 0.70f, 1f, 1f);

    [Header("--- AUDIO (Opzionale) ---")]
    [SerializeField] private AudioClip clickSound;
    [Range(0f, 1f)]
    [SerializeField] private float clickVolume = 1f;

    private TMP_Text _tmpText;
    private string _lastProcessedText;

    private void Awake()
    {
        _tmpText = GetComponent<TMP_Text>();
        EnsureLinkSetup();
    }

    private void OnEnable()
    {
        if (_tmpText == null) _tmpText = GetComponent<TMP_Text>();
        EnsureLinkSetup();
    }

    /// <summary>
    /// Prepara il TextMeshPro assicurandosi che Rich Text e Raycast Target siano attivi
    /// e wrappando eventuali URL non ancora formattati con tag <link>.
    /// </summary>
    public void EnsureLinkSetup()
    {
        if (_tmpText == null) return;

        _tmpText.richText = true;
        _tmpText.raycastTarget = true;

        if (!autoLinkPlainUrls || string.IsNullOrEmpty(_tmpText.text)) return;
        if (_tmpText.text == _lastProcessedText) return;

        string wrapped = WrapPlainUrls(_tmpText.text);
        if (wrapped != _tmpText.text)
        {
            _tmpText.text = wrapped;
        }
        _lastProcessedText = _tmpText.text;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_tmpText == null || !isActiveAndEnabled) return;

        Camera eventCamera = GetEventCamera(eventData);
        int linkIndex = TMP_TextUtilities.FindIntersectingLink(_tmpText, eventData.position, eventCamera);
        if (linkIndex == -1) return;

        TMP_LinkInfo linkInfo = _tmpText.textInfo.linkInfo[linkIndex];
        string rawLinkId = linkInfo.GetLinkID();
        string url = NormalizeUrl(rawLinkId);
        if (string.IsNullOrEmpty(url)) return;

        if (AudioManager.Instance != null && clickSound != null)
        {
            AudioManager.Instance.PlaySFX(clickSound, AudioManager.SFXCategory.MenuClick, clickVolume);
        }

        Application.OpenURL(url);
    }

    private Camera GetEventCamera(PointerEventData eventData)
    {
        Canvas rootCanvas = _tmpText.canvas != null ? _tmpText.canvas.rootCanvas : null;
        if (rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            return null;
        }

        return eventData.pressEventCamera != null ? eventData.pressEventCamera : rootCanvas.worldCamera;
    }

    private string WrapPlainUrls(string input)
    {
        string[] segments = ExistingLinkRegex.Split(input);
        bool changed = false;
        StringBuilder sb = new StringBuilder(input.Length + 64);

        for (int i = 0; i < segments.Length; i++)
        {
            string segment = segments[i];
            if (string.IsNullOrEmpty(segment)) continue;

            // I segmenti dispari corrispondono a tag <link>...</link> gia' esistenti.
            if (i % 2 == 1)
            {
                sb.Append(segment);
                continue;
            }

            string replaced = PlainUrlRegex.Replace(segment, match =>
            {
                string raw = match.Groups["url"].Value;
                string trimmedUrl = raw.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']');
                if (string.IsNullOrEmpty(trimmedUrl)) return raw;

                changed = true;
                string trailing = raw.Substring(trimmedUrl.Length);
                string normalizedUrl = NormalizeUrl(trimmedUrl);
                return FormatLinkTag(normalizedUrl, trimmedUrl) + trailing;
            });

            sb.Append(replaced);
        }

        return changed ? sb.ToString() : input;
    }

    private string FormatLinkTag(string targetUrl, string displayText)
    {
        string inner = displayText;
        if (tintAutoLinks)
        {
            inner = $"<color=#{ColorUtility.ToHtmlStringRGBA(autoLinkColor)}>{inner}</color>";
        }
        if (underlineAutoLinks)
        {
            inner = $"<u>{inner}</u>";
        }
        return $"<link=\"{targetUrl}\">{inner}</link>";
    }

    private static string NormalizeUrl(string rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl)) return string.Empty;

        string trimmed = rawUrl.Trim();
        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            return "https://" + trimmed;
        }

        return trimmed;
    }
}
