using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class BackgroundCloseAction : MonoBehaviour
{
    [SerializeField] private Button closeButton;

    public void InvokeCloseButton()
    {
        // Preserve both Inspector calls and listeners registered by the window at runtime.
        if (closeButton != null && closeButton.isActiveAndEnabled && closeButton.IsInteractable())
            closeButton.onClick.Invoke();
    }
}
