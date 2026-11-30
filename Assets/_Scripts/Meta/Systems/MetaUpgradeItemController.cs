using UnityEngine;
using System.Collections.Generic;
using System;
using Newtonsoft.Json.Linq;

[RequireComponent(typeof(PlanetObject))]
public class MetaUpgradeItemController : MonoBehaviour
{
    public enum UpgradeVisualMode
    {
        BoxThenPrefab,
        BoxWithChildrenByLevel
    }

    [SerializeField] private string upgradeId;
    public MetaUpgradeItemData data;
    private GameObject instance;
    private GameObject box;
    private GameObject _instancePrefab;
    private GameManager _gameManager;
    internal string SaveId => string.IsNullOrEmpty(upgradeId) ? gameObject.name : upgradeId;
    private bool CanChangeProgress => _gameManager != null &&
        _gameManager.IsPlanetDataRestored && !SaveSystem.IsRecoveryRequired;
    internal void BindSaveContext(GameManager gameManager) => _gameManager = gameManager;

    [SerializeField] private UpgradePanelUI panelUI;
    public UpgradePanelUI PanelUI => panelUI;

    public MetaUpgradeObjectController itemController;
    private MetaGameRules _metaGameRules;

    public List<PlanetObject> objectsToActivate;
    [SerializeField] private int itemCount = 0;
    [SerializeField] private MetaObjectPlaceRotator objectPlaceRotator;
    [HideInInspector] public int currentLevel;
    [HideInInspector] public Sprite nextIcon;
    public bool isActive;

    [Header("Visual Mode")]
    [SerializeField] private UpgradeVisualMode visualMode = UpgradeVisualMode.BoxThenPrefab;

    [Header("Box Children By Level Mode")]
    [SerializeField] private int activeChildrenOnPurchase = 2;

    private const string ES3_FILE = "meta_upgrades.es3";
    private string Es3Key => $"upgrade.{(string.IsNullOrEmpty(upgradeId) ? gameObject.name : upgradeId)}";

    private Vector3 mouseDownPosition;
    private bool isDragging;
    private bool worldPressAllowed;
    [SerializeField] private float dragThreshold = 15f;

    public event Action OnUpgradePurchased;

    public void SetMetaObjectController(MetaUpgradeObjectController item)
    {
        itemController = item;
        itemController.OnObjectAddButtonClicked += InstantiateBoxPrefab;
    }

    public void SetMetaGameRules(MetaGameRules metaGameRules)
    {
        _metaGameRules = metaGameRules;
    }

    public bool CanAdd()
    {
        if (!CanChangeProgress || isActive ||
            data == null ||
            data.BoxPrefab == null ||
            data.Upgrades == null ||
            data.Upgrades.Count == 0 ||
            _metaGameRules == null ||
            !_metaGameRules.IsPrepared)
        {
            return false;
        }

        double price = data.Price;

        return !double.IsNaN(price) &&
               !double.IsInfinity(price) &&
               price >= 0d &&
               (price == 0d || _metaGameRules.CanAfford(price));
    }

    public bool CanUpgrade()
    {
        return CanChangeProgress && TryGetNextUpgradeCost(out double price) &&
               _metaGameRules != null &&
               _metaGameRules.CanAfford(price);
    }

    public bool Upgrade()
    {
        if (!CanChangeProgress || !TryGetNextUpgradeCost(out double price) ||
            _metaGameRules == null ||
            !_metaGameRules.TryHandleUpgradeLevel(price))
        {
            return false;
        }

        try
        {
            currentLevel++;
            ApplyLevel(currentLevel);
            SaveToES3();
            if (!_gameManager.TrySaveGeneralGameData()) return false;
        }
        catch (Exception exception)
        {
            _gameManager.InvalidateSaveData();
            Debug.LogException(exception, this);
            return false;
        }
        OnUpgradePurchased?.Invoke();
        return true;
    }

    public bool TryGetNextUpgradeCost(out double price)
    {
        price = 0d;

        if (data == null ||
            data.Upgrades == null ||
            data.Upgrades.Count == 0 ||
            currentLevel < 0 ||
            currentLevel >= data.Upgrades.Count - 1)
        {
            return false;
        }

        price = data.Upgrades[currentLevel + 1].UpgradeCost;
        return price >= 0d;
    }

    void ApplyLevel(int lvl)
    {
        if (data != null && data.Upgrades != null && lvl >= 0 && lvl < data.Upgrades.Count)
            Debug.Log($"[Upgrade] {gameObject.name} level {lvl}, bonus = {data.Upgrades[lvl].BonusValue}");

        if (!isActive)
        {
            HideAllVisuals();
            return;
        }

        if (visualMode == UpgradeVisualMode.BoxWithChildrenByLevel)
        {
            EnsureBoxExists();
            ApplyBoxChildrenState();
            return;
        }

        if (lvl > 0)
            BuildInstance();
    }

    void OnMouseDown()
    {
        worldPressAllowed = !PlanetInputBlocker.IsBlocked();

        if (!worldPressAllowed)
            return;

        mouseDownPosition = Input.mousePosition;
        isDragging = false;
    }

    void OnMouseDrag()
    {
        if (Vector3.Distance(Input.mousePosition, mouseDownPosition) > dragThreshold)
            isDragging = true;
    }

    void OnMouseUpAsButton()
    {
        bool canOpen = worldPressAllowed
                       && !isDragging
                       && !PlanetInputBlocker.IsBlocked();

        worldPressAllowed = false;

        if (canOpen)
            panelUI.Open(this);
    }

