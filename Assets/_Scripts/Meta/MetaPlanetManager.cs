using Firebase.Analytics;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class MetaPlanetManager : MonoBehaviour
{
    [SerializeField] private UpgradePanelUI _upgradeUI;
    GeneralGameData _generalGameData;
    [SerializeField] private MetaGameRules _metaGameRules;

    [Header("Score Panel")]
    [SerializeField] private ScorePanel _diamonds;
    [SerializeField] private GameObject _variantObjectPrefab;
    [SerializeField] private GameObject _upgradeObjectPrefab;

    [Header("Variant Planet Objects")]
    [SerializeField] private RectTransform _variantObjectParent;
    [SerializeField] private List<MetaVariantsController> _variants;
    [SerializeField] private List<MetaVariantItemData> _variantItemDataList;
    private List<MetaObjectController> _variantObjectsList = new();

    [Header("Upgrade Planet Objects")]
    [SerializeField] private RectTransform _upgradeObjectParent;
    [SerializeField] private List<MetaUpgradeItemController> _upgradeControllerList;
    [SerializeField] private List<MetaUpgradeItemData> _upgradeItemDataList;
    private List<MetaUpgradeObjectController> _upgradeObjectsList = new();
    private MetaPlanetMaterialController[] _materialControllers = Array.Empty<MetaPlanetMaterialController>();

    internal Action PrepareSaveRestoration(GameManager gameManager)
    {
        if (_variants == null || _variantItemDataList == null ||
            _variants.Count != _variantItemDataList.Count ||
            _upgradeControllerList == null || _upgradeItemDataList == null ||
            _upgradeControllerList.Count != _upgradeItemDataList.Count)
            throw new InvalidOperationException("Meta controller lists do not match their catalogues.");

        var groups = GetSceneComponents<MetaVariantsController>();
        var upgrades = GetSceneComponents<MetaUpgradeItemController>();
        _materialControllers = GetSceneComponents<MetaPlanetMaterialController>();
        if (groups.Length != _variants.Count || groups.Any(g => !_variants.Contains(g)) ||
            groups.Select(g => g.controllerId).Distinct(StringComparer.Ordinal).Count() != groups.Length ||
            upgrades.Length != _upgradeControllerList.Count || upgrades.Any(u => !_upgradeControllerList.Contains(u)) ||
            upgrades.Select(u => u.SaveId).Distinct(StringComparer.Ordinal).Count() != upgrades.Length ||
            _materialControllers.Select(m => m.SaveId).Distinct(StringComparer.Ordinal).Count() != _materialControllers.Length)
            throw new InvalidOperationException("Unknown or duplicate Meta save controller.");

        var groupSaves = new List<VariantsControllerSaveData>();
        for (int i = 0; i < _variants.Count; i++)
        {
            var group = _variants[i];
            if (group == null || _variantItemDataList[i] == null || group.items == null ||
                _variantItemDataList[i].Quantity != group.items.Count)
                throw new InvalidOperationException("Meta group quantity does not match its objects.");
            group.BindSaveContext(gameManager);
            groupSaves.Add(group.ReadSaveData());
        }
        var upgradeSaves = new List<ItemUpgradeSaveData>();
        for (int i = 0; i < _upgradeControllerList.Count; i++)
        {
            var upgrade = _upgradeControllerList[i];
            if (upgrade == null || upgrade.data == null || upgrade.data != _upgradeItemDataList[i] ||
                upgrade.SaveId != upgrade.data.SaveId)
                throw new InvalidOperationException("Meta upgrade SaveId does not match its catalogue.");
            upgrade.BindSaveContext(gameManager);
            var save = MetaUpgradeItemController.ReadValidatedSaveData(upgrade.SaveId, upgrade.data) ??
                new ItemUpgradeSaveData();
            MetaUpgradeItemController.ValidateSaveData(save, upgrade.data);
            upgradeSaves.Add(save);
        }
        var materialSaves = new List<PlanetMaterialControllerSaveData>();
        foreach (var material in _materialControllers)
        {
            material.BindSaveContext(gameManager);
            materialSaves.Add(material.ReadSaveData());
        }

        // Nothing is applied until every component and dependent effect has been checked.
        return () =>
        {
            for (int i = 0; i < _variants.Count; i++)
                _variants[i].LoadFromSave(groupSaves[i]);
            for (int i = 0; i < _upgradeControllerList.Count; i++)
                _upgradeControllerList[i].LoadFromSave(upgradeSaves[i]);
            for (int i = 0; i < _materialControllers.Length; i++)
                _materialControllers[i].LoadFromSave(materialSaves[i]);
        };
    }

    private T[] GetSceneComponents<T>() where T : Component
    {
        var components = new List<T>();
        foreach (var root in gameObject.scene.GetRootGameObjects())
            components.AddRange(root.GetComponentsInChildren<T>(true));
        return components.ToArray();
    }

    internal void SaveMetaProgress()
    {
        // Prevalidate all runtime snapshots before the first ES3 write.
        foreach (var group in _variants) group.ValidateSaveData(group.GetSaveData());
        foreach (var upgrade in _upgradeControllerList)
            MetaUpgradeItemController.ValidateSaveData(upgrade.GetSaveData(), upgrade.data);
        foreach (var material in _materialControllers) material.ValidateSaveData(material.GetSaveData());
        foreach (var group in _variants) group.SaveToES3();
        foreach (var upgrade in _upgradeControllerList) upgrade.SaveToES3();
        foreach (var material in _materialControllers) material.SaveToES3();
    }

    public event Action<int> OnVariantBuyButonClicked, OnUpgradeBuyButonClicked, OnVariantObjectAddButtonClicked, OnUpgradeObjectAddButtonClicked;
    public event Action OnVariantOpened, OnUpgradeOpened;

    public GameObject FirstVariantObjectButton =>
        _variantObjectsList.Count > 0 && _variantObjectsList[0] != null
            ? _variantObjectsList[0].BuyButtonGameObject
            : null;

    public GameObject FirstUpgradeObjectButton =>
        _upgradeObjectsList.Count > 0 && _upgradeObjectsList[0] != null
            ? _upgradeObjectsList[0].BuyButtonGameObject
            : null;


    public void Initialize(GeneralGameData generalData)
    {
        _generalGameData = generalData;

        PrepareVariantUI();
        PrepareUpgradeUI();
        ConnectRulesToUI();

        UpdateUI(_generalGameData, null);
    }

    void Start()
    {
        UpdatePanelUI();
    }

    public void PrepareData(GeneralGameData generalData)
    {
        _generalGameData = generalData;
    }

    public void PrepareGameData(GeneralGameData generalGameData, GameData gameData)
    {
        _generalGameData = generalGameData;

        foreach (var controller in _variants)
            controller.PrepareData(_generalGameData);
    }

    private void ConnectRulesToUI()
    {
        _metaGameRules.OnUpdateGameData += UpdateUI;

        foreach (var controller in _variants)
            controller.SetMetaGameRules(_metaGameRules);
    }

    public void PrepareVariantUI()
    {
        _variantObjectsList.Clear();

        for (int i = 0; i < _variantItemDataList.Count; i++)
        {
            MetaObjectController itemController = Instantiate(_variantObjectPrefab, _variantObjectParent).GetComponent<MetaObjectController>();
            _variantObjectsList.Add(itemController);
            itemController.PrepareVariantObject(_variantItemDataList[i].Icon, _variantItemDataList[i].ItemName);

            _variants[i].SetMetaObjectController(itemController);

            itemController.OnObjectAddButtonClicked += UpdatePanelUI;
        }

        float _scrollItemGroupHeight = 165 * _variantItemDataList.Count;
        _variantObjectParent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _scrollItemGroupHeight);

        UpdatePanelUI();
    }

    public void PrepareUpgradeUI()
    {
        _upgradeObjectsList.Clear();

        for (int i = 0; i < _upgradeItemDataList.Count; i++)
        {
            MetaUpgradeObjectController itemController = Instantiate(_upgradeObjectPrefab, _upgradeObjectParent).GetComponent<MetaUpgradeObjectController>();
            _upgradeObjectsList.Add(itemController);
            itemController.PrepareUpgradeObject(_upgradeItemDataList[i].Icon, _upgradeItemDataList[i].ItemName);

            MetaUpgradeItemController upgradeController = _upgradeControllerList[i];

            if (upgradeController.data != null)
                itemController.SetBuyPrice(upgradeController.data.Price);

            upgradeController.SetMetaGameRules(_metaGameRules);
            upgradeController.SetMetaObjectController(itemController);

            itemController.OnObjectAddButtonClicked += UpdatePanelUI;
        }

        float _scrollItemGroupHeight = 165 * _upgradeItemDataList.Count;
        _upgradeObjectParent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _scrollItemGroupHeight);

        OnUpgradeObjectAddButtonClicked += ActivateNewUpgradeObject;

        UpdatePanelUI();
    }

    private void ConnectEvents(int i, MetaObjectController itemController)
    {
        itemController.OnObjectAddButtonClicked += () => OnVariantObjectAddButtonClicked?.Invoke(i);
    }

    public void ActivateNewVariantObject(int i)
    {
        _variants[i].ActivateNextObject();
    }

    public void ActivateNewUpgradeObject(int i)
    {
        //_upgradeObjectActivator[i].ActivateNextObject();
    }

    public void UpdateUI(GeneralGameData data, GameData gameData)
    {
        _diamonds.SetDiamondsScore(data.Diamonds);

        foreach (MetaVariantsController controller in _variants)
        {
            controller.PrepareData(data);
            controller.MetaObjectUI();
        }

        UpdatePanelUI();
    }

    public void UpdatePanelUI()
    {
        for (int i = 0; i < _variantObjectsList.Count; i++)
        {
            _variantObjectsList[i].SetItemCount(_variants[i].ItemCount, _variantItemDataList[i].Quantity);

            _variantObjectsList[i].DisableBuyPanel(_variants[i].CanAddObject(_variantItemDataList[i].Quantity));
        }

        for (int i = 0; i < _upgradeObjectsList.Count; i++)
        {
            MetaUpgradeItemController controller = _upgradeControllerList[i];

            _upgradeObjectsList[i].DisableBuyPanel(!controller.isActive);
            _upgradeObjectsList[i].ToggleBuyButton(controller.CanAdd());
        }
    }
}
