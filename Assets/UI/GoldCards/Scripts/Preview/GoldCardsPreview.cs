using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    /// <summary>
    /// Test-only driver for the GoldCardsPreview scene: shows one window at a time (buttons or arrow keys),
    /// fills the leaderboards through LeaderboardView.Populate (incl. a long name to check the ellipsis).
    /// Not used by the game.
    /// </summary>
    public class GoldCardsPreview : MonoBehaviour
    {
        [SerializeField] private WindowView[] windows;
        [SerializeField] private Button prevButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text caption;
        [SerializeField] private Sprite avatar;

        private int _index;

        private void Start()
        {
            if (prevButton != null) prevButton.onClick.AddListener(() => Show(_index - 1));
            if (nextButton != null) nextButton.onClick.AddListener(() => Show(_index + 1));

            foreach (WindowView w in windows)
            {
                if (w == null) continue;
                w.OnClose += () => Debug.Log($"[GoldCardsPreview] {w.name}: OnClose");
                if (w is LeaderboardView lb) FillLeaderboard(lb);
            }

            Show(0);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.RightArrow)) Show(_index + 1);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Show(_index - 1);
        }

        private void Show(int index)
        {
            if (windows == null || windows.Length == 0) return;
            _index = (index % windows.Length + windows.Length) % windows.Length;
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] == null) continue;
                if (i == _index) windows[i].Show();
                else windows[i].Hide();
            }

            if (caption != null)
                caption.text = $"{_index + 1}/{windows.Length}  {windows[_index].name}";
        }

        private void FillLeaderboard(LeaderboardView view)
        {
            var entries = new List<LeaderboardEntry>();
            for (int rank = 1; rank <= 15; rank++)
            {
                string name = rank == 5 ? "VeryVeryLongUsernameThatMustBeCut" : "Username";
                entries.Add(new LeaderboardEntry(rank, name, 1000000 - rank * 12345, avatar));
            }
            view.Populate(entries);
            view.SetPlayer(new LeaderboardEntry(100, "Username", 1000000, avatar));
        }
    }
}
