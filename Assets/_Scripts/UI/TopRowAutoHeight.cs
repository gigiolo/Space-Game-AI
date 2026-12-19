using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adatta dinamicamente l'altezza di Top_Row all'altezza effettiva delle colonne di testo
/// (Text_Container e Right_Column), evitando che un'altezza fissa impedisca al ContentSizeFitter
/// di Top_Bar_Wrapper di ridimensionare la barra nera semitrasparente al minimo indispensabile.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class TopRowAutoHeight : MonoBehaviour
{
    [SerializeField] private RectTransform textContainer;
    [SerializeField] private RectTransform rightColumn;
    [SerializeField] private RectTransform topBarWrapper;
    [SerializeField] private float minHeight = 148f;

    private RectTransform _rect;
    private VerticalLayoutGroup _textLayout;
    private VerticalLayoutGroup _rightLayout;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();
        RefreshHeight();
    }

    private void LateUpdate()
    {
        RefreshHeight();
    }

    /// <summary>
    /// Ricalcola l'altezza di Top_Row in base alla colonna più alta attiva
    /// e forza il rebuild del layout di Top_Bar_Wrapper se l'altezza è cambiata.
    /// </summary>
    public void RefreshHeight()
    {
        if (_rect == null) CacheReferences();
        if (_rect == null) return;

        float leftHeight = GetColumnHeight(textContainer, _textLayout);
        float rightHeight = GetColumnHeight(rightColumn, _rightLayout);
        float targetHeight = Mathf.Max(minHeight, Mathf.Max(leftHeight, rightHeight));

        if (targetHeight <= 0f) return;

        if (Mathf.Abs(_rect.sizeDelta.y - targetHeight) > 0.01f)
        {
            _rect.sizeDelta = new Vector2(_rect.sizeDelta.x, targetHeight);
            if (topBarWrapper != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(topBarWrapper);
            }
        }
    }

    private void CacheReferences()
    {
        if (_rect == null) _rect = GetComponent<RectTransform>();

        if (textContainer == null)
        {
            Transform found = transform.Find("Text_Container");
            if (found != null) textContainer = found as RectTransform;
        }

        if (rightColumn == null)
        {
            Transform found = transform.Find("Right_Column");
            if (found != null) rightColumn = found as RectTransform;
        }

        if (topBarWrapper == null && transform.parent != null)
        {
            topBarWrapper = transform.parent as RectTransform;
        }

        if (textContainer != null && _textLayout == null)
        {
            _textLayout = textContainer.GetComponent<VerticalLayoutGroup>();
        }

        if (rightColumn != null && _rightLayout == null)
        {
            _rightLayout = rightColumn.GetComponent<VerticalLayoutGroup>();
        }
    }

    private static float GetColumnHeight(RectTransform column, VerticalLayoutGroup vlg)
    {
        if (column == null || !column.gameObject.activeInHierarchy) return 0f;

        if (vlg != null)
        {
            vlg.CalculateLayoutInputVertical();
            return vlg.preferredHeight;
        }

        return LayoutUtility.GetPreferredHeight(column);
    }
}
