using UnityEngine;
using System;
using System.Collections.Generic;

public class MetaPlanetMode : MonoBehaviour, IPlanetMode
{
    [SerializeField] private MetaGameRules _metaGameRules;
    [SerializeField] private MetaPlanetManager _metaPlanetManager;
    [SerializeField] private CurrencyUI _currencyUI;
    [SerializeField] private LevelController _levelController;
    [Header("Meta Planet Currency Exchange")]
    [SerializeField] private MetaPlanetCurrencyExchange _currencyExchange;

    private GeneralGameData _generalGameData;
    private SaveSystem _exchangeSaveSystem;
    private OfflinePlanetCatalog _exchangeCatalog;
    private MetaUpgradeEffects _exchangeEffects;
    private bool _isInitialized;
    private bool _isLevelControllerSubscribed;
    private GameManager _gameManager;
    internal Action PrepareSaveRestoration(GameManager gameManager)
    {
        _gameManager = gameManager;
        return _metaPlanetManager.PrepareSaveRestoration(gameManager);
    }
    internal void SaveMetaProgress() => _metaPlanetManager.SaveMetaProgress();
    public bool IsCurrencyExchangeReady =>
    _isInitialized &&
    _currencyExchange != null &&
    _currencyExchange.IsInitialized &&
    _exchangeSaveSystem != null &&
    _exchangeCatalog != null &&
    _exchangeEffects != null;

    private void OnEnable()
    {
        SubscribeLevelController();
    }

    public void ConfigureCurrencyExchange(SaveSystem saveSystem, OfflinePlanetCatalog catalog)
    {
        _exchangeSaveSystem = saveSystem;
        _exchangeCatalog = catalog;
    }

    public void Initialize(GeneralGameData generalGameData)
    {
        _generalGameData = generalGameData;
        if (_isInitialized)
        {
            _metaPlanetManager.PrepareData(_generalGameData);
            _metaGameRules.PrepareData(_generalGameData);
            return;
        }

        ConnectSystems();

        _metaGameRules.PrepareData(_generalGameData);
        _metaPlanetManager.Initialize(_generalGameData);

        if (_currencyExchange == null || _exchangeSaveSystem == null || _exchangeCatalog == null || _exchangeCatalog.Planets == null || _exchangeCatalog.MetaUpgradeConfigs == null || _exchangeCatalog.MetaUpgradeConfigs.Count == 0)
        {
            Debug.LogError(
                "[CurrencyExchange] Missing component, SaveSystem or catalog.",
                this);
        }
        else
        {
            _exchangeEffects = new MetaUpgradeEffects();

            if (!_currencyExchange.Initialize())
            {
                Debug.LogError(
                    "[CurrencyExchange] Initialization failed.",
                    this);
            }
        }

        _isInitialized = true;
    }

    public List<int> GetExchangeAvailablePlanetIds()
    {
        var result = new List<int>();

        if (!IsCurrencyExchangeReady || _generalGameData == null)
            return result;

        foreach (OfflinePlanetEntry entry in _exchangeCatalog.Planets)
        {
            if (entry == null || entry.SceneBuildIndex <= 0 || string.IsNullOrWhiteSpace(entry.SaveKey) || !IsPlanetUnlocked(entry) || !PlayerPrefs.HasKey(entry.SaveKey))
                continue;

            result.Add(entry.SceneBuildIndex);
        }

        return result;
    }

    public List<int> OpenCurrencyExchange()
    {
        var availablePlanets = new List<int>();

        if (!IsCurrencyExchangeReady || _gameManager == null || !_gameManager.IsPlanetDataRestored)
            return availablePlanets;


        if (_currencyExchange.IsOpen)
        {
            foreach (int planetId in GetExchangeAvailablePlanetIds())
            {
                if (_currencyExchange.TryGetQuote(planetId, out _))
                    availablePlanets.Add(planetId);
            }

            return availablePlanets;
        }

        try
        {
            _exchangeEffects.Rebuild(_exchangeCatalog.MetaUpgradeConfigs);
        }
        catch (Exception exception)
        {
            _gameManager.InvalidateSaveData();
            CloseCurrencyExchange();
            Debug.LogException(exception, this);
            return availablePlanets;
        }
        _currencyExchange.OpenExchange();
        bool hasPurchasedCoinsBooster = SaveSystem.HasPurchasedCoinsBooster;


        foreach (int planetId in GetExchangeAvailablePlanetIds())
        {
            if (!TryReadExchangePlanet(planetId, out OfflinePlanetEntry entry, out GameDataSave planetSave, out string error))
            {
                Debug.LogWarning($"[CurrencyExchange] Planet {planetId}: {error}");
                continue;
            }

            if (!OfflinePlanetIncomeCalculator.TryCalculate(
                    entry,
                    planetSave,
                    _exchangeEffects,
                    out double moneyPerSecond,
                    out error,
                    permanentBooster: hasPurchasedCoinsBooster))
            {
                Debug.LogWarning($"[CurrencyExchange] Planet {planetId}: {error}");
                continue;
            }

            if (_currencyExchange.SetRate(planetId, moneyPerSecond))
                availablePlanets.Add(planetId);
        }

        return availablePlanets;
    }

