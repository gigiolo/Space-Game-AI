using System.Collections;
using UnityEngine;

/// <summary>
/// Utility leggera per animazioni di entrata/uscita "Glide & Fade" e "Ring-First"
/// coerenti con lo stile Zen/Interstellar di Space Inc., senza modificare layout manuali
/// e senza dipendere da librerie esterne.
/// </summary>
public static class UIButtonEntranceAnimator
{
    public enum SlideDirection
    {
        Auto,
        FromLeft,
        FromRight,
        FromTop,
        FromBottom
    }

    /// <summary>
    /// Mantiene traccia della posizione base assegnata manualmente o dal LayoutGroup
    /// così da applicare un offset visivo sicuro anche se il LayoutGroup riposiziona
    /// l'elemento durante l'animazione (es. quando un'altra notifica viene aggiunta/rimossa).
    /// </summary>
    public sealed class SlideState
    {
        public readonly RectTransform Target;
        private Vector2 _basePosition;
        private Vector2 _lastAppliedPosition;
        private bool _isCaptured;

        public SlideState(RectTransform target)
        {
            Target = target;
            Capture();
        }

        public void Capture()
        {
            if (Target == null) return;
            _basePosition = Target.anchoredPosition;
            _lastAppliedPosition = _basePosition;
            _isCaptured = true;
        }

        public void ApplyOffset(Vector2 offset)
        {
            if (Target == null) return;

            if (!_isCaptured)
            {
                Capture();
            }
            else if ((Target.anchoredPosition - _lastAppliedPosition).sqrMagnitude > 0.01f)
            {
                // Un LayoutGroup (o codice esterno) ha spostato l'elemento: aggiorniamo la posizione base.
                _basePosition = Target.anchoredPosition;
            }

            Vector2 nextPos = _basePosition + offset;
            Target.anchoredPosition = nextPos;
            _lastAppliedPosition = nextPos;
        }

        public void Restore()
        {
            if (Target == null || !_isCaptured) return;

            if ((Target.anchoredPosition - _lastAppliedPosition).sqrMagnitude <= 0.01f)
            {
                Target.anchoredPosition = _basePosition;
            }

            _lastAppliedPosition = Target.anchoredPosition;
            _basePosition = Target.anchoredPosition;
        }
    }

    public static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    public static float EaseOutQuart(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv * inv;
    }

    public static float EaseInCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t;
    }

    public static CanvasGroup GetOrAddCanvasGroup(GameObject go)
    {
        if (go == null) return null;
        CanvasGroup cg = go.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = go.AddComponent<CanvasGroup>();
        }
        return cg;
    }

    public static SlideDirection DetectNearestEdge(RectTransform rt)
    {
        if (rt == null) return SlideDirection.FromRight;

        // 1. Controlla prima i nomi dei container noti nella gerarchia
        Transform current = rt.transform;
        while (current != null)
        {
            string lowerName = current.name.ToLowerInvariant();
            if (lowerName.Contains("leftnotification")) return SlideDirection.FromLeft;
            if (lowerName.Contains("rightnotification")) return SlideDirection.FromRight;
            if (lowerName.Contains("bottom_panel") || lowerName.Contains("bottompanel") || lowerName.Contains("bottom_deck"))
                return SlideDirection.FromBottom;
            if (lowerName.Contains("top_panel") || lowerName.Contains("toppanel") || lowerName.Contains("tophud") || lowerName.Contains("top_hud"))
                return SlideDirection.FromTop;
            current = current.parent;
        }

        // 2. Fallback geometrico: calcola il bordo più vicino rispetto al Canvas radice
        Canvas rootCanvas = rt.GetComponentInParent<Canvas>();
        if (rootCanvas != null)
        {
            rootCanvas = rootCanvas.rootCanvas;
            RectTransform canvasRt = rootCanvas.transform as RectTransform;
            if (canvasRt != null && canvasRt.rect.width > 1f && canvasRt.rect.height > 1f)
            {
                Vector3 localCenter = canvasRt.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
                Rect r = canvasRt.rect;
                float nx = Mathf.InverseLerp(r.xMin, r.xMax, localCenter.x);
                float ny = Mathf.InverseLerp(r.yMin, r.yMax, localCenter.y);

                float distLeft = nx;
                float distRight = 1f - nx;
                float distBottom = ny;
                float distTop = 1f - ny;

                float minDist = Mathf.Min(Mathf.Min(distLeft, distRight), Mathf.Min(distBottom, distTop));
                if (Mathf.Approximately(minDist, distLeft)) return SlideDirection.FromLeft;
                if (Mathf.Approximately(minDist, distRight)) return SlideDirection.FromRight;
                if (Mathf.Approximately(minDist, distBottom)) return SlideDirection.FromBottom;
                return SlideDirection.FromTop;
            }
        }

        return SlideDirection.FromRight;
    }

    public static Vector2 ResolveSlideOffset(RectTransform rt, SlideDirection direction, float distance)
    {
        SlideDirection resolved = direction == SlideDirection.Auto ? DetectNearestEdge(rt) : direction;
        switch (resolved)
        {
            case SlideDirection.FromLeft:
                return new Vector2(-distance, 0f);
            case SlideDirection.FromRight:
                return new Vector2(distance, 0f);
            case SlideDirection.FromTop:
                return new Vector2(0f, distance);
            case SlideDirection.FromBottom:
                return new Vector2(0f, -distance);
            default:
                return new Vector2(distance, 0f);
        }
    }

    /// <summary>
    /// Entrata pulita Glide & Fade: movimento corto con decelerazione morbida (nessun rimbalzo),
    /// fade-in leggermente più rapido e leggera scala opzionale.
    /// </summary>
    public static IEnumerator GlideAndFadeInRoutine(
        RectTransform rt,
        CanvasGroup cg,
        Vector3 baseScale,
        SlideDirection direction,
        float slideDistance = 30f,
        float duration = 0.38f,
        float fadePortion = 0.62f,
        float startScale = 0.94f,
        float delay = 0f,
        bool waitOneFrameForLayout = true,
        CanvasGroup secondaryFadeGroup = null,
        float secondaryFadeDelay = 0.08f,
        bool manageInteractable = false,
        SlideState externalState = null)
    {
        if (rt == null) yield break;

        if (cg != null)
        {
            cg.alpha = 0f;
            if (manageInteractable)
            {
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
        }

        if (secondaryFadeGroup != null)
        {
            secondaryFadeGroup.alpha = 0f;
        }

        rt.localScale = baseScale * startScale;

        if (waitOneFrameForLayout)
        {
            yield return null;
            if (rt == null) yield break;
        }

        if (delay > 0f)
        {
            float delayTimer = 0f;
            while (delayTimer < delay)
            {
                delayTimer += Time.unscaledDeltaTime;
                yield return null;
                if (rt == null) yield break;
            }
        }

        SlideState slideState = externalState ?? new SlideState(rt);
        slideState.Capture();

        Vector2 startOffset = ResolveSlideOffset(rt, direction, slideDistance);
        slideState.ApplyOffset(startOffset);

        float safeDuration = Mathf.Max(0.05f, duration);
        float safeFadeDuration = Mathf.Max(0.04f, safeDuration * Mathf.Clamp01(fadePortion));
        float safeSecondaryDelay = Mathf.Clamp(secondaryFadeDelay, 0f, safeDuration * 0.7f);
        float safeSecondaryDuration = Mathf.Max(0.05f, safeDuration - safeSecondaryDelay);

        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float eased = EaseOutCubic(t);

            slideState.ApplyOffset(Vector2.LerpUnclamped(startOffset, Vector2.zero, eased));
            rt.localScale = Vector3.LerpUnclamped(baseScale * startScale, baseScale, eased);

            if (cg != null)
            {
                float fadeT = Mathf.Clamp01(elapsed / safeFadeDuration);
                cg.alpha = EaseOutCubic(fadeT);
            }

            if (secondaryFadeGroup != null)
            {
                float secT = Mathf.Clamp01((elapsed - safeSecondaryDelay) / safeSecondaryDuration);
                secondaryFadeGroup.alpha = EaseOutCubic(secT);
            }

            yield return null;
            if (rt == null) yield break;
        }

        slideState.Restore();
        rt.localScale = baseScale;
        if (cg != null) cg.alpha = 1f;
        if (secondaryFadeGroup != null) secondaryFadeGroup.alpha = 1f;
    }

    /// <summary>
    /// Uscita Glide & Fade verso lo stesso bordo di entrata, senza rimbalzo.
    /// </summary>
    public static IEnumerator GlideAndFadeOutRoutine(
        RectTransform rt,
        CanvasGroup cg,
        Vector3 baseScale,
        SlideDirection direction,
        float slideDistance = 24f,
        float duration = 0.22f,
        float endScale = 0.94f,
        bool restorePositionOnComplete = false,
        SlideState externalState = null)
    {
        if (rt == null) yield break;

        SlideState slideState = externalState ?? new SlideState(rt);
        slideState.Capture();

        float startAlpha = cg != null ? cg.alpha : 1f;
        Vector3 startScale = rt.localScale;
        Vector3 targetScale = baseScale * endScale;
        Vector2 endOffset = ResolveSlideOffset(rt, direction, slideDistance);

        float safeDuration = Mathf.Max(0.05f, duration);
        float elapsed = 0f;

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float moveEased = EaseInCubic(t);
            float fadeEased = EaseOutCubic(t);

            slideState.ApplyOffset(Vector2.LerpUnclamped(Vector2.zero, endOffset, moveEased));
            rt.localScale = Vector3.LerpUnclamped(startScale, targetScale, moveEased);

            if (cg != null)
            {
                cg.alpha = Mathf.Lerp(startAlpha, 0f, fadeEased);
            }

            yield return null;
            if (rt == null) yield break;
        }

        if (cg != null) cg.alpha = 0f;
        rt.localScale = targetScale;

        if (restorePositionOnComplete)
        {
            slideState.Restore();
            rt.localScale = baseScale;
        }
    }
}
