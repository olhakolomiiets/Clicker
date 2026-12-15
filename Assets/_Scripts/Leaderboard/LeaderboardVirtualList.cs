using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

// A view for the existing Leaderboard controller. Only visible rows have GameObjects.
public sealed class LeaderboardVirtualList : MonoBehaviour
{
    [SerializeField] private ScrollRect _scrollRect;
    [SerializeField] private RectTransform _content;
    [Tooltip("Prepared Medal row: its four Inspector style slots cover ranks 1, 2, 3 and 4+.")]
    [SerializeField] private LeaderboardUser _rowPrefab;
    [SerializeField] private LeaderboardUser _ownRowPrefab;
    [SerializeField, Range(1, 8)] private int _bufferRows = 3;
    private readonly Dictionary<int, LeaderboardUser> _visible = new();
    private readonly List<int> _release = new();
    private readonly HashSet<LeaderboardUser> _ownRows = new();
    private ObjectPool<LeaderboardUser> _pool, _ownPool;
    private Transform _poolRoot;
    private LeaderboardPageCache _cache;
    private string _deviceId, _localName, _selectedAvatar;
    private AvatarCatalog _catalog;
    private int _pageSize, _ownRank;
    private float _height, _ownHeight, _spacing;
    private RectOffset _padding;
    private bool _initialized, _rendering;
    public event Action<int> PageNeeded;
    public int ActiveRowCount => _visible.Count;
    public int CreatedRowCount => (_pool?.CountAll ?? 0) + (_ownPool?.CountAll ?? 0);
    public float ScrollOffset => _content.anchoredPosition.y;
    public RectTransform Content => _content;
    public ScrollRect ScrollRect => _scrollRect;

    public bool TryValidateConfiguration(out string error)
    {
        error = null;
        if (_scrollRect == null || _content == null || _scrollRect.viewport == null || _scrollRect.content != _content)
            error = "Assign ScrollRect, its Viewport and matching Content.";
        else if (!_content.IsChildOf(_scrollRect.viewport))
            error = "Content must be inside the assigned Viewport.";
        else if (_rowPrefab == null || _ownRowPrefab == null || !_rowPrefab.IsConfigured || !_ownRowPrefab.IsConfigured)
            error = "Assign prepared common and own row prefabs with LeaderboardRowView bindings.";
        return error == null;
    }

    public void Initialize(LeaderboardPageCache cache, int pageSize, string deviceId, AvatarCatalog catalog)
    {
        _cache = cache; _pageSize = pageSize; _deviceId = deviceId; _catalog = catalog;
        if (_initialized) return;
        _initialized = true;
        _height = ((RectTransform)_rowPrefab.transform).rect.height;
        _ownHeight = ((RectTransform)_ownRowPrefab.transform).rect.height;
        var layout = _content.GetComponent<VerticalLayoutGroup>();
        _spacing = layout != null ? layout.spacing : 0;
        _padding = layout != null ? new RectOffset(layout.padding.left, layout.padding.right, layout.padding.top, layout.padding.bottom) : new RectOffset();
        if (layout != null) layout.enabled = false;
        var fitter = _content.GetComponent<ContentSizeFitter>();
        if (fitter != null) fitter.enabled = false;
        // Remove only prepared sample rows; static elements outside Content are untouched.
        for (int i = _content.childCount - 1; i >= 0; i--)
        {
            Transform child = _content.GetChild(i);
            if (child.GetComponent<GoldCards.UI.LeaderboardRowView>() != null)
            { child.gameObject.SetActive(false); RemoveObject(child.gameObject); }
        }
        _poolRoot = new GameObject("PooledLeaderboardRows", typeof(RectTransform)).transform;
        _poolRoot.SetParent(transform, false); _poolRoot.gameObject.SetActive(false);
        _pool = MakePool(_rowPrefab, false); _ownPool = MakePool(_ownRowPrefab, true);
        _scrollRect.onValueChanged.AddListener(OnScroll);
    }

    private ObjectPool<LeaderboardUser> MakePool(LeaderboardUser prefab, bool own) => new(
        () => { var row = Instantiate(prefab, _poolRoot); if (own) _ownRows.Add(row); return row; },
        row => { row.transform.SetParent(_content, false); row.gameObject.SetActive(true); },
        row => { row.gameObject.SetActive(false); row.transform.SetParent(_poolRoot, false); },
        row => { _ownRows.Remove(row); if (row != null) RemoveObject(row.gameObject); }, true, 16, 128);