    public void CloseCurrencyExchange()
    {
        _currencyExchange?.CloseExchange();
    }

    public bool TryGetCurrencyExchangeQuote(int planetId, out MetaPlanetCurrencyExchange.ExchangeQuote quote, out double planetMoney, out string error)
    {
        quote = default;
        planetMoney = 0d;

        if (!TryReadExchangePlanet(planetId, out _, out GameDataSave planetSave, out error))
            return false;

        planetMoney = planetSave.Money;

        if (!_currencyExchange.TryGetQuote(planetId, out quote))
        {
            error = "Could not calculate the exchange rate.";
            return false;
        }

        return true;
    }

    public int GetMaxCurrencyExchangeDiamonds(
        MetaPlanetCurrencyExchange.ExchangeQuote quote,
        double planetMoney,
        out string error)
    {
        error = null;

        if (!IsCurrencyExchangeReady || _generalGameData == null)
        {
            error = "Currency exchange is not ready.";
            return 0;
        }

        double price = quote.pricePerDiamond;
        if (!IsFinite(planetMoney) || planetMoney < 0d ||
            !IsFinite(price) || price <= 0d)
        {
            error = "Invalid exchange cost.";
            return 0;
        }

        long low = 0;
        long high = int.MaxValue;

        while (low < high)
        {
            long middle = (low + high + 1) / 2;
            double cost = Math.Ceiling(price * middle);

            if (IsFinite(cost) && cost > 0d && cost <= planetMoney)
                low = middle;
            else
                high = middle - 1;
        }

        int amount = (int)low;
        if (amount == 0)
            return 0;

        double maximumCost = Math.Ceiling(price * amount);
        if (!CanRepresentCurrencyExchange(planetMoney, maximumCost, amount))
        {
            error = "Currency balances cannot represent this exchange.";
            return 0;
        }

        return amount;
    }

    public bool CanRepresentCurrencyExchange(double planetMoney, double cost, int diamonds)
    {
        if (_generalGameData == null)
            return false;

        double currentDiamonds = _generalGameData.Diamonds;
        double updatedMoney = planetMoney - cost;
        double updatedDiamonds = currentDiamonds + diamonds;

        return diamonds > 0 &&
               IsFinite(cost) && cost > 0d &&
               IsFinite(planetMoney) && planetMoney >= cost &&
               IsFinite(updatedMoney) && updatedMoney >= 0d && updatedMoney < planetMoney &&
               IsFinite(currentDiamonds) && currentDiamonds >= 0d &&
               IsFinite(updatedDiamonds) && updatedDiamonds > currentDiamonds;
    }


    private bool TryReadExchangePlanet(
        int planetId,
        out OfflinePlanetEntry entry,
        out GameDataSave save,
        out string error)
    {
        return TryReadExchangePlanet(planetId, out entry, out save, out _, out error, false);
    }

    private bool TryReadExchangePlanet(
        int planetId,
        out OfflinePlanetEntry entry,
        out GameDataSave save,
        out SaveSystem.SaveSource source,
        out string error,
        bool confirmSource = true)
    {
        source = null;
        entry = null;
        save = default;
        error = null;

        if (!IsCurrencyExchangeReady || _generalGameData == null || _exchangeCatalog.Planets == null)
        {
            error = "Currency exchange is not ready.";
            return false;
        }

        entry = _exchangeCatalog.Planets.Find(
            p => p != null && p.SceneBuildIndex == planetId);

        if (entry == null || entry.SceneBuildIndex <= 0 || string.IsNullOrWhiteSpace(entry.SaveKey) || !IsPlanetUnlocked(entry))
        {
            error = "Planet is unavailable for exchange.";
            return false;
        }

        bool read = confirmSource
            ? OfflinePlanetSaveReader.TryRead(_exchangeSaveSystem, entry,
                out save, out source, out _, out error)
            : OfflinePlanetSaveReader.TryRead(_exchangeSaveSystem, entry, out save, out error);
        if (!read)
            return false;

        if (!IsFinite(save.Money) || save.Money < 0d)
        {
            error = "Saved planet balance is invalid.";
            return false;
        }

        return true;
    }


    public MetaPlanetCurrencyExchange.ExchangeResult TryExchangeCurrency(
        MetaPlanetCurrencyExchange.ExchangeQuote approvedQuote,
        int diamonds,
        out double spentCurrency,
        out string error)
    {
        spentCurrency = 0d;
        error = null;

        if (!IsCurrencyExchangeReady)
        {
            error = "Currency exchange is not initialized.";
            return MetaPlanetCurrencyExchange.ExchangeResult.NotInitialized;
        }


        string callbackError = null;

        var result = _currencyExchange.TryExchange(
            approvedQuote,
            diamonds,
            (planetId, cost, amount) =>
                CommitCurrencyExchange(planetId, cost, amount, out callbackError),
            out spentCurrency);

        if (result == MetaPlanetCurrencyExchange.ExchangeResult.Success)
        {
            _metaGameRules.SendDataUpdate();
        }
        else
        {
            error = callbackError ?? result.ToString();
        }

        return result;

    }

