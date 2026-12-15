using System;
using System.Collections.Generic;
using Firebase.Analytics;
using PlanetBuilder.Messages.Tutorial;
using UnityEngine;
using UnityEngine.SceneManagement;
using Samples.Purchasing.IAP5.Demo;

public partial class GameManager : MonoBehaviour
{
    [SerializeField] private SaveSystem _saveSystem;

    [Header("Planet Mode")]
    [SerializeField] private MonoBehaviour _planetModeBehaviour;

    [Space(10)]
    [SerializeField] private PurchaseManager _purchaseManager;

    [Header("Meta Upgrade Effects")]
    [SerializeField]
    private List<MetaUpgradeItemData> _metaUpgradeConfigs = new();

    private IPlanetMode _planetMode;
    private GeneralGameData _generalGameData;

    private bool _isGameSaved = true;

    private bool _isPlanetDataRestored;
    internal bool IsPlanetDataRestored
    {
        // A saved, departing Meta context must not accept changes while the scene loads.
        get => _isPlanetDataRestored &&
            !(_planetMode is MetaPlanetMode && _isGameSaved && !_iapGameContextReady);
        private set => _isPlanetDataRestored = value;
    }
    internal event Action OnPlanetDataRestored;
    internal bool IsPlanetCompletionReady => IsPlanetDataRestored &&
        !_iapApplicationPaused && isActiveAndEnabled && _planetMode is StandardPlanetMode &&
        !SaveSystem.IsRecoveryRequired;
    internal bool PlanetCompletionVideoConfirmed =>
        _planetMode is StandardPlanetMode mode && mode.PlanetCompletionVideoConfirmed;

    [SerializeField] private OfflinePlanetCatalog _offlinePlanetCatalog;
    private static string _observedOfflineExitTime;
    private static DateTime _observedOfflineReturnUtc;

    [Header("Passive Income Chest")]
    [SerializeField] private PassiveIncomeChestController _passiveIncomeChestController;

    private bool _iapGameContextReady;
    private static bool _iapApplicationPaused;

    public enum IapGrantResult
    {
        Granted,
        AlreadyProcessed,
        Deferred,
        UnsupportedProduct
    }

    private const string GearsSaveKey = "SavelPlanetLevel1";
    private const string BatteriesSaveKey = "SavelPlanetLevel3";
    private const string LikesSaveKey = "SavelPlanetLevel4";

    private readonly struct IapReward
    {
        public readonly double Diamonds;
        public readonly string PlanetKey;
        public readonly double Money;
        public readonly bool StarterPackPurchased;
        public readonly bool SpecialOfferPurchased;
        public readonly bool AdsRemoved;
        public readonly bool CoinsBoosterPurchased;

        public IapReward(double diamonds = 0, string planetKey = null, double money = 0,
            bool starterPackPurchased = false, bool specialOfferPurchased = false, bool adsRemoved = false,
            bool coinsBoosterPurchased = false)
        {
            Diamonds = diamonds;
            PlanetKey = planetKey;
            Money = money;
            StarterPackPurchased = starterPackPurchased;
            SpecialOfferPurchased = specialOfferPurchased;
            AdsRemoved = adsRemoved;
            CoinsBoosterPurchased = coinsBoosterPurchased;
        }
    }

    private void OnEnable()
    {
        IsPlanetDataRestored = false;
        _iapGameContextReady = false;
        if (gameObject.scene.name == "PlanetLevel5" && !SaveSystem.HasPurchasedRobotPartsFactory)
        {
            Debug.LogWarning("[PlanetLevel5] RobotPartsFactory is required; returning to PlanetMeta.", this);
            SceneManager.LoadScene("PlanetMeta");
            return;
        }
        _generalGameData = new GeneralGameData();

        _planetMode = _planetModeBehaviour as IPlanetMode;

        if (_planetMode == null)
        {
            Debug.LogError($"{nameof(_planetModeBehaviour)} must implement IPlanetMode");
            return;
        }

        if (!TryRestoreSaveData(
                initializeMode: true,
                prepareOfflineRewards:
                    !_iapApplicationPaused &&
                    _observedOfflineReturnUtc == DateTime.MinValue))
        {
            return;
        }

        ConnectPurchaseManager();

#if UNITY_EDITOR
            if (_planetMode is StandardPlanetMode)
            {
                var catalog = _offlinePlanetCatalog;

                if (catalog == null)
                {
                    Debug.LogError("[OfflineIncomeTest] Catalog not found");
                }
                else
                {
                    var entry = catalog.Planets.Find(p => p != null && p.SaveKey == _saveSystem.PlanetSaveKey);

                    if (entry == null)
                    {
                        Debug.LogError("[OfflineIncomeTest] Planet not found in catalog");
                    }
                    else
                    {
                        GameDataSave snapshot = JsonUtility.FromJson<GameDataSave>(_planetMode.Save());

                        bool success = OfflinePlanetIncomeCalculator.TryCalculate(
                            entry,
                            snapshot,
                            _generalGameData.MetaUpgradeEffects,
                            out double calculated,
                            out string error);

                        if (!success)
                        {
                            Debug.LogError($"[OfflineIncomeTest] {error}");
                        }
                        else
                        {
                            double expected = snapshot.MoneyPerSec;

                            double tolerance = System.Math.Max(
                                1e-9,
                                System.Math.Abs(expected) * 1e-12);

                            bool matched =
                                System.Math.Abs(expected - calculated) <= tolerance;

                            Debug.Log(
                                $"[OfflineIncomeTest] Planet={entry.SaveKey} | " +
                                $"GameRules={expected:R} | " +
                                $"OfflineCalculator={calculated:R} | " +
                                $"Match={matched}"
                            );
                        }
                    }
                }
            }
#endif

#if UNITY_EDITOR
        if (gameObject.scene.name == "PlanetMeta")
        {
            TestOfflinePlanetIncomes();
        }
#endif

        if (_planetMode is StandardPlanetMode standardMode)
        {
            standardMode.SetPassiveIncomeSaver(SavePassiveIncomeReward);

            _passiveIncomeChestController?.Initialize(_generalGameData, _saveSystem,
                FindOfflinePlanet(_saveSystem.PlanetSaveKey));

            standardMode.TryActivatePassiveIncome();
        }

        string sceneName = gameObject.scene.name;
        if (LastSceneLoader.TryGetSceneId(sceneName, out int sceneId))
        {
            bool shouldSave = sceneName == "PlanetLevel1" && MetaPlanetTutorialController.ConfirmFirstPlanetArrival();

            if (!PlayerPrefs.HasKey("SavedScene") || PlayerPrefs.GetInt("SavedScene") != sceneId)
            {
                PlayerPrefs.SetInt("SavedScene", sceneId);
                shouldSave = true;
            }

            if (shouldSave)
            {
                try
                {
                    _saveSystem.Flush();
                }
                catch (Exception exception)
                {
                    InvalidateSaveData();
                    Debug.LogException(exception, this);
                    return;
                }
            }
        }

        // Journal recovery can finish after the shop's OnEnable.
        if (SaveSystem.HasPurchasedCoinsBooster || SaveSystem.HasRemovedAds)
            RefreshIapShop(SaveSystem.HasRemovedAds);

        _iapGameContextReady = true;

        if (!_iapApplicationPaused)
            PaywallManager.Instance?.RegisterGameContext(this);
    }

