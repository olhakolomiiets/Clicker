using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GoldCards.UI
{
    /// <summary>Glossy button press feedback: scales the button down while pressed (no color change).</summary>
    [DisallowMultipleComponent]
    public class ButtonPressEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float pressedScale = 0.95f;

        private Selectable _selectable;
        private Vector3 _baseScale = Vector3.one;
        private bool _pressed;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            _baseScale = transform.localScale;
        }

        private void OnDisable() => Release();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.IsInteractable()) return;
            _pressed = true;
            transform.localScale = _baseScale * pressedScale;
        }

        public void OnPointerUp(PointerEventData eventData) => Release();

        public void OnPointerExit(PointerEventData eventData) => Release();

        private void Release()
        {
            if (!_pressed) return;
            _pressed = false;
            transform.localScale = _baseScale;
        }
    }
}
