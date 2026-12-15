using UnityEngine;

public class LeaderboardUser : MonoBehaviour
{
    [SerializeField] private GoldCards.UI.LeaderboardRowView _rowView;

    private string playerDeviceId;
    private AvatarCatalog _catalog;
    public bool IsConfigured => _rowView != null;

    public void BindGlobal(LeaderboardEntry data, string ownDeviceId, AvatarCatalog catalog, string localName, string selectedId)
    {
        playerDeviceId = data.device_id; _catalog = catalog;
        string name = playerDeviceId == ownDeviceId && !string.IsNullOrEmpty(localName) ? localName : data.name;
        Sprite sprite = catalog != null ? catalog.GetSprite(playerDeviceId == ownDeviceId ? selectedId : data.avatar_id) : null;
        if (_rowView != null) _rowView.Set(data.rank, name, data.total_score, sprite);
    }

    public void RefreshOwnProfile(string ownDeviceId, string localName, string selectedId)
    {
        if (playerDeviceId != ownDeviceId) return;
        Sprite sprite = _catalog != null ? _catalog.GetSprite(selectedId) : null;
        if (_rowView != null) _rowView.SetIdentity(localName, sprite);
    }

    public void DisplayUnknownRank(string text)
    {
        if (_rowView != null) _rowView.SetUnknownRank(text);
    }

    [System.Serializable]
    public class LeaderboardEntry
    {
        public string device_id;
        public string name;
        public double total_score;
        public string avatar_id;
        public int rank;
    }
}
