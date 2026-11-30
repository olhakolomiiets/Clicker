using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

public class MetaVariantsController : MonoBehaviour
{
    public string controllerId;
    public List<MetaVariantItemController> items;

    [Header("Variant UI")]
    [SerializeField] private GameObject _variantButton;
    [SerializeField] private RectTransform _variantItemParent;
    [SerializeField] private GameObject _variantPanel;
    [SerializeField] private Button _closeButton;
    [SerializeField] private MetaVariantItemController _variant;
    public List<VariantButtonUI> _variantButtonList = new();

    [Header("Variant Object Activator")]
    public MetaObjectController itemController;
    public List<PlanetObject> objectsToActivate = new();
    [SerializeField] private int itemCount;
    public int ItemCount => itemCount;
    [SerializeField] private MetaObjectPlaceRotator objectPlaceRotator;
    private DragRotateGPT _planetRotator;

    private bool _firstTutorialAdd;
    private bool _firstTutorialAddQueued;

    private GeneralGameData gameData;
    private MetaGameRules _metaGameRules;
    private GameManager _gameManager;
    internal bool CanChangeProgress => _gameManager != null &&
        _gameManager.IsPlanetDataRestored && !SaveSystem.IsRecoveryRequired;

    internal void BindSaveContext(GameManager gameManager)
    {
        _gameManager = gameManager;
        ValidateUniqueIds();
        objectsToActivate.Clear();
        foreach (var item in items)
        {
            item.BindSaveContext(this);
            var planetObject = item.GetComponent<PlanetObject>();
            if (planetObject == null)
                throw new InvalidOperationException($"Missing PlanetObject: {item.itemId}.");
            objectsToActivate.Add(planetObject);
        }
    }

    public event Action OnVariantOpened;
    public event Action<double> OnVariantBuyButonClicked, OnVariantObjectAddButtonClicked;

    #region ES3 SETTINGS
    private const string ES3_FILE = "meta.es3";
    private string Es3Key => $"meta.{controllerId}";
    #endregion

    void OnEnable()
    {
        _planetRotator = objectPlaceRotator.gameObject.GetComponent<DragRotateGPT>();

        objectsToActivate.Clear();

        foreach (MetaVariantItemController controller in items)
        {
            PlanetObject obj = controller.GetComponent<PlanetObject>();
            objectsToActivate.Add(obj);

            controller.OnVariantPanelOpened -= OpenVariantPanel;
            controller.OnVariantPanelOpened += OpenVariantPanel;
        }

        _closeButton.onClick.RemoveListener(CloseVariantPanel);
        _closeButton.onClick.AddListener(CloseVariantPanel);
    }

    public void OpenVariantPanel(MetaVariantItemController item)
    {
        if (!CanChangeProgress) return;
        Debug.Log(
            $"[Variants] OPEN | " +
            $"Controller: {controllerId} | " +
            $"Item: {item.itemId} | " +
            $"Variants: {item.Variants.Count} | " +
            $"Children: {_variantItemParent.childCount} | " +
            $"Frame: {Time.frameCount}"
        );

        for (int i = _variantItemParent.childCount - 1; i >= 0; i--)
        {
            Transform child = _variantItemParent.GetChild(i);
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }

        _variantButtonList.Clear();

        if (_variant != null)
            _variant.OnSelectVariantItem -= UpdateVariantUI;

        _variant = item;
        _variantPanel.SetActive(true);
        _planetRotator.enabled = false;

        for (int i = 0; i < item.Variants.Count; i++)
        {
            VariantButtonUI btn = Instantiate(_variantButton, _variantItemParent).GetComponent<VariantButtonUI>();

            _variantButtonList.Add(btn);

            btn.Init(
                item.Variants[i],
                i,
                item,
                item.state[i].isActive,
                item.state[i].isBought,
                TryPurchaseVariant);

            if (gameData != null) btn.ToggleBuyButton(gameData.Diamonds >= item.Variants[i].Price);
            ConnectVariantEvents(btn);
        }

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_variantItemParent);

        _variant.OnSelectVariantItem += UpdateVariantUI;