    private void ConnectPurchaseManager()
    {
        _purchaseManager.OnPurchasingPack += _planetMode.AddPurchasedPack;
        _purchaseManager.OnPurchasingDiamonds += _planetMode.AddPurchasedDiamonds;
        _purchaseManager.OnPurchasingBooster += _planetMode.ActivatePurchasedBooster;
    }

    public IapGrantResult GrantIapPurchase(string store, string transactionId, string productId)
    {
        if (SaveSystem.IsRecoveryRequired)
        {
            UnregisterIapGameContext();
            return IapGrantResult.Deferred;
        }

        if (!HasReadyIapGameContext())
            return IapGrantResult.Deferred;

        if (_saveSystem.IsIapTransactionProcessed(store, transactionId, productId))
            return IapGrantResult.AlreadyProcessed;

        if (GetIapReward(productId) is not IapReward reward)
            return IapGrantResult.UnsupportedProduct;

        StandardPlanetMode openPlanet = null;
        string planetSnapshot = null;
        SaveSystem.SaveSource planetSource = null;
        SaveSystem.SaveSource generalSource = null;
        double updatedMoney = 0d;
        if (reward.PlanetKey != null)
        {
            GameDataSave planetSave;
            if (reward.PlanetKey == _saveSystem.PlanetSaveKey)
            {
                openPlanet = _planetMode as StandardPlanetMode;
                if (openPlanet == null || !openPlanet.HasInitializedIapData)
                    return IapGrantResult.Deferred;

                planetSource = _saveSystem.GetPlanetSource();
                planetSave = JsonUtility.FromJson<GameDataSave>(_planetMode.Save());
            }
            else if (!OfflinePlanetSaveReader.TryRead(_saveSystem, FindOfflinePlanet(reward.PlanetKey),
                out planetSave, out planetSource, out _, out _))
            {
                return IapGrantResult.Deferred;
            }

            if (!TryAddIapBalance(planetSave.Money, reward.Money, out updatedMoney))
            {
                return IapGrantResult.Deferred;
            }

            planetSave.Money = updatedMoney;
            planetSnapshot = JsonUtility.ToJson(planetSave);
        }

        string generalSnapshot = null;
        double updatedDiamonds = 0d;
        if (reward.Diamonds > 0d)
        {
            generalSource = _saveSystem.GetGeneralSource();
            var generalSave = JsonUtility.FromJson<GeneralGameDataSave>(_generalGameData.GetSaveData());
            if (!TryAddIapBalance(generalSave.Diamonds, reward.Diamonds, out updatedDiamonds))
                return IapGrantResult.Deferred;

            generalSave.Diamonds = updatedDiamonds;
            generalSnapshot = JsonUtility.ToJson(generalSave);
        }

        bool firstCoinsBoosterPurchase = reward.CoinsBoosterPurchased && !SaveSystem.HasPurchasedCoinsBooster;
        bool saved;
        try
        {
            saved = _saveSystem.SaveIapTransaction(store, transactionId, productId,
                planetKey: reward.PlanetKey,
                planetSnapshot: planetSnapshot,
                generalSnapshot: generalSnapshot,
                starterPackPurchased: reward.StarterPackPurchased,
                specialOfferPurchased: reward.SpecialOfferPurchased,
                adsRemoved: reward.AdsRemoved,
                coinsBoosterPurchased: reward.CoinsBoosterPurchased,
                planetSource: planetSource,
                generalSource: generalSource);
        }
        catch
        {
            if (SaveSystem.IsRecoveryRequired)
                UnregisterIapGameContext();

            throw;
        }

        if (!saved)
            return IapGrantResult.AlreadyProcessed;

        if (reward.Diamonds > 0d)
            _generalGameData.Diamonds = updatedDiamonds;

        openPlanet?.ApplySavedIapMoney(updatedMoney);

        LogIapPurchase(productId, reward, firstCoinsBoosterPurchase);

        try
        {
            _planetMode.UpdateData();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }

        RefreshIapShop(reward.AdsRemoved);

        return IapGrantResult.Granted;
    }

