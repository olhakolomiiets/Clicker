using Lean.Localization;
using TMPro;
using UnityEngine;

namespace PlanetBuilder.Messages.UI
{
    public class ToastView : TypewriterMessageView
    {
        [Header("Optional Post-Tutorial Speaker Name")]
        [SerializeField] private TMP_Text _speakerNameLabel;
        [SerializeField] private GameObject _speakerNameplate;

        private string _speakerNameLocalizationKey;

        protected override string DefaultSpeakerId => "1";
        internal bool HasSpeakerName => !string.IsNullOrEmpty(_speakerNameLocalizationKey);

        private void OnEnable()
        {
            LeanLocalization.OnLocalizationChanged += RefreshSpeakerName;
            RefreshSpeakerName();
        }

        private void OnDisable()
        {
            LeanLocalization.OnLocalizationChanged -= RefreshSpeakerName;
        }

        public override void Show(MessageData data)
        {
            if (data != null && !ReferenceEquals(DisplayedMessage, data))
                SetSpeakerName(null);

            base.Show(data);
        }

        public override void Hide()
        {
            SetSpeakerName(null);
            base.Hide();
        }

        internal void SetSpeakerName(string localizationKey)
        {
            _speakerNameLocalizationKey = localizationKey;
            RefreshSpeakerName();
        }

        private void RefreshSpeakerName()
        {
            string name = HasSpeakerName
                ? LeanLocalization.GetTranslationText(_speakerNameLocalizationKey, string.Empty)
                : string.Empty;
            bool visible = _speakerNameLabel != null && !string.IsNullOrWhiteSpace(name);

            if (_speakerNameplate != null)
                _speakerNameplate.SetActive(visible);

            if (_speakerNameLabel != null)
            {
                _speakerNameLabel.gameObject.SetActive(visible);
                _speakerNameLabel.text = name;
            }
        }
    }
}