    private void InstantiateBoxPrefab()
    {
        if (!CanAdd())
            return;

        double price = data.Price;

        if (price > 0d &&
            !_metaGameRules.TryHandleUpgradeLevel(price, notify: false))
        {
            return;
        }

        currentLevel = 0;
        isActive = true;

        BuildInstance();
        SaveToES3();
        if (!_gameManager.TrySaveGeneralGameData())
            throw new InvalidOperationException("Meta upgrade balance could not be saved.");

        _metaGameRules.SendDataUpdate();

        if (objectPlaceRotator != null)
            objectPlaceRotator.AddToNeedToShowList(GetComponent<PlanetObject>());
    }

    public void BuildInstance()
    {
        if (!isActive)
        {
            HideAllVisuals();
            return;
        }

        if (visualMode == UpgradeVisualMode.BoxWithChildrenByLevel)
        {
            EnsureBoxExists();
            ApplyBoxChildrenState();
            return;
        }

        if (isActive && currentLevel == 0)
        {
            if (instance != null)
                instance.SetActive(false);

            EnsureBoxExists();

            if (box != null)
                box.SetActive(true);

            return;
        }

        if (currentLevel > 0)
        {
            if (box != null)
                box.SetActive(false);

            var targetPrefab = GetPrefabForCurrentLevel();
            if (targetPrefab == null)
                return;

            if (instance != null && _instancePrefab != targetPrefab)
            {
                Destroy(instance);
                instance = null;
            }
            if (instance == null)
                instance = Instantiate(targetPrefab, transform);
            _instancePrefab = targetPrefab;
            instance.SetActive(true);
        }
    }

    private void EnsureBoxExists()
    {
        if (box == null && data?.BoxPrefab != null)
            box = Instantiate(data.BoxPrefab, transform);
    }

    private void HideAllVisuals()
    {
        if (box != null)
            box.SetActive(false);

        if (instance != null)
            instance.SetActive(false);

        DisableAllBoxChildren();
    }

    private void DisableAllBoxChildren()
    {
        if (box == null) return;

        for (int i = 0; i < box.transform.childCount; i++)
        {
            var child = box.transform.GetChild(i);
            if (child != null)
                child.gameObject.SetActive(false);
        }
    }

    private void ApplyBoxChildrenState()
    {
        if (box == null) return;

        if (instance != null)
            instance.SetActive(false);

        box.SetActive(true);
        DisableAllBoxChildren();

        int activeCount = Mathf.Clamp(activeChildrenOnPurchase + currentLevel, 0, box.transform.childCount);

        for (int i = 0; i < activeCount; i++)
        {
            var child = box.transform.GetChild(i);
            if (child != null)
                child.gameObject.SetActive(true);
        }
    }

    public void ActivateUpgradeObject()
    {
        //if (objectsToActivate == null || objectPlaceRotator == null) return;

        if (itemCount < objectsToActivate.Count)
        {
            objectPlaceRotator.AddToNeedToShowList(objectsToActivate[itemCount]);
            itemCount++;
        }
        else
        {
            itemCount = 0;
        }
    }

    private GameObject GetPrefabForCurrentLevel()
    {
        if (data == null || data.LevelPrefabs == null || data.LevelPrefabs.Count == 0)
            return null;

        int prefabIndex = currentLevel - 1;

        if (prefabIndex < 0 || prefabIndex >= data.LevelPrefabs.Count)
            return null;

        return data.LevelPrefabs[prefabIndex];
    }


    #region SAVE / LOAD (Easy Save 3)

    public ItemUpgradeSaveData GetSaveData()
    {
        return new ItemUpgradeSaveData
        {
            upgradeLevel = currentLevel,
            isActive = isActive
        };
    }

    public void LoadFromSave(ItemUpgradeSaveData s)
    {
        ValidateSaveData(s, data);

        currentLevel = s.upgradeLevel;
        isActive = s.isActive;

        ApplyLevel(currentLevel);
        BuildInstance();
    }

    public void SaveToES3()
    {
        if (!CanChangeProgress)
            throw new InvalidOperationException("Meta progress is not restored.");
        try
        {
            var payload = GetSaveData();
            ValidateSaveData(payload, data);
            ES3.Save(Es3Key, payload, ES3_FILE);
        }
        catch { _gameManager.InvalidateSaveData(); throw; }
    }

    public void LoadFromES3()
    {
        try { LoadFromSave(ReadValidatedSaveData(SaveId, data) ?? new ItemUpgradeSaveData()); }
        catch { _gameManager?.InvalidateSaveData(); throw; }
    }

    internal static ItemUpgradeSaveData ReadValidatedSaveData(string id, MetaUpgradeItemData config)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new InvalidOperationException("Missing Meta upgrade ID.");
        string key = $"upgrade.{id}";
        JToken stored = MetaVariantsController.ReadStoredValue(ES3_FILE, key);
        if (stored == null) return null;
        if (stored is not JObject json)
            throw new InvalidOperationException($"Invalid upgrade snapshot: {key}.");
        MetaVariantsController.RequireField(json, "upgradeLevel", JTokenType.Integer);
        MetaVariantsController.RequireField(json, "isActive", JTokenType.Boolean);
        var result = ES3.Load<ItemUpgradeSaveData>(key, ES3_FILE);
        ValidateSaveData(result, config);
        return result;
    }

    internal static void ValidateSaveData(ItemUpgradeSaveData save, MetaUpgradeItemData config)
    {
        if (config == null || config.Upgrades == null || config.Upgrades.Count == 0 ||
            save == null || save.upgradeLevel < 0 || save.upgradeLevel >= config.Upgrades.Count ||
            config.Upgrades[save.upgradeLevel] == null || (!save.isActive && save.upgradeLevel != 0))
            throw new InvalidOperationException("Invalid Meta upgrade level or configuration.");
    }

    #endregion
}

#region SAVE DATA
[Serializable]
public class ItemUpgradeSaveData
{
    public int upgradeLevel;
    public bool isActive;
}
#endregion
