using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    /// <summary>
    /// Leaderboard window (all four variants). Rows are created from <see cref="rowPrefab"/> inside the ScrollRect content.
    /// Podium variant: the first entries go to <see cref="podium"/> (index 0 = 1st place), the rest to the list.
    /// Medals variant: <see cref="SetPlayer"/> fills the pinned player row.
    /// </summary>
    public class LeaderboardView : WindowView
    {
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform content;
        [SerializeField] private LeaderboardRowView rowPrefab;
        [Tooltip("Podium slots: 0 = 1st, 1 = 2nd, 2 = 3rd. Leave empty for list-only variants.")]
        [SerializeField] private LeaderboardRowView[] podium;
        [Tooltip("Pinned player row outside the scroll (Medals variant).")]
        [SerializeField] private LeaderboardRowView playerRow;

        private readonly List<LeaderboardRowView> _rows = new List<LeaderboardRowView>();

        public ScrollRect ScrollRect => scrollRect;

        public void Populate(IList<LeaderboardEntry> entries)
        {
            int count = entries?.Count ?? 0;
            int start = 0;

            if (podium != null && podium.Length > 0)
            {
                for (int i = 0; i < podium.Length; i++)
                {
                    if (podium[i] == null) continue;
                    bool has = i < count;
                    // keep the column in the layout so 2-1-3 order does not shift
                    var group = podium[i].GetComponent<CanvasGroup>();
                    if (group == null) group = podium[i].gameObject.AddComponent<CanvasGroup>();
                    group.alpha = has ? 1f : 0f;
                    if (has) podium[i].Set(entries[i]);
                }
                start = Mathf.Min(podium.Length, count);
            }

            ClearRows();
            if (content == null || rowPrefab == null) return;

            for (int i = start; i < count; i++)
            {
                LeaderboardRowView row = Instantiate(rowPrefab, content);
                row.name = $"{rowPrefab.name}_{entries[i].rank}";
                row.Set(entries[i]);
                _rows.Add(row);
            }

            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        public void SetPlayer(LeaderboardEntry entry)
        {
            if (playerRow == null) return;
            playerRow.gameObject.SetActive(true);
            playerRow.Set(entry);
        }

        public void HidePlayer()
        {
            if (playerRow != null) playerRow.gameObject.SetActive(false);
        }

        private void ClearRows()
        {
            _rows.Clear();
            if (content == null) return;
            // also removes the placeholder rows the prefab was built with
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                Transform child = content.GetChild(i);
                if (child.GetComponent<LeaderboardRowView>() == null) continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }
    }
}
