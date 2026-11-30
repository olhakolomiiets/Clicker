using System;
using System.Collections.Generic;
using Lean.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetBuilder.Messages.UI
{
    public sealed class VideoDialogView : TypewriterMessageView
    {
        [Serializable]
        public sealed class Speaker
        {
            public string SpeakerId;
            [LeanTranslationName] public string NameLocalizationKey;
            public Sprite NameplateSprite;
            public Color NameplateColor = Color.white;
        }

        [Serializable]
        public sealed class SpeakerOverride
        {
            [Min(0)] public int LineIndex;
            public string SpeakerId;
        }

        [Header("Optional Video Speakers")]
        [SerializeField] private Image _nameplateImage;
        [SerializeField] private TMP_Text _speakerNameLabel;
        [SerializeField] private List<Speaker> _speakers = new();

        [Header("Video Speaker Sequence")]
        [Tooltip("Speaker IDs repeated cyclically over displayed video lines. Empty keeps each line's existing SpeakerId.")]
        [SerializeField] private List<string> _speakerPattern = new();
        [Tooltip("Optional overrides by zero-based displayed line index. Overrides do not shift the pattern.")]
        [SerializeField] private List<SpeakerOverride> _speakerOverrides = new();

        private Sprite _defaultNameplateSprite;
        private bool _hasDefaultNameplateSprite;

        internal string ResolveSpeakerId(int lineIndex, string fallbackSpeakerId)
        {
            if (lineIndex < 0)
                return fallbackSpeakerId;

            if (_speakerOverrides != null)
            {
                for (int i = 0; i < _speakerOverrides.Count; i++)
                {
                    SpeakerOverride entry = _speakerOverrides[i];
                    if (entry != null && entry.LineIndex == lineIndex &&
                        !string.IsNullOrWhiteSpace(entry.SpeakerId))
                    {
                        return entry.SpeakerId;
                    }
                }
            }

            if (_speakerPattern != null && _speakerPattern.Count > 0)
            {
                string speakerId = _speakerPattern[lineIndex % _speakerPattern.Count];
                if (!string.IsNullOrWhiteSpace(speakerId))
                    return speakerId;
            }

            return fallbackSpeakerId;
        }

        public override void Show(MessageData data)
        {
            // Unassigned nameplate references preserve legacy video dialogs.
            if (data != null && (_nameplateImage != null || _speakerNameLabel != null))
                ShowSpeaker(data.SpeakerId);

            base.Show(data);
        }

        private void ShowSpeaker(string speakerId)
        {
            if (_speakerNameLabel != null)
                _speakerNameLabel.text = string.Empty;

            if (_nameplateImage == null)
                return;

            if (!_hasDefaultNameplateSprite)
            {
                _defaultNameplateSprite = _nameplateImage.sprite;
                _hasDefaultNameplateSprite = true;
            }

            Speaker speaker = FindSpeaker(speakerId);
            string name = speaker != null && !string.IsNullOrWhiteSpace(speaker.NameLocalizationKey)
                ? LeanLocalization.GetTranslationText(speaker.NameLocalizationKey, string.Empty)
                : string.Empty;

            bool visible = _speakerNameLabel != null && !string.IsNullOrWhiteSpace(name);
            if (visible)
            {
                _nameplateImage.sprite = speaker.NameplateSprite != null
                    ? speaker.NameplateSprite
                    : _defaultNameplateSprite;
                _nameplateImage.color = speaker.NameplateColor;
            }

            _nameplateImage.gameObject.SetActive(visible);
            if (visible)
                _speakerNameLabel.text = name;
            else if (!string.IsNullOrWhiteSpace(speakerId))
                Debug.LogWarning($"[VideoDialog] Speaker '{speakerId}' requires a configured speaker, name translation and nameplate references.", this);
        }

        private Speaker FindSpeaker(string speakerId)
        {
            if (string.IsNullOrWhiteSpace(speakerId) || _speakers == null)
                return null;

            for (int i = 0; i < _speakers.Count; i++)
            {
                Speaker speaker = _speakers[i];
                if (speaker != null && speaker.SpeakerId == speakerId)
                    return speaker;
            }

            return null;
        }

        private void OnValidate()
        {
            if (_speakers == null || _speakers.Count == 0)
                return;

            if (_nameplateImage == null || _speakerNameLabel == null)
                Debug.LogWarning("[VideoDialog] Assign the existing Name Image and Name/Label text.", this);

            var ids = new HashSet<string>();
            for (int i = 0; i < _speakers.Count; i++)
            {
                Speaker speaker = _speakers[i];
                if (speaker == null || string.IsNullOrWhiteSpace(speaker.SpeakerId) ||
                    !ids.Add(speaker.SpeakerId) || string.IsNullOrWhiteSpace(speaker.NameLocalizationKey))
                {
                    Debug.LogWarning($"[VideoDialog] Speaker at index {i} requires a unique non-empty ID and a name localization key.", this);
                }
            }

            for (int i = 0; _speakerPattern != null && i < _speakerPattern.Count; i++)
            {
                if (FindSpeaker(_speakerPattern[i]) == null)
                    Debug.LogWarning($"[VideoDialog] Speaker Pattern at index {i} must reference a configured SpeakerId.", this);
            }

            var lineIndexes = new HashSet<int>();
            for (int i = 0; _speakerOverrides != null && i < _speakerOverrides.Count; i++)
            {
                SpeakerOverride entry = _speakerOverrides[i];
                if (entry == null || entry.LineIndex < 0 || !lineIndexes.Add(entry.LineIndex) ||
                    FindSpeaker(entry.SpeakerId) == null)
                {
                    Debug.LogWarning($"[VideoDialog] Speaker Override at index {i} requires a unique non-negative line index and a configured SpeakerId.", this);
                }
            }
        }
    }
}
