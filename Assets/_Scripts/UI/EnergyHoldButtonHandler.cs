using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Gestisce la pressione prolungata multi-touch sul pulsante EnergyButton.
/// Traccia i singoli pointerId in modo che l'interazione con altri elementi HUD
/// tramite altre dita (o il rilascio di un secondo tocco) non interrompa il boost.
/// </summary>
public class EnergyHoldButtonHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, ICancelHandler
{
    private static readonly HashSet<EnergyHoldButtonHandler> _instances = new HashSet<EnergyHoldButtonHandler>();
    private readonly HashSet<int> _activePointerIds = new HashSet<int>();

    public bool IsHeld => _activePointerIds.Count > 0;

    /// <summary>
    /// True se almeno un EnergyHoldButtonHandler è attualmente premuto.
    /// </summary>
    public static bool IsAnyHeld
    {
        get
        {
            foreach (EnergyHoldButtonHandler handler in _instances)
            {
                if (handler != null && handler.IsHeld) return true;
            }
            return false;
        }
    }

    private void OnEnable()
    {
        _instances.Add(this);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData == null) return;

        _instances.Add(this);
        bool wasHeld = _activePointerIds.Count > 0;
        _activePointerIds.Add(eventData.pointerId);

        if (!wasHeld && GameManager.Instance != null)
        {
            GameManager.Instance.OnEnergyButtonPress();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData == null) return;

        if (_activePointerIds.Remove(eventData.pointerId) && _activePointerIds.Count == 0)
        {
            ReleaseIfNeeded();
        }
    }

    public void OnCancel(BaseEventData eventData)
    {
        ForceRelease();
    }

    private void OnDisable()
    {
        _instances.Remove(this);
        ForceRelease();
    }

    private void OnDestroy()
    {
        _instances.Remove(this);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            ForceRelease();
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            ForceRelease();
        }
    }

    public void ForceRelease()
    {
        if (_activePointerIds.Count == 0) return;
        _activePointerIds.Clear();
        ReleaseIfNeeded();
    }

    private static void ReleaseIfNeeded()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnEnergyButtonRelease();
        }
    }
}
