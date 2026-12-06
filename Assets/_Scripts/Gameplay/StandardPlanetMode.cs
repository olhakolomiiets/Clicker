using System.Collections.Generic;
using UnityEngine;

public class StandardPlanetMode : MonoBehaviour, IPlanetMode
{
    [SerializeField] private GameUI _gameUI;
    [SerializeField] private GameRules _gameRules;

    [SerializeField] private List<ItemData> _creationItemsDataList;
    [SerializeField] private List<int> _creationItemsCount = new();

    [SerializeField] private List<UpgradeItemData> _upgradeItemsDataList;
    [SerializeField] private List<int> _upgradeItemCount = new();

    [SerializeField] private PassiveIncome _passiveIncome;
    [SerializeField] private LevelController _levelController;
    [SerializeField] private RewardsManager _rewardsManager;
    [SerializeField] private RewardTimers _rewardTimers;

    private GameData _gameData;
    private GeneralGameData _generalGameData;

    public void Initialize(GeneralGameData generalGameData)
    {
        _generalGameData = generalGameData;

        PrepareGameData();
        PrepareUI();

        _gameRules.PrepareGameData(_gameData, _generalGameData, _rewardTimers);
    }

    public void UpdateData()
    {
        _gameRules.SendDataUpdate();
    }

    public void Load(string data)
    {
        Load(data, null);
    }

    internal void Load(string data, System.Action beforeApplyAdaptedData)
    {
        if (!string.IsNullOrEmpty(data))
            _gameRules.LoadPlanet(data, beforeApplyAdaptedData);

        _creationItemsCount = _gameData.ItemCount;
        _upgradeItemCount = _gameData.UpgradeItemCount;

        _gameUI.ActivatePurchasedCreationObject(_creationItemsCount);
        _gameUI.ActivatePurchasedUpgradeObject(_upgradeItemCount);
    }

    public string Save()
    {
        return _gameData.GetSaveData();
    }

    internal bool HasInitializedIapData => _gameData != null;
    internal bool PlanetCompletionVideoConfirmed
    {
        get => _gameData != null && _gameData.PlanetCompletionVideoConfirmed;
        set => _gameData.PlanetCompletionVideoConfirmed = value;
    }

    internal bool PlanetLevel5IntroConfirmed
    {
        get => _gameData != null && _gameData.PlanetLevel5IntroConfirmed;
        set => _gameData.PlanetLevel5IntroConfirmed = value;
    }

    public void ApplySavedIapMoney(double money)
    {
        _gameData.Money = money;
    }

    private void PrepareGameData()
    {
        _gameData = new GameData
        {
            ItemDataList = _creationItemsDataList,
            UpgradeItemDataList = _upgradeItemsDataList
        };
    }

    private void PrepareUI()
    {
        _gameUI.PrepareCreationUI(_creationItemsDataList);
        _gameUI.PrepareUpgradeUI(_upgradeItemsDataList);

        _gameUI.OnProgressButtonClicked += _gameRules.HandleStartItemProgress;
        _gameUI.OnWorkFinished += _gameRules.IncreaseScore;
        _gameUI.OnWorkFinished += _gameRules.HandleManager;
        _gameUI.OnUpgradeItemPurchased += _gameRules.HandleDiamondsUpgrade;
        _gameUI.OnBuyButonClicked += _gameRules.HandleUpgrade;
        _gameUI.OnActivationPremium += _gameRules.HandlePremiumManager;
        _gameUI.OnPurchaseItemFirstTime += _gameRules.PurchaseItemFirstTime;
        _gameUI.OnManagerPurchased += _gameRules.HandleManagerPurchased;
        _gameRules.OnItemFirstPurchaseConfirmed += SaveFactoryPurchase;

        _gameRules.OnModifyManagerAvailability += _gameUI.UpdateManagerAvailability;
        _gameRules.OnActivateItem += _gameUI.ActivateItem;
        _gameRules.OnStartWorkOnItem += _gameUI.StartWorkOnItem;
        _gameRules.OnToggleItemActivationState += _gameUI.ToggleItemActiveState;
        _gameRules.OnUpdateData += _gameUI.UpdateUI;
        _gameRules.OnUpdateUpgradeData += _gameUI.UpdateUpgradeUI;

        _gameRules.OnUpdateGameData += _passiveIncome.PrepareGameData;
        _gameRules.OnActivatePassiveIncome += _passiveIncome.ActivatePassiveIncome;
        _passiveIncome.OnEarningPassiveIncome += _gameRules.GetPassiveIncome;
        _passiveIncome.OnPassiveIncomeQuotePrepared += _gameRules.SetPassiveIncomeQuote;

        _passiveIncome.OnClaimChestReward += _gameRules.ClaimChestReward;

        _gameRules.SetPassiveIncomeTimeConfig(_passiveIncome.ExtraTimeConfig);
        _passiveIncome.OnGetPassiveIncomeExtraTime -= _gameRules.UpdatePassiveIncomeTime;

        _passiveIncome.OnGetPassiveIncomeExtraTime += _gameRules.UpdatePassiveIncomeTime;

        _gameRules.OnUpdateGameData += _levelController.PrepareGameData;
        _levelController.OnNextPlanetPurchased += _gameRules.HandlePlanet;

        // Astronaut rewards
        _rewardsManager.OnEarningReward += _gameRules.GetReward;
        _rewardsManager.OnEarningDiamonds += _gameRules.GetDiamonds;

        // Coins offer
        _rewardTimers.OnActivatedCoinsRewardButton.AddListener(PrepareCoinsReward);

        // Advertisement booster
        _rewardTimers.OnSetBoosterTimer += _gameRules.GetCoinsBooster;
        _rewardTimers.OnEndBoosterTimer += _gameRules.DisableCoinsBooster;
    }

    private void PrepareCoinsReward()
    {
        _rewardsManager.PrepareRewardData(_gameData.MoneyPerSec);
    }

    private void SaveFactoryPurchase(int index)
    {
        if (gameObject.scene.name == "PlanetLevel4" && index == SaveSystem.RobotPartsFactoryCreationIndex &&
            GameManager.TryGetSceneContext(out GameManager context) && context != null &&
            context.TrySaveCurrentContext())
        {
            _gameRules.SendDataUpdate();
        }
    }

    public void AddPurchasedPack(double coins, double diamonds)
    {
        _gameRules.GetPurchasedProduct(coins, diamonds);
    }

    public void AddPurchasedDiamonds(double diamonds)
    {
        _gameRules.GetPurchasedProduct(diamonds);
    }

    public void ActivatePurchasedBooster()
    {
        _gameRules.GetPurchasedBooster();
    }

    public void SetPassiveIncomeSaver(System.Action saver)
    {
        _gameRules.SetPassiveIncomeSaver(saver);
    }

    public void TryActivatePassiveIncome()
    {
        _gameRules.TryActivatePassiveIncome();
    }

    private void OnDestroy()
    {
        _gameRules.OnItemFirstPurchaseConfirmed -= SaveFactoryPurchase;
        if (_rewardsManager != null)
        {
            _rewardsManager.OnEarningReward -= _gameRules.GetReward;
            _rewardsManager.OnEarningDiamonds -= _gameRules.GetDiamonds;
        }

        if (_rewardTimers != null)
        {
            _rewardTimers.OnActivatedCoinsRewardButton.RemoveListener(PrepareCoinsReward);
            _rewardTimers.OnSetBoosterTimer -= _gameRules.GetCoinsBooster;
            _rewardTimers.OnEndBoosterTimer -= _gameRules.DisableCoinsBooster;
        }
    }
}
