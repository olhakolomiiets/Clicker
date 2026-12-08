using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    public class SettingsWindowView : WindowView
    {
        [SerializeField] private TMP_Text displayNameLabel;
        [SerializeField] private Button editNameButton;
        [SerializeField] private SpriteToggle soundToggle;
        [SerializeField] private SpriteToggle vibrationToggle;
        [Tooltip("UK, ES, RU, UA")]
        [SerializeField] private Toggle[] languageToggles;
        [SerializeField] private Button privacyPolicyButton;
        [SerializeField] private Button termsOfUseButton;
        [SerializeField] private TMP_InputField codeInput;
        [SerializeField] private Button submitCodeButton;

        public event Action<int> OnLanguageSelected;

        public TMP_Text DisplayNameLabel => displayNameLabel;
        public Button EditNameButton => editNameButton;
        public SpriteToggle SoundToggle => soundToggle;
        public SpriteToggle VibrationToggle => vibrationToggle;
        public Button PrivacyPolicyButton => privacyPolicyButton;
        public Button TermsOfUseButton => termsOfUseButton;
        public TMP_InputField CodeInput => codeInput;
        public Button SubmitCodeButton => submitCodeButton;

        protected override void Awake()
        {
            base.Awake();
            if (languageToggles == null) return;
            for (int i = 0; i < languageToggles.Length; i++)
            {
                int index = i;
                if (languageToggles[i] != null)
                    languageToggles[i].onValueChanged.AddListener(on => { if (on) OnLanguageSelected?.Invoke(index); });
            }
        }

        public void SetSound(bool on) { if (soundToggle != null) soundToggle.SetIsOnWithoutNotify(on); }

        public void SetVibration(bool on) { if (vibrationToggle != null) vibrationToggle.SetIsOnWithoutNotify(on); }

        /// <summary>0 = UK, 1 = ES, 2 = RU, 3 = UA.</summary>
        public void SetLanguage(int index)
        {
            if (languageToggles == null) return;
            for (int i = 0; i < languageToggles.Length; i++)
            {
                Toggle t = languageToggles[i];
                if (t == null) continue;
                var st = t.GetComponent<SpriteToggle>();
                if (st != null) st.SetIsOnWithoutNotify(i == index);
                else t.SetIsOnWithoutNotify(i == index);
            }
        }
    }
}
