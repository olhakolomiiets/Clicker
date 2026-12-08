using System.Globalization;

namespace GoldCards.UI
{
    public static class GoldCardsFormat
    {
        private static readonly NumberFormatInfo SpaceGroups = new NumberFormatInfo
        {
            NumberGroupSeparator = " ",
            NumberGroupSizes = new[] { 3 },
            NumberDecimalDigits = 0,
        };

        /// <summary>40000000 -> "40 000 000".</summary>
        public static string Number(long value) => value.ToString("N0", SpaceGroups);

        public static string Number(double value) => value.ToString("N0", SpaceGroups);
    }
}
