using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    /// <summary>
    /// Wraps a <see cref="Toggle"/>: swaps the target sprite (sound / vibration buttons)
    /// and/or shows an object while on (language selection frame).
    /// </summary>
    [RequireComponent(typeof(Toggle))]
    public class SpriteToggle : MonoBehaviour
    {
        [SerializeField] private Image target;
        [SerializeField] private Sprite onSprite;
        [SerializeField] private Sprite offSprite;
        [SerializeField] private GameObject activeWhenOn;

        private Toggle _toggle;

        public Toggle Toggle => _toggle != null ? _toggle : (_toggle = GetComponent<Toggle>());

        public bool IsOn
        {
            get => Toggle.isOn;
            set => Toggle.isOn = value;
        }

        public void SetIsOnWithoutNotify(bool value)
        {
            Toggle.SetIsOnWithoutNotify(value);
            Apply(value);
        }

        private void Awake()
        {
            Toggle.onValueChanged.AddListener(Apply);
            Apply(Toggle.isOn);
        }

        private void OnDestroy()
        {
            if (_toggle != null) _toggle.onValueChanged.RemoveListener(Apply);
        }

        private void Apply(bool on)
        {
            if (target != null)
            {
                Sprite s = on ? onSprite : offSprite;
                if (s != null) target.sprite = s;
            }

            if (activeWhenOn != null) activeWhenOn.SetActive(on);
        }
    }
}
