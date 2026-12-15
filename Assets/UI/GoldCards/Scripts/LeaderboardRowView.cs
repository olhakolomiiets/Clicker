using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    [Serializable]
    public struct LeaderboardEntry
    {
        public int rank;
        public string name;
        public long score;
        public Sprite avatar;

        public LeaderboardEntry(int rank, string name, long score, Sprite avatar = null)
        {
            this.rank = rank;
            this.name = name;
            this.score = score;
            this.avatar = avatar;
        }
    }

    /// <summary>
    /// One leaderboard entry (list row or podium column). Picks medal, avatar ring and row background by rank:
    /// 1/2/3 -> gold/silver/bronze, otherwise the plain variant (index 3 of every style array).
    /// Every reference is optional, so the same script serves all row prefabs.
    /// </summary>
    public class LeaderboardRowView : MonoBehaviour
    {
        private const int Plain = 3;

        [Header("Row background (gold, silver, bronze, plain)")]
        [SerializeField] private Image background;
        [SerializeField] private Sprite[] backgroundSprites = new Sprite[4];

        [Header("Medal (gold, silver, bronze, plain circle)")]
        [SerializeField] private Image medal;
        [SerializeField] private Sprite[] medalSprites = new Sprite[4];
        [SerializeField] private Color plainMedalColor = new Color32(0x08, 0x17, 0x45, 0xff);
        [SerializeField] private TMP_Text medalText;
        [SerializeField] private Material[] medalTextMaterials = new Material[4];
        [SerializeField] private Color plainMedalTextColor = new Color32(0xd6, 0xe6, 0xff, 0xff);
        [Tooltip("Offset of the number on a colored medal (half of its bottom lip).")]
        [SerializeField] private float medalTextLift = 1.5f;

        [Header("Avatar ring (gold, silver, bronze, plain)")]
        [SerializeField] private Image ring;
        [SerializeField] private Sprite[] ringSprites = new Sprite[4];
        [SerializeField] private Image avatar;

        [Header("Texts")]
        [Tooltip("Plain rank text used instead of a medal (LeaderboardRowPlain).")]
        [SerializeField] private TMP_Text rankText;
        [SerializeField] private string rankFormat = "{0}.";
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text scoreText;
        [Tooltip("Additional prepared score text layers, such as ScoreText/Fill.")]
        [SerializeField] private TMP_Text[] scoreTextLayers;
        [SerializeField] private bool groupScoreDigits = true;

        public int Rank { get; private set; }

        public void Set(LeaderboardEntry entry) => Set(entry.rank, entry.name, entry.score, entry.avatar);

        public void Set(int rank, string playerName, double score, Sprite avatarSprite)
        {
            Set(rank, playerName, 0L, avatarSprite);
            SetScoreText(groupScoreDigits ? GoldCardsFormat.Number(score) : score.ToString());
        }

        public void SetIdentity(string playerName, Sprite avatarSprite)
        {
            if (nameText != null) nameText.text = playerName;
            if (avatar != null) avatar.sprite = avatarSprite;
        }

        public void SetUnknownRank(string text)
        {
            if (medalText != null) medalText.text = text;
            if (rankText != null) rankText.text = text;
        }

        public void Set(int rank, string playerName, long score, Sprite avatarSprite)
        {
            Rank = rank;
            int style = rank >= 1 && rank <= 3 ? rank - 1 : Plain;

            if (background != null && Pick(backgroundSprites, style) is Sprite bg)
                background.sprite = bg;

            if (medal != null)
            {
                if (Pick(medalSprites, style) is Sprite m) medal.sprite = m;
                medal.color = style == Plain ? plainMedalColor : Color.white;
            }

            if (medalText != null)
            {
                medalText.text = rank.ToString();
                if (Pick(medalTextMaterials, style) is Material mat) medalText.fontSharedMaterial = mat;
                medalText.color = style == Plain ? plainMedalTextColor : Color.white;
                var rt = medalText.rectTransform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, style == Plain ? 0f : medalTextLift);
            }

            if (ring != null && Pick(ringSprites, style) is Sprite r)
                ring.sprite = r;

            if (avatar != null && avatarSprite != null)
                avatar.sprite = avatarSprite;

            if (rankText != null) rankText.text = string.Format(rankFormat, rank);
            if (nameText != null) nameText.text = playerName;
            SetScoreText(groupScoreDigits ? GoldCardsFormat.Number(score) : score.ToString());
        }

        private void SetScoreText(string value)
        {
            if (scoreText != null) scoreText.text = value;
            if (scoreTextLayers != null)
                foreach (var layer in scoreTextLayers) if (layer != null) layer.text = value;
        }

        private static T Pick<T>(T[] items, int index) where T : UnityEngine.Object
        {
            if (items == null || items.Length == 0) return null;
            T item = index < items.Length ? items[index] : null;
            return item != null ? item : null;
        }
    }
}
