using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using PlanetBuilder.Messages;
using PlanetBuilder.Messages.Tutorial;

public class PlanetInputBlocker : MonoBehaviour
{
    private static readonly HashSet<Behaviour> activeBlockers = new();
    private static TutorialInteractionOverlay tutorialOverlay;

    public static bool HasActiveBlockers => HasVisibleBlockers(includeModalWindows: false);

    private static bool HasVisibleBlockers(bool includeModalWindows)
    {
        activeBlockers.RemoveWhere(blocker => blocker == null);
        foreach (var blocker in activeBlockers)
        {
            if ((includeModalWindows || blocker is PlanetInputBlocker) && IsWindowVisible(blocker))
                return true;
        }
        return false;
    }

    // Pointer hits on the HUD must not pause automatic rotation.
    public static bool PausesAutomaticRotation => IsGameplayBlocked;

    public static bool IsGameplayBlocked
    {
        get
        {
            if (HasVisibleBlockers(includeModalWindows: true))
                return true;

            var messages = MessageManager.Instance;
            if (messages == null)
                return false;

            var validator = messages.DisplayValidator;
            if (validator.IsModalWindowOpen || validator.IsShopOpen || validator.IsAdvertisementOpen)
                return true;

            var overlay = GetTutorialOverlay();
            return overlay != null && overlay.isActiveAndEnabled && overlay.IsBlockingRaycasts;
        }
    }

    private static TutorialInteractionOverlay GetTutorialOverlay()
    {
        if (tutorialOverlay == null && MessageManager.Instance != null)
            tutorialOverlay = MessageManager.Instance.GetComponentInChildren<TutorialInteractionOverlay>(true);
        return tutorialOverlay;
    }

    internal static void Register(Behaviour blocker) => activeBlockers.Add(blocker);
    internal static void Unregister(Behaviour blocker) => activeBlockers.Remove(blocker);

    internal static bool IsWindowVisible(Behaviour window)
    {
        if (window == null || !window.isActiveAndEnabled)
            return false;

        // CanvasGroup.Hide can leave the window GameObject enabled.
        for (var parent = window.transform; parent != null; parent = parent.parent)
        {
            if (parent.TryGetComponent<CanvasGroup>(out var group) && group.alpha <= 0f)
                return false;
        }
        return true;
    }

    private void OnEnable()
    {
        Register(this);
    }

    private void OnDisable()
    {
        Unregister(this);
    }

    private void OnDestroy()
    {
        Unregister(this);
    }

    public static bool IsBlocked()
    {
        if (IsGameplayBlocked)
            return true;

        // Preserve world-object clicks: any UI graphic blocks the mouse pointer.
        return IsPointerOverUI(Input.mousePosition, -1, interactiveOnly: false);
    }

    public static bool IsRotationBlocked()
    {
        if (IsGameplayBlocked)
            return true;

        // Use actual touch positions/IDs, not the emulated mouse pointer.
        if (Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (IsPointerOverUI(touch.position, touch.fingerId, interactiveOnly: true))
                    return true;
            }
            return false;
        }

        return IsPointerOverUI(Input.mousePosition, -1, interactiveOnly: true);
    }

    private static bool IsPointerOverUI(Vector2 position, int pointerId, bool interactiveOnly)
    {
        if (EventSystem.current == null)
            return false;

        var pointerData = new PointerEventData(EventSystem.current)
        {
            position = position,
            pointerId = pointerId
        };

        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);

        foreach (var result in results)
        {
            if (!(result.module is GraphicRaycaster))
                continue;

            if (!interactiveOnly)
                return true;

            // Decorative HUD graphics must not capture planet gestures.
            var target = result.gameObject;
            if (ExecuteEvents.GetEventHandler<IPointerDownHandler>(target) != null ||
                ExecuteEvents.GetEventHandler<IPointerUpHandler>(target) != null ||
                ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) != null ||
                ExecuteEvents.GetEventHandler<IBeginDragHandler>(target) != null ||
                ExecuteEvents.GetEventHandler<IDragHandler>(target) != null ||
                ExecuteEvents.GetEventHandler<IScrollHandler>(target) != null)
                return true;
        }

        return false;
    }
}
