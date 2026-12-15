using UnityEngine;
using UnityEngine.Networking;

public partial class Leaderboard : MonoBehaviour
{
    [SerializeField] private GameManager _profileContext;
    private UnityWebRequest _activeRequest;
    private string ApiUrl => LeaderboardApiConfiguration.Current.ApiUrl;

    private string deviceID;
    private bool _pagingReady;

    private void OnEnable()
    {
        if (_profileContext == null) GameManager.TryGetSceneContext(out _profileContext);
        _pagingReady = false;
        if (!TryValidateConfiguration(out string error))
        {
            Debug.LogWarning("[Leaderboard] Global UI is not configured: " + error, this);
            return;
        }
        deviceID = SystemInfo.deviceUniqueIdentifier;
        _pagingReady = true;
        EnablePaging();
        _profileContext.OnProfileChanged += RefreshPagedIdentity;
        _profileContext.OnPlanetDataRestored += RefreshPagedIdentity;
    }

    public bool TryValidateConfiguration(out string error)
    {
        error = null;
        if (_profileContext == null || _profileContext.Avatars == null)
            error = "Assign the scene GameManager with its AvatarCatalog.";
        else if (_virtualList == null || _playerRow == null || _window == null || _statusLabel == null || _retryButton == null)
            error = "Assign Virtual List, Player Row, Window, Status Label and Retry Button.";
        else if (!_playerRow.IsConfigured)
            error = "PlayerRow requires its prepared LeaderboardRowView.";
        else if (!_virtualList.TryValidateConfiguration(out error)) return false;
        else if (_window.ScrollRect != _virtualList.ScrollRect || _playerRow.transform.IsChildOf(_virtualList.Content))
            error = "Use this window's ScrollRect and keep PlayerRow outside Content.";
        return error == null;
    }

    private void OnDisable()
    {
        _pagingReady = false;
        DisablePaging();
        if (_profileContext != null)
        {
            _profileContext.OnProfileChanged -= RefreshPagedIdentity;
            _profileContext.OnPlanetDataRestored -= RefreshPagedIdentity;
        }
        if (_activeRequest != null) _activeRequest.Abort();
        StopAllCoroutines();
        _activeRequest = null;
    }
}
