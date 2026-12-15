using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Entry = LeaderboardUser.LeaderboardEntry;

[Serializable]
public sealed class LeaderboardPage
{
    public bool success;
    public string snapshot_id;
    public int total_count;
    public double as_of;
    public double expires_at;
    public Entry[] entries;
    public int next_cursor;
    public bool has_more;
}

[Serializable]
public sealed class LeaderboardPlayerRank
{
    public bool success;
    public string snapshot_id;
    public int total_count;
    public int rank;
    public string device_id;
    public string name;
    public double total_score;
    public string avatar_id;
}

// Caches data, never UI objects. Ranks and cursors are valid only inside one immutable snapshot.
public sealed class LeaderboardPageCache
{
    private readonly Dictionary<int, Entry> _entries = new();
    private readonly Dictionary<string, int> _players = new(StringComparer.Ordinal);
    private readonly HashSet<int> _pages = new();
    public string SnapshotId { get; private set; }
    public int TotalCount { get; private set; }
    public int Extent { get; private set; }
    public int Count => _entries.Count;
    public bool HasPage(int afterRank) => _pages.Contains(afterRank);
    public bool TryGet(int rank, out Entry entry) => _entries.TryGetValue(rank, out entry);
    public int KnownRank(string deviceId) => deviceId != null && _players.TryGetValue(deviceId, out int rank) ? rank : 0;

    public void Replace(LeaderboardPage page, int size, int preservedExtent = 0)
    {
        Validate(page, 0, size);
        _entries.Clear(); _players.Clear(); _pages.Clear();
        SnapshotId = page.snapshot_id; TotalCount = page.total_count; Extent = 0;
        Add(page, 0, size);
        Extent = Math.Max(Extent, Math.Min(preservedExtent, TotalCount));
    }

    public bool Add(LeaderboardPage page, int afterRank, int size)
    {
        Validate(page, afterRank, size);
        if (page.snapshot_id != SnapshotId || page.total_count != TotalCount)
            throw new FormatException("A page belongs to a different ranking snapshot.");
        foreach (Entry entry in page.entries)
        {
            if (_players.TryGetValue(entry.device_id, out int known) && known != entry.rank)
                throw new FormatException("Duplicate player at a different rank.");
            if (_entries.TryGetValue(entry.rank, out Entry old) &&
                (old.device_id != entry.device_id || old.name != entry.name || old.total_score != entry.total_score || old.avatar_id != entry.avatar_id))
                throw new FormatException("An immutable ranking page changed.");
        }
        if (!_pages.Add(afterRank)) return false;
        foreach (Entry entry in page.entries) { _entries[entry.rank] = entry; _players[entry.device_id] = entry.rank; }
        Extent = Math.Max(Extent, page.next_cursor);
        return true;
    }

    public static LeaderboardPage ParsePage(string json)
    {
        var data = JObject.Parse(json);
        if (data["success"]?.Type != JTokenType.Boolean || data.Value<bool>("success") != true ||
            data["snapshot_id"]?.Type != JTokenType.String || data["entries"] is not JArray ||
            data["total_count"]?.Type != JTokenType.Integer || data["next_cursor"]?.Type != JTokenType.Integer ||
            data["has_more"]?.Type != JTokenType.Boolean)
            throw new FormatException("Invalid paginated ranking response.");
        // Checked conversions reject overflow before Unity's deserializer can truncate an integer.
        _ = checked(data.Value<int>("total_count")); _ = checked(data.Value<int>("next_cursor"));
        foreach (JObject entry in (JArray)data["entries"])
        {
            if (entry["rank"]?.Type != JTokenType.Integer || entry["device_id"]?.Type != JTokenType.String ||
                (entry["total_score"]?.Type != JTokenType.Float && entry["total_score"]?.Type != JTokenType.Integer))
                throw new FormatException("Invalid ranking entry.");
            _ = checked(entry.Value<int>("rank"));
        }
        return JsonUtility.FromJson<LeaderboardPage>(json);
    }

    public static LeaderboardPlayerRank ParsePlayer(string json, string snapshotId, string deviceId, int totalCount)
    {
        JObject data = JObject.Parse(json);
        if (data["success"]?.Type != JTokenType.Boolean || data.Value<bool>("success") != true ||
            data["rank"]?.Type != JTokenType.Integer || data["total_count"]?.Type != JTokenType.Integer || data["snapshot_id"]?.Type != JTokenType.String ||
            data["device_id"]?.Type != JTokenType.String ||
            (data["total_score"]?.Type != JTokenType.Integer && data["total_score"]?.Type != JTokenType.Float))
            throw new FormatException("Invalid personal rank response.");
        int rank = checked(data.Value<int>("rank"));
        _ = checked(data.Value<int>("total_count"));
        var result = JsonUtility.FromJson<LeaderboardPlayerRank>(json);
        if (rank < 1 || rank > totalCount || result.snapshot_id != snapshotId || result.device_id != deviceId ||
            result.total_count != totalCount || !IsFinite(result.total_score))
            throw new FormatException("Personal rank does not belong to the current snapshot.");
        return result;
    }

    private static void Validate(LeaderboardPage page, int afterRank, int size)
    {
        if (page == null || !page.success || page.snapshot_id == null ||
            !Regex.IsMatch(page.snapshot_id, @"\A[a-f0-9]{32}\z") || size < 1 || size > 200 ||
            page.total_count < 0 || afterRank < 0 || afterRank > page.total_count || page.entries == null ||
            page.entries.Length != Math.Min(size, page.total_count - afterRank) ||
            page.next_cursor != afterRank + page.entries.Length || page.has_more != (page.next_cursor < page.total_count))
            throw new FormatException("Invalid page boundary or cursor.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < page.entries.Length; i++)
        {
            var entry = page.entries[i];
            if (entry == null || entry.rank != afterRank + i + 1 || string.IsNullOrEmpty(entry.device_id) ||
                !ids.Add(entry.device_id) || !IsFinite(entry.total_score))
                throw new FormatException("Ranking page has a gap, duplicate or invalid player.");
        }
    }
    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
