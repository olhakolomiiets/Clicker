using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameData class stores all the data about the Incremental Game part of our project (not the visuals - enemie health and count)
/// </summary>
public class GameData
{
    //Money representation should handle a lot but at some point it will get reset to 0
    public double Money { get; set; }
    public double MoneyPerSec { get; set; }

    //Bonus multiplier allows us to better balance the incremental game
    //https://www.gamedeveloper.com/design/the-math-of-idle-games-part-i
    public List<int> ItemCount = new();
    public List<int> UpgradeItemCount = new();
    public List<bool> Managers = new();
    public List<int> ItemBonusMultiplayer = new();
    public List<int> ItemMaxCountHelper = new();
    public List<ItemData> ItemDataList = new();
    public List<double> ItemIncomePerSec = new();
    public double BoosterMultiplier { get; set; }
    public bool IsBoosterPurchased { get; set; }
    public bool PlanetCompletionVideoConfirmed { get; set; }
    public bool PlanetLevel5IntroConfirmed { get; set; }

    public List<UpgradeItemData> UpgradeItemDataList = new();
    public int IsManagerPurchased;

    public int PassiveIncomeChestSpawnPointIndex;
    public int PassiveIncomeChestPrefabIndex;

    public void SetData(string dataString)
    {
        SetData(dataString, null);
    }

    internal void SetData(string dataString, Action beforeApplyAdaptedData)
    {
        if (String.IsNullOrEmpty(dataString))
            return;
        GameDataSave source = JsonUtility.FromJson<GameDataSave>(dataString);
        PlanetSaveCompatibility.Status status = PlanetSaveCompatibility.Adapt(
            source, ItemDataList, UpgradeItemDataList, out GameDataSave data, out string error);
        if (status == PlanetSaveCompatibility.Status.Invalid)
            throw new InvalidOperationException(error);
        if (status == PlanetSaveCompatibility.Status.Adapted)
            beforeApplyAdaptedData?.Invoke();

        Money = data.Money;
        MoneyPerSec = data.MoneyPerSec;
        ItemCount = data.ItemCount;
        UpgradeItemCount = data.UpgradeItemCount;
        Managers = data.Managers;
        ItemBonusMultiplayer = data.ItemBonusMultiplayer;
        BoosterMultiplier = data.BoosterMultiplier;
        ItemMaxCountHelper = data.ItemMaxCountHelper;
        IsManagerPurchased = data.IsManagerPurchased;
        IsBoosterPurchased = data.IsBoosterPurchased;
        PlanetCompletionVideoConfirmed = data.PlanetCompletionVideoConfirmed;
        PlanetLevel5IntroConfirmed = data.PlanetLevel5IntroConfirmed;
        PassiveIncomeChestSpawnPointIndex = Mathf.Max(0, data.PassiveIncomeChestSpawnPointIndex);
        PassiveIncomeChestPrefabIndex = Mathf.Max(0, data.PassiveIncomeChestPrefabIndex);

        Debug.Log("!!!!!!!!!!!!-------------!!!!!!!!!! GameData /// SetData " + dataString);
    }

    public string GetSaveData()
        => JsonUtility.ToJson(new GameDataSave
        {
            Money = Money,
            MoneyPerSec = MoneyPerSec,
            ItemCount = ItemCount,
            UpgradeItemCount = UpgradeItemCount,
            Managers = Managers,
            ItemBonusMultiplayer = ItemBonusMultiplayer,
            BoosterMultiplier = BoosterMultiplier,
            ItemMaxCountHelper = ItemMaxCountHelper,
            IsManagerPurchased = IsManagerPurchased,
            IsBoosterPurchased = IsBoosterPurchased,
            PlanetCompletionVideoConfirmed = PlanetCompletionVideoConfirmed,
            PlanetLevel5IntroConfirmed = PlanetLevel5IntroConfirmed,
            PassiveIncomeChestSpawnPointIndex = PassiveIncomeChestSpawnPointIndex,
            PassiveIncomeChestPrefabIndex = PassiveIncomeChestPrefabIndex,
        });
}

[Serializable]
public struct GameDataSave
{
    public double Money;
    public double MoneyPerSec;
    public List<int> ItemCount;
    public List<int> UpgradeItemCount;
    public List<bool> Managers;
    public List<int> ItemBonusMultiplayer;
    public double BoosterMultiplier;
    public List<int> ItemMaxCountHelper;
    public int IsManagerPurchased;
    public bool IsBoosterPurchased;
    public bool PlanetCompletionVideoConfirmed;
    public bool PlanetLevel5IntroConfirmed;
    public int PassiveIncomeChestSpawnPointIndex;
    public int PassiveIncomeChestPrefabIndex;
}

