using System;
using PlanetBuilder.Messages;
using PlanetBuilder.Messages.Dialogs;
using PlanetBuilder.Messages.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace PlanetBuilder.Messages.Tutorial
{
    public class MetaTutorialVideoView : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private VideoPlayer _videoPlayer;
        [SerializeField] private Button _skipButton;
        [SerializeField] private VideoDialogView _videoDialogView;

        private VideoClip _inspectorVideoClip;
        private bool _hasInspectorVideoClip;
        private string _dialogId;
        private MessageManager _modalMessageManager;
        private Action _onVideoCompleted;
        private Action _onCompleted;
        private Func<bool> _tryConfirm;
        private bool _canSkip;
        private bool _loopUntilConfirmed;
        private bool _videoCompleted;
        private bool _dialogCompleted;
        private const double PrepareTimeoutSeconds = 15d;
        private const double FirstFrameTimeoutSeconds = 10d;
        private enum PlaybackWaitStage { None, Prepare, FirstFrame }

        private PlaybackWaitStage _playbackWaitStage;
        private double _playbackDeadline;
        private RawImage _videoImage;
        private int _playbackVersion;
        private bool _waitingForFirstFrame;
        private Action _onPlaybackReady;
        private VideoPlayer.EventHandler _prepareHandler;
        private VideoPlayer.FrameReadyEventHandler _frameHandler;
        private VideoPlayer.ErrorEventHandler _errorHandler;
        private VideoPlayer.EventHandler _loopHandler;

        internal VideoDialogView DialogView => _videoDialogView;
        internal bool IsConfigured => enabled && _videoPlayer != null && _videoPlayer.enabled &&
            _skipButton != null &&
            _videoDialogView != null && _videoDialogView.enabled;

        internal void SetConfirmationHandler(Func<bool> tryConfirm)
        {
            _tryConfirm = tryConfirm;
        }

        private void OnEnable()
        {
            if (_skipButton != null)
                _skipButton.onClick.AddListener(HandleButton);

            SetModalOpen(true);
        }

        private void Update()
        {
            if (_playbackWaitStage == PlaybackWaitStage.None || !_waitingForFirstFrame ||
                Time.unscaledTimeAsDouble < _playbackDeadline)
                return;

            HandlePlaybackError($"{_playbackWaitStage}: timed out waiting for video readiness " +
                $"(dialog='{_dialogId}').");
        }

        private void OnDisable()
        {
            MessageTutorialTrace.LogHide(
                "MetaTutorialVideoView.OnDisable",
                gameObject,
                $"canSkip={_canSkip} videoCompleted={_videoCompleted} dialogCompleted={_dialogCompleted}");

            if (_skipButton != null)
                _skipButton.onClick.RemoveListener(HandleButton);

            StopPlayback();
            if (_videoPlayer != null && _hasInspectorVideoClip)
                _videoPlayer.clip = _inspectorVideoClip;

            if (_videoDialogView != null && _videoDialogView.gameObject.activeSelf)
                _videoDialogView.Hide();

            SetModalOpen(false);
            _onVideoCompleted = null;
            _onCompleted = null;
            _tryConfirm = null;
            _loopUntilConfirmed = false;
            _dialogId = null;
        }

        private void OnDestroy()
        {
            StopPlayback();
        }

        public void Show(bool canSkip, Action onVideoCompleted, Action onCompleted,
            Action onPlaybackReady = null)
        {
            CacheInspectorVideoClip();
            Show(_inspectorVideoClip, "MetaPlanetTutorial.FirstOrder",
                canSkip, onVideoCompleted, onCompleted, loopUntilConfirmed: true,
                onPlaybackReady: onPlaybackReady);
        }

        public void Show(
            VideoClip videoClip,
            string dialogId,
            bool canSkip,
            Action onVideoCompleted,
            Action onCompleted)
        {
            Show(videoClip, dialogId, canSkip,
                onVideoCompleted, onCompleted, loopUntilConfirmed: false);
        }

        public void Show(
            VideoClip videoClip,
            string dialogId,
            bool canSkip,
            Action onVideoCompleted,
            Action onCompleted,
            bool loopUntilConfirmed,
            Action onPlaybackReady = null)
        {
            CacheVideoImage();
            StopPlayback();
            int version = _playbackVersion;
            if (string.IsNullOrEmpty(dialogId))
            {
                Debug.LogWarning("Video view requires a dialog ID.", this);
                return;
            }

            CacheInspectorVideoClip();
            _dialogId = dialogId;
            _canSkip = canSkip;
            _loopUntilConfirmed = loopUntilConfirmed;
            _tryConfirm = null;
            _videoCompleted = false;
            _dialogCompleted = false;
            _onVideoCompleted = onVideoCompleted;
            _onCompleted = onCompleted;
            _onPlaybackReady = onPlaybackReady;

            if (_videoPlayer != null)
            {
                _videoPlayer.playOnAwake = false;
                _videoPlayer.clip = videoClip;
                _videoPlayer.isLooping = _loopUntilConfirmed;
            }

            bool textureCleared = TryClearTargetTexture(out string textureError);
            gameObject.SetActive(true);
            RefreshButton();

            if (this == null || version != _playbackVersion || !isActiveAndEnabled)
                return;

            if (!textureCleared)
            {
                HandlePlaybackError(textureError);
                return;
            }

            if (_videoPlayer == null || !_videoPlayer.isActiveAndEnabled || videoClip == null)
            {
                HandlePlaybackError("Video player or clip is unavailable.");
                return;
            }

            if (_videoImage == null)
            {
                HandlePlaybackError("Configuration: no RawImage under the video panel references " +
                    "VideoPlayer.targetTexture. Check the RawImage texture and VideoPlayer targetTexture assignments.");
                return;
            }

            _waitingForFirstFrame = true;
            _playbackWaitStage = PlaybackWaitStage.Prepare;
            _playbackDeadline = Time.unscaledTimeAsDouble + PrepareTimeoutSeconds;
            bool playRequested = false;
            bool IsCurrent(VideoPlayer source) => this != null && isActiveAndEnabled &&
                version == _playbackVersion && source != null &&
                source == _videoPlayer && source.clip == videoClip;

            _prepareHandler = source =>
            {
                if (!IsCurrent(source) || !_waitingForFirstFrame ||
                    _playbackWaitStage != PlaybackWaitStage.Prepare || !source.isPrepared)
                    return;

                source.prepareCompleted -= _prepareHandler;
                _prepareHandler = null;
                _playbackWaitStage = PlaybackWaitStage.FirstFrame;
                _playbackDeadline = Time.unscaledTimeAsDouble + FirstFrameTimeoutSeconds;
                playRequested = true;
                try
                {
                    source.Play();
                }
                catch (Exception exception)
                {
                    if (IsCurrent(source))
                        HandlePlaybackError(exception.Message);
                }
            };
            _frameHandler = (source, frameIndex) =>
            {
                if (!IsCurrent(source) || !playRequested || !_waitingForFirstFrame ||
                    _playbackWaitStage != PlaybackWaitStage.FirstFrame || !source.isPrepared || frameIndex < 0)
                    return;

                _waitingForFirstFrame = false;
                _playbackWaitStage = PlaybackWaitStage.None;
                _playbackDeadline = 0d;
                source.frameReady -= _frameHandler;
                _frameHandler = null;
                source.sendFrameReadyEvents = false;
                if (_videoCompleted && !_loopUntilConfirmed)
                    source.Pause();
                if (!IsCurrent(source))
                    return;
                if (_videoImage != null)
                    _videoImage.enabled = true;
                Action ready = _onPlaybackReady;
                _onPlaybackReady = null;
                ready?.Invoke();
            };
            _errorHandler = (source, message) =>
            {
                if (IsCurrent(source))
                    HandlePlaybackError(message);
            };
            _loopHandler = source =>
            {
                if (IsCurrent(source) && !_waitingForFirstFrame)
                    HandleVideoFinished(source);
            };
            _videoPlayer.prepareCompleted += _prepareHandler;
            _videoPlayer.frameReady += _frameHandler;
            _videoPlayer.errorReceived += _errorHandler;
            _videoPlayer.loopPointReached += _loopHandler;
            _videoPlayer.sendFrameReadyEvents = true;
            try
            {
                _videoPlayer.Prepare();
            }
            catch (Exception exception)
            {
                if (IsCurrent(_videoPlayer))
                    HandlePlaybackError(exception.Message);
            }
        }

        private bool TryClearTargetTexture(out string error)
        {
            error = null;
            RenderTexture texture = _videoPlayer != null ? _videoPlayer.targetTexture : null;
            if (texture == null)
                return true;

            MetaTutorialVideoView[] videoViews = FindObjectsByType<MetaTutorialVideoView>(FindObjectsSortMode.None);
            foreach (VideoPlayer player in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
            {
                if (player == _videoPlayer || !player.isActiveAndEnabled || player.targetTexture != texture)
                    continue;

                // Unity has no isPreparing flag; use the existing per-view startup state.
                bool isStarting = Array.Exists(videoViews,
                    view => view._videoPlayer == player && view._waitingForFirstFrame);
                if (player.isPlaying || player.isPaused || player.isPrepared || isStarting)
                {
                    error = $"RenderTexture '{texture.name}' is in use by another active VideoPlayer " +
                        $"'{player.name}'; the new video was not started.";
                    return false;
                }
            }

            RenderTexture previous = RenderTexture.active;
            try
            {
                if (!texture.IsCreated() && !texture.Create())
                {
                    error = $"Could not create RenderTexture '{texture.name}' for clearing.";
                    return false;
                }

                Image background = GetComponent<Image>();
                RenderTexture.active = texture;
                GL.Clear(false, true, background != null ? background.color : Color.black);
                return true;
            }
            catch (Exception exception)
            {
                error = $"Could not clear RenderTexture '{texture.name}': {exception.Message}";
                return false;
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private void CacheVideoImage()
        {
            if (_videoImage != null)
                _videoImage.enabled = false;
            _videoImage = null;
            RawImage[] images = GetComponentsInChildren<RawImage>(true);
            foreach (RawImage image in images)
            {
                if (_videoPlayer != null && _videoPlayer.targetTexture != null &&
                    image.texture == _videoPlayer.targetTexture)
                {
                    _videoImage = image;
                    break;
                }
            }

            if (_videoImage == null)
            {
                // A misassigned texture must not expose an old video frame when the panel opens.
                foreach (RawImage image in images)
                    if (image.texture is RenderTexture)
                        image.enabled = false;
            }
        }

        private void HandlePlaybackError(string message)
        {
            Action ready = _onPlaybackReady;
            StopPlayback();
            int version = _playbackVersion;
            Debug.LogWarning($"[VideoView] {message} Continuing the dialog over the panel background.", this);
            // Use the existing no-video completion path; confirmation still belongs to the user.
            CompleteVideo(pausePlayback: false);
            if (this != null && isActiveAndEnabled && version == _playbackVersion)
                ready?.Invoke();
        }

        private void CacheInspectorVideoClip()
        {
            if (_hasInspectorVideoClip || _videoPlayer == null)
                return;

            _inspectorVideoClip = _videoPlayer.clip;
            _hasInspectorVideoClip = true;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_dialogCompleted || string.IsNullOrEmpty(_dialogId))
                return;

            MessageManager messageManager = MessageManager.Instance;
            DialogManager dialogManager = messageManager != null
                ? messageManager.GetComponent<DialogManager>()
                : null;

            DialogData activeDialog = dialogManager != null ? dialogManager.ActiveDialog : null;
            if (_videoDialogView != null && activeDialog != null &&
                activeDialog.DialogId == _dialogId && activeDialog.VideoView == _videoDialogView)
            {
                dialogManager.ShowNext();
            }
        }

        internal void StopPlayback()
        {
            if (_videoImage != null)
                _videoImage.enabled = false;
            ++_playbackVersion;
            _waitingForFirstFrame = false;
            _playbackWaitStage = PlaybackWaitStage.None;
            _playbackDeadline = 0d;
            _onPlaybackReady = null;
            if (_videoPlayer != null)
            {
                _videoPlayer.prepareCompleted -= _prepareHandler;
                _videoPlayer.frameReady -= _frameHandler;
                _videoPlayer.errorReceived -= _errorHandler;
                _videoPlayer.loopPointReached -= _loopHandler;
                _videoPlayer.sendFrameReadyEvents = false;
                _videoPlayer.Stop();
            }
            _prepareHandler = null;
            _frameHandler = null;
            _errorHandler = null;
            _loopHandler = null;
        }

        public void SetDialogCompleted()
        {
            if (!isActiveAndEnabled)
                return;

            _dialogCompleted = true;
            RefreshButton();
        }

        private void HandleButton()
        {
            if (!_videoCompleted)
            {
                if (_canSkip)
                    CompleteVideo();

                return;
            }

            if (_dialogCompleted)
                Complete();
        }

        private void HandleVideoFinished(VideoPlayer source)
        {
            CompleteVideo();
        }

        private void CompleteVideo(bool pausePlayback = true)
        {
            if (_videoCompleted)
                return;

            _videoCompleted = true;

            if (pausePlayback && !_waitingForFirstFrame && _videoPlayer != null && !_loopUntilConfirmed)
                _videoPlayer.Pause();

            Action videoCompleted = _onVideoCompleted;
            _onVideoCompleted = null;
            videoCompleted?.Invoke();
            if (isActiveAndEnabled)
                RefreshButton();
        }

        private void RefreshButton()
        {
            if (_skipButton == null)
                return;

            bool buttonVisible = (!_videoCompleted && _canSkip) ||
                                 (_videoCompleted && _dialogCompleted);
            _skipButton.gameObject.SetActive(buttonVisible);
        }

        private void Complete()
        {
            if (!_videoCompleted || !_dialogCompleted)
                return;

            if (_tryConfirm != null && !_tryConfirm())
                return;

            Action completed = _onCompleted;
            MessageTutorialTrace.LogHide(
                "MetaTutorialVideoView.Complete",
                gameObject,
                $"hasCompletedCallback={completed != null}");
            gameObject.SetActive(false);
            completed?.Invoke();
        }

        private void SetModalOpen(bool isOpen)
        {
            MessageManager messageManager = isOpen ? MessageManager.Instance : _modalMessageManager;
            if (messageManager == null)
                return;

            if (isOpen)
            {
                _modalMessageManager = messageManager;
                messageManager.RegisterModalWindow(this);
            }
            else
            {
                _modalMessageManager = null;
                messageManager.UnregisterModalWindow(this);
            }

            messageManager.SetConversationPortraitsHidden(isOpen, this);
        }
    }
}
