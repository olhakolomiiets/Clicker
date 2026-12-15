using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Save system for our game
/// </summary>
public class SaveSystem : MonoBehaviour
{
    //We areu using PlayerPrefs so here is the default key that we use
    [SerializeField]
    private string _saveKeyName;
    public string PlanetSaveKey => _saveKeyName;
    public string LastPlanetRawJson { get; private set; }
    public string LastGeneralRawJson { get; private set; }
    public string LastLoadError { get; private set; }
    private const string _saveGameKeyName = "SaveGeneralData";

    private GameManager _gameContext;
    private readonly Dictionary<string, SaveSource> _confirmedSources = new(StringComparer.Ordinal);

    // A receipt belongs to one read/application, not to whichever read happened most recently.
    public sealed class SaveSource
    {
        internal readonly SaveSystem Owner;
        internal readonly string Key;
        internal readonly string RawJson;
        internal readonly Action<JObject> Validator;

        internal SaveSource(SaveSystem owner, string key, string rawJson,
            Action<JObject> validator)
        {
            Owner = owner;
            Key = key;
            RawJson = rawJson;
            Validator = validator;
        }
    }

    private readonly struct SaveWrite
    {
        internal readonly SaveSource Source;
        internal readonly string Json;

        internal SaveWrite(SaveSource source, string json)
        {
            Source = source;
            Json = json;
        }
    }

    // SaveSystem instances are scene-local; pending originals must survive scene changes.
    private static readonly Dictionary<string, string> s_pendingBackupOriginals =
        new(StringComparer.Ordinal);

    private const string PassiveIncomeTransactionKey =
    "PendingPassiveIncomeTransaction_v1";

    private const string CurrencyExchangeTransactionKey =
        "PendingCurrencyExchangeTransaction_v1";

    private const string IapTransactionKey = "PendingIapTransaction_v1";
    private const string ProcessedIapTransactionsKey = "ProcessedIapTransactions_v1";
    private const string GeneralProgressTransactionKey = "PendingGeneralProgressTransaction";
#if UNITY_EDITOR
    internal static Action<string> ProfileWriteCheckpoint;
#endif
    internal const string MetaPlanetTransitionCompletedKey = "MetaPlanetTransitionCompleted";
    internal const string PlanetTutorialCompletedKey = "PlanetTutorialCompleted";
    internal const string LegacyTutorialCompletedKey = "TutorialCompleted";
    internal const string StartingDiamondsGrantedKey = "MetaPlanetTutorialStartingDiamondsGranted";
    internal static bool HasCompletedMetaPlanetTransition =>
        PlayerPrefs.GetInt(MetaPlanetTransitionCompletedKey, 0) == 1;
    internal const string CoinsBoosterPurchasedKey = "CoinsBoosterPurchased";
    internal static bool HasPurchasedCoinsBooster => PlayerPrefs.GetInt(CoinsBoosterPurchasedKey, 0) == 1;

    // PlanetLevel4's serialized Creation order places RobotPartsFactory at index 11.
    internal const int RobotPartsFactoryCreationIndex = 11;
    internal static bool HasPurchasedRobotPartsFactory =>
        TryReadPlanetSnapshot("SavelPlanetLevel4", out GameDataSave save, out _, out _, out _) &&
        save.ItemCount.Count > RobotPartsFactoryCreationIndex &&
        save.ItemCount[RobotPartsFactoryCreationIndex] > 0;

    internal static bool HasPlanetLevel5Progress =>
        TryReadPlanetSnapshot("SavelPlanetLevel5", out _, out _, out _, out _);
    internal const string NoAdsProductId = "com.planetclicker.noads";
    internal const string AdsRemovedKey = "adsRemoved";
    internal static bool HasRemovedAds => s_IapSaveFailed
        ? s_AdsRemovedBeforeIapSaveFailure
        : PlayerPrefs.GetInt(AdsRemovedKey, 0) == 1;

