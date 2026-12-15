using System;
using System.Collections;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

public partial class UserManager
{
    private const int RequestTimeout = 15;
    private const int MaxAttempts = 6;
    [SerializeField] private GameManager _profileContext;
    [SerializeField] private UserProfilePanel _profilePanel;
    [SerializeField] private TMPro.TMP_Text _nicknameTMP;

    private Coroutine _profileLoop;
    private UnityWebRequest _activeProfileRequest;
    private bool _profileStarted;
    private bool _loggedIn;
    private bool _supportsAvatars;
    private bool _syncBlocked;
    private bool _loginBlocked;
    private bool _nameNeedsSync;
    private bool _nameRequestSucceeded;
    private int _attempts;
    private int _nameAttempts;
    private float _nextProfileAttempt;
    private float _nextNameAttempt;
    private string _serverName;

    public string ApiUrl => LeaderboardApiConfiguration.Current.ApiUrl;
    public GameManager ProfileContext => _profileContext;
    public string CurrentName => _profileContext != null ? _profileContext.UserName : string.Empty;
    public bool IsLoggedIn => _loggedIn;
    public bool AvatarSyncEnabled => LeaderboardApiConfiguration.Current.AvatarSyncEnabled;
    public event Action OnProfileChanged;
    public string SyncStatusKey => _loginBlocked || (_nameNeedsSync && _nameAttempts >= MaxAttempts) ||
        (AvatarSyncEnabled && (_syncBlocked || (_loggedIn && !_supportsAvatars))) ? "profile_sync_error" :
        !_loggedIn || _nameNeedsSync || (AvatarSyncEnabled && (_profileContext == null || _profileContext.AvatarSyncPending))
            ? "profile_sync_waiting" : AvatarSyncEnabled ? "profile_sync_complete" : "profile_sync_disabled";

    private void OnEnable()
    {
        if (_profileStarted) StartProfileSession();
    }

    private void StartProfileSession()
    {
        _profileStarted = true;
        if (_profileContext == null) GameManager.TryGetSceneContext(out _profileContext);
        if (_profileContext == null || _profileLoop != null) return;
        _profileContext.OnProfileChanged += HandleProfileChanged;
        _profileContext.OnPlanetDataRestored += HandleProfileChanged;
        HandleProfileChanged();
        _profileLoop = StartCoroutine(RunProfileSession());
    }

