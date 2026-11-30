using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

public class MetaPlanetMaterialController : MonoBehaviour
{
    [SerializeField] private string controllerId = "PlanetMaterials";
    [SerializeField] private MetaPlanetMaterialData data;

    [SerializeField] private MetaGameRules _metaGameRules;
    [SerializeField] private GameManager _gameManager;
    private const int DefaultMaterialIndex = 3; // Mat4

    [Header("Targets")]
    [SerializeField] private List<MeshRenderer> largeRenderers = new();
    [SerializeField] private List<MeshRenderer> smallRenderers = new();

    [SerializeField] private int activeMaterialId = -1;
    public List<PlanetMaterialSaveData> state = new();

    private const string ES3_FILE = "meta_materials.es3";
    private string Es3Key => $"materials.{controllerId}";
    internal string SaveId => controllerId;
    private bool CanChangeProgress => _gameManager != null &&
        _gameManager.IsPlanetDataRestored && !SaveSystem.IsRecoveryRequired;
    internal void BindSaveContext(GameManager gameManager) => _gameManager = gameManager;

    public event Action OnMaterialSelected;

    public IReadOnlyList<PlanetMaterialVariant> Materials => data != null && data.Materials != null
        ? data.Materials
        : Array.Empty<PlanetMaterialVariant>();

    private void InitStateIfNeeded()
    {
        if (data == null || data.Materials == null)
        {
            Debug.LogWarning($"[MetaPlanetMaterialController] Data missing on '{name}'");
            return;
        }

        state ??= new List<PlanetMaterialSaveData>();
        if (state.Count > data.Materials.Count || state.Any(s => s == null))
            throw new InvalidOperationException("Incompatible Meta materials state.");
        while (state.Count < data.Materials.Count)
            state.Add(new PlanetMaterialSaveData());
    }

    public bool BuyMaterial(int index)
    {
        if (!CanChangeProgress || !IsValidIndex(index))
            return false;

        if (state[index].isBought)
        {
            SelectMaterial(index);
            return true;
        }

        double price = data.Materials[index].Price;

        if (double.IsNaN(price) ||
            double.IsInfinity(price) ||
            price < 0d)
        {
            Debug.LogWarning(
                $"[MetaPlanetMaterialController] Invalid material price: {price}");
            return false;
        }

        if (_metaGameRules == null || _gameManager == null)
        {
            Debug.LogError(
                "[MetaPlanetMaterialController] GameRules or GameManager is missing");
            return false;
        }

        if (!_metaGameRules.TryHandleVariantItem(price))
            return false;

        try
        {
            state[index].isBought = true;
            SelectMaterial(index);
            if (!_gameManager.TrySaveGeneralGameData()) return false;
        }
        catch (Exception exception)
        {
            _gameManager.InvalidateSaveData();
            Debug.LogException(exception, this);
            return false;
        }

        return true;
    }

    public void SelectMaterial(int index)
    {
        if (!CanChangeProgress) return;
        if (!IsValidIndex(index)) return;
        if (!state[index].isBought) return;

        for (int i = 0; i < state.Count; i++)
            state[i].isActive = i == index;

        activeMaterialId = index;

        ApplyMaterial(index);
        SaveToES3();

        OnMaterialSelected?.Invoke();
    }

    private void ApplyVisualStateFromFlags()
    {
        activeMaterialId = -1;

        for (int i = 0; i < state.Count; i++)
        {
            if (state[i].isActive)
            {
                activeMaterialId = i;
                break;
            }
        }

        if (activeMaterialId >= 0)
            ApplyMaterial(activeMaterialId);
    }

    private void ApplyMaterial(int index)
    {
        if (!IsValidIndex(index)) return;

        PlanetMaterialVariant variant = data.Materials[index];

        ApplyMaterialToRenderers(largeRenderers, variant.LargeObjectsMaterial);
        ApplyMaterialToRenderers(smallRenderers, variant.SmallObjectsMaterial);
    }

    private void ApplyMaterialToRenderers(List<MeshRenderer> renderers, Material material)
    {
        if (material == null) return;

        foreach (var renderer in renderers)
        {
            if (renderer == null) continue;
            renderer.sharedMaterial = material;
        }
    }

    private bool IsValidIndex(int index)
    {
        return data != null &&
               data.Materials != null &&
               state != null &&
               index >= 0 &&
               index < data.Materials.Count &&
               index < state.Count;
    }

    public bool IsMaterialBought(int index)
    {
        return IsValidIndex(index) && state[index].isBought;
    }

    public bool IsMaterialActive(int index)
    {
        return IsValidIndex(index) && state[index].isActive;
    }

    public PlanetMaterialControllerSaveData GetSaveData()
    {
        return new PlanetMaterialControllerSaveData
        {
            id = controllerId,
            materials = state
        };
    }

    public void LoadFromSave(PlanetMaterialControllerSaveData save)
    {
        ValidateSaveData(save);
        state = new List<PlanetMaterialSaveData>();
        InitStateIfNeeded();

        for (int i = 0; i < save.materials.Count; i++)
        {
            state[i].isBought = save.materials[i].isBought;
            state[i].isActive = save.materials[i].isActive;
        }

        if (IsValidIndex(DefaultMaterialIndex))
        {
            state[DefaultMaterialIndex].isBought = true;
            if (!state.Any(s => s.isActive))
                state[DefaultMaterialIndex].isActive = true;
        }
        ApplyVisualStateFromFlags();
    }

    internal PlanetMaterialControllerSaveData ReadSaveData()
    {
        JObject json = MetaVariantsController.ReadJsonSnapshot(ES3_FILE, Es3Key);
        if (json == null)
        {
            var initial = new PlanetMaterialControllerSaveData { id = controllerId };
            ValidateSaveData(initial);
            return initial;
        }
        MetaVariantsController.RequireField(json, "id", JTokenType.String);
        MetaVariantsController.ValidatePurchaseFlags(json["materials"]);
        var save = json.ToObject<PlanetMaterialControllerSaveData>();
        ValidateSaveData(save);
        return save;
    }

    internal void ValidateSaveData(PlanetMaterialControllerSaveData save)
    {
        if (string.IsNullOrWhiteSpace(controllerId) || data == null || data.Materials == null ||
            data.Materials.Any(m => m == null) || save == null || save.id != controllerId ||
            save.materials == null || save.materials.Count > data.Materials.Count ||
            save.materials.Any(m => m == null || (m.isActive && !m.isBought)) ||
            save.materials.Count(m => m.isActive) > 1)
            throw new InvalidOperationException("Invalid Meta materials snapshot or configuration.");
    }

    public void SaveToES3()
    {
        if (!CanChangeProgress)
            throw new InvalidOperationException("Meta progress is not restored.");
        try
        {
            var save = GetSaveData();
            ValidateSaveData(save);
            ES3.Save(Es3Key, JsonUtility.ToJson(save, true), ES3_FILE);
        }
        catch { _gameManager.InvalidateSaveData(); throw; }
    }

    public void LoadFromES3()
    {
        try { LoadFromSave(ReadSaveData()); }
        catch { _gameManager?.InvalidateSaveData(); throw; }
    }
}

[Serializable]
public class PlanetMaterialSaveData
{
    public bool isBought;
    public bool isActive;
}

[Serializable]
public class PlanetMaterialControllerSaveData
{
    public string id;
    public List<PlanetMaterialSaveData> materials = new();
}