    public void SetOwnProfile(string localName, string selectedAvatar)
    {
        _localName = localName; _selectedAvatar = selectedAvatar;
        foreach (var row in _visible.Values) row.RefreshOwnProfile(_deviceId, localName, selectedAvatar);
    }

    public void Present(int ownRank, bool replace = false)
    {
        bool moved = _ownRank != ownRank;
        _ownRank = ownRank;
        float offset = ScrollOffset;
        if (replace || moved) ReleaseAll();
        int count = _cache.Extent;
        float height = _padding.vertical + count * _height + Mathf.Max(0, count - 1) * _spacing;
        if (ownRank > 0 && ownRank <= count) height += _ownHeight - _height;
        _content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        // Keep the same viewing position, clamped only if the ranking became shorter.
        _content.anchoredPosition = new Vector2(_content.anchoredPosition.x,
            Mathf.Clamp(offset, 0, Mathf.Max(0, height - _scrollRect.viewport.rect.height)));
        Render();
    }

    private float Top(int rank) => _padding.top + (rank - 1) * (_height + _spacing) +
        (_ownRank > 0 && rank > _ownRank ? _ownHeight - _height : 0);

    private int FirstVisible() => Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(0, ScrollOffset) - _padding.top -
        (_ownRank > 0 && ScrollOffset > Top(_ownRank) ? _ownHeight - _height : 0)) / (_height + _spacing)) + 1,
        1, Mathf.Max(1, _cache.Extent));

    // Called after a request as well as after scrolling: fast scrolls during a request are not lost.
    public int NeededPage()
    {
        if (!_initialized || _cache.SnapshotId == null || _cache.TotalCount == 0) return -1;
        int first = Mathf.Max(1, FirstVisible() - _bufferRows);
        int last = Mathf.Min(_cache.Extent, FirstVisible() + Mathf.CeilToInt(_scrollRect.viewport.rect.height / (_height + _spacing)) + _bufferRows);
        for (int rank = first; rank <= last; rank++)
            if (!_cache.TryGet(rank, out _)) return (rank - 1) / _pageSize * _pageSize;
        return last >= _cache.Extent - _bufferRows && _cache.Extent < _cache.TotalCount ? _cache.Extent : -1;
    }

    private void OnScroll(Vector2 _) { Render(); }
    private void LateUpdate() { if (_initialized && isActiveAndEnabled) Render(); }
    private void Render()
    {
        if (!_initialized || _rendering) return;
        _rendering = true;
        try
        {
            int first = Mathf.Max(1, FirstVisible() - _bufferRows);
            // A hard ceiling also bounds objects if a Canvas is accidentally configured at a huge height.
            int last = Mathf.Min(_cache.Extent, first + Mathf.Min(127,
                Mathf.CeilToInt(_scrollRect.viewport.rect.height / (_height + _spacing)) + 2 * _bufferRows));
            _release.Clear();
            foreach (var pair in _visible)
                if (pair.Key < first || pair.Key > last || !_cache.TryGet(pair.Key, out _)) _release.Add(pair.Key);
            foreach (int rank in _release) Release(rank);
            for (int rank = first; rank <= last; rank++)
            {
                if (!_cache.TryGet(rank, out var entry) || _visible.ContainsKey(rank)) continue;
                bool own = entry.device_id == _deviceId;
                var row = (own ? _ownPool : _pool).Get();
                _visible.Add(rank, row);
                var rect = (RectTransform)row.transform;
                rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(.5f, 1);
                rect.sizeDelta = new Vector2(-_padding.horizontal, own ? _ownHeight : _height);
                rect.anchoredPosition = new Vector2((_padding.left - _padding.right) * .5f, -Top(rank));
                row.BindGlobal(entry, _deviceId, _catalog, _localName, _selectedAvatar);
            }
        }
        finally { _rendering = false; }
        int needed = NeededPage();
        if (needed >= 0) PageNeeded?.Invoke(needed);
    }

    private void Release(int rank)
    {
        var row = _visible[rank];
        bool own = _ownRows.Contains(row);
        (own ? _ownPool : _pool).Release(row); _visible.Remove(rank);
    }
    private void ReleaseAll() { _release.Clear(); _release.AddRange(_visible.Keys); foreach (int rank in _release) Release(rank); }
    private void RemoveObject(GameObject target)
    {
        if (target == null) return;
        if (Application.isPlaying) Destroy(target); else DestroyImmediate(target);
    }
    private void OnDestroy()
    {
        if (_scrollRect != null) _scrollRect.onValueChanged.RemoveListener(OnScroll);
        _pool?.Clear(); _ownPool?.Clear();
    }
}