        OnVariantOpened?.Invoke();
    }

    public void CloseVariantPanel()
    {
        for (int i = _variantItemParent.childCount - 1; i >= 0; i--)
        {
            Transform child = _variantItemParent.GetChild(i);
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }

        if (_variant != null)
        {
            _variant.OnSelectVariantItem -= UpdateVariantUI;
            _variant = null;
        }

        _variantButtonList.Clear();
        _variantPanel.SetActive(false);
        _planetRotator.enabled = true;
    }

    public void PrepareData(GeneralGameData data)
    {
        gameData = data;
        UpdateVariantUI();
    }

    public void SetMetaObjectController(MetaObjectController item)
    {
        itemController = item;
        itemController.OnObjectAddButtonClicked += ActivateNextObject;
    }

    public void SetMetaGameRules(MetaGameRules metaGameRules)
    {
        _metaGameRules = metaGameRules;
    }

    public void UpdateVariantUI()
    {
        if (gameData == null) return;

        foreach (var btn in _variantButtonList)
        {
            btn.ToggleBuyButton(CanChangeProgress && gameData.Diamonds >= btn.Price);
            btn.UpdateButtonText(_variant.state[btn.Index].isActive, _variant.state[btn.Index].isBought);
        }
    }

    public void MetaObjectUI()
    {
        bool allActive = items.Any(item => !item.gameObject.activeInHierarchy);
        itemController.DisableBuyPanel(allActive);
    }

    private void ConnectVariantEvents(VariantButtonUI variantButton)
    {
        variantButton.OnBuyButtonClicked += (price) => OnVariantBuyButonClicked?.Invoke(price);
    }

    private bool TryPurchaseVariant(double price)
    {
        return CanChangeProgress && _metaGameRules != null && _metaGameRules.TryHandleVariantItem(price);
    }

    private void ConnectEvents(int i, MetaObjectController itemController)
    {
        itemController.OnObjectAddButtonClicked += () => OnVariantObjectAddButtonClicked?.Invoke(i);
    }

    #region  SAVE / LOAD

    public VariantsControllerSaveData GetSaveData()
    {
        VariantsControllerSaveData data = new();
        data.id = controllerId;
        data.variantCount = itemCount;

        foreach (var item in items)
            data.items.Add(item.GetSaveData());

        return data;
    }

    public void LoadFromSave(VariantsControllerSaveData data)
    {
        ValidateSaveData(data);
        itemCount = data.variantCount;
        foreach (var controller in items)
        {
            var itemData = data.items.FirstOrDefault(s => s.id == controller.itemId) ??
                new ItemControllerSaveData { id = controller.itemId };
            controller.LoadFromSave(itemData);
            controller.gameObject.SetActive(controller.isActive);
        }
    }

    internal VariantsControllerSaveData ReadSaveData()
    {
        ValidateUniqueIds();
        JObject json = ReadJsonSnapshot(ES3_FILE, Es3Key);
        if (json == null)
            return new VariantsControllerSaveData { id = controllerId };
        RequireField(json, "id", JTokenType.String);
        RequireField(json, "variantCount", JTokenType.Integer);
        var savedItems = (JArray)RequireField(json, "items", JTokenType.Array);
        foreach (var token in savedItems)
        {
            if (token is not JObject item)
                throw new InvalidOperationException($"Invalid item in {Es3Key}.");
            RequireField(item, "id", JTokenType.String);
            bool active = RequireField(item, "isActive", JTokenType.Boolean).Value<bool>();
            JToken variants = item["variants"];
            if (variants == null || variants.Type == JTokenType.Null)
            {
                if (active) throw new InvalidOperationException($"Missing variants in {Es3Key}.");
                item["variants"] = new JArray();
                continue;
            }
            ValidatePurchaseFlags(variants);
        }
        var data = json.ToObject<VariantsControllerSaveData>();
        ValidateSaveData(data);
        return data;
    }

    internal void ValidateSaveData(VariantsControllerSaveData data)
    {
        ValidateUniqueIds();
        if (data == null || data.id != controllerId || data.items == null ||
            data.variantCount < 0 || data.variantCount > items.Count || data.items.Count > items.Count)
            throw new InvalidOperationException($"Invalid group snapshot: {Es3Key}.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var saved in data.items)
        {
            var item = saved == null ? null : items.FirstOrDefault(i => i.itemId == saved.id);
            if (item == null || !ids.Add(saved.id))
                throw new InvalidOperationException($"Unknown or duplicate item in {Es3Key}.");
            item.ValidateSaveData(saved);
        }
    }

    public void SaveToES3()
    {
        if (!CanChangeProgress)
            throw new InvalidOperationException("Meta progress is not restored.");
        try
        {
            var data = GetSaveData();
            ValidateSaveData(data);
            ES3.Save(Es3Key, JsonUtility.ToJson(data, true), ES3_FILE);
        }
        catch
        {
            _gameManager.InvalidateSaveData();
            throw;
        }
    }

    internal void SaveVariantSelection()
    {
        SaveToES3();
        if (!_gameManager.TrySaveGeneralGameData())
            throw new InvalidOperationException("Meta purchase balance could not be saved.");
    }

    public void LoadFromES3()
    {
        try { LoadFromSave(ReadSaveData()); }
        catch { _gameManager?.InvalidateSaveData(); throw; }
    }
    private void OnDisable()
    {
        _closeButton.onClick.RemoveListener(CloseVariantPanel);

        foreach (var controller in items)
            controller.OnVariantPanelOpened -= OpenVariantPanel;
    }

    #endregion

    #region OBJECT ACTIVATOR

    internal void SetFirstTutorialAdd(bool enabled)
    {
        _firstTutorialAdd = enabled;
        _firstTutorialAddQueued = false;
    }

    internal bool CanAddObject(int maxCount)
    {
        if (!CanChangeProgress) return false;
        return _firstTutorialAdd
            ? !_firstTutorialAddQueued && items.Count > 0 && !items[0].isActive
            : itemCount >= 0 && itemCount < maxCount;
    }

    public void ActivateNextObject()
    {
        if (!CanAddObject(objectsToActivate.Count) || objectsToActivate.Count == 0) return;
        if (_firstTutorialAdd)
        {
            // A saved cursor can already point past an interrupted first placement.
            _firstTutorialAddQueued = true;
            itemCount = Mathf.Max(itemCount, 1);
            objectPlaceRotator.AddToNeedToShowList(objectsToActivate[0]);
            SaveToES3();
            return;
        }

        if (itemCount < objectsToActivate.Count)
        {
            objectPlaceRotator.AddToNeedToShowList(objectsToActivate[itemCount]);
            itemCount++;
            SaveToES3();
        }
    }

    public void ActivatePurchasedObject(int objectCount)
    {
        for (int i = 0; i < objectCount; i++)
        {
            Animator animator = objectsToActivate[i].gameObject.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;
            objectsToActivate[i].gameObject.SetActive(true);
        }

        itemCount = objectCount;
    }
    #endregion

    private void ValidateUniqueIds()
    {
        if (string.IsNullOrWhiteSpace(controllerId))
            throw new InvalidOperationException("Missing Meta group controllerId.");
        if (items == null)
            throw new InvalidOperationException($"Missing Meta items list: group='{controllerId}'.");
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (item == null)
            {
                string reason = ReferenceEquals(item, null) ? "missing" : "destroyed";
                string id = ReferenceEquals(item, null) ? "<unavailable>" : item.itemId;
                throw new InvalidOperationException(
                    $"Unavailable Meta component: group='{controllerId}', index={index}, id='{id}', reason={reason}.");
            }
            if (string.IsNullOrWhiteSpace(item.itemId))
                throw new InvalidOperationException(
                    $"Missing Meta itemId: group='{controllerId}', index={index}.");
            if (indices.TryGetValue(item.itemId, out int previousIndex))
                throw new InvalidOperationException(
                    $"Duplicate Meta itemId: group='{controllerId}', index={index}, id='{item.itemId}', firstIndex={previousIndex}.");
            indices.Add(item.itemId, index);
        }
        foreach (var item in items)
            item.ValidateConfiguration();
    }

    // Validate the complete file: a missing key is safe only in a readable ES3 container.
    internal static JToken ReadStoredValue(string file, string key)
    {
        if (!ES3.FileExists(file)) return null;
        JObject contents = ParseObject(ES3.LoadRawString(file));
        foreach (var property in contents.Properties())
        {
            if (property.Value is not JObject stored || stored["__type"]?.Type != JTokenType.String ||
                stored.Property("value") == null)
                throw new InvalidOperationException($"Invalid ES3 container: {file}.");
        }
        if (!contents.TryGetValue(key, out JToken entry)) return null;
        if (entry is not JObject wrapper || wrapper["__type"]?.Type != JTokenType.String ||
            wrapper["value"] == null || wrapper["value"].Type == JTokenType.Null)
            throw new InvalidOperationException($"Invalid ES3 entry: {file}/{key}.");
        return wrapper["value"];
    }

    internal static JObject ReadJsonSnapshot(string file, string key)
    {
        JToken value = ReadStoredValue(file, key);
        if (value == null) return null;
        if (value.Type != JTokenType.String)
            throw new InvalidOperationException($"Invalid JSON snapshot: {file}/{key}.");
        return ParseObject(ES3.Load<string>(key, file));
    }

    private static JObject ParseObject(string json) => JObject.Parse(json,
        new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

    internal static JToken RequireField(JObject json, string field, JTokenType type)
    {
        JToken value = json[field];
        if (value == null || value.Type != type)
            throw new InvalidOperationException($"Invalid Meta field: {field}.");
        return value;
    }

    internal static void ValidatePurchaseFlags(JToken values)
    {
        if (values is not JArray array)
            throw new InvalidOperationException("Invalid Meta purchase list.");
        foreach (var value in array)
        {
            if (value is not JObject flags)
                throw new InvalidOperationException("Invalid Meta purchase entry.");
            RequireField(flags, "isBought", JTokenType.Boolean);
            RequireField(flags, "isActive", JTokenType.Boolean);
        }
    }
}


#region SAVE DATA
[Serializable]
public class ItemVariantSaveData
{
    public bool isBought;
    public bool isActive;
}

[Serializable]
public class ItemControllerSaveData
{
    public string id;
    public bool isActive;
    public List<ItemVariantSaveData> variants = new();
}

[Serializable]
public class VariantsControllerSaveData
{
    public string id;
    public int variantCount;
    public List<ItemControllerSaveData> items = new();
}
#endregion
