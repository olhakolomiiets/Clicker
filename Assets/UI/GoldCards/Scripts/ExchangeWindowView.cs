using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    public class ExchangeWindowView : WindowView
    {
        [SerializeField] private TMP_Dropdown planetDropdown;
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private TMP_Text diamondsText;
        [SerializeField] private TMP_Text totalCostText;
        [SerializeField] private TMP_Text rateCostText;
        [SerializeField] private TMP_Text rateDiamondsText;
        [SerializeField] private TMP_Text footnoteText;
        [SerializeField] private Image[] currencyIcons;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private Button maxButton;
        [SerializeField] private Button exchangeButton;

        public TMP_Dropdown PlanetDropdown => planetDropdown;
        public Button MinusButton => minusButton;
        public Button PlusButton => plusButton;
        public Button MaxButton => maxButton;
        public Button ExchangeButton => exchangeButton;
        public TMP_Text FootnoteText => footnoteText;

        /// <param name="balance">Planet currency balance.</param>
        /// <param name="diamonds">Diamonds to receive.</param>
        /// <param name="totalCost">Price of <paramref name="diamonds"/> in planet currency.</param>
        /// <param name="rate">Planet currency per 1 diamond.</param>
        public void SetData(long balance, long diamonds, long totalCost, long rate)
        {
            if (balanceText != null) balanceText.text = GoldCardsFormat.Number(balance);
            if (diamondsText != null) diamondsText.text = GoldCardsFormat.Number(diamonds);
            if (totalCostText != null) totalCostText.text = GoldCardsFormat.Number(totalCost);
            if (rateCostText != null) rateCostText.text = GoldCardsFormat.Number(rate);
            if (rateDiamondsText != null) rateDiamondsText.text = "1";
        }

        /// <summary>Replaces every planet-currency icon (battery by default).</summary>
        public void SetCurrencyIcon(Sprite icon)
        {
            if (icon == null || currencyIcons == null) return;
            foreach (Image image in currencyIcons)
                if (image != null) image.sprite = icon;
        }
    }
}
