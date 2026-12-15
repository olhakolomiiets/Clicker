using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

[CreateAssetMenu(fileName = "AvatarCatalog", menuName = "Planet Builder/Avatar Catalog")]
public sealed class AvatarCatalog : ScriptableObject
{
    public const string StandardAvatarId = "default";
    public string DefaultAvatarId = StandardAvatarId;
    public List<AvatarDefinition> Avatars = new();

    public bool TryGet(string id, out AvatarDefinition avatar)
    {
        avatar = Avatars?.Find(item => item != null && string.Equals(item.Id, id, StringComparison.Ordinal));
        return avatar != null;
    }

    public Sprite GetSprite(string id)
    {
        if (TryGet(id, out var avatar) && avatar.Sprite != null)
            return avatar.Sprite;
        return TryGet(DefaultAvatarId, out var standard) ? standard.Sprite : null;
    }

    public static bool IsValidId(string id) => id != null &&
        Regex.IsMatch(id, @"\A[a-z0-9][a-z0-9_-]{0,63}\z", RegexOptions.CultureInvariant);

    public bool Validate(out string error)
    {
        error = null;
        if (DefaultAvatarId != StandardAvatarId || Avatars == null)
            error = "DefaultAvatarId must be 'default' and the catalog must exist.";
        else
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var avatar in Avatars)
            {
                if (avatar == null || !IsValidId(avatar.Id) || !ids.Add(avatar.Id))
                    error = "Avatar IDs must be valid, permanent and unique.";
                else if (!AvatarProfileChanges.IsValidBalance(avatar.Price) || avatar.Sprite == null)
                    error = "Every avatar needs a Sprite and a finite, nonnegative price.";
                if (error != null) return false;
            }
            if (!TryGet(DefaultAvatarId, out var standard) || standard.Price != 0d)
                error = "The catalog needs a free default avatar.";
        }
        return error == null;
    }

    private void OnValidate()
    {
        if (!Validate(out string error)) Debug.LogWarning(error, this);
    }
}

[Serializable]
public sealed class AvatarDefinition
{
    [Tooltip("Permanent ID. Never reuse a published ID for another avatar.")]
    public string Id;
    public Sprite Sprite;
    [Min(0)] public double Price;
}

public enum AvatarProfileResult
{
    Success, Unchanged, NotReady, InvalidCatalog, UnknownAvatar, AlreadyOwned,
    NotOwned, InsufficientDiamonds, InvalidData, SaveFailed
}

// Prepares detached snapshots; only GameManager/SaveSystem commit them.
public static class AvatarProfileChanges
{
    public const int SchemaVersion = 1;
    public static bool IsValidBalance(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0d;

    public static bool Migrate(ref GeneralGameDataSave data, string legacyName)
    {
        bool changed = false;
        var owned = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (data.OwnedAvatarIds != null)
            foreach (string id in data.OwnedAvatarIds)
                if (seen.Add(id)) owned.Add(id);
        if (data.OwnedAvatarIds == null || owned.Count != data.OwnedAvatarIds.Count) changed = true;
        if (seen.Add(AvatarCatalog.StandardAvatarId)) { owned.Add(AvatarCatalog.StandardAvatarId); changed = true; }
        if (string.IsNullOrEmpty(data.SelectedAvatarId))
        {
            data.SelectedAvatarId = AvatarCatalog.StandardAvatarId;
            data.AvatarSyncPending = true;
            changed = true;
        }
        if (data.AvatarSchemaVersion == 0 && !string.IsNullOrWhiteSpace(legacyName))
        {
            data.UserName = legacyName;
            changed = true;
        }
        if (data.AvatarSchemaVersion < SchemaVersion)
        {
            data.AvatarSchemaVersion = SchemaVersion;
            data.AvatarSyncPending = true;
            changed = true;
        }
        data.OwnedAvatarIds = owned;
        return changed;
    }

    public static AvatarProfileResult Purchase(ref GeneralGameDataSave data, AvatarCatalog catalog, string id)
    {
        if (catalog == null || !catalog.Validate(out _)) return AvatarProfileResult.InvalidCatalog;
        if (!catalog.TryGet(id, out var avatar)) return AvatarProfileResult.UnknownAvatar;
        if (data.OwnedAvatarIds == null) return AvatarProfileResult.NotReady;
        if (data.OwnedAvatarIds.Contains(id)) return AvatarProfileResult.AlreadyOwned;
        if (!IsValidBalance(data.Diamonds) || !IsValidBalance(avatar.Price)) return AvatarProfileResult.InvalidData;
        if (data.Diamonds < avatar.Price) return AvatarProfileResult.InsufficientDiamonds;
        double balance = data.Diamonds - avatar.Price;
        if (!IsValidBalance(balance) || (avatar.Price > 0d && balance >= data.Diamonds))
            return AvatarProfileResult.InvalidData;
        data.OwnedAvatarIds = new List<string>(data.OwnedAvatarIds) { id };
        data.Diamonds = balance;
        return AvatarProfileResult.Success;
    }

    public static AvatarProfileResult Select(ref GeneralGameDataSave data, AvatarCatalog catalog, string id)
    {
        if (id == data.SelectedAvatarId) return AvatarProfileResult.Unchanged;
        if (!AvatarCatalog.IsValidId(id)) return AvatarProfileResult.InvalidData;
        if (catalog == null || !catalog.TryGet(id, out _)) return AvatarProfileResult.UnknownAvatar;
        if (data.OwnedAvatarIds == null || !data.OwnedAvatarIds.Contains(id)) return AvatarProfileResult.NotOwned;
        if (data.AvatarRevision < 0 || data.AvatarRevision == long.MaxValue) return AvatarProfileResult.InvalidData;
        data.SelectedAvatarId = id;
        data.AvatarRevision++;
        data.AvatarSyncPending = true;
        return AvatarProfileResult.Success;
    }

    public static bool Acknowledge(ref GeneralGameDataSave data, string id, long revision)
    {
        if (!data.AvatarSyncPending || data.SelectedAvatarId != id || data.AvatarRevision != revision) return false;
        data.AvatarSyncPending = false;
        return true;
    }

    public static bool Rebase(ref GeneralGameDataSave data, long serverRevision)
    {
        long revision = Math.Max(data.AvatarRevision, serverRevision);
        if (serverRevision < 0 || revision == long.MaxValue) return false;
        data.AvatarRevision = revision + 1;
        data.AvatarSyncPending = true;
        return true;
    }
}
