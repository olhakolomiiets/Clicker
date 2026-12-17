using UnityEngine;

namespace PlanetBuilder.Messages
{
    public sealed class MessageDisplayModalBlocker : MonoBehaviour
    {
        private MessageManager _messageManager;

        private void OnEnable()
        {
            PlanetInputBlocker.Register(this);
            TryRegister();
        }

        private void Start()
        {
            TryRegister();
        }

        private void Update()
        {
            // Also handles late MessageManager creation and CanvasGroup-only hiding.
            TryRegister();
        }

        private void TryRegister()
        {
            if (!PlanetInputBlocker.IsWindowVisible(this))
            {
                UnregisterFromMessages();
                return;
            }

            if (_messageManager != null)
                return;

            _messageManager = MessageManager.Instance;

            if (_messageManager != null)
                _messageManager.RegisterModalWindow(this);
        }

        private void OnDisable()
        {
            PlanetInputBlocker.Unregister(this);
            UnregisterFromMessages();
        }

        private void OnDestroy()
        {
            PlanetInputBlocker.Unregister(this);
            UnregisterFromMessages();
        }

        private void UnregisterFromMessages()
        {
            if (_messageManager != null)
                _messageManager.UnregisterModalWindow(this);

            _messageManager = null;
        }
    }
}