    private void LogIapPurchase(string productId, IapReward reward, bool firstCoinsBoosterPurchase)
    {
        try
        {
            var product = new Parameter("product_id", productId);
            string diamondsEvent = productId switch
            {
                "com.planetclicker.diamonds.small" or "com.planetclicker.diamondspack50" => "money_diamondsPack50_purchased",
                "com.planetclicker.diamonds.medium" or "com.planetclicker.diamondspack100" => "money_diamondsPack100_purchased",
                "com.planetclicker.diamonds.large" or "com.planetclicker.diamondspack300" => "money_diamondsPack300_purchased",
                _ => null
            };

            if (diamondsEvent != null)
            {
                FirebaseAnalytics.LogEvent(diamondsEvent, product, new Parameter("amount", reward.Diamonds));
            }
            else if (reward.StarterPackPurchased || reward.SpecialOfferPurchased)
            {
                string eventName = reward.StarterPackPurchased ? "money_starterPack_purchased" : "money_specialOffer_purchased";
                FirebaseAnalytics.LogEvent(eventName, product, new Parameter("diamonds_amount", reward.Diamonds),
                    new Parameter("gears_amount", reward.Money));
            }
            else if (productId == "com.planetclicker.noads")
            {
                FirebaseAnalytics.LogEvent("no_ads_purchased", product);
            }
            else if (firstCoinsBoosterPurchase)
            {
                FirebaseAnalytics.LogEvent("money_coinsBooster_purchased", product);
            }
            else if (reward.PlanetKey != null)
            {
                string resourceType = reward.PlanetKey switch
                {
                    GearsSaveKey => "gears",
                    BatteriesSaveKey => "batteries",
                    LikesSaveKey => "likes",
                    _ => null
                };

                if (resourceType != null)
                {
                    string packSize = productId.Substring(productId.LastIndexOf('.') + 1);
                    FirebaseAnalytics.LogEvent("money_planetCurrencyPack_purchased", product,
                        new Parameter("resource_type", resourceType), new Parameter("pack_size", packSize),
                        new Parameter("amount", reward.Money));
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }
    }

    internal bool RestoreNoAds(string store, string transactionId)
    {
        if (!HasReadyIapGameContext() || SaveSystem.IsRecoveryRequired)
            return false;

        bool restored;
        try
        {
            restored = _saveSystem.RestoreNoAds(store, transactionId);
        }
        catch
        {
            if (SaveSystem.IsRecoveryRequired)
                UnregisterIapGameContext();

            throw;
        }

        if (restored)
            RefreshIapShop(adsRemoved: true);

        return true;
    }

    private bool HasReadyIapGameContext()
    {
        return IsPlanetDataRestored && _iapGameContextReady && !_iapApplicationPaused && isActiveAndEnabled &&
               _saveSystem != null && _planetModeBehaviour != null && _planetMode != null && _generalGameData != null;
    }

    private void RefreshIapShop(bool adsRemoved)
    {
        if (adsRemoved)
            PurchaseManager.ApplyNoAds();

        try
        {
            if (_purchaseManager != null)
                _purchaseManager.RefreshShopVisibility();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }
    }

    private static bool TryAddIapBalance(double balance, double reward, out double updatedBalance)
    {
        updatedBalance = balance + reward;
        // Reject rounding that changes the whole-unit reward.
        return balance >= 0d && updatedBalance > balance && !double.IsInfinity(updatedBalance) &&
               Math.Abs((updatedBalance - balance) - reward) < 0.5d;
    }

    private static IapReward? GetIapReward(string productId)
    {
        return productId switch
        {
            "com.planetclicker.diamonds.mini" => new IapReward(diamonds: 25),
            "com.planetclicker.diamonds.small" => new IapReward(diamonds: 100),
            "com.planetclicker.diamonds.medium" => new IapReward(diamonds: 250),
            "com.planetclicker.diamonds.large" => new IapReward(diamonds: 600),
            "com.planetclicker.coins.1p.small" => new IapReward(planetKey: GearsSaveKey, money: 600000),
            "com.planetclicker.coins.1p.medium" => new IapReward(planetKey: GearsSaveKey, money: 2100000),
            "com.planetclicker.coins.1p.large" => new IapReward(planetKey: GearsSaveKey, money: 4200000),
            "com.planetclicker.coins.2p.small" => new IapReward(planetKey: BatteriesSaveKey, money: 1200000),
            "com.planetclicker.coins.2p.medium" => new IapReward(planetKey: BatteriesSaveKey, money: 4200000),
            "com.planetclicker.coins.2p.large" => new IapReward(planetKey: BatteriesSaveKey, money: 8400000),
            "com.planetclicker.coins.3p.small" => new IapReward(planetKey: LikesSaveKey, money: 900000),
            "com.planetclicker.coins.3p.medium" => new IapReward(planetKey: LikesSaveKey, money: 3150000),
            "com.planetclicker.coins.3p.large" => new IapReward(planetKey: LikesSaveKey, money: 6300000),
            "com.planetclicker.starterpack.v2" => new IapReward(diamonds: 150, planetKey: GearsSaveKey, money: 3600, starterPackPurchased: true),
            "com.planetclicker.specialoffer.v2" => new IapReward(diamonds: 50, planetKey: GearsSaveKey, money: 1200, specialOfferPurchased: true, adsRemoved: true),
            "com.planetclicker.noads" => new IapReward(adsRemoved: true),
            "com.planetclicker.coinsbooster" => new IapReward(coinsBoosterPurchased: true),
            "com.planetclicker.diamondspack50" => new IapReward(diamonds: 50),
            "com.planetclicker.diamondspack100" => new IapReward(diamonds: 100),
            "com.planetclicker.diamondspack300" => new IapReward(diamonds: 300),
            "com.planetclicker.starterpack" => new IapReward(diamonds: 50, planetKey: GearsSaveKey, money: 50000, starterPackPurchased: true),
            "com.planetclicker.specialoffer" => new IapReward(diamonds: 50, planetKey: GearsSaveKey, money: 50000, specialOfferPurchased: true, adsRemoved: true),
            _ => null
        };
    }

    internal void InvalidateSaveData()
    {
        IsPlanetDataRestored = false;
        UnregisterIapGameContext();
    }

    internal bool TrySaveCurrentContext()
    {
        _isGameSaved = false;
        if (!_isPlanetDataRestored || SaveSystem.IsRecoveryRequired)
            return false;
        try
        {
            if (_planetMode is MetaPlanetMode metaMode)
                metaMode.SaveMetaProgress();
            SaveSystem.SaveSource planetSource = _saveSystem.GetPlanetSource();
            SaveSystem.SaveSource generalSource = _saveSystem.GetGeneralSource();
            _saveSystem.SaveContext(new List<string> { _planetMode.Save() },
                new List<string> { _generalGameData.GetSaveData() }, planetSource, generalSource);
            _saveSystem.Flush();
            _isGameSaved = true;
            return true;
        }
        catch (Exception exception)
        {
            InvalidateSaveData();
            Debug.LogException(exception, this);
            return false;
        }
    }

    internal bool HasPendingMetaPlacement
    {
        get
        {
            if (_planetMode is not MetaPlanetMode)
                return false;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                foreach (var rotator in root.GetComponentsInChildren<MetaObjectPlaceRotator>(true))
                    if (rotator.isRotating)
                        return true;
            return false;
        }
    }

    internal static bool TryGetSceneContext(out GameManager context)
    {
        context = null;
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (GameManager candidate in root.GetComponentsInChildren<GameManager>(true))
            {
                if (context != null)
                {
                    Debug.LogError($"[SceneTransition] Multiple GameManagers in '{scene.name}'.");
                    return false;
                }
                context = candidate;
            }
        }
        if (context == null && LastSceneLoader.TryGetSceneId(scene.name, out _))
        {
            Debug.LogError($"[SceneTransition] GameManager is missing in '{scene.name}'.");
            return false;
        }
        return true;
    }

    internal static bool TryPrepareSceneChange(out GameManager context)
    {
        return TryGetSceneContext(out context) &&
            (context == null || context.TryPrepareSceneChange());
    }

    internal bool TryPrepareSceneChange()
    {
        if (!IsPlanetDataRestored || _iapApplicationPaused || SaveSystem.IsRecoveryRequired)
            return false;
        if (HasPendingMetaPlacement)
        {
            Debug.LogWarning("[SceneTransition] Meta object placement must finish before leaving.", this);
            return false;
        }
        if (!TrySaveCurrentContext())
            return false;
        if (_planetMode is MetaPlanetMode)
            UnregisterIapGameContext();
        else
            // Ordinary planets keep producing until their existing OnDisable save.
            _isGameSaved = false;
        return true;
    }

    internal void ResumeAfterCancelledSceneChange()
    {
        // A failed write still requires restoration; cancellation must not clear that protection.
        if (!_isPlanetDataRestored || SaveSystem.IsRecoveryRequired || !isActiveAndEnabled)
            return;
        _isGameSaved = false;
        _iapGameContextReady = true;
        if (!_iapApplicationPaused)
            PaywallManager.Instance?.RegisterGameContext(this);
    }

    private void UnregisterIapGameContext()
    {
        _iapGameContextReady = false;
        PaywallManager.Instance?.UnregisterGameContext(this);
    }

    [RuntimeInitializeOnLoadMethod(
    RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOfflineCaptureObservation()
    {
        _observedOfflineExitTime = null;
        _observedOfflineReturnUtc = DateTime.MinValue;
        _iapApplicationPaused = false;
    }

    private DateTime ObserveOfflineReturnUtc(DateTime utcNow)
    {
        if (_observedOfflineReturnUtc == DateTime.MinValue ||
            _observedOfflineExitTime != _generalGameData.ExitTime)
        {
            return utcNow;
        }

        return _observedOfflineReturnUtc;
    }

    private OfflinePlanetEntry FindOfflinePlanet(string saveKey)
    {
        return _offlinePlanetCatalog?.Planets?.Find(p => p != null && p.SaveKey == saveKey);
    }

    private bool CaptureOfflinePlanetRewards(
        DateTime utcNow,
        out bool changed)
    {
        changed = false;

        if (_offlinePlanetCatalog == null ||
            _offlinePlanetCatalog.PassiveIncomeConfig == null ||
            _offlinePlanetCatalog.Planets == null ||
            _offlinePlanetCatalog.Planets.Count == 0 ||
            _offlinePlanetCatalog.MetaUpgradeConfigs == null ||
            _offlinePlanetCatalog.MetaUpgradeConfigs.Count == 0)
        {
            Debug.LogError(
                "[OfflinePlanetRewards] Missing planet catalog configuration.");
            return false;
        }

        // Работаем с копией, чтобы при ошибке не сохранять
        // частично рассчитанные награды.
        var working = new GeneralGameData();
        working.SetData(_generalGameData.GetSaveData());

        bool modeChanged = !working.OfflinePlanetRewardsEnabled;
        working.OfflinePlanetRewardsEnabled = true;

        bool captured = working.CaptureOfflineTime(
            utcNow,
            out int newOfflineSeconds);

        if (!captured && !modeChanged)
            return true;

        if (captured && newOfflineSeconds > 0)
        {
            bool? permanentBooster = working.OfflineCoinsBoosterState switch
            {
                1 => false,
                2 => true,
                _ => null
            };

            var effects = new MetaUpgradeEffects();
            effects.Rebuild(_offlinePlanetCatalog.MetaUpgradeConfigs);

            var catalogKeys = new HashSet<string>();
            var rewardKeys = new HashSet<string>();

            foreach (var existing in working.OfflinePlanetRewards)
            {
                if (existing == null ||
                    string.IsNullOrWhiteSpace(existing.PlanetKey) ||
                    string.IsNullOrWhiteSpace(existing.RewardId) ||
                    existing.CreditedSeconds < 0 ||
                    existing.MoneyX1 < 0d ||
                    double.IsNaN(existing.MoneyX1) ||
                    double.IsInfinity(existing.MoneyX1) ||
                    existing.DiamondsX1 < 0d ||
                    double.IsNaN(existing.DiamondsX1) ||
                    double.IsInfinity(existing.DiamondsX1) ||
                    !rewardKeys.Add(existing.PlanetKey))
                {
                    Debug.LogError(
                        "[OfflinePlanetRewards] Invalid saved reward.");
                    return false;
                }
            }

            foreach (OfflinePlanetEntry entry in _offlinePlanetCatalog.Planets)
            {
                if (entry == null ||
                    string.IsNullOrWhiteSpace(entry.SaveKey) ||
                    entry.SceneBuildIndex <= 0 ||
                    !catalogKeys.Add(entry.SaveKey))
                {
                    Debug.LogError(
                        "[OfflinePlanetRewards] Invalid planet catalog entry.");
                    return false;
                }

                bool isUnlocked = LevelController.IsSceneUnlocked(entry.SceneBuildIndex, working);

                if (!isUnlocked)
                    continue;

                OfflinePlanetRewardData reward =
                    working.OfflinePlanetRewards.Find(
                        r => r.PlanetKey == entry.SaveKey);

                if (reward != null && reward.CreditedSeconds >= 60)
                    continue;

                int creditedSeconds = reward?.CreditedSeconds ?? 0;

                int remainingSeconds = Math.Max(
                    0,
                    working.PassiveIncomeTime - creditedSeconds);

                int addedSeconds = Math.Min(
                    newOfflineSeconds,
                    remainingSeconds);

                if (addedSeconds <= 0)
                    continue;

                if (!PlayerPrefs.HasKey(entry.SaveKey))
                {
                    Debug.LogWarning(
                        $"[OfflinePlanetRewards] No save: {entry.SaveKey}");
                    continue;
                }

                if (!OfflinePlanetSaveReader.TryRead(
                        _saveSystem, entry,
                        out GameDataSave planetSave,
                        out string error))
                {
                    Debug.LogError(
                        $"[OfflinePlanetRewards] {entry.SaveKey}: {error}");
                    return false;
                }

                if (!OfflinePlanetIncomeCalculator.TryCalculate(
                        entry,
                        planetSave,
                        effects,
                        out double moneyPerSec,
                        out error,
                        permanentBooster: permanentBooster) ||
                    !OfflinePlanetIncomeCalculator.TryCalculateDiamonds(
                        entry, planetSave, effects, addedSeconds,
                        out double addedDiamonds, out error,
                        _offlinePlanetCatalog.PassiveIncomeConfig.PassiveDiamondsMultiplier))
                {
                    Debug.LogError(
                        $"[OfflinePlanetRewards] {entry.SaveKey}: {error}");
                    return false;
                }

                double moneyX1 =
                    (reward?.MoneyX1 ?? 0d) +
                    addedSeconds * moneyPerSec;

                double diamondsX1 = (reward?.DiamondsX1 ?? 0d) + addedDiamonds;

                double moneyX2 = Math.Truncate(moneyX1) * 2d;
                double moneyX3 = Math.Truncate(moneyX1) * 3d;

                if (double.IsNaN(moneyX1) ||
                    double.IsInfinity(moneyX1) ||
                    double.IsInfinity(moneyX2) ||
                    double.IsInfinity(moneyX3) ||
                    diamondsX1 < 0d ||
                    double.IsNaN(diamondsX1) ||
                    double.IsInfinity(diamondsX1))
                {
                    Debug.LogError(
                        $"[OfflinePlanetRewards] Reward overflow: {entry.SaveKey}");
                    return false;
                }

                if (moneyX1 <= 0d && diamondsX1 <= 0d)
                    continue;

                if (reward == null)
                {
                    reward = new OfflinePlanetRewardData
                    {
                        PlanetKey = entry.SaveKey,
                        RewardId = Guid.NewGuid().ToString("N")
                    };

                    working.OfflinePlanetRewards.Add(reward);
                }

                reward.CreditedSeconds += addedSeconds;
                reward.MoneyX1 = moneyX1;
                reward.MoneyX2 = moneyX2;
                reward.MoneyX3 = moneyX3;
                reward.DiamondsX1 = diamondsX1;
                reward.LastCalculatedExitTime = working.ExitTime;

                Debug.Log(
                    $"[OfflinePlanetRewards] Planet={entry.SaveKey} | " +
                    $"AddedSeconds={addedSeconds} | " +
                    $"TotalSeconds={reward.CreditedSeconds} | " +
                    $"MoneyX1={reward.MoneyX1:R} | " +
                    $"MoneyX2={reward.MoneyX2:R} | " +
                    $"MoneyX3={reward.MoneyX3:R}");
            }
        }

        // Применяем только полностью подготовленные данные.
        _generalGameData.SetData(working.GetSaveData());
        changed = true;

        Debug.Log(
            $"[OfflinePlanetRewards] Prepared | " +
            $"Captured={captured} | " +
            $"NewSeconds={newOfflineSeconds} | " +
            $"Rewards={working.OfflinePlanetRewards.Count}");

        return true;
    }

    private void SavePassiveIncomeReward()
    {
        try
        {
            SaveSystem.SaveSource planetSource = _saveSystem.GetPlanetSource();
            SaveSystem.SaveSource generalSource = _saveSystem.GetGeneralSource();
            _saveSystem.SavePassiveIncomeReward(
                new List<string> { _planetMode.Save() },
                new List<string> { _generalGameData.GetSaveData() },
                planetSource, generalSource);
        }
        catch
        {
            InvalidateSaveData();
            throw;
        }
    }

    public void SaveGame()
    {
        if (!IsPlanetDataRestored)
            return;
        _isGameSaved = false;
        if (_planetMode is MetaPlanetMode)
        {
            TrySaveCurrentContext();
            // A manual checkpoint does not finish the active gameplay session.
            _isGameSaved = false;
        }
        else
            TrySavePlanetSnapshot();
    }

    internal bool TrySavePlanetSnapshot()
    {
        if (!IsPlanetDataRestored ||
            _planetMode == null ||
            SaveSystem.IsRecoveryRequired)
        {
            return false;
        }

        try
        {
            if (_planetMode is MetaPlanetMode metaMode)
                metaMode.SaveMetaProgress();
            SaveSystem.SaveSource source = _saveSystem.GetPlanetSource();
            _saveSystem.SaveThePlanet(new List<string> { _planetMode.Save() }, source);
            return true;
        }
        catch (Exception exception)
        {
            InvalidateSaveData();
            Debug.LogException(exception, this);
            return false;
        }
    }

    private bool TryRestoreSaveData(
        bool initializeMode,
        bool prepareOfflineRewards)
    {
        IsPlanetDataRestored = false;
        _avatarDataReady = false;
        _saveSystem.BindGameContext(this);

        try
        {
            LoadGeneralGameData(out string generalRawJson);

            DateTime returnUtc = DateTime.UtcNow;

            Action applyMetaProgress = (_planetMode as MetaPlanetMode)?.PrepareSaveRestoration(this);
            var effects = new MetaUpgradeEffects();
            effects.Rebuild(_metaUpgradeConfigs);
            applyMetaProgress?.Invoke();
            _generalGameData.MetaUpgradeEffects = effects;

            if (initializeMode)
            {
                if (_planetMode is MetaPlanetMode metaPlanetMode)
                {
                    metaPlanetMode.ConfigureCurrencyExchange(
                        _saveSystem,
                        _offlinePlanetCatalog);
                }

                _planetMode.Initialize(_generalGameData);
            }

            LoadSavedData(out string planetRawJson);
            _saveSystem.ConfirmRestoredContext(planetRawJson, generalRawJson,
                _planetMode is StandardPlanetMode);

            IsPlanetDataRestored = true;

            CompleteMetaPlanetTransition(generalRawJson);
            RestoreAvatarProfile(generalRawJson);

            if (prepareOfflineRewards)
                PrepareOfflinePlanetRewards(returnUtc);

            if (_planetMode is MetaPlanetMode restoredMetaMode)
                restoredMetaMode.UpdateData();
            OnPlanetDataRestored?.Invoke();
            return true;
        }
        catch (Exception exception)
        {
            IsPlanetDataRestored = false;

            UnregisterIapGameContext();
            Debug.LogException(exception, this);

            return false;
        }
    }

    private void CompleteMetaPlanetTransition(string originalRawJson)
    {
        if (SaveSystem.HasCompletedMetaPlanetTransition)
            return;

        SaveSystem.SaveSource source = _saveSystem.GetGeneralSource();
        var snapshot = JsonUtility.FromJson<GeneralGameDataSave>(_generalGameData.GetSaveData());
        if (originalRawJson != null)
        {
            snapshot.ActivePlanet = snapshot.ActivePlanet switch
            {
                1 => 2,
                2 => 3,
                3 => 4,
                _ => throw new InvalidOperationException("Unsupported legacy ActivePlanet value.")
            };
            _saveSystem.RegisterPendingBackup(source.Key, originalRawJson);
        }

        string json = JsonUtility.ToJson(snapshot);
        _saveSystem.SaveGeneralProgress(new List<string> { json }, source,
            completeTransition: true,
            completePlanetTutorial: PlayerPrefs.GetInt(SaveSystem.LegacyTutorialCompletedKey, 0) == 1);
        _generalGameData.SetData(json);
        _planetMode.UpdateData();
    }

    internal bool TryGrantMetaTutorialStartingDiamonds(double amount)
    {
        if (!IsPlanetDataRestored || SaveSystem.IsRecoveryRequired)
            return false;
        try
        {
            if (PlayerPrefs.GetInt(SaveSystem.StartingDiamondsGrantedKey, 0) == 1)
                return true;

            SaveSystem.SaveSource source = _saveSystem.GetGeneralSource();
            var snapshot = JsonUtility.FromJson<GeneralGameDataSave>(_generalGameData.GetSaveData());
            if (!TryAddIapBalance(snapshot.Diamonds, amount, out double diamonds))
                return false;
            snapshot.Diamonds = diamonds;
            string json = JsonUtility.ToJson(snapshot);
            _saveSystem.SaveGeneralProgress(new List<string> { json }, source,
                completeTransition: false, grantStartingDiamonds: true);
            _generalGameData.SetData(json);
            _planetMode.UpdateData();
            return true;
        }
        catch (Exception exception)
        {
            InvalidateSaveData();
            Debug.LogException(exception, this);
            return false;
        }
    }

    public void LoadSavedData()
    {
        LoadSavedData(out _);
    }

    private void LoadSavedData(out string rawJson)
    {
        rawJson = null;
        if (_planetMode == null)
            throw new InvalidOperationException("Planet mode is missing.");

        List<string> data = _saveSystem.LoadPlanet(
            _planetMode is StandardPlanetMode);

        if (data == null)
        {
            throw new InvalidOperationException(
                _saveSystem.LastLoadError ??
                "Planet save could not be loaded.");
        }

        rawJson = _saveSystem.LastPlanetRawJson;
        if (data.Count > 0)
        {
            if (_planetMode is StandardPlanetMode standardMode)
            {
                // Pin this read's wrapper before applying data can invoke other callbacks.
                string originalRawJson = rawJson;
                string saveKey = _saveSystem.PlanetSaveKey;
                standardMode.Load(data[0],
                    () => _saveSystem.RegisterPendingBackup(saveKey, originalRawJson));
            }
            else
            {
                _planetMode.Load(data[0]);
            }
        }
        else if (gameObject.scene.name == "PlanetLevel1" &&
                 _planetMode is StandardPlanetMode firstPlanetMode)
        {
            firstPlanetMode.Load(string.Empty);
        }

        _isGameSaved = false;
    }

    internal bool CanAccessPlanetScene(string sceneName)
    {
        return LastSceneLoader.TryGetSceneId(sceneName, out int sceneId) &&
            LevelController.IsSceneUnlocked(sceneId, _generalGameData);
    }

    internal bool PlanetLevel5IntroConfirmed =>
        _planetMode is StandardPlanetMode mode && mode.PlanetLevel5IntroConfirmed;

    internal bool TryConfirmPlanetLevel5Intro()
    {
        if (gameObject.scene.name != "PlanetLevel5" || !IsPlanetCompletionReady ||
            SaveSystem.IsRecoveryRequired)
            return false;

        StandardPlanetMode mode = (StandardPlanetMode)_planetMode;
        bool previous = mode.PlanetLevel5IntroConfirmed;
        mode.PlanetLevel5IntroConfirmed = true;
        try
        {
            SavePassiveIncomeReward();
            return true;
        }
        catch (Exception exception)
        {
            mode.PlanetLevel5IntroConfirmed = previous;
            Debug.LogException(exception, this);
            return false;
        }
    }

    internal bool TryConfirmPlanetCompletion()
    {
        if (!IsPlanetCompletionReady || _saveSystem == null || _generalGameData == null ||
            SaveSystem.IsRecoveryRequired)
        {
            return false;
        }

        StandardPlanetMode mode = (StandardPlanetMode)_planetMode;
        bool previousConfirmation = mode.PlanetCompletionVideoConfirmed;
        mode.PlanetCompletionVideoConfirmed = true;
        try
        {
            // Reuse the existing journal that durably saves both snapshots together.
            SavePassiveIncomeReward();
            return true;
        }
        catch (Exception exception)
        {
            mode.PlanetCompletionVideoConfirmed = previousConfirmation;
            Debug.LogException(exception, this);
            return false;
        }
    }

    public void SaveGeneralGameData()
    {
        TrySaveGeneralGameData();
    }

    internal bool TrySaveGeneralGameData()
    {
        if (!IsPlanetDataRestored ||
            SaveSystem.IsRecoveryRequired)
        {
            return false;
        }

        try
        {
            SaveSystem.SaveSource source = _saveSystem.GetGeneralSource();
            _saveSystem.SaveTheGame(new List<string> { _generalGameData.GetSaveData() }, source);
            return true;
        }
        catch (Exception exception)
        {
            InvalidateSaveData();
            Debug.LogException(exception, this);
            return false;
        }
    }

    public void LoadGeneralGameData()
    {
        LoadGeneralGameData(out _);
    }

    private void LoadGeneralGameData(out string rawJson)
    {
        rawJson = null;
        List<string> data = _saveSystem.LoadGame();

        if (data == null)
        {
            throw new InvalidOperationException(
                _saveSystem.LastLoadError ??
                "General save could not be loaded.");
        }

        rawJson = _saveSystem.LastGeneralRawJson;
        if (data.Count > 0)
            _generalGameData.SetData(data[0]);
        else if (SaveSystem.HasCompletedMetaPlanetTransition ||
                 PlayerPrefs.HasKey(GearsSaveKey) || PlayerPrefs.HasKey(BatteriesSaveKey) ||
                 PlayerPrefs.HasKey(LikesSaveKey) || PlayerPrefs.HasKey("SaveMetaPlanet") ||
                 PlayerPrefs.GetInt(SaveSystem.LegacyTutorialCompletedKey, 0) == 1 ||
                 PlayerPrefs.GetInt(SaveSystem.PlanetTutorialCompletedKey, 0) == 1)
            throw new InvalidOperationException("General save is missing for an existing profile.");

        // The factory unlocks PlanetLevel5 without incrementing ActivePlanet.
        if (gameObject.scene.name == "PlanetLevel5" &&
            _generalGameData.ActivePlanet == 4 && SaveSystem.HasPurchasedRobotPartsFactory)
            _generalGameData.ActivePlanet = 5;

        Debug.Log(
            $"[PassiveIncomeTime] LOADED | " +
            $"Scene={gameObject.scene.name} | " +
            $"ExitTime={_generalGameData.ExitTime} | " +
            $"LastCalculated={_generalGameData.LastCalculatedExitTime} | " +
            $"Pending={_generalGameData.PendingOfflineSeconds}s"
        );
    }

    private void PrepareOfflinePlanetRewards(DateTime returnUtc)
    {
        DateTime observedUtc = ObserveOfflineReturnUtc(returnUtc);

        if (!CaptureOfflinePlanetRewards(
                observedUtc,
                out bool changed))
        {
            throw new InvalidOperationException(
                "Offline planet rewards could not be prepared.");
        }

        if (changed)
        {
            if (!TrySaveGeneralGameData())
            {
                throw new InvalidOperationException(
                    "General save was rejected during offline reward preparation.");
            }

            _saveSystem.Flush();

            Debug.Log(
                $"[PassiveIncomeTime] SAVED AFTER CAPTURE | " +
                $"Pending={_generalGameData.PendingOfflineSeconds}s"
            );
        }

        _observedOfflineExitTime = _generalGameData.ExitTime;
        _observedOfflineReturnUtc = observedUtc;
    }

    public void ResetGame()
    {
        _saveSystem.ResetData();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!_isPlanetDataRestored ||
            _generalGameData == null ||
            _planetMode == null ||
            pauseStatus == _iapApplicationPaused)
        {
            return;
        }

        if (SaveSystem.IsRecoveryRequired)
        {
            UnregisterIapGameContext();
            return;
        }

        if (pauseStatus)
        {
            _iapApplicationPaused = true;
            PaywallManager.Instance?.UnregisterGameContext(this);
            _generalGameData.ExitTime = System.DateTime.UtcNow.ToBinary().ToString();
            _generalGameData.OfflineCoinsBoosterState = SaveSystem.HasPurchasedCoinsBooster ? 2 : 1;

            Debug.Log(
                $"[PassiveIncomeTime] APPLICATION PAUSED | " +
                $"Scene={gameObject.scene.name} | " +
                $"ExitTime={_generalGameData.ExitTime} | " +
                $"Pending={_generalGameData.PendingOfflineSeconds}s"
            );

            if (!TrySaveCurrentContext())
                return;

            Debug.Log(
                $"[PassiveIncomeTime] EXIT SAVED | " +
                $"ExitTime={_generalGameData.ExitTime}"
            );
        }
        else
        {
            bool wasDepartingMeta = _planetMode is MetaPlanetMode &&
                _isGameSaved && !_iapGameContextReady;
            if (_iapApplicationPaused)
            {
                if (!TryRestoreSaveData(
                        initializeMode: false,
                        prepareOfflineRewards: true))
                {
                    return;
                }

                Debug.Log("GameManager /// OnApplicationPause /// Load");

                _iapGameContextReady = true;
                if (_planetMode is StandardPlanetMode standardMode)
                {
                    standardMode.TryActivatePassiveIncome();
                    _passiveIncomeChestController?.Refresh();
                }
            }

            _iapApplicationPaused = false;
            if (wasDepartingMeta)
            {
                // Resume callbacks can update offline data; seal a fresh snapshot before unloading.
                if (TrySaveCurrentContext())
                    UnregisterIapGameContext();
                return;
            }
            if (_iapGameContextReady && isActiveAndEnabled)
            {
                PaywallManager.Instance?.RegisterGameContext(this);
            }
        }
    }

    private void OnApplicationQuit()
    {
        // Keep the original background timestamp when quitting after a pause.
        OnApplicationPause(true);
    }

    private void OnDisable()
    {
        UnregisterIapGameContext();

        if (_planetMode != null && _purchaseManager != null)
        {
            _purchaseManager.OnPurchasingPack -= _planetMode.AddPurchasedPack;
            _purchaseManager.OnPurchasingDiamonds -= _planetMode.AddPurchasedDiamonds;
            _purchaseManager.OnPurchasingBooster -= _planetMode.ActivatePurchasedBooster;
        }

        try
        {
            if (!_isGameSaved && _planetMode is not MetaPlanetMode)
            {
                TrySaveCurrentContext();
            }
        }
        finally
        {
            IsPlanetDataRestored = false;
        }
    }

    private void OnDestroy()
    {
        if (!_isGameSaved && _planetMode is not MetaPlanetMode)
        {
            SaveGame();
            SaveGeneralGameData();
        }
    }

#if UNITY_EDITOR
    private void TestOfflinePlanetIncomes()
    {
        var catalog = _offlinePlanetCatalog;

        if (catalog == null || catalog.Planets == null ||
            catalog.Planets.Count == 0)
        {
            Debug.LogError("[OfflineIncomeTest] Catalog is empty or missing");
            return;
        }

        var effects = new MetaUpgradeEffects();
        effects.Rebuild(catalog.MetaUpgradeConfigs);

        foreach (var entry in catalog.Planets)
        {
            if (!OfflinePlanetSaveReader.TryRead(
                    _saveSystem, entry,
                    out GameDataSave save,
                    out string error))
            {
                Debug.LogWarning(
                    $"[OfflineIncomeTest] {entry.SaveKey}: {error}");
                continue;
            }

            if (!OfflinePlanetIncomeCalculator.TryCalculate(
                    entry,
                    save,
                    effects,
                    out double moneyPerSec,
                    out error))
            {
                Debug.LogWarning(
                    $"[OfflineIncomeTest] {entry.SaveKey}: {error}");
                continue;
            }

            Debug.Log(
                $"[OfflineIncomeTest] Planet={entry.SaveKey} | " +
                $"MoneyPerSec={moneyPerSec:R} | " +
                $"Managers={save.IsManagerPurchased}");
        }
    }
#endif
}
