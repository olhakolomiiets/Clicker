using System.Collections;
using System.Collections.Generic;
using Lean.Localization;
using MoreMountains.Feedbacks;
using PlanetBuilder.Loading;
using PlanetBuilder.Messages.Dialogs;
using PlanetBuilder.Messages.Tutorial;
using UnityEngine;
using UnityEngine.Video;

namespace PlanetBuilder.Messages
{
    [DisallowMultipleComponent]
    public sealed class PlanetCompletionController : MonoBehaviour
    {
        private const string FallbackSceneName = "PlanetMeta";
        [SerializeField] private string _targetSceneName = FallbackSceneName;

        [Header("Planet")]
        [SerializeField] private GameManager _gameManager;
        [SerializeField] private GameUI _gameUI;
        [SerializeField] private UIController _uiController;

        [Header("Optional Next Planet Purchase")]
        [SerializeField] private LevelController _levelController;
        [SerializeField] private GameRules _gameRules;
        [SerializeField] private GameObject _contractWindow;
        [SerializeField] private MMF_Player _purchaseFeedbacks;

        [Header("Temporary Creation Purchase Trigger")]
        [SerializeField] private bool _autoShowAfterCreationPurchase;
        [Tooltip("Zero-based Creation category index. Enable only on the factory's planet.")]
        [SerializeField, Min(0)] private int _completionCreationIndex;
        [SerializeField] private PlanetObject _completionCreationObject;
        [SerializeField] private ObjectPlaceRotator _completionObjectPlaceRotator;

        [Header("Completion Video")]
        [SerializeField] private MetaTutorialVideoView _videoView;
        [SerializeField] private VideoClip _videoClip;
        [SerializeField] private List<string> _dialogTextKeys = new();
        [SerializeField] private bool _closeVideoInsteadOfSceneTransition;

        private MessageManager _messageManager;
        private DialogManager _dialogManager;
        private TutorialManager _tutorialManager;
        private PlanetTutorialController _planetTutorialController;
        private MetaPlanetTutorialController _metaTutorialController;
        private PlanetLoadingScreen _loadingScreen;
        private DialogData _activeDialog;
        private string _dialogId;
        private string _confirmedTargetSceneName;
        private bool _showing;
        private bool _transitionRequested;
        private bool _purchaseInProgress;
        private bool _purchaseConfirmed;
        private bool _purchaseSucceeded;
        private Coroutine _purchaseVideoRoutine;
        private Coroutine _creationVideoRoutine;
        // shortcut: no recovery across restarts; add durable completion state next release.
        private bool _creationVideoRequested;
        private readonly WaitForSecondsRealtime _purchaseRetryDelay = new(0.1f);

        private void OnEnable()
        {
            _dialogId = "PlanetCompletion." + gameObject.scene.name;
            _confirmedTargetSceneName = null;
            _transitionRequested = false;
            if (_autoShowAfterCreationPurchase && _gameRules != null)
                _gameRules.OnItemFirstPurchaseConfirmed += HandleCompletionCreationPurchased;
        }

        private void OnDisable()
        {
            if (_gameRules != null)
            {
                _gameRules.OnPlanetPurchasedConfirmed -= HandlePlanetPurchasedConfirmed;
                _gameRules.OnItemFirstPurchaseConfirmed -= HandleCompletionCreationPurchased;
            }
            if (_creationVideoRoutine != null)
                StopCoroutine(_creationVideoRoutine);
            _creationVideoRoutine = null;
            if (_purchaseVideoRoutine != null)
                StopCoroutine(_purchaseVideoRoutine);
            _purchaseVideoRoutine = null;
            _purchaseInProgress = false;
            if (_dialogManager != null)
            {
                _dialogManager.OnDialogCompleted -= HandleDialogCompleted;
                _dialogManager.OnDialogCancelled -= HandleDialogCancelled;
            }
            StopPresentation();
            _messageManager = null;
            _dialogManager = null;
            _tutorialManager = null;
            _planetTutorialController = null;
            _metaTutorialController = null;
            _loadingScreen = null;
            _confirmedTargetSceneName = null;
        }

