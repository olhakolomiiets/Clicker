using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldCards.UI
{
    public class PlanetReadyWindowView : WindowView
    {
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text depositText;
        [SerializeField] private TMP_Text footnoteText;
        [SerializeField] private Button payButton;

        public TMP_Text DescriptionText => descriptionText;
        public TMP_Text FootnoteText => footnoteText;
        public Button PayButton => payButton;

        public void SetDeposit(long deposit)
        {
            if (depositText != null) depositText.text = GoldCardsFormat.Number(deposit);
        }
    }
}