    private bool CommitCurrencyExchange(int planetId, double cost, int diamonds, out string error)
    {
        error = null;

        if (!IsFinite(cost) ||
            cost <= 0d ||
            diamonds <= 0)
        {
            error = "Invalid exchange transaction.";
            return false;
        }

        if (!TryReadExchangePlanet(planetId, out OfflinePlanetEntry entry, out GameDataSave planetSave,
                out SaveSystem.SaveSource planetSource, out error))
        {
            return false;
        }

        if (planetSave.Money < cost)
        {
            error = "Not enough planet currency.";
            return false;
        }

        double updatedMoney = planetSave.Money - cost;
        double updatedDiamonds = _generalGameData.Diamonds + diamonds;

        // Prevent invalid or unrepresentable double operations.
        if (!IsFinite(updatedMoney) || updatedMoney < 0d || updatedMoney >= planetSave.Money || !IsFinite(_generalGameData.Diamonds) || _generalGameData.Diamonds < 0d || !IsFinite(updatedDiamonds) || updatedDiamonds <= _generalGameData.Diamonds)
        {
            error = "Currency balances cannot represent this exchange.";
            return false;
        }

        planetSave.Money = updatedMoney;

        SaveSystem.SaveSource generalSource;
        try
        {
            generalSource = _exchangeSaveSystem.GetGeneralSource();
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }

        GeneralGameDataSave generalSave =
            JsonUtility.FromJson<GeneralGameDataSave>(
                _generalGameData.GetSaveData());

        generalSave.Diamonds = updatedDiamonds;
        string planetJson = JsonUtility.ToJson(planetSave);
        string generalJson = JsonUtility.ToJson(generalSave);

        try
        {
            _exchangeSaveSystem.SaveCurrencyExchange(entry.SaveKey, new List<string> { planetJson },
                new List<string> { generalJson }, planetSource, generalSource);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);

            // A rejected preflight has no journal. An uncertain storage write requires
            // a fresh process; replay is performed during data restoration, not here.
            if (SaveSystem.IsRecoveryRequired)
                _exchangeSaveSystem.InvalidateGameContext();
            error = SaveSystem.IsStorageRecoveryRequired
                ? "Storage recovery requires restarting the application."
                : SaveSystem.HasPendingTransactions
                    ? "Pending transaction recovery is required."
                    : exception.Message;
            return false;
        }

        _generalGameData.Diamonds = updatedDiamonds;
        return true;
    }

    private bool IsPlanetUnlocked(OfflinePlanetEntry entry)
    {
        return entry.SceneBuildIndex == 1 ||
               _generalGameData.ActivePlanet > entry.SceneBuildIndex;
    }

    private static bool IsFinite(double value)
    {
        return !double.IsNaN(value) &&
               !double.IsInfinity(value);
    }


    public void UpdateData()
    {
        _metaGameRules.SendDataUpdate();
    }

    public void Load(string data)
    {
        // Meta progress пока не сохраняется отдельно.
    }

    public string Save()
    {
        return string.Empty;
    }

    private void ConnectSystems()
    {
        _metaGameRules.OnUpdateGameData += _currencyUI.UpdateCurrency;
    }

    private void OnDisable()
    {
        CloseCurrencyExchange();
        UnsubscribeLevelController();

        if (!_isInitialized)
            return;

        _metaGameRules.OnUpdateGameData -= _currencyUI.UpdateCurrency;
    }

    private void SubscribeLevelController()
    {
        if (_isLevelControllerSubscribed)
            return;

        if (_metaGameRules == null)
        {
            Debug.LogWarning("MetaPlanetMode cannot subscribe LevelController because MetaGameRules is missing.", this);
            return;
        }

        if (_levelController == null)
        {
            Debug.LogWarning("MetaPlanetMode cannot subscribe LevelController because the reference is missing.", this);
            return;
        }

        _metaGameRules.OnUpdateGameData += _levelController.PrepareGameData;
        _isLevelControllerSubscribed = true;
    }

    private void UnsubscribeLevelController()
    {
        if (!_isLevelControllerSubscribed)
            return;

        if (_metaGameRules != null && _levelController != null)
            _metaGameRules.OnUpdateGameData -= _levelController.PrepareGameData;

        _isLevelControllerSubscribed = false;
    }

    public void AddPurchasedPack(double coins, double diamonds)
    {
        _metaGameRules.GetPurchasedProduct(coins, diamonds);
    }

    public void AddPurchasedDiamonds(double diamonds)
    {
        _metaGameRules.GetPurchasedProduct(diamonds);
    }

    public void ActivatePurchasedBooster()
    {
        // meta booster пока не нужен
    }
}
