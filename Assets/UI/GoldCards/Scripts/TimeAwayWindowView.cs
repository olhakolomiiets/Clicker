using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    public class TimeAwayWindowView : WindowView
    {
        [SerializeField] private TMP_Text timeLimitText;
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private TMP_Text diamondsText;
        [SerializeField] private TMP_Text incomeX2Text;
        [SerializeField] private TMP_Text incomeX3Text;
        [SerializeField] private TMP_Text x3PriceText;
        [SerializeField] private Button incomeX2Button;
        [SerializeField] private Button incomeX3Button;

        public Button IncomeX2Button => incomeX2Button;
        public Button IncomeX3Button => incomeX3Button;

        public void SetIncome(long coins, long diamonds, long x2, long x3)
        {
            if (coinsText != null) coinsText.text = GoldCardsFormat.Number(coins);
            if (diamondsText != null) diamondsText.text = GoldCardsFormat.Number(diamonds);
            if (incomeX2Text != null) incomeX2Text.text = GoldCardsFormat.Number(x2);
            if (incomeX3Text != null) incomeX3Text.text = GoldCardsFormat.Number(x3);
        }

        public void SetTimeLimit(int minutes)
        {
            if (timeLimitText != null) timeLimitText.text = $"{minutes} minutes";
        }

        public void SetX3Price(long diamonds)
        {
            if (x3PriceText != null) x3PriceText.text = GoldCardsFormat.Number(diamonds);
        }
    }
}