    private void OnDisable()
    {
        if (_profileContext != null) _profileContext.OnProfileChanged -= HandleProfileChanged;
        if (_profileContext != null) _profileContext.OnPlanetDataRestored -= HandleProfileChanged;
        if (_activeProfileRequest != null) _activeProfileRequest.Abort();
        if (_profileLoop != null) StopCoroutine(_profileLoop);
        _profileLoop = null;
        _activeProfileRequest = null;
        _loggedIn = false;
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused) { _nextProfileAttempt = 0f; _nextNameAttempt = 0f; }
    }

    public void OpenProfile()
    {
        if (_profilePanel != null) _profilePanel.Open(this);
    }

    public void RetryAvatarSync()
    {
        _syncBlocked = false;
        _loginBlocked = false;
        _loggedIn = false;
        _attempts = 0;
        _nameAttempts = 0;
        _nextProfileAttempt = 0f;
        _nextNameAttempt = 0f;
        OnProfileChanged?.Invoke();
    }

    public AvatarProfileResult PurchaseAvatar(string id) => _profileContext != null
        ? _profileContext.TryPurchaseAvatar(id) : AvatarProfileResult.NotReady;

    public AvatarProfileResult SelectAvatar(string id) => _profileContext != null
        ? _profileContext.TrySelectAvatar(id) : AvatarProfileResult.NotReady;

    private void HandleProfileChanged()
    {
        if (_nicknameTMP != null) _nicknameTMP.text = CurrentName;
        if (_serverName != null && CurrentName != _serverName) _nameNeedsSync = true;
        OnProfileChanged?.Invoke();
    }

    private IEnumerator RunProfileSession()
    {
        bool wasOffline = !IsInternetAvailable();
        while (true)
        {
            if (_profileContext == null) yield break;
            if (!_profileContext.IsProfileReady) { yield return null; continue; }
            if (!IsInternetAvailable()) { wasOffline = true; yield return new WaitForSecondsRealtime(1f); continue; }
            if (wasOffline) { _nextProfileAttempt = 0f; _nextNameAttempt = 0f; wasOffline = false; }

            if (!_loggedIn && !_loginBlocked && Time.realtimeSinceStartup >= _nextProfileAttempt)
            {
                yield return Login();
                if (!_loggedIn && !_loginBlocked) ScheduleRetry();
                OnProfileChanged?.Invoke();
            }

            if (_loggedIn && _profileContext.IsProfileReady)
            {
                if (_nameNeedsSync && _nameAttempts < MaxAttempts && Time.realtimeSinceStartup >= _nextNameAttempt)
                {
                    _nameRequestSucceeded = false;
                    yield return UpdateUserNameRequest(deviceID, CurrentName);
                    if (_nameRequestSucceeded) _nameAttempts = 0;
                    else _nextNameAttempt = Time.realtimeSinceStartup + RetryDelay(++_nameAttempts);
                }
                if (AvatarSyncEnabled && _supportsAvatars && !_syncBlocked && _profileContext.AvatarSyncPending &&
                    Time.realtimeSinceStartup >= _nextProfileAttempt)
                    yield return SynchronizeAvatar();
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    private void HandleLoginResponse(UnityWebRequest request)
    {
        if (!_profileContext.IsProfileReady) return;
        if (request.result != UnityWebRequest.Result.Success)
        {
            if (IsPermanentStatus(request.responseCode)) _loginBlocked = true;
            return;
        }
        try
        {
            JObject reply = JObject.Parse(request.downloadHandler.text);
            if ((reply["success"] != null && reply.Value<bool?>("success") != true) ||
                reply.Value<string>("device_id") != deviceID || reply["name"]?.Type != JTokenType.String ||
                string.IsNullOrWhiteSpace(reply.Value<string>("name"))) return;
            _serverName = reply.Value<string>("name");
            if (string.IsNullOrWhiteSpace(CurrentName))
            {
                var saved = _profileContext.TrySetUserName(_serverName);
                if (saved != AvatarProfileResult.Success && saved != AvatarProfileResult.Unchanged) return;
            }
            _nameNeedsSync = CurrentName != _serverName;
            _supportsAvatars = AvatarApiResponse.TryReadAvatar(reply, out string id, out long revision);
            if (AvatarSyncEnabled && _supportsAvatars &&
                (id != _profileContext.SelectedAvatarId || revision != _profileContext.AvatarRevision))
            {
                if (_profileContext.TryRebaseAvatar(revision) != AvatarProfileResult.Success)
                { _syncBlocked = true; return; }
            }
            _loggedIn = true;
            _attempts = 0;
            _nextProfileAttempt = 0f;
            totalScore = _profileContext.TotalScore;
            HandleProfileChanged();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Invalid login response: " + exception.Message, this);
        }
    }

    private IEnumerator SynchronizeAvatar()
    {
        GameManager context = _profileContext;
        string id = context.SelectedAvatarId;
        long revision = context.AvatarRevision;
        if (!AvatarCatalog.IsValidId(id) || revision < 0) { _syncBlocked = true; yield break; }
        var form = new WWWForm();
        form.AddField("device_id", deviceID);
        form.AddField("avatar_id", id);
        form.AddField("avatar_revision", revision.ToString(CultureInfo.InvariantCulture));
        using (var request = UnityWebRequest.Post(ApiUrl + "update_avatar.php", form))
        {
            _activeProfileRequest = request;
            request.timeout = RequestTimeout;
            yield return request.SendWebRequest();
            _activeProfileRequest = null;
            if (context == null || context != _profileContext || !context.IsProfileReady) yield break;
            bool parsed = AvatarApiResponse.TryParse(request.downloadHandler.text, out var reply);
            if (request.result == UnityWebRequest.Result.Success && parsed && reply.success && reply.HasAvatar &&
                reply.avatar_id == id && reply.avatar_revision == revision)
            {
                AvatarProfileResult saved = context.TryAcknowledgeAvatar(id, revision);
                if (saved == AvatarProfileResult.Success)
                {
                    _attempts = 0;
                }
                else if (saved != AvatarProfileResult.Unchanged) _syncBlocked = true;
            }
            else if (request.responseCode == 409 && parsed && !reply.success && reply.HasAvatar)
            {
                if (context.TryRebaseAvatar(reply.avatar_revision) != AvatarProfileResult.Success) _syncBlocked = true;
                else ScheduleRetry();
            }
            else if (IsPermanentStatus(request.responseCode) || (parsed && !reply.success && request.responseCode >= 200 && request.responseCode < 300))
                _syncBlocked = true;
            else ScheduleRetry();
        }
        OnProfileChanged?.Invoke();
    }

    private void ScheduleRetry()
    {
        if (++_attempts >= MaxAttempts)
        {
            if (_loggedIn) _syncBlocked = true;
            else _loginBlocked = true;
        }
        _nextProfileAttempt = Time.realtimeSinceStartup + RetryDelay(_attempts);
    }

    internal static float RetryDelay(int attempt) => Mathf.Min(60f, Mathf.Pow(2f, Mathf.Min(attempt, 6)));
    private static bool IsPermanentStatus(long status) => status >= 400 && status < 500 &&
        status != 408 && status != 409 && status != 429;

    [Serializable]
    private sealed class LoginPayload { public string device_id; public string name; }
}

public sealed class AvatarApiResponse
{
    public bool success;
    public bool HasAvatar;
    public string avatar_id;
    public long avatar_revision;

    public static bool TryParse(string json, out AvatarApiResponse reply)
    {
        reply = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            var data = JObject.Parse(json);
            if (data["success"]?.Type != JTokenType.Boolean) return false;
            reply = new AvatarApiResponse { success = data.Value<bool>("success") };
            reply.HasAvatar = TryReadAvatar(data, out reply.avatar_id, out reply.avatar_revision);
            return true;
        }
        catch (Exception) { return false; }
    }

    public static bool TryReadAvatar(JObject data, out string id, out long revision)
    {
        id = null;
        revision = 0;
        if (data["avatar_id"]?.Type != JTokenType.String || data["avatar_revision"]?.Type != JTokenType.Integer)
            return false;
        id = data.Value<string>("avatar_id");
        return AvatarCatalog.IsValidId(id) && long.TryParse(data["avatar_revision"].ToString(),
            NumberStyles.None, CultureInfo.InvariantCulture, out revision) && revision >= 0;
    }
}
