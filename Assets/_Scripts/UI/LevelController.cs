using DG.Tweening;
using Firebase.Analytics;
using Lean.Localization;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
//using UnityEngine.AddressableAssets;
//using UnityEngine.ResourceManagement.AsyncOperations;
//using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelController : MonoBehaviour
{
    [SerializeField] private List<Button> _buyButtons;
    [SerializeField] private List<Button> _levelButtons;

    [Serializable]
    private struct CollectButtonBinding
    {
        public Button Button;
        public int SceneBuildIndex;
    }

    [SerializeField] private OfflinePlanetCatalog _offlinePlanetCatalog;
    [SerializeField] private List<CollectButtonBinding> _collectButtons = new();

    [SerializeField] private Color disabledColor = new Color(1, 1, 1, 0.5f);
    [SerializeField] private Color enabledColor = Color.white;

    [SerializeField] private GameObject levelInfo;
    [SerializeField] private bool isMetaPlanet = false;

    private CanvasGroup tipCanvasGroup;
    private RectTransform tipRectTransform;
    private Vector2 originalPosition;
    private float duration = 0.5f;
    private bool isHidingTip = false;

    [SerializeField] private double nextPlanetPrice;

    private GeneralGameData generalData;
    private GameData data;

    //private AsyncOperationHandle<SceneInstance> loadHandle;
    public event Action<double> OnNextPlanetPurchased;
    private int level;
    private Coroutine _moneyChecker;

    [Header("Money Checker")]
    [SerializeField] private GameObject _moneyDependentGO;
    [SerializeField] private float _checkInterval = 0.5f;

    private const int FreeScenesCount = 2;
    private const int FirstPaidSceneIndex = 2;

    private void Awake()
    {
        tipRectTransform = levelInfo.GetComponent<RectTransform>();
        tipCanvasGroup = levelInfo.GetComponent<CanvasGroup>();
        originalPosition = tipRectTransform.anchoredPosition;
    }

    private void Start()
    {
        if (!LastSceneLoader.TryGetSceneId(
                gameObject.scene.name,
                out int sceneId))
        {
            Debug.LogError(
                $"[LevelController] Unknown scene: {gameObject.scene.name}",
                this
            );

            return;
        }

        level = sceneId + 1;

        Debug.Log("!!!!!!!!!!!!-------------!!!!!!!!!! " + "LevelController /// Start /// Level: " + level);

        UpdateLevelButtons();
        UpdateBuyButtons();

        if (_moneyChecker == null)
            _moneyChecker = StartCoroutine(CheckMoneyRoutine());
    }
    private IEnumerator CheckMoneyRoutine()
    {
        yield return new WaitUntil(() => data != null && generalData != null);

        while (true)
        {
            bool isPaidScene = level >= FirstPaidSceneIndex;

            bool hasEnough =
                isPaidScene &&
                data.Money >= nextPlanetPrice &&
                generalData.ActivePlanet == level;

            if (level == 4)
                hasEnough = SaveSystem.HasPurchasedRobotPartsFactory && !SaveSystem.HasPlanetLevel5Progress;

            if (_moneyDependentGO != null)
                _moneyDependentGO.SetActive(hasEnough);

            yield return new WaitForSeconds(_checkInterval);
        }
    }

    private void UpdateLevelButtons()
    {
        RefreshCollectButtons();

        if (generalData == null)
            return;

        for (int i = 0; i < _levelButtons.Count; i++)
        {
            int sceneIndex = i + 1;

            bool isUnlocked = IsSceneUnlocked(sceneIndex, generalData);
            if (sceneIndex == 4)
                isUnlocked &= SaveSystem.HasPlanetLevel5Progress;

            _levelButtons[i].interactable = isUnlocked;

            ColorBlock colors = _levelButtons[i].colors;
            colors.normalColor = isUnlocked ? enabledColor : disabledColor;
            colors.pressedColor = isUnlocked ? enabledColor : disabledColor;
            colors.highlightedColor = isUnlocked ? enabledColor : disabledColor;
            colors.selectedColor = isUnlocked ? enabledColor : disabledColor;
            colors.disabledColor = disabledColor;

            _levelButtons[i].colors = colors;
        }
    }

    private void UpdateBuyButtons()
    {
        if (generalData == null)
            return;

        for (int i = 0; i < _buyButtons.Count; i++)
        {
            int paidSceneIndex = FirstPaidSceneIndex + i;

            bool alreadyPurchased = generalData.ActivePlanet > paidSceneIndex;
            bool isCurrentPurchase =
                level == paidSceneIndex &&
                generalData.ActivePlanet == paidSceneIndex;

            bool hasEnoughMoney = data != null && data.Money >= nextPlanetPrice;
            bool isActive = isCurrentPurchase && hasEnoughMoney;

            if (paidSceneIndex == 4)
            {
                alreadyPurchased = SaveSystem.HasPlanetLevel5Progress;
                isActive = SaveSystem.HasPurchasedRobotPartsFactory;
                _buyButtons[i].interactable = isActive;
            }

            _buyButtons[i].gameObject.SetActive(!alreadyPurchased);

            ColorBlock colors = _buyButtons[i].colors;
            colors.normalColor = isActive ? enabledColor : disabledColor;
            colors.pressedColor = isActive ? enabledColor : disabledColor;
            colors.highlightedColor = isActive ? enabledColor : disabledColor;
            colors.selectedColor = isActive ? enabledColor : disabledColor;
            colors.disabledColor = disabledColor;

            _buyButtons[i].colors = colors;
        }
    }

    public void PurchaseNextPlanet()
    {
        if (data == null || generalData == null)
            return;

        if (level == 4)
        {
            LoadSceene(4);
            return;
        }

        int buyButtonIndex = level - FirstPaidSceneIndex;

        bool validButtonIndex =
            buyButtonIndex >= 0 &&
            buyButtonIndex < _buyButtons.Count;

        bool canPurchase =
            validButtonIndex &&
            data.Money >= nextPlanetPrice &&
            generalData.ActivePlanet == level;

        if (!canPurchase)
        {
            ShowTip();
            return;
        }

        OnNextPlanetPurchased?.Invoke(nextPlanetPrice);
        _buyButtons[buyButtonIndex].gameObject.SetActive(false);

        int planetNumber = level + 1;
        FirebaseAnalytics.LogEvent("bought_planet_" + planetNumber);

        UpdateLevelButtons();
        UpdateBuyButtons();
    }

    internal static bool IsSceneUnlocked(int sceneId, GeneralGameData generalData)
    {
        return generalData != null && LastSceneLoader.GetSceneName(sceneId) != null &&
            (sceneId == 4
                ? SaveSystem.HasPurchasedRobotPartsFactory
                : sceneId < FreeScenesCount || generalData.ActivePlanet > sceneId);
    }

    public void LoadSceene(int sceneIndex)
    {
        if (generalData == null)
            return;

        string sceneName = LastSceneLoader.GetSceneName(sceneIndex);

        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError(
                $"[LevelController] Unknown scene ID: {sceneIndex}",
                this
            );

            return;
        }

        if (IsSceneUnlocked(sceneIndex, generalData))
        {
            if (!GameManager.TryPrepareSceneChange(out GameManager context))
                return;
            try
            {
                SceneManager.LoadScene(sceneName);
            }
            catch (Exception exception)
            {
                context?.ResumeAfterCancelledSceneChange();
                Debug.LogException(exception, this);
                return;
            }

            Debug.Log(
                "LevelController /// LoadSceene /// Scene: " +
                sceneName
            );
        }
        else
        {
            ShowTip();
        }
    }

    public void LoadNewScene(int sceneID)
    {
        if (SceneUtility.GetScenePathByBuildIndex(sceneID).EndsWith("/PlanetLevel5.unity", StringComparison.Ordinal))
        {
            LoadSceene(4);
            return;
        }
        SceneManager.LoadScene(sceneID);
    }

    public void PrepareGameData(GeneralGameData generalGameData, GameData gameData)
    {
        generalData = generalGameData;
        data = gameData;
        UpdateLevelButtons();
        UpdateBuyButtons();
    }

    public void ShowTip()
    {
        if (isHidingTip)
        {
            DOTween.Sequence()
                .AppendInterval(duration)
                .OnComplete(() => ShowTip());
            return;
        }

        levelInfo.SetActive(true);

        float startX = originalPosition.x + 100f;
        tipRectTransform.anchoredPosition = new Vector2(startX, originalPosition.y);
        tipCanvasGroup.alpha = 0f;

        Sequence sequence = DOTween.Sequence();
        sequence.Append(tipRectTransform.DOAnchorPosX(originalPosition.x, duration));
        sequence.Join(tipCanvasGroup.DOFade(1f, duration));

        StartCoroutine(HideTip());
    }

    private IEnumerator HideTip()
    {
        yield return new WaitForSeconds(2f);
        isHidingTip = true;
        Sequence sequence = DOTween.Sequence();
        sequence.Append(tipRectTransform.DOAnchorPosX(originalPosition.x + 100f, duration));
        sequence.Join(tipCanvasGroup.DOFade(0f, duration));
        sequence.OnComplete(() =>
        {
            levelInfo.SetActive(false);
            isHidingTip = false;
        });
    }

    public void RefreshCollectButtons()
    {
        if (_collectButtons == null)
            return;

        foreach (var binding in _collectButtons)
        {
            Button button = binding.Button;

            if (button == null)
                continue;

            bool hasReward = HasCollectReward(binding.SceneBuildIndex);

            button.interactable = hasReward;
            button.gameObject.SetActive(hasReward);
        }
    }

    private bool HasCollectReward(int sceneIndex)
    {
        if (generalData == null ||
            !generalData.OfflinePlanetRewardsEnabled ||
            generalData.OfflinePlanetRewards == null ||
            _offlinePlanetCatalog == null ||
            _offlinePlanetCatalog.Planets == null)
        {
            return false;
        }

        bool isUnlocked = IsSceneUnlocked(sceneIndex, generalData);

        if (!isUnlocked)
            return false;

        OfflinePlanetEntry planet = _offlinePlanetCatalog.Planets.Find(
            p => p != null && p.SceneBuildIndex == sceneIndex);

        if (planet == null)
            return false;

        foreach (var reward in generalData.OfflinePlanetRewards)
        {
            if (reward != null &&
                reward.PlanetKey == planet.SaveKey &&
                reward.CreditedSeconds >= 60 &&
                reward.MoneyX1 >= 0d &&
                !double.IsNaN(reward.MoneyX1) &&
                !double.IsInfinity(reward.MoneyX1) &&
                reward.DiamondsX1 >= 0d &&
                !double.IsNaN(reward.DiamondsX1) &&
                !double.IsInfinity(reward.DiamondsX1) &&
                (reward.MoneyX1 > 0d || reward.DiamondsX1 > 0d))
            {
                return true;
            }
        }

        return false;
    }

}
