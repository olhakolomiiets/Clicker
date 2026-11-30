using System;
using System.Collections.Generic;
using UnityEngine;

public class MetaUpgradeEffects
{
    private Dictionary<ItemData, double> _incomeMultipliers = new();
    private Dictionary<ItemData, double> _timeMultipliers = new();

    public void Rebuild(IEnumerable<MetaUpgradeItemData> configs)
    {
        var incomeMultipliers = new Dictionary<ItemData, double>();
        var timeMultipliers = new Dictionary<ItemData, double>();

        if (configs == null)
        {
            _incomeMultipliers = incomeMultipliers;
            _timeMultipliers = timeMultipliers;
            return;
        }

        HashSet<string> processedIds = new();

        foreach (var config in configs)
        {
            if (config == null) continue;

            if (string.IsNullOrWhiteSpace(config.SaveId))
            {
                throw new InvalidOperationException($"[MetaUpgradeEffects] Missing SaveId: {config.name}");
            }

            if (!processedIds.Add(config.SaveId))
            {
                throw new InvalidOperationException($"[MetaUpgradeEffects] Duplicate SaveId: {config.SaveId}");
            }

            ItemUpgradeSaveData save = MetaUpgradeItemController.ReadValidatedSaveData(config.SaveId, config);

            if (save == null || !save.isActive)
                continue;

            if (config.EffectType == MetaUpgradeEffectType.None) continue;
            if (config.TargetItems == null)
                throw new InvalidOperationException($"[MetaUpgradeEffects] Missing targets: {config.SaveId}");

            int level = save.upgradeLevel;

            double multiplier = config.Upgrades[level].BonusValue;

            if (double.IsNaN(multiplier) ||
                double.IsInfinity(multiplier) ||
                multiplier <= 0)
            {
                throw new InvalidOperationException($"[MetaUpgradeEffects] Invalid multiplier: {config.SaveId}");
            }

            Dictionary<ItemData, double> targetDictionary;

            switch (config.EffectType)
            {
                case MetaUpgradeEffectType.IncomeMultiplier:
                    targetDictionary = incomeMultipliers;
                    break;

                case MetaUpgradeEffectType.ProductionTimeMultiplier:
                    targetDictionary = timeMultipliers;
                    break;

                default:
                    continue;
            }

            HashSet<ItemData> uniqueItems = new(config.TargetItems);

            foreach (ItemData item in uniqueItems)
            {
                if (item == null)
                    continue;

                double current = targetDictionary.TryGetValue(
                    item, out double value) ? value : 1d;

                targetDictionary[item] = current * multiplier;
            }
        }
        _incomeMultipliers = incomeMultipliers;
        _timeMultipliers = timeMultipliers;
    }

    public double GetIncomeMultiplier(ItemData item)
    {
        return item != null &&
               _incomeMultipliers.TryGetValue(item, out double value)
            ? value
            : 1d;
    }

    public double GetTimeMultiplier(ItemData item)
    {
        return item != null &&
               _timeMultipliers.TryGetValue(item, out double value)
            ? value
            : 1d;
    }
}
