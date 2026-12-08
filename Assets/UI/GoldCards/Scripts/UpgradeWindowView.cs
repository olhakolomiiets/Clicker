using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    public class UpgradeWindowView : WindowView
    {
        [SerializeField] private Image picture;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private Image[] pips;
        [SerializeField] private Sprite pipOn;
        [SerializeField] private Sprite pipOff;
        [SerializeField] private TMP_Text currentBonusText;
        [SerializeField] private TMP_Text nextBonusText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private Button upgradeButton;

        public Button UpgradeButton => upgradeButton;

        public void SetData(Sprite image, int level, int maxLevel, string currentBonus, string nextBonus, long cost)
        {
            if (picture != null && image != null) picture.sprite = image;
            if (levelText != null) levelText.text = $"Level {level}/{maxLevel}";
            SetPips(level, maxLevel);
            if (currentBonusText != null) currentBonusText.text = currentBonus;
            if (nextBonusText != null) nextBonusText.text = nextBonus;
            if (costText != null) costText.text = GoldCardsFormat.Number(cost);
        }

        public void SetPips(int level, int maxLevel)
        {
            if (pips == null) return;
            for (int i = 0; i < pips.Length; i++)
            {
                if (pips[i] == null) continue;
                pips[i].gameObject.SetActive(i < maxLevel);
                pips[i].sprite = i < level ? pipOn : pipOff;
            }
        }
    }
}
