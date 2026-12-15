using System;
using System.Collections.Generic;
using UnityEngine;

public partial class GameManager
{
    [Header("User Profile")]
    [SerializeField] private AvatarCatalog _avatarCatalog;
    private bool _avatarDataReady;
    private bool _profileOperationInProgress;

    public AvatarCatalog Avatars => _avatarCatalog;
    public double TotalScore => _generalGameData?.TotalScore ?? 0d;
    public double Diamonds => _generalGameData?.Diamonds ?? 0d;
    public string UserName => _generalGameData?.UserName;
    public string SelectedAvatarId => _generalGameData?.SelectedAvatarId;
    public long AvatarRevision => _generalGameData?.AvatarRevision ?? 0;
    public bool AvatarSyncPending => _generalGameData?.AvatarSyncPending ?? false;
    public bool IsProfileReady => _avatarDataReady && IsPlanetDataRestored && _iapGameContextReady &&
        !_iapApplicationPaused && isActiveAndEnabled && !SaveSystem.IsRecoveryRequired;
    public event Action OnProfileChanged;

    public bool OwnsAvatar(string id) => _generalGameData?.OwnedAvatarIds?.Contains(id) == true;

    private void RestoreAvatarProfile(string originalRawJson)
    {
        var snapshot = JsonUtility.FromJson<GeneralGameDataSave>(_generalGameData.GetSaveData());
        if (AvatarProfileChanges.Migrate(ref snapshot, PlayerPrefs.GetString("UserName", string.Empty)))
        {
            // A prior transition may already have backed up/replaced the original receipt.
            if (originalRawJson != null && _saveSystem.GetGeneralSource().RawJson == originalRawJson)
                _saveSystem.RegisterPendingBackup("SaveGeneralData", originalRawJson);
            CommitProfileSnapshot(snapshot);
        }
        _avatarDataReady = true;
    }

    public AvatarProfileResult TryPurchaseAvatar(string id)
    {
        return ChangeAvatarProfile((ref GeneralGameDataSave snapshot) =>
            AvatarProfileChanges.Purchase(ref snapshot, _avatarCatalog, id), updateEconomy: true);
    }

    public AvatarProfileResult TrySelectAvatar(string id)
    {
        return ChangeAvatarProfile((ref GeneralGameDataSave snapshot) =>
            AvatarProfileChanges.Select(ref snapshot, _avatarCatalog, id));
    }

    public AvatarProfileResult TrySetUserName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return AvatarProfileResult.InvalidData;
        return ChangeAvatarProfile((ref GeneralGameDataSave snapshot) =>
        {
            if (snapshot.UserName == name) return AvatarProfileResult.Unchanged;
            snapshot.UserName = name;
            return AvatarProfileResult.Success;
        });
    }

    internal AvatarProfileResult TryAcknowledgeAvatar(string id, long revision)
    {
        return ChangeAvatarProfile((ref GeneralGameDataSave snapshot) =>
            AvatarProfileChanges.Acknowledge(ref snapshot, id, revision)
                ? AvatarProfileResult.Success : AvatarProfileResult.Unchanged);
    }

    internal AvatarProfileResult TryRebaseAvatar(long serverRevision)
    {
        return ChangeAvatarProfile((ref GeneralGameDataSave snapshot) =>
            AvatarProfileChanges.Rebase(ref snapshot, serverRevision)
                ? AvatarProfileResult.Success : AvatarProfileResult.InvalidData);
    }

    private delegate AvatarProfileResult ProfileChange(ref GeneralGameDataSave snapshot);

    private AvatarProfileResult ChangeAvatarProfile(ProfileChange change, bool updateEconomy = false)
    {
        if (!IsProfileReady || _profileOperationInProgress) return AvatarProfileResult.NotReady;
        _profileOperationInProgress = true;
        try
        {
            // Capture now, including when acknowledging a response received much later.
            var snapshot = JsonUtility.FromJson<GeneralGameDataSave>(_generalGameData.GetSaveData());
            AvatarProfileResult result = change(ref snapshot);
            if (result != AvatarProfileResult.Success) return result;
            CommitProfileSnapshot(snapshot);
        }
        catch (Exception exception)
        {
            InvalidateSaveData();
            Debug.LogException(exception, this);
            return AvatarProfileResult.SaveFailed;
        }
        finally
        {
            _profileOperationInProgress = false;
        }

        if (updateEconomy) _planetMode.UpdateData();
        OnProfileChanged?.Invoke();
        return AvatarProfileResult.Success;
    }

    private void CommitProfileSnapshot(GeneralGameDataSave snapshot)
    {
        string json = JsonUtility.ToJson(snapshot);
        _saveSystem.SaveGeneralProgress(new List<string> { json }, _saveSystem.GetGeneralSource(),
            completeTransition: false, profileUpdate: true);
        // SaveGeneralProgress flushes the journal, the snapshot and journal completion.
        _generalGameData.SetData(json);
    }
}