        private bool HasConfiguration()
        {
            if (!LastSceneLoader.TryGetSceneId(gameObject.scene.name, out int sceneId) || sceneId <= 0 ||
                _gameManager == null || _gameUI == null || _uiController == null ||
                _videoView == null || !_videoView.IsConfigured || _videoClip == null ||
                _dialogTextKeys == null || _dialogTextKeys.Count == 0)
            {
                return false;
            }

            if (_gameManager.gameObject.scene != gameObject.scene ||
                _gameUI.gameObject.scene != gameObject.scene ||
                _uiController.gameObject.scene != gameObject.scene ||
                _videoView.gameObject.scene != gameObject.scene ||
                transform.IsChildOf(_videoView.transform))
            {
                return false;
            }

            for (int i = 0; i < _dialogTextKeys.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(_dialogTextKeys[i]))
                    return false;
            }
            return true;
        }

        private void HandleCompletionCreationPurchased(int index)
        {
            if (!isActiveAndEnabled || !_autoShowAfterCreationPurchase || _creationVideoRequested ||
                index != _completionCreationIndex || _showing || _transitionRequested ||
                _purchaseInProgress || _purchaseVideoRoutine != null)
                return;
            if (!HasConfiguration() || _gameRules == null || !_gameRules.IsPrepared ||
                !_gameManager.IsPlanetDataRestored || _gameManager.PlanetCompletionVideoConfirmed ||
                _gameRules.GetItemCount(index) != 1 || _completionCreationObject == null ||
                _completionObjectPlaceRotator == null || _gameRules.gameObject.scene != gameObject.scene ||
                _completionCreationObject.gameObject.scene != gameObject.scene ||
                _completionObjectPlaceRotator.gameObject.scene != gameObject.scene)
            {
                Debug.LogWarning("[PlanetCompletion] Assign the Creation index, PlanetObject and ObjectPlaceRotator from this scene.", this);
                return;
            }

            _creationVideoRequested = true;
            _creationVideoRoutine = StartCoroutine(ShowAfterCompletionCreationPurchase());
        }

        private IEnumerator ShowAfterCompletionCreationPurchase()
        {
            // Allow all purchase callbacks to finish before observing the appearance state.
            yield return null;
            bool hasAppeared = false;
            while (isActiveAndEnabled && gameObject.scene.isLoaded && !_showing && !_transitionRequested &&
                   _completionCreationObject != null && _completionObjectPlaceRotator != null &&
                   _gameManager != null && _gameUI != null && _uiController != null && _videoView != null)
            {
                bool active = _completionCreationObject.gameObject.activeInHierarchy;
                if (!_completionObjectPlaceRotator.isActiveAndEnabled || !_completionCreationObject.enabled ||
                    (hasAppeared && !active))
                    break;
                hasAppeared |= active;

                if (active && !_completionObjectPlaceRotator.IsProcessingPurchase &&
                    !_completionCreationObject.IsPurchaseEffectPlaying)
                {
                    if (_uiController.IsShopDisplayed)
                        _uiController.ToggleUpgradeStorePanel();
                    if (_uiController.isLevelsDisplayed)
                        _uiController.ToggleLevelsPanel();
                    if (HasConfiguration() && ResolveInfrastructure() && !_messageManager.HasActiveMessages)
                        ShowCompletionVideo();
                }
                yield return null;
            }
            _creationVideoRoutine = null;
        }

        private bool ResolveInfrastructure()
        {
            if (_messageManager == null)
                _messageManager = MessageManager.Instance;
            if (_messageManager == null)
                return false;
            if (_dialogManager == null)
            {
                _dialogManager = _messageManager.GetComponent<DialogManager>();
                if (_dialogManager != null)
                {
                    _dialogManager.OnDialogCompleted += HandleDialogCompleted;
                    _dialogManager.OnDialogCancelled += HandleDialogCancelled;
                }
            }
            if (_tutorialManager == null)
                _tutorialManager = _messageManager.GetComponent<TutorialManager>();
            if (_planetTutorialController == null)
                _planetTutorialController = FindFirstObjectByType<PlanetTutorialController>();
            if (_metaTutorialController == null)
                _metaTutorialController = FindFirstObjectByType<MetaPlanetTutorialController>();
            if (_loadingScreen == null)
                _loadingScreen = PlanetLoadingScreen.Instance;
            return _dialogManager != null && _dialogManager.isActiveAndEnabled &&
                _tutorialManager != null && _loadingScreen != null;
        }

        private bool IsTutorialActive() =>
            _tutorialManager.IsRunning || _messageManager.DisplayValidator.IsTutorialRunning ||
            (_planetTutorialController != null && _planetTutorialController.isActiveAndEnabled &&
             PlanetTutorialController.ShouldStartTutorial()) ||
            (_metaTutorialController != null && _metaTutorialController.isActiveAndEnabled &&
             MetaPlanetTutorialController.ShouldStartTutorial());

        public void PurchaseAndShowCompletionVideo()
        {
            if (!isActiveAndEnabled || _showing || _transitionRequested || _purchaseInProgress ||
                _purchaseSucceeded || _purchaseVideoRoutine != null)
            {
                return;
            }
            if (!HasConfiguration() || _levelController == null || _gameRules == null ||
                _contractWindow == null || _purchaseFeedbacks == null ||
                _levelController.gameObject.scene != gameObject.scene ||
                _gameRules.gameObject.scene != gameObject.scene || _contractWindow.scene != gameObject.scene ||
                _purchaseFeedbacks.gameObject.scene != gameObject.scene ||
                transform.IsChildOf(_contractWindow.transform) || _videoView.transform.IsChildOf(_contractWindow.transform))
            {
                Debug.LogWarning("[PlanetCompletion] Assign the purchase LevelController, GameRules, ContractWindow and feedback player.", this);
                return;
            }
            if (!_gameRules.IsPrepared || !CanStart() || !HasDialogTranslations())
                return;

            if (string.IsNullOrWhiteSpace(_targetSceneName) ||
                !Application.CanStreamedLevelBeLoaded(_targetSceneName) ||
                !LastSceneLoader.TryGetSceneId(_targetSceneName, out _) ||
                !Application.CanStreamedLevelBeLoaded(FallbackSceneName) ||
                !_gameManager.CanAccessPlanetScene(FallbackSceneName))
            {
                Debug.LogWarning("[PlanetCompletion] Configure a built-in target scene and an accessible PlanetMeta fallback before purchasing.", this);
                return;
            }

            _purchaseConfirmed = false;
            _purchaseInProgress = true;
            GameRules purchaseRules = _gameRules;
            purchaseRules.OnPlanetPurchasedConfirmed += HandlePlanetPurchasedConfirmed;
            try
            {
                _levelController.PurchaseNextPlanet();
            }
            finally
            {
                purchaseRules.OnPlanetPurchasedConfirmed -= HandlePlanetPurchasedConfirmed;
                _purchaseInProgress = false;
            }
            if (!_purchaseConfirmed || !isActiveAndEnabled)
                return;

            _purchaseSucceeded = true;
            _purchaseVideoRoutine = StartCoroutine(ShowAfterPlanetPurchase());
        }

        private void HandlePlanetPurchasedConfirmed()
        {
            if (_purchaseInProgress)
                _purchaseConfirmed = true;
        }

        private IEnumerator ShowAfterPlanetPurchase()
        {
            // Let the remaining Button.onClick callbacks, including PlayFeedbacks, execute first.
            yield return null;
            while (_purchaseFeedbacks != null && _purchaseFeedbacks.IsPlaying)
                yield return _purchaseRetryDelay;
            if (_contractWindow != null)
                _contractWindow.SetActive(false);
            if (_uiController.IsShopDisplayed)
                _uiController.ToggleUpgradeStorePanel();
            if (_uiController.isLevelsDisplayed)
                _uiController.ToggleLevelsPanel();

            while (isActiveAndEnabled && !_showing && !_transitionRequested)
            {
                MessageDisplayValidator validator = _messageManager.DisplayValidator;
                if (_gameManager.IsPlanetCompletionReady && Time.timeScale > 0f && !_loadingScreen.IsShowing &&
                    !validator.IsModalWindowOpen && !validator.IsAdvertisementOpen && !validator.IsDialogOpen &&
                    !_dialogManager.IsRunning && !_messageManager.HasActiveMessages && !IsTutorialActive())
                {
                    break;
                }
                yield return _purchaseRetryDelay;
            }

            _purchaseVideoRoutine = null;
            if (isActiveAndEnabled && !_showing && !_transitionRequested)
                ShowCompletionVideo();
        }

        public void ShowCompletionVideo()
        {
            if (!isActiveAndEnabled || _showing || _transitionRequested || _purchaseInProgress || _purchaseVideoRoutine != null)
                return;
            if (!HasConfiguration())
            {
                Debug.LogWarning("[PlanetCompletion] Assign the scene references, video and dialogue keys.", this);
                return;
            }
            if (!CanStart())
                return;

            _confirmedTargetSceneName = null;
            TryShow();
        }