    private static bool s_nonIapSaveFailed;
    internal static bool IsPassiveIncomeRecoveryRequired => s_nonIapSaveFailed;
    internal static bool IsStorageRecoveryRequired => s_nonIapSaveFailed || s_IapSaveFailed;
    internal static bool HasPendingTransactions => PlayerPrefs.HasKey(PassiveIncomeTransactionKey) ||
        PlayerPrefs.HasKey(CurrencyExchangeTransactionKey) || PlayerPrefs.HasKey(IapTransactionKey) ||
        PlayerPrefs.HasKey(GeneralProgressTransactionKey);
    internal static bool IsRecoveryRequired => IsStorageRecoveryRequired || HasPendingTransactions;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetNonIapSaveState()
    {
        s_nonIapSaveFailed = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPendingBackupState()
    {
        s_pendingBackupOriginals.Clear();
    }

    private static bool s_IapSaveFailed;
    private static bool s_AdsRemovedBeforeIapSaveFailure;

    internal static bool IsIapRecoveryRequired =>
        s_IapSaveFailed || PlayerPrefs.HasKey(IapTransactionKey);

    [Serializable]
    private sealed class PassiveIncomeTransaction
    {
        public string PlanetKey;
        public string PlanetJson;
        public string GeneralJson;
    }

    [Serializable]
    private sealed class CurrencyExchangeTransaction
    {
        public string PlanetKey;
        public string PlanetJson;
        public string GeneralJson;
    }

    [Serializable]
    private sealed class GeneralProgressTransaction
    {
        public string GeneralJson;
        public bool CompleteTransition;
        public bool CompletePlanetTutorial;
        public bool GrantStartingDiamonds;
        public bool ProfileUpdate;
    }

    [Serializable]
    private sealed class IapTransaction
    {
        public string Store;
        public string TransactionId;
        public string ProductId;
        public string PlanetKey;
        public string PlanetJson;
        public string GeneralJson;
        public bool StarterPackPurchased;
        public bool SpecialOfferPurchased;
        public bool AdsRemoved;
        public bool CoinsBoosterPurchased;
    }

    [Serializable]
    private sealed class ProcessedIapTransaction
    {
        public string Store;
        public string TransactionId;
        public string ProductId;
    }

    [Serializable]
    private sealed class ProcessedIapTransactions
    {
        public List<ProcessedIapTransaction> Transactions;
    }

    [Serializable]
    private sealed class IapSnapshotFields
    {
        public double Money = double.NaN;
        public double Diamonds = double.NaN;
        public int ActivePlanet = -1;
    }

    /// <summary>Checks a completed IAP transaction. Throws if recovery is required or the registry is invalid.</summary>
    public bool IsIapTransactionProcessed(string store, string transactionId, string productId)
    {
        ThrowIfAnyRecoveryRequired();
        ValidateIapIdentity(store, transactionId, productId);
        return FindProcessedIapTransaction(LoadProcessedIapTransactions(), store, transactionId, productId);
    }

    /// <summary>Returns true for a new save and false for an already processed purchase. Throws on failure.</summary>
    public bool SaveIapTransaction(
        string store,
        string transactionId,
        string productId,
        string planetKey = null,
        string planetSnapshot = null,
        string generalSnapshot = null,
        bool starterPackPurchased = false,
        bool specialOfferPurchased = false,
        bool adsRemoved = false,
        bool coinsBoosterPurchased = false,
        SaveSource planetSource = null,
        SaveSource generalSource = null)
    {
        ThrowIfIapSaveBlocked();
        ValidateIapIdentity(store, transactionId, productId);
        var registry = LoadProcessedIapTransactions();
        if (FindProcessedIapTransaction(registry, store, transactionId, productId))
            return false;

        var transaction = new IapTransaction
        {
            Store = store,
            TransactionId = transactionId,
            ProductId = productId,
            PlanetKey = planetKey,
            PlanetJson = planetSnapshot == null ? null : JsonUtility.ToJson(new SavedData
            {
                savedData = new List<string> { planetSnapshot }
            }),
            GeneralJson = generalSnapshot == null ? null : JsonUtility.ToJson(new SavedGeneralData
            {
                savedGeneralData = new List<string> { generalSnapshot }
            }),
            StarterPackPurchased = starterPackPurchased,
            SpecialOfferPurchased = specialOfferPurchased,
            AdsRemoved = adsRemoved,
            CoinsBoosterPurchased = coinsBoosterPurchased
        };

        ValidateIapTransaction(transaction);
        var writes = new List<SaveWrite>();
        if (planetSnapshot != null)
            writes.Add(MakeWrite(planetKey, new List<string> { planetSnapshot }, planetSource));
        if (generalSnapshot != null)
            writes.Add(MakeWrite(_saveGameKeyName, new List<string> { generalSnapshot }, generalSource, true));
        ApplyIapTransaction(transaction, registry, JsonUtility.ToJson(transaction), writes.ToArray());
        return true;
    }

    private void RecoverIapTransaction()
    {
        if (!PlayerPrefs.HasKey(IapTransactionKey))
            return;

        var transaction = JsonUtility.FromJson<IapTransaction>(PlayerPrefs.GetString(IapTransactionKey));
        if (transaction == null)
            throw new InvalidOperationException("IAP transaction is invalid.");

        ValidateIapIdentity(transaction.Store, transaction.TransactionId, transaction.ProductId);
        ValidateIapTransaction(transaction);

        ApplyIapTransaction(transaction, LoadProcessedIapTransactions());
    }

    internal bool RestoreNoAds(string store, string transactionId)
    {
        ThrowIfIapSaveBlocked();
        ValidateIapIdentity(store, transactionId, NoAdsProductId);
        if (HasRemovedAds)
            return false;

        // Only the entitlement can be repaired when this ID is already registered.
        var transaction = new IapTransaction
        {
            Store = store,
            TransactionId = transactionId,
            ProductId = NoAdsProductId,
            AdsRemoved = true
        };

        ApplyIapTransaction(transaction, LoadProcessedIapTransactions(), JsonUtility.ToJson(transaction), Array.Empty<SaveWrite>());
        return true;
    }

    private static void ThrowIfIapSaveBlocked()
    {
        ThrowIfAnyRecoveryRequired();
    }

    private void ApplyIapTransaction(
        IapTransaction transaction,
        ProcessedIapTransactions registry,
        string newJournalJson = null,
        SaveWrite[] newWrites = null)
    {
        if (newJournalJson != null)
            PrepareWrites(newWrites ?? throw new InvalidOperationException("Prepared writes are missing."));

        if (!FindProcessedIapTransaction(registry, transaction.Store, transaction.TransactionId, transaction.ProductId))
        {
            registry.Transactions.Add(new ProcessedIapTransaction
            {
                Store = transaction.Store,
                TransactionId = transaction.TransactionId,
                ProductId = transaction.ProductId
            });
        }

        string registryJson = JsonUtility.ToJson(registry);
        bool adsRemovedBeforeSave = HasRemovedAds;
        try
        {
            if (newJournalJson != null)
            {
                PlayerPrefs.SetString(IapTransactionKey, newJournalJson);
                PlayerPrefs.Save();
            }

            if (!string.IsNullOrEmpty(transaction.PlanetJson))
                PlayerPrefs.SetString(transaction.PlanetKey, transaction.PlanetJson);

            if (!string.IsNullOrEmpty(transaction.GeneralJson))
                PlayerPrefs.SetString(_saveGameKeyName, transaction.GeneralJson);

            if (transaction.StarterPackPurchased)
                PlayerPrefs.SetInt("StarterPackPurchased", 1);

            if (transaction.SpecialOfferPurchased)
                PlayerPrefs.SetInt("SpecialOfferPurchased", 1);

            if (transaction.AdsRemoved)
                PlayerPrefs.SetInt(AdsRemovedKey, 1);

            if (transaction.CoinsBoosterPurchased)
                PlayerPrefs.SetInt(CoinsBoosterPurchasedKey, 1);

            PlayerPrefs.SetString(ProcessedIapTransactionsKey, registryJson);
            PlayerPrefs.Save();

            PlayerPrefs.DeleteKey(IapTransactionKey);
            PlayerPrefs.Save();

            if (newJournalJson != null)
                CompleteWrites(newWrites);
            else
            {
                if (!string.IsNullOrEmpty(transaction.PlanetJson))
                    s_pendingBackupOriginals.Remove(transaction.PlanetKey);
                if (!string.IsNullOrEmpty(transaction.GeneralJson))
                    s_pendingBackupOriginals.Remove(_saveGameKeyName);
            }
        }
        catch
        {
            // A failed save can leave the in-memory keys ahead of disk.
            s_AdsRemovedBeforeIapSaveFailure = adsRemovedBeforeSave;
            s_IapSaveFailed = true;
            InvalidateGameContext();
            throw;
        }
    }

    private static ProcessedIapTransactions LoadProcessedIapTransactions()
    {
        if (!PlayerPrefs.HasKey(ProcessedIapTransactionsKey))
            return new ProcessedIapTransactions { Transactions = new List<ProcessedIapTransaction>() };

        var registry = JsonUtility.FromJson<ProcessedIapTransactions>(PlayerPrefs.GetString(ProcessedIapTransactionsKey));
        if (registry?.Transactions == null)
            throw new InvalidOperationException("Processed IAP registry is invalid.");

        var keys = new HashSet<(string Store, string TransactionId)>();
        foreach (var transaction in registry.Transactions)
        {
            if (transaction == null)
                throw new InvalidOperationException("Processed IAP registry contains an invalid entry.");

            ValidateIapIdentity(transaction.Store, transaction.TransactionId, transaction.ProductId);
            if (!keys.Add((transaction.Store, transaction.TransactionId)))
                throw new InvalidOperationException("Processed IAP registry contains a duplicate transaction.");
        }

        return registry;
    }

    private static bool FindProcessedIapTransaction(
        ProcessedIapTransactions registry, string store, string transactionId, string productId)
    {
        var existing = registry.Transactions.Find(entry => entry.Store == store && entry.TransactionId == transactionId);
        if (existing == null)
            return false;

        if (existing.ProductId != productId)
            throw new InvalidOperationException("The processed IAP transaction has a different product ID.");

        return true;
    }

    private static void ValidateIapIdentity(string store, string transactionId, string productId)
    {
        if (string.IsNullOrWhiteSpace(store) || string.IsNullOrWhiteSpace(transactionId) ||
            string.IsNullOrWhiteSpace(productId))
        {
            throw new InvalidOperationException("IAP transaction store, transaction ID and product ID are required.");
        }
    }

    private static void ValidateIapTransaction(IapTransaction transaction)
    {
        bool hasPlanet = !string.IsNullOrEmpty(transaction.PlanetJson);
        bool hasGeneral = !string.IsNullOrEmpty(transaction.GeneralJson);
        if (hasPlanet != !string.IsNullOrEmpty(transaction.PlanetKey))
            throw new InvalidOperationException("IAP planet key and snapshot must be supplied together.");

        if (!hasPlanet && !hasGeneral && !transaction.StarterPackPurchased &&
            !transaction.SpecialOfferPurchased && !transaction.AdsRemoved && !transaction.CoinsBoosterPurchased)
        {
            throw new InvalidOperationException("IAP transaction has no changes.");
        }

        if (hasPlanet)
        {
            if (transaction.PlanetKey != "SavelPlanetLevel1" &&
                transaction.PlanetKey != "SavelPlanetLevel3" &&
                transaction.PlanetKey != "SavelPlanetLevel4")
            {
                throw new InvalidOperationException("IAP planet save key is invalid.");
            }

            string snapshot = GetIapSnapshot(JsonUtility.FromJson<SavedData>(transaction.PlanetJson).savedData);
            var data = JsonUtility.FromJson<GameDataSave>(snapshot);
            var fields = new IapSnapshotFields();
            JsonUtility.FromJsonOverwrite(snapshot, fields);
            if (!IsValidIapBalance(fields.Money) ||
                data.ItemCount == null || data.ItemCount.Count == 0 || data.UpgradeItemCount == null ||
                data.Managers?.Count != data.ItemCount.Count ||
                data.ItemBonusMultiplayer?.Count != data.ItemCount.Count ||
                data.ItemMaxCountHelper?.Count != data.ItemCount.Count)
            {
                throw new InvalidOperationException("IAP planet snapshot is invalid.");
            }
        }

        if (hasGeneral)
        {
            string snapshot = GetIapSnapshot(JsonUtility.FromJson<SavedGeneralData>(transaction.GeneralJson).savedGeneralData);
            var fields = new IapSnapshotFields();
            JsonUtility.FromJsonOverwrite(snapshot, fields);
            if (!IsValidIapBalance(fields.Diamonds) || fields.ActivePlanet < 0)
                throw new InvalidOperationException("IAP general snapshot is invalid.");
        }
    }

    private static string GetIapSnapshot(List<string> data)
    {
        if (data == null || data.Count != 1 || string.IsNullOrWhiteSpace(data[0]))
            throw new InvalidOperationException("IAP snapshot envelope is invalid.");

        return data[0];
    }

    private static bool IsValidIapBalance(double balance)
    {
        return balance >= 0d && !double.IsInfinity(balance);
    }

    private static void ThrowIfAnyRecoveryRequired()
    {
        if (IsStorageRecoveryRequired)
            throw new InvalidOperationException("Storage recovery requires a fresh application process.");
        if (HasPendingTransactions)
            throw new InvalidOperationException("Pending economy transaction recovery is required.");
    }

    public void SavePassiveIncomeReward(List<string> planetData, List<string> generalData,
        SaveSource planetSource, SaveSource generalSource)
    {
        SaveWrite[] writes = {
            MakeWrite(_saveKeyName, planetData, planetSource),
            MakeWrite(_saveGameKeyName, generalData, generalSource, true)
        };
        PrepareWrites(writes);
        var transaction = new PassiveIncomeTransaction
        {
            PlanetKey = _saveKeyName,
            PlanetJson = writes[0].Json,
            GeneralJson = writes[1].Json
        };
        string journalJson = JsonUtility.ToJson(transaction);
        try
        {
            PlayerPrefs.SetString(PassiveIncomeTransactionKey, journalJson);
            PlayerPrefs.Save();
        }
        catch
        {
            MarkStorageWriteFailed();
            throw;
        }
        RecoverPassiveIncomeTransaction(writes);
    }

    private void RecoverPassiveIncomeTransaction(SaveWrite[] newWrites = null)
    {
        if (!PlayerPrefs.HasKey(PassiveIncomeTransactionKey))
            return;
        var transaction = JsonUtility.FromJson<PassiveIncomeTransaction>(
            PlayerPrefs.GetString(PassiveIncomeTransactionKey));
        if (transaction == null)
            throw new InvalidOperationException("Passive income transaction is invalid.");
        ValidateTransactionSnapshots(transaction.PlanetKey, transaction.PlanetJson, transaction.GeneralJson);
        try
        {
            PlayerPrefs.SetString(transaction.PlanetKey, transaction.PlanetJson);
            PlayerPrefs.SetString(_saveGameKeyName, transaction.GeneralJson);
            PlayerPrefs.Save();
            PlayerPrefs.DeleteKey(PassiveIncomeTransactionKey);
            PlayerPrefs.Save();

            if (newWrites != null)
                CompleteWrites(newWrites);
            else
            {
                s_pendingBackupOriginals.Remove(transaction.PlanetKey);
                s_pendingBackupOriginals.Remove(_saveGameKeyName);
            }
        }
        catch
        {
            MarkStorageWriteFailed();
            throw;
        }
    }

    public void RecoverPendingTransactions()
    {
        if (IsStorageRecoveryRequired)
            throw new InvalidOperationException("Storage recovery requires a fresh application process.");
        bool hasPassive = PlayerPrefs.HasKey(PassiveIncomeTransactionKey);
        bool hasExchange = PlayerPrefs.HasKey(CurrencyExchangeTransactionKey);
        bool hasIap = PlayerPrefs.HasKey(IapTransactionKey);
        bool hasGeneralProgress = PlayerPrefs.HasKey(GeneralProgressTransactionKey);
        int pendingCount = (hasPassive ? 1 : 0) + (hasExchange ? 1 : 0) + (hasIap ? 1 : 0) +
            (hasGeneralProgress ? 1 : 0);
        if (pendingCount == 0)
            return;

        InvalidateGameContext();
        if (pendingCount > 1)
            throw new InvalidOperationException("Multiple pending economy transactions found.");

        RecoverPassiveIncomeTransaction();
        RecoverCurrencyExchangeTransaction();
        RecoverIapTransaction();
        RecoverGeneralProgressTransaction();
    }

    // LoadingScene has no GameManager; replay its routing flags before choosing a scene.
    internal static void RecoverGeneralProgressBeforeStartup()
    {
        if (IsStorageRecoveryRequired)
            throw new InvalidOperationException("Storage recovery requires a fresh application process.");
        if (!PlayerPrefs.HasKey(GeneralProgressTransactionKey))
            return;
        if (PlayerPrefs.HasKey(PassiveIncomeTransactionKey) ||
            PlayerPrefs.HasKey(CurrencyExchangeTransactionKey) || PlayerPrefs.HasKey(IapTransactionKey))
            throw new InvalidOperationException("Multiple pending economy transactions found.");
        RecoverGeneralProgressTransaction();
    }

    internal void SaveGeneralProgress(List<string> generalData, SaveSource source,
        bool completeTransition, bool completePlanetTutorial = false, bool grantStartingDiamonds = false,
        bool profileUpdate = false)
    {
        if ((completeTransition ? 1 : 0) + (grantStartingDiamonds ? 1 : 0) + (profileUpdate ? 1 : 0) != 1 ||
            (completePlanetTutorial && !completeTransition))
            throw new ArgumentException("Invalid general progress operation.");
        if ((completeTransition && HasCompletedMetaPlanetTransition) ||
            (grantStartingDiamonds && (!HasCompletedMetaPlanetTransition ||
                PlayerPrefs.GetInt(StartingDiamondsGrantedKey, 0) == 1)))
            throw new InvalidOperationException("General progress changed. Restore it again before writing.");

        SaveWrite write = MakeWrite(_saveGameKeyName, generalData, source, true);
        PrepareWrites(write);
        var transaction = new GeneralProgressTransaction
        {
            GeneralJson = write.Json,
            CompleteTransition = completeTransition,
            CompletePlanetTutorial = completePlanetTutorial,
            GrantStartingDiamonds = grantStartingDiamonds,
            ProfileUpdate = profileUpdate
        };
        ValidateGeneralProgressTransaction(transaction);
        string journalJson = JsonUtility.ToJson(transaction);
        try
        {
            PlayerPrefs.SetString(GeneralProgressTransactionKey, journalJson);
            PlayerPrefs.Save();
#if UNITY_EDITOR
            if (profileUpdate) ProfileWriteCheckpoint?.Invoke("journal_flushed");
#endif
            RecoverGeneralProgressTransaction();
            CompleteWrites(new[] { write });
        }
        catch
        {
            MarkStorageWriteFailed();
            throw;
        }
    }

    private static void RecoverGeneralProgressTransaction()
    {
        if (!PlayerPrefs.HasKey(GeneralProgressTransactionKey))
            return;
        var transaction = JsonUtility.FromJson<GeneralProgressTransaction>(
            PlayerPrefs.GetString(GeneralProgressTransactionKey));
        ValidateGeneralProgressTransaction(transaction);
        try
        {
            PlayerPrefs.SetString(_saveGameKeyName, transaction.GeneralJson);
#if UNITY_EDITOR
            if (transaction.ProfileUpdate) ProfileWriteCheckpoint?.Invoke("snapshot_set");
#endif
            if (transaction.CompletePlanetTutorial)
                PlayerPrefs.SetInt(PlanetTutorialCompletedKey, 1);
            if (transaction.GrantStartingDiamonds)
                PlayerPrefs.SetInt(StartingDiamondsGrantedKey, 1);
            if (transaction.CompleteTransition)
                PlayerPrefs.SetInt(MetaPlanetTransitionCompletedKey, 1);
            PlayerPrefs.Save();
#if UNITY_EDITOR
            if (transaction.ProfileUpdate) ProfileWriteCheckpoint?.Invoke("snapshot_flushed");
#endif
            PlayerPrefs.DeleteKey(GeneralProgressTransactionKey);
            PlayerPrefs.Save();
            s_pendingBackupOriginals.Remove(_saveGameKeyName);
        }
        catch
        {
            s_nonIapSaveFailed = true;
            throw;
        }
    }

    private static void ValidateGeneralProgressTransaction(GeneralProgressTransaction transaction)
    {
        if (transaction == null ||
            (transaction.CompleteTransition ? 1 : 0) + (transaction.GrantStartingDiamonds ? 1 : 0) +
            (transaction.ProfileUpdate ? 1 : 0) != 1 ||
            (transaction.CompletePlanetTutorial && !transaction.CompleteTransition))
            throw new InvalidOperationException("General progress transaction is invalid.");
        List<string> snapshots = ParseSavedData(transaction.GeneralJson, "savedGeneralData", ValidateGeneralSnapshot);
        if (transaction.ProfileUpdate && JObject.Parse(snapshots[0]).Value<int?>("AvatarSchemaVersion") is not >= 1)
            throw new InvalidOperationException("Profile transaction has no avatar schema.");
        JToken activePlanet = JObject.Parse(snapshots[0])["ActivePlanet"];
        if (activePlanet == null || activePlanet.Type != JTokenType.Integer || activePlanet.Value<int>() < 2 ||
            (transaction.CompleteTransition && activePlanet.Value<int>() > 4))
            throw new InvalidOperationException("General progress ActivePlanet is invalid.");
    }

    public void SaveCurrencyExchange(string planetKey, List<string> planetData, List<string> generalData,
        SaveSource planetSource, SaveSource generalSource)
    {
        ValidateTransactionPlanetKey(planetKey);
        if (!PlayerPrefs.HasKey(planetKey))
            throw new InvalidOperationException("Selected planet save does not exist.");
        SaveWrite[] writes = {
            MakeWrite(planetKey, planetData, planetSource),
            MakeWrite(_saveGameKeyName, generalData, generalSource, true)
        };
        PrepareWrites(writes);
        var transaction = new CurrencyExchangeTransaction
        {
            PlanetKey = planetKey,
            PlanetJson = writes[0].Json,
            GeneralJson = writes[1].Json
        };
        string journalJson = JsonUtility.ToJson(transaction);
        try
        {
            PlayerPrefs.SetString(CurrencyExchangeTransactionKey, journalJson);
            PlayerPrefs.Save();
        }
        catch
        {
            MarkStorageWriteFailed();
            throw;
        }
        RecoverCurrencyExchangeTransaction(writes);
    }

    private void RecoverCurrencyExchangeTransaction(SaveWrite[] newWrites = null)
    {
        if (!PlayerPrefs.HasKey(CurrencyExchangeTransactionKey))
            return;
        var transaction = JsonUtility.FromJson<CurrencyExchangeTransaction>(
            PlayerPrefs.GetString(CurrencyExchangeTransactionKey));
        if (transaction == null)
            throw new InvalidOperationException("Currency exchange transaction is invalid.");
        ValidateTransactionSnapshots(transaction.PlanetKey, transaction.PlanetJson, transaction.GeneralJson);
        try
        {
            // Apply absolute snapshots, never increment balances.
            PlayerPrefs.SetString(transaction.PlanetKey, transaction.PlanetJson);
            PlayerPrefs.SetString(_saveGameKeyName, transaction.GeneralJson);
            PlayerPrefs.Save();
            PlayerPrefs.DeleteKey(CurrencyExchangeTransactionKey);
            PlayerPrefs.Save();

            if (newWrites != null)
                CompleteWrites(newWrites);
            else
            {
                s_pendingBackupOriginals.Remove(transaction.PlanetKey);
                s_pendingBackupOriginals.Remove(_saveGameKeyName);
            }
        }
        catch
        {
            MarkStorageWriteFailed();
            throw;
        }
    }


    public void SaveThePlanet(List<string> dataToSave, SaveSource source)
    {
        WriteOrdinary(MakeWrite(_saveKeyName, dataToSave, source));
    }

    public List<string> LoadPlanet()
    {
        return LoadPlanet(true);
    }

    public List<string> LoadPlanet(bool validateSnapshot)
    {
        List<string> result = ReadSavedData(
            _saveKeyName,
            "savedData",
            validateSnapshot ? ValidatePlanetSnapshot : null,
            out string rawJson);

        LastPlanetRawJson = rawJson;
        return result;
    }

    public void SaveTheGame(List<string> dataToSave, SaveSource source)
    {
        WriteOrdinary(MakeWrite(_saveGameKeyName, dataToSave, source, true));
    }

    public List<string> LoadGame()
    {
        List<string> result = ReadSavedData(
            _saveGameKeyName,
            "savedGeneralData",
            ValidateGeneralSnapshot,
            out string rawJson);

        LastGeneralRawJson = rawJson;
        return result;
    }

    private List<string> ReadSavedData(
        string saveKey,
        string listField,
        Action<JObject> validateSnapshot,
        out string rawJson)
    {
        rawJson = null;
        LastLoadError = null;
        try
        {
            if (string.IsNullOrWhiteSpace(saveKey))
                throw new InvalidOperationException("Save key is missing.");
            _confirmedSources.Remove(saveKey);
            RecoverPendingTransactions();
            if (!PlayerPrefs.HasKey(saveKey))
                return new List<string>();
            rawJson = PlayerPrefs.GetString(saveKey);
            return ParseSavedData(rawJson, listField, validateSnapshot);
        }
        catch (Exception exception)
        {
            LastLoadError = $"Cannot load '{saveKey}': {exception.Message}";
            Debug.LogError(LastLoadError, this);
            return null;
        }
    }

    private static List<string> ParseSavedData(string rawJson, string listField,
        Action<JObject> validateSnapshot)
    {
        JObject envelope = JObject.Parse(rawJson);
        JArray snapshots = envelope[listField] as JArray;
        if (snapshots == null || snapshots.Count != 1 || snapshots[0].Type != JTokenType.String)
            throw new FormatException("Invalid save envelope.");
        string snapshot = snapshots[0].Value<string>();
        if (validateSnapshot != null)
            validateSnapshot(JObject.Parse(snapshot));
        return new List<string> { snapshot };
    }

    private void ValidateTransactionPlanetKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key == _saveGameKeyName ||
            key == PassiveIncomeTransactionKey || key == CurrencyExchangeTransactionKey ||
            key == IapTransactionKey || key == ProcessedIapTransactionsKey || key == GeneralProgressTransactionKey)
            throw new InvalidOperationException("Transaction planet save key is invalid.");
    }

    private void ValidateTransactionSnapshots(string key, string planetJson, string generalJson)
    {
        ValidateTransactionPlanetKey(key);
        ParseSavedData(planetJson, "savedData", ValidatePlanetSnapshot);
        ParseSavedData(generalJson, "savedGeneralData", ValidateGeneralSnapshot);
    }

    private static void ValidatePlanetSnapshot(JObject snapshot)
    {
        RequireSavedNumber(snapshot, "Money");

        JArray counts = RequireSavedArray(
            snapshot, "ItemCount", JTokenType.Integer);

        JArray managers = RequireSavedArray(
            snapshot, "Managers", JTokenType.Boolean);

        JArray bonuses = RequireSavedArray(
            snapshot, "ItemBonusMultiplayer", JTokenType.Integer, 1);

        JArray helpers = RequireSavedArray(
            snapshot, "ItemMaxCountHelper", JTokenType.Integer);

        RequireSavedArray(
            snapshot, "UpgradeItemCount", JTokenType.Integer);

        if (counts.Count == 0 ||
            managers.Count != counts.Count ||
            bonuses.Count != counts.Count ||
            helpers.Count != counts.Count)
        {
            throw new FormatException(
                "Creation lists are empty or have different lengths.");
        }
    }

    private static void ValidateGeneralSnapshot(JObject snapshot)
    {
        RequireSavedNumber(snapshot, "Diamonds");
        RequireSavedNumber(snapshot, "TotalScore");
        if (snapshot.Value<int?>("AvatarSchemaVersion") is int version && version > 0)
        {
            if (snapshot["OwnedAvatarIds"] is not JArray owned ||
                !owned.Any(id => id.Type == JTokenType.String && id.Value<string>() == AvatarCatalog.StandardAvatarId) ||
                snapshot["SelectedAvatarId"]?.Type != JTokenType.String ||
                string.IsNullOrEmpty(snapshot.Value<string>("SelectedAvatarId")) ||
                snapshot["AvatarRevision"]?.Type != JTokenType.Integer || snapshot.Value<long>("AvatarRevision") < 0 ||
                snapshot["AvatarSyncPending"]?.Type != JTokenType.Boolean)
                throw new FormatException("Invalid avatar profile snapshot.");
        }
    }

    private static void RequireSavedNumber(
        JObject snapshot,
        string fieldName)
    {
        JToken value = snapshot[fieldName];

        if (value == null ||
            (value.Type != JTokenType.Integer &&
             value.Type != JTokenType.Float) ||
            !IsValidIapBalance(value.Value<double>()))
        {
            throw new FormatException(
                $"Invalid or missing '{fieldName}'.");
        }
    }

    private static JArray RequireSavedArray(
        JObject snapshot,
        string fieldName,
        JTokenType elementType,
        int minimum = 0)
    {
        JArray values = snapshot[fieldName] as JArray;

        if (values == null)
            throw new FormatException(
                $"Missing array '{fieldName}'.");

        foreach (JToken value in values)
        {
            if (value.Type != elementType ||
                (elementType == JTokenType.Integer &&
                 value.Value<int>() < minimum))
            {
                throw new FormatException(
                    $"Invalid element in '{fieldName}'.");
            }
        }

        return values;
    }

    internal void BindGameContext(GameManager context)
    {
        _gameContext = context;
        _confirmedSources.Clear();
    }

    internal void InvalidateGameContext()
    {
        _confirmedSources.Clear();
        if (_gameContext != null)
            _gameContext.InvalidateSaveData();
    }

    internal void ConfirmRestoredContext(string planetRawJson, string generalRawJson, bool validatePlanet)
    {
        ConfirmSource(_saveKeyName, planetRawJson,
            validatePlanet ? ValidatePlanetSnapshot : null);
        ConfirmSource(_saveGameKeyName, generalRawJson, ValidateGeneralSnapshot);
    }

    internal SaveSource GetPlanetSource() => GetLiveSource(_saveKeyName);
    internal SaveSource GetGeneralSource() => GetLiveSource(_saveGameKeyName);

    private SaveSource GetLiveSource(string key)
    {
        if (!_confirmedSources.TryGetValue(key, out SaveSource source))
            throw new InvalidOperationException($"Live data for '{key}' has not been restored.");
        return source;
    }

    private SaveSource ConfirmSource(string key, string rawJson, Action<JObject> validator)
    {
        VerifyCurrentSource(key, rawJson);
        var source = new SaveSource(this, key, rawJson, validator);
        _confirmedSources[key] = source;
        return source;
    }

    private static void VerifyCurrentSource(string key, string rawJson)
    {
        if (rawJson == null)
        {
            if (!PlayerPrefs.HasKey(key))
                return;
        }
        else if (PlayerPrefs.HasKey(key) &&
            string.Equals(PlayerPrefs.GetString(key), rawJson, StringComparison.Ordinal))
        {
            return;
        }

        throw new InvalidOperationException($"Save '{key}' changed. Restore it again before writing.");
    }

    private static bool TryReadPlanetSnapshot(string saveKey, out GameDataSave save,
        out string rawJson, out PlanetSaveCompatibility.Status status, out string error)
    {
        save = default;
        rawJson = null;
        status = PlanetSaveCompatibility.Status.Invalid;
        error = null;
        try
        {
            ThrowIfAnyRecoveryRequired();
            if (string.IsNullOrWhiteSpace(saveKey))
                throw new ArgumentException("Save key is missing.");
            if (!PlayerPrefs.HasKey(saveKey))
            {
                status = PlanetSaveCompatibility.Status.Missing;
                error = $"Planet save was not found: {saveKey}.";
                return false;
            }

            rawJson = PlayerPrefs.GetString(saveKey);
            List<string> data = ParseSavedData(rawJson, "savedData", ValidatePlanetSnapshot);
            save = JsonUtility.FromJson<GameDataSave>(data[0]);
            status = PlanetSaveCompatibility.Status.Valid;
            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    internal PlanetSaveCompatibility.Status ReadCompatiblePlanetSnapshot(OfflinePlanetEntry entry,
        out GameDataSave save, out string rawJson, out string error)
    {
        save = default;
        rawJson = null;
        error = null;
        try
        {
            if (entry == null)
                throw new InvalidOperationException("Planet configuration is missing.");
            if (!TryReadPlanetSnapshot(entry.SaveKey, out GameDataSave original,
                    out rawJson, out PlanetSaveCompatibility.Status status, out error))
            {
                return status;
            }

            status = PlanetSaveCompatibility.Adapt(original, entry.Items, entry.UpgradeItems,
                out save, out error);
            if (status == PlanetSaveCompatibility.Status.Adapted)
                RegisterPendingBackup(entry.SaveKey, rawJson);
            return status;
        }
        catch (Exception exception)
        {
            save = default;
            error = exception.Message;
            return PlanetSaveCompatibility.Status.Invalid;
        }
    }

    internal bool TryReadClosedPlanet(OfflinePlanetEntry entry, out GameDataSave save,
        out SaveSource source, out string rawJson, out string error)
    {
        save = default;
        source = null;
        rawJson = null;
        error = null;
        string saveKey = entry?.SaveKey;
        if (saveKey == _saveKeyName || saveKey == _saveGameKeyName)
        {
            error = "Use the restored live context for this save key.";
            return false;
        }
        if (!string.IsNullOrWhiteSpace(saveKey))
            _confirmedSources.Remove(saveKey);
        PlanetSaveCompatibility.Status status = ReadCompatiblePlanetSnapshot(
            entry, out save, out rawJson, out error);
        if (status != PlanetSaveCompatibility.Status.Valid &&
            status != PlanetSaveCompatibility.Status.Adapted)
            return false;
        try
        {
            source = ConfirmSource(saveKey, rawJson, ValidatePlanetSnapshot);
            return true;
        }
        catch (Exception exception)
        {
            save = default;
            error = exception.Message;
            return false;
        }
    }

    private SaveWrite MakeWrite(string key, List<string> data, SaveSource source, bool general = false)
    {
        if (source == null || source.Owner != this || source.Key != key)
            throw new InvalidOperationException($"A matching source receipt is required for '{key}'.");
        if (data == null || data.Count != 1 || data[0] == null)
            throw new ArgumentException("Invalid save snapshot.");
        if (source.Validator != null)
            source.Validator(JObject.Parse(data[0]));

        string json = general
            ? JsonUtility.ToJson(new SavedGeneralData { savedGeneralData = data })
            : JsonUtility.ToJson(new SavedData { savedData = data });
        return new SaveWrite(source, json);
    }

    private void PrepareWrites(params SaveWrite[] writes)
    {
        ThrowIfAnyRecoveryRequired();
        if (_gameContext == null || !_gameContext.IsPlanetDataRestored)
            throw new InvalidOperationException("Game data has not been restored.");

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (SaveWrite write in writes)
        {
            SaveSource source = write.Source;
            if (source == null || source.Owner != this || !keys.Add(source.Key) ||
                !_confirmedSources.TryGetValue(source.Key, out SaveSource confirmed) ||
                !ReferenceEquals(source, confirmed))
            {
                throw new InvalidOperationException("The prepared snapshot has an expired source receipt.");
            }
            VerifyCurrentSource(source.Key, source.RawJson);
        }

        foreach (SaveWrite write in writes)
            EnsureBackupBeforeWrite(write.Source.Key);
    }

    private void CompleteWrites(SaveWrite[] writes)
    {
        foreach (SaveWrite write in writes)
        {
            SaveSource source = write.Source;
            ConfirmSource(source.Key, write.Json, source.Validator);
            s_pendingBackupOriginals.Remove(source.Key);
        }
    }

    private void WriteOrdinary(params SaveWrite[] writes)
    {
        PrepareWrites(writes);
        try
        {
            foreach (SaveWrite write in writes)
                PlayerPrefs.SetString(write.Source.Key, write.Json);
            CompleteWrites(writes);
        }
        catch
        {
            MarkStorageWriteFailed();
            throw;
        }
    }

    internal void SaveContext(List<string> planetData, List<string> generalData,
        SaveSource planetSource, SaveSource generalSource)
    {
        WriteOrdinary(MakeWrite(_saveKeyName, planetData, planetSource),
            MakeWrite(_saveGameKeyName, generalData, generalSource, true));
    }

    internal void Flush()
    {
        ThrowIfAnyRecoveryRequired();
        try
        {
            PlayerPrefs.Save();
        }
        catch
        {
            MarkStorageWriteFailed();
            throw;
        }
    }

    private void MarkStorageWriteFailed()
    {
        s_nonIapSaveFailed = true;
        InvalidateGameContext();
    }

    internal void RegisterPendingBackup(string saveKey, string originalRawJson)
    {
        ValidateBackupSaveKey(saveKey);

        if (string.IsNullOrWhiteSpace(originalRawJson))
            throw new ArgumentException("Original save JSON is missing.", nameof(originalRawJson));

        // Only an explicitly registered, current source may replace a stale request.
        VerifyBackupSource(saveKey, originalRawJson);
        s_pendingBackupOriginals[saveKey] = originalRawJson;
    }

    private void EnsureBackupBeforeWrite(string saveKey)
    {
        if (!s_pendingBackupOriginals.TryGetValue(saveKey, out string originalRawJson))
            return;

        VerifyBackupSource(saveKey, originalRawJson);
        CreateOrVerifyOriginalBackup(saveKey, originalRawJson);

        // Keep the request until the primary write succeeds.
    }

    private static void VerifyBackupSource(string saveKey, string originalRawJson)
    {
        if (!PlayerPrefs.HasKey(saveKey) ||
            !string.Equals(PlayerPrefs.GetString(saveKey), originalRawJson, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Save '{saveKey}' changed. Read and adapt it again before writing.");
        }
    }

    private static void ValidateBackupSaveKey(string saveKey)
    {
        if (string.IsNullOrWhiteSpace(saveKey) ||
            saveKey == "." || saveKey == ".." ||
            saveKey.IndexOf('/') >= 0 || saveKey.IndexOf('\\') >= 0 ||
            saveKey.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("Invalid backup save key.", nameof(saveKey));
        }
    }

    private static void CreateOrVerifyOriginalBackup(string saveKey, string originalRawJson)
    {
        string persistentPath = Application.persistentDataPath;
        if (string.IsNullOrEmpty(persistentPath))
            throw new InvalidOperationException("Persistent save directory is unavailable.");

        byte[] originalBytes = new UTF8Encoding(false, true).GetBytes(originalRawJson);
        string hash;
        using (SHA256 sha = SHA256.Create())
        {
            hash = BitConverter.ToString(sha.ComputeHash(originalBytes))
                .Replace("-", string.Empty).ToLowerInvariant();
        }

        string directory = Path.Combine(persistentPath, "SaveBackups", saveKey);
        Directory.CreateDirectory(directory);

        string backupPath = Path.Combine(directory, hash + ".json");
        if (File.Exists(backupPath))
        {
            VerifyOriginalBackupContents(backupPath, originalBytes);
            return;
        }

        string temporaryPath = backupPath + ".tmp";
        try
        {
            using (FileStream stream = new FileStream(
                temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(originalBytes, 0, originalBytes.Length);
                stream.Flush(true);
            }

            File.Move(temporaryPath, backupPath);
            VerifyOriginalBackupContents(backupPath, originalBytes);
        }
        finally
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"Could not remove temporary save backup '{temporaryPath}': {exception.Message}");
            }
        }
    }

    private static void VerifyOriginalBackupContents(string backupPath, byte[] originalBytes)
    {
        byte[] backupBytes = File.ReadAllBytes(backupPath);
        if (backupBytes.Length != originalBytes.Length)
            throw new IOException($"Save backup contents do not match the original: {backupPath}");

        for (int i = 0; i < originalBytes.Length; i++)
        {
            if (backupBytes[i] != originalBytes[i])
                throw new IOException($"Save backup contents do not match the original: {backupPath}");
        }
    }

    public void ResetData()
    {
        ThrowIfAnyRecoveryRequired();
        RecoverPendingTransactions();
        PlayerPrefs.DeleteKey(_saveKeyName);
    }


    [Serializable]
    private struct SavedData
    {
        public List<string> savedData;
    }

    [Serializable]
    private struct SavedGeneralData
    {
        public List<string> savedGeneralData;
    }
}
