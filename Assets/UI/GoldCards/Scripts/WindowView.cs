using System;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    /// <summary>Base for all Gold Cards windows: close button, Show/Hide.</summary>
    public class WindowView : MonoBehaviour
    {
        [SerializeField] protected Button closeButton;
        [Tooltip("Optional. If set, Show/Hide toggle the CanvasGroup instead of SetActive.")]
        [SerializeField] protected CanvasGroup canvasGroup;
        [SerializeField] private bool hideOnClose = true;

        public event Action OnClose;

        public Button CloseButton => closeButton;
        public bool IsShown => canvasGroup != null ? canvasGroup.alpha > 0f : gameObject.activeSelf;

        protected virtual void Awake()
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(HandleClose);
        }

        protected virtual void OnDestroy()
        {
            if (closeButton != null)
                closeButton.onClick.RemoveListener(HandleClose);
        }

        public virtual void Show()
        {
            if (canvasGroup != null)
            {
                gameObject.SetActive(true);
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            else
            {
                gameObject.SetActive(true);
            }
        }

        public virtual void Hide()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void HandleClose()
        {
            OnClose?.Invoke();
            if (hideOnClose) Hide();
        }
    }
}