        private bool CanStart()
        {
            if (!isActiveAndEnabled || _showing || _transitionRequested ||
                (_closeVideoInsteadOfSceneTransition && _gameManager.PlanetCompletionVideoConfirmed) ||
                !_gameManager.IsPlanetCompletionReady || !ResolveInfrastructure() || IsTutorialActive() ||
                Time.timeScale <= 0f || _loadingScreen.IsShowing || _videoView == null || !_videoView.IsConfigured ||
                _videoView.gameObject.activeSelf ||
                (_videoView.transform.parent != null && !_videoView.transform.parent.gameObject.activeInHierarchy) ||
                _dialogManager.IsRunning || _messageManager.DisplayValidator.IsDialogOpen ||
                _messageManager.DisplayValidator.IsAdvertisementOpen ||
                _messageManager.GetCurrentMessage(MessageChannel.Dialog) != null ||
                _messageManager.GetCurrentMessage(MessageChannel.Tutorial) != null)
            {
                return false;
            }
            return true;
        }

        private bool HasDialogTranslations()
        {
            for (int i = 0; i < _dialogTextKeys.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(LeanLocalization.GetTranslationText(_dialogTextKeys[i], null)))
                    return false;
            }
            return true;
        }

        private bool TryShow()
        {
            if (!HasDialogTranslations())
                return false;

            if (_uiController.IsShopDisplayed)
                _uiController.ToggleUpgradeStorePanel();
            if (_uiController.isLevelsDisplayed)
                _uiController.ToggleLevelsPanel();
            if (!CanStart() || _messageManager.DisplayValidator.IsModalWindowOpen)
                return false;

            _activeDialog = new DialogData
            {
                DialogId = _dialogId,
                Owner = this,
                VideoView = _videoView.DialogView
            };
            for (int i = 0; i < _dialogTextKeys.Count; i++)
            {
                _activeDialog.ListDialogLine.Add(new DialogLine
                {
                    Text = LeanLocalization.GetTranslationText(_dialogTextKeys[i], null)
                });
            }

            _showing = true;
            _videoView.DialogView.SetPortraitHidden(true);
            DialogData dialog = _activeDialog;
            _videoView.Show(_videoClip, _dialogId,
                canSkip: false, onVideoCompleted: null, onCompleted: HandleConfirmed, loopUntilConfirmed: true,
                onPlaybackReady: () =>
                {
                    if (_showing && ReferenceEquals(_activeDialog, dialog) &&
                        !_dialogManager.StartDialog(dialog))
                        StopPresentation();
                });
            if (_showing && _videoView.isActiveAndEnabled)
            {
                _videoView.SetConfirmationHandler(TryConfirm);
                return true;
            }

            StopPresentation();
            return false;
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
            if (!ReferenceEquals(dialog, _activeDialog))
                return;
            StopPresentation();
        }

        private bool TryConfirm()
        {
            if (!_showing || _activeDialog != null || !_gameManager.IsPlanetCompletionReady ||
                Time.timeScale <= 0f || _messageManager == null ||
                _loadingScreen == null || _loadingScreen.IsShowing || IsTutorialActive() ||
                _messageManager.DisplayValidator.IsAdvertisementOpen)
            {
                return false;
            }

            if (_closeVideoInsteadOfSceneTransition)
                return _gameManager.TryConfirmPlanetCompletion();

            if (!TryResolveTargetScene(out string targetSceneName))
                return false;
            if (!_gameManager.TryConfirmPlanetCompletion())
                return false;

            _confirmedTargetSceneName = targetSceneName;
            return true;
        }

        private bool TryResolveTargetScene(out string sceneName)
        {
            sceneName = null;
            if (string.IsNullOrWhiteSpace(_targetSceneName) ||
                !Application.CanStreamedLevelBeLoaded(_targetSceneName) ||
                !LastSceneLoader.TryGetSceneId(_targetSceneName, out _))
            {
                return false;
            }

            string targetSceneName = _gameManager.CanAccessPlanetScene(_targetSceneName)
                ? _targetSceneName
                : FallbackSceneName;
            if (!Application.CanStreamedLevelBeLoaded(targetSceneName) ||
                !_gameManager.CanAccessPlanetScene(targetSceneName))
            {
                return false;
            }

            sceneName = targetSceneName;
            return true;
        }

        private void HandleConfirmed()
        {
            if (_closeVideoInsteadOfSceneTransition)
            {
                StopPresentation();
                return;
            }

            _showing = false;
            _transitionRequested = true;
            _loadingScreen.LoadBuiltInScene(_confirmedTargetSceneName);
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
    }
}
