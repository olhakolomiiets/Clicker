using System.Collections.Generic;
using Lean.Localization;
using PlanetBuilder.Loading;
using PlanetBuilder.Messages.Dialogs;
using PlanetBuilder.Messages.Tutorial;
using UnityEngine;
using UnityEngine.Video;

namespace PlanetBuilder.Messages
{
    [DefaultExecutionOrder(-200), DisallowMultipleComponent]
    public sealed class PlanetLevel5IntroController : MonoBehaviour
    {
        [SerializeField] private GameManager _gameManager;
        [SerializeField] private MetaTutorialVideoView _videoView;
        [SerializeField] private VideoClip _videoClip;
        [SerializeField] private List<CanvasGroup> _gameplayCanvases = new();

        private const string DialogId = "PlanetLevel5.Intro";
        private const int DialogLineCount = 9;
        private readonly List<(CanvasGroup Group, float Alpha, bool Interactable, bool BlocksRaycasts)> _hiddenGroups = new();
        private DialogManager _dialogManager;
        private DialogData _activeDialog;
        private bool _showing;
        private bool _paused;
        private bool _gated;
        private bool _warned;
        private float _previousTimeScale;

        private void OnEnable()
        {
            if (_gated)
                return;
            if (gameObject.scene.name != "PlanetLevel5")
            {
                enabled = false;
                return;
            }

            _paused = false;
            _previousTimeScale = Time.timeScale;
            _gated = true;
            Time.timeScale = 0f;
            foreach (CanvasGroup group in _gameplayCanvases)
            {
                if (group == null)
                    continue;
                _hiddenGroups.Add((group, group.alpha, group.interactable, group.blocksRaycasts));
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        private void Update()
        {
            if (!_gated || _paused)
                return;
            if (_gameManager == null)
            {
                WarnMissingConfiguration();
                return;
            }
            if (!_gameManager.IsPlanetDataRestored)
                return;
            if (_gameManager.PlanetLevel5IntroConfirmed)
            {
                enabled = false;
                return;
            }
            if (_showing || !_gameManager.IsPlanetCompletionReady ||
                (PlanetLoadingScreen.Instance != null && PlanetLoadingScreen.Instance.IsShowing))
                return;

            if (_videoView == null || !_videoView.IsConfigured || _videoClip == null ||
                _hiddenGroups.Count == 0 || _videoView.gameObject.scene != gameObject.scene ||
                _gameManager.gameObject.scene != gameObject.scene || transform.IsChildOf(_videoView.transform))
            {
                WarnMissingConfiguration();
                return;
            }

            VideoPlayer player = _videoView.GetComponentInChildren<VideoPlayer>(true);
            if (player == null)
            {
                WarnMissingConfiguration();
                return;
            }
            for (int i = 1; i <= DialogLineCount; i++)
            {
                if (string.IsNullOrWhiteSpace(LeanLocalization.GetTranslationText($"planet5_intro_{i:00}", null)))
                {
                    WarnMissingConfiguration();
                    return;
                }
            }

            MessageManager messages = MessageManager.Instance;
            if (messages == null || messages.HasActiveMessages || messages.DisplayValidator.IsModalWindowOpen)
                return;
            if (_dialogManager == null)
            {
                _dialogManager = messages.GetComponent<DialogManager>();
                if (_dialogManager == null)
                    return;
                _dialogManager.OnDialogCompleted += HandleDialogCompleted;
                _dialogManager.OnDialogCancelled += HandleDialogCancelled;
            }
            if (_dialogManager.IsRunning)
                return;

            _activeDialog = new DialogData { DialogId = DialogId, Owner = this, VideoView = _videoView.DialogView };
            for (int i = 0; i < DialogLineCount; i++)
            {
                _activeDialog.ListDialogLine.Add(new DialogLine
                {
                    Text = LeanLocalization.GetTranslationText($"planet5_intro_{i + 1:00}", null),
                    SpeakerId = i % 2 == 0 ? "Professor" : "Tree"
                });
            }

            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _showing = true;
            _videoView.DialogView.SetPortraitHidden(true);
            DialogData dialog = _activeDialog;
            _videoView.Show(_videoClip, DialogId, canSkip: false, onVideoCompleted: null,
                onCompleted: HandleConfirmed, loopUntilConfirmed: true,
                onPlaybackReady: () =>
                {
                    if (_showing && ReferenceEquals(_activeDialog, dialog) &&
                        !_dialogManager.StartDialog(dialog))
                        StopPresentation();
                });
            if (_showing)
                _videoView.SetConfirmationHandler(TryConfirm);
        }

        private bool TryConfirm() => _showing && !_paused && _activeDialog == null &&
            _gameManager != null && _gameManager.TryConfirmPlanetLevel5Intro();

        private void HandleConfirmed()
        {
            _showing = false;
            enabled = false;
        }

        private void HandleDialogCompleted(DialogData dialog)
        {
            if (!_showing || !ReferenceEquals(dialog, _activeDialog))
                return;
            _activeDialog = null;
            _videoView.SetDialogCompleted();
        }

        private void HandleDialogCancelled(DialogData dialog)
        {
            if (ReferenceEquals(dialog, _activeDialog))
                StopPresentation();
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (paused)
                StopPresentation();
        }

        private void StopPresentation()
        {
            bool wasShowing = _showing;
            _showing = false;
            DialogData dialog = _activeDialog;
            _activeDialog = null;
            if (_dialogManager != null && dialog != null && ReferenceEquals(_dialogManager.ActiveDialog, dialog))
                _dialogManager.CancelDialog();
            if (wasShowing && _videoView != null)
            {
                _videoView.SetConfirmationHandler(null);
                _videoView.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            StopPresentation();
            if (_dialogManager != null)
            {
                _dialogManager.OnDialogCompleted -= HandleDialogCompleted;
                _dialogManager.OnDialogCancelled -= HandleDialogCancelled;
                _dialogManager = null;
            }
            if (!_gated)
                return;
            _gated = false;
            Time.timeScale = _previousTimeScale;
            foreach (var state in _hiddenGroups)
            {
                if (state.Group == null)
                    continue;
                state.Group.alpha = state.Alpha;
                state.Group.interactable = state.Interactable;
                state.Group.blocksRaycasts = state.BlocksRaycasts;
            }
            _hiddenGroups.Clear();
        }

        private void WarnMissingConfiguration()
        {
            if (_warned)
                return;
            _warned = true;
            Debug.LogError("[PlanetLevel5Intro] Assign this scene's GameManager, video view, PlanetLevel5 clip, gameplay CanvasGroups and nine localized lines. Gameplay remains paused until the intro can be shown.", this);
        }
    }
}
