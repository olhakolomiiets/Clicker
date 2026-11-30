using System;
using System.Collections.Generic;

public static class PlanetSaveCompatibility
{
    public enum Status
    {
        Missing,
        Valid,
        Adapted,
        Invalid
    }

    public static Status Adapt(
        GameDataSave? source,
        IReadOnlyList<ItemData> creationItems,
        IReadOnlyList<UpgradeItemData> upgradeItems,
        out GameDataSave adapted,
        out string error)
    {
        adapted = default;
        error = null;

        if (!source.HasValue)
            return Status.Missing;

        if (creationItems == null ||
            creationItems.Count == 0 ||
            upgradeItems == null)
        {
            return Fail("Missing planet configuration.", out error);
        }

        GameDataSave data = source.Value;

        if (data.ItemCount == null ||
            data.Managers == null ||
            data.ItemBonusMultiplayer == null ||
            data.ItemMaxCountHelper == null ||
            data.UpgradeItemCount == null)
        {
            return Fail("Required save lists are missing.", out error);
        }

        int creationCount = data.ItemCount.Count;
        int upgradeCount = data.UpgradeItemCount.Count;

        if (creationCount == 0 ||
            data.Managers.Count != creationCount ||
            data.ItemBonusMultiplayer.Count != creationCount ||
            data.ItemMaxCountHelper.Count != creationCount)
        {
            return Fail(
                "Creation lists are empty or have different lengths.",
                out error);
        }

        if (creationCount > creationItems.Count ||
            upgradeCount > upgradeItems.Count)
        {
            return Fail(
                "Save contains more categories than the current catalog.",
                out error);
        }

        if (!IsNonNegativeFinite(data.Money) ||
            !IsNonNegativeFinite(data.MoneyPerSec) ||
            !IsNonNegativeFinite(data.BoosterMultiplier) ||
            data.IsManagerPurchased < 0)
        {
            return Fail("Save contains invalid numeric fields.", out error);
        }

        for (int i = 0; i < creationItems.Count; i++)
        {
            if (creationItems[i] == null ||
                creationItems[i].MaxCountIncrement < 0)
            {
                return Fail(
                    $"Invalid Creation configuration at index {i}.",
                    out error);
            }

            if (i < creationCount &&
                (data.ItemCount[i] < 0 ||
                 data.ItemBonusMultiplayer[i] <= 0 ||
                 data.ItemMaxCountHelper[i] < 0))
            {
                return Fail(
                    $"Invalid Creation state at index {i}.",
                    out error);
            }
        }

        for (int i = 0; i < upgradeItems.Count; i++)
        {
            if (upgradeItems[i] == null ||
                upgradeItems[i].MaxCountIncrement < 0)
            {
                return Fail(
                    $"Invalid Upgrade configuration at index {i}.",
                    out error);
            }

            if (i < upgradeCount &&
                data.UpgradeItemCount[i] < 0)
            {
                return Fail(
                    $"Invalid Upgrade state at index {i}.",
                    out error);
            }
        }

        adapted = data;

        adapted.ItemCount = new List<int>(data.ItemCount);
        adapted.Managers = new List<bool>(data.Managers);
        adapted.ItemBonusMultiplayer =
            new List<int>(data.ItemBonusMultiplayer);
        adapted.ItemMaxCountHelper =
            new List<int>(data.ItemMaxCountHelper);
        adapted.UpgradeItemCount =
            new List<int>(data.UpgradeItemCount);

        bool changed =
            creationCount < creationItems.Count ||
            upgradeCount < upgradeItems.Count;

        for (int i = 0; i < creationItems.Count; i++)
        {
            if (i >= creationCount)
            {
                adapted.ItemCount.Add(0);
                adapted.Managers.Add(false);
                adapted.ItemBonusMultiplayer.Add(1);
                adapted.ItemMaxCountHelper.Add(0);
            }
            else if (adapted.ItemCount[i] >
                     creationItems[i].MaxCountIncrement)
            {
                adapted.ItemCount[i] =
                    creationItems[i].MaxCountIncrement;

                changed = true;
            }
        }

        for (int i = 0; i < upgradeItems.Count; i++)
        {
            if (i >= upgradeCount)
            {
                adapted.UpgradeItemCount.Add(0);
            }
            else if (adapted.UpgradeItemCount[i] >
                     upgradeItems[i].MaxCountIncrement)
            {
                adapted.UpgradeItemCount[i] =
                    upgradeItems[i].MaxCountIncrement;

                changed = true;
            }
        }

        return changed ? Status.Adapted : Status.Valid;
    }

    private static bool IsNonNegativeFinite(double value)
    {
        return !double.IsNaN(value) &&
               !double.IsInfinity(value) &&
               value >= 0d;
    }

    private static Status Fail(string message, out string error)
    {
        error = message;
        return Status.Invalid;
    }
}