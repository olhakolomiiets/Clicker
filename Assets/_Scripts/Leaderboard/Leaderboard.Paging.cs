using System;
using System.Collections;
using Lean.Localization;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Entry = LeaderboardUser.LeaderboardEntry;

public partial class Leaderboard
{
    [Header("Global leaderboard")]
    [SerializeField] private LeaderboardVirtualList _virtualList;
    [SerializeField] private LeaderboardUser _playerRow;
    [SerializeField] private GoldCards.UI.LeaderboardView _window;
    [SerializeField] private TMP_Text _statusLabel;
    [SerializeField] private Button _retryButton;
    [SerializeField, Range(1, 200)] private int _pageSize = 100;
    [SerializeField, Min(2)] private float _refreshSeconds = 15;
    private readonly LeaderboardPageCache _pages = new();
    private int _generation, _personalRank;
    private bool _pagingBusy, _pagingBlocked, _needsSnapshot, _rankNeedsRetry, _playerMissing;
    private float _nextSnapshot;
    private double _sentScore = double.NaN;
    private long _httpStatus;
    private string _httpBody;
    private bool _httpOk;
    private string _statusKey;

    private void EnablePaging()
    {
        _generation++;
        _pageSize = Mathf.Clamp(_pageSize, 1, 200);
        _pagingBusy = _pagingBlocked = false; _needsSnapshot = true; _rankNeedsRetry = _playerMissing = false;
        _nextSnapshot = 0;
        _window.OnClose += ClosePagedWindow;
        _window.Show();
        _retryButton.onClick.AddListener(RetryLeaderboard);
        var statusLayout = _statusLabel.GetComponent<LayoutElement>();
        if (statusLayout == null) statusLayout = _statusLabel.gameObject.AddComponent<LayoutElement>();
        statusLayout.preferredHeight = Mathf.Max(28, _statusLabel.GetPreferredValues("•••").y);
        statusLayout.flexibleHeight = 0;
        _virtualList.Initialize(_pages, _pageSize, deviceID, _profileContext.Avatars);
        _virtualList.PageNeeded += RequestPage;
        LeanLocalization.OnLocalizationChanged += UpdatePagingStatus;
        RefreshPagedIdentity();
        BindUnknownPlayer();
        SetPagingStatus("leaderboard_loading");
    }

    private void DisablePaging()
    {
        _generation++;
        _pagingBusy = false;
        if (_virtualList != null) _virtualList.PageNeeded -= RequestPage;
        if (_window != null) _window.OnClose -= ClosePagedWindow;
        if (_retryButton != null) _retryButton.onClick.RemoveListener(RetryLeaderboard);
        LeanLocalization.OnLocalizationChanged -= UpdatePagingStatus;
    }
    private void ClosePagedWindow() => gameObject.SetActive(false);
    private void Update()
    {
        if (!_pagingReady || !_profileContext.IsProfileReady ||
            _pagingBusy || _pagingBlocked) return;
        if (Time.unscaledTime >= _nextSnapshot) StartSnapshot();
    }

    private void StartSnapshot()
    {
        if (!_pagingReady || _pagingBusy || !_profileContext.IsProfileReady) return;
        _pagingBusy = true; _needsSnapshot = false;
        _nextSnapshot = Time.unscaledTime + Mathf.Max(2, _refreshSeconds);
        StartCoroutine(RefreshSnapshot(_generation));
    }

    private IEnumerator RefreshSnapshot(int generation)
    {
        // Saved profile data can become ready after this window was enabled.
        RefreshPagedIdentity();
        SetPagingStatus("leaderboard_loading");
        double score = _profileContext.TotalScore;
        if (_sentScore != score)
        {
            var form = new WWWForm(); form.AddField("device_id", deviceID);
            form.AddField("total_score", score.ToString(System.Globalization.CultureInfo.InvariantCulture));
            yield return SendPaged(UnityWebRequest.Post(ApiUrl + "update_score.php", form), generation);
            if (!IsCurrent(generation)) yield break;
            bool accepted = _httpOk && ScoreWriteAccepted(_httpBody);
            if (!accepted) { _needsSnapshot = true; PagingFailed("leaderboard_error"); yield break; }
            _sentScore = score;
        }
        yield return SendPaged(UnityWebRequest.Get(ApiUrl + "leaderboard.php?page_size=" + _pageSize +
            "&device_id=" + UnityWebRequest.EscapeURL(deviceID)), generation);
        if (!IsCurrent(generation)) yield break;
        if (!_httpOk) { _needsSnapshot = true; PagingFailed("leaderboard_error"); yield break; }
        try
        {
            _playerMissing = _rankNeedsRetry = false;
            var page = LeaderboardPageCache.ParsePage(_httpBody);
            if (_pages.SnapshotId == page.snapshot_id) _pages.Add(page, 0, _pageSize);
            else _pages.Replace(page, _pageSize, _pages.Extent);
            _personalRank = 0;
            BindUnknownPlayer();
            _virtualList.Present(_personalRank, true);
        }
        catch (Exception error) { Debug.LogWarning("Invalid ranking: " + error.Message, this); _needsSnapshot = true; PagingFailed("leaderboard_error"); yield break; }
        yield return FetchPersonalRank(generation);
        if (!IsCurrent(generation)) yield break;
        if (_needsSnapshot) { _pagingBusy = false; yield break; }
        _pagingBusy = false;
        _nextSnapshot = Time.unscaledTime + Mathf.Max(2, _refreshSeconds);
        FinishPagingStatus();
        RequestPage(_virtualList.NeededPage());
    }

    private IEnumerator FetchPersonalRank(int generation)
    {
        yield return SendPaged(UnityWebRequest.Get(ApiUrl + "get_player_rank.php?snapshot_id=" + _pages.SnapshotId +
            "&device_id=" + UnityWebRequest.EscapeURL(deviceID)), generation);
        if (!IsCurrent(generation)) yield break;
        _rankNeedsRetry = _playerMissing = false;
        if (_httpOk)
        {
            try
            {
                var rank = LeaderboardPageCache.ParsePlayer(_httpBody, _pages.SnapshotId, deviceID, _pages.TotalCount);
                _personalRank = rank.rank;
                _playerRow.BindGlobal(new Entry { rank = rank.rank, device_id = deviceID, name = rank.name,
                    total_score = rank.total_score, avatar_id = rank.avatar_id }, deviceID, _profileContext.Avatars,
                    LocalPlayerName, _profileContext.SelectedAvatarId);
                _virtualList.Present(_personalRank);
            }
            catch (Exception error) { Debug.LogWarning("Invalid personal rank: " + error.Message, this); _rankNeedsRetry = true; }
        }
        else if (_httpStatus == 409 || _httpStatus == 410)
        {
            _needsSnapshot = true;
            _personalRank = 0; BindUnknownPlayer();
            _nextSnapshot = Time.unscaledTime + 2;
        }
        else if (_httpStatus == 404 && _httpBody.Contains("player_not_found")) { _playerMissing = true; _personalRank = 0; BindUnknownPlayer(); }
        else _rankNeedsRetry = true;
        if (_rankNeedsRetry) { BindCachedOrUnknownPlayer(); _virtualList.Present(_personalRank); }
    }

    private void RequestPage(int afterRank)
    {
        if (!_pagingReady || !isActiveAndEnabled || _pagingBusy || _pagingBlocked || _needsSnapshot ||
            afterRank < 0 || afterRank >= _pages.TotalCount || _pages.HasPage(afterRank)) return;
        _pagingBusy = true;
        StartCoroutine(LoadPage(afterRank, _generation));
    }
    private IEnumerator LoadPage(int afterRank, int generation)
    {
        SetPagingStatus("leaderboard_loading");
        yield return SendPaged(UnityWebRequest.Get(ApiUrl + "leaderboard.php?page_size=" + _pageSize +
            "&snapshot_id=" + _pages.SnapshotId + "&after_rank=" + afterRank), generation);
        if (!IsCurrent(generation)) yield break;
        if (!_httpOk)
        {
            if (_httpStatus == 410) { _needsSnapshot = true; _nextSnapshot = Time.unscaledTime + 2; _pagingBusy = false; BindUnknownPlayer(); }
            else PagingFailed("leaderboard_error");
            yield break;
        }
        try
        {
            _pages.Add(LeaderboardPageCache.ParsePage(_httpBody), afterRank, _pageSize);
            if (_personalRank == 0 && _pages.KnownRank(deviceID) > 0) BindCachedOrUnknownPlayer();
            _virtualList.Present(_personalRank);
        }
        catch (Exception error) { Debug.LogWarning("Invalid page: " + error.Message, this); PagingFailed("leaderboard_error"); yield break; }
        _pagingBusy = false;
        FinishPagingStatus();
        RequestPage(_virtualList.NeededPage());
    }

    private IEnumerator SendPaged(UnityWebRequest request, int generation)
    {
        using (request)
        {
            _activeRequest = request; request.timeout = 15;
            yield return request.SendWebRequest();
            if (!IsCurrent(generation)) yield break;
            _activeRequest = null;
            _httpStatus = request.responseCode; _httpBody = request.downloadHandler?.text ?? string.Empty;
            _httpOk = request.result == UnityWebRequest.Result.Success;
        }
    }
    // The existing score endpoint may use a legacy message/status response rather than success:true.
    private static bool ScoreWriteAccepted(string json)
    {
        try
        {
            var data = JObject.Parse(json);
            if (data["success"] != null) return data["success"].Type == JTokenType.Boolean && data.Value<bool>("success");
            return data["error"] == null && !string.Equals(data.Value<string>("status"), "error", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception) { return false; }
    }
    private bool IsCurrent(int generation) => _pagingReady && isActiveAndEnabled && generation == _generation;
    private void PagingFailed(string key) { _pagingBusy = false; _pagingBlocked = true; SetPagingStatus(key); }

    public void RetryLeaderboard()
    {
        if (!_pagingReady || !isActiveAndEnabled || _pagingBusy) return;
        _pagingBlocked = false;
        if (_rankNeedsRetry && !_needsSnapshot) { _pagingBusy = true; StartCoroutine(RetryPersonalRank(_generation)); }
        else if (_needsSnapshot || _pages.SnapshotId == null || Time.unscaledTime >= _nextSnapshot) StartSnapshot();
        else RequestPage(_virtualList.NeededPage());
    }
    private IEnumerator RetryPersonalRank(int generation)
    {
        SetPagingStatus("leaderboard_loading");
        yield return FetchPersonalRank(generation);
        if (!IsCurrent(generation)) yield break;
        _pagingBusy = false; FinishPagingStatus(); RequestPage(_virtualList.NeededPage());
    }

    private string LocalPlayerName => _profileContext.UserName;
    private void RefreshPagedIdentity()
    {
        _virtualList.SetOwnProfile(LocalPlayerName, _profileContext.SelectedAvatarId);
        _playerRow.RefreshOwnProfile(deviceID, LocalPlayerName, _profileContext.SelectedAvatarId);
    }
    private void BindUnknownPlayer()
    {
        _playerRow.BindGlobal(new Entry { rank = 0, device_id = deviceID, name = LocalPlayerName,
            total_score = _profileContext.TotalScore }, deviceID, _profileContext.Avatars, LocalPlayerName, _profileContext.SelectedAvatarId);
        _playerRow.DisplayUnknownRank("—");
    }
    private void BindCachedOrUnknownPlayer()
    {
        int known = _pages.KnownRank(deviceID);
        if (known > 0 && _pages.TryGet(known, out var entry))
        { _personalRank = known; _playerRow.BindGlobal(entry, deviceID, _profileContext.Avatars, LocalPlayerName, _profileContext.SelectedAvatarId); }
        else { _personalRank = 0; BindUnknownPlayer(); }
    }
    private void FinishPagingStatus()
    {
        if (_needsSnapshot) SetPagingStatus("leaderboard_loading");
        else if (_rankNeedsRetry) SetPagingStatus("leaderboard_rank_error");
        else if (_playerMissing) SetPagingStatus("leaderboard_unregistered");
        else SetPagingStatus(_pages.TotalCount == 0 ? "leaderboard_empty" : null);
    }
    private void SetPagingStatus(string key) { _statusKey = key; UpdatePagingStatus(); }
    private void UpdatePagingStatus()
    {
        if (_statusLabel == null) return;
        _statusLabel.gameObject.SetActive(true);
        _statusLabel.text = _statusKey == null ? string.Empty : LeanLocalization.GetTranslationText(_statusKey, _statusKey);
        _retryButton.interactable = !_pagingBusy && (_pagingBlocked || _rankNeedsRetry);
    }
}
