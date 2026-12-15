
using System.Globalization;

namespace Easymakemoney.Converters
{
    public class PercentageConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value == null)
                return string.Empty;

            if (value is double doubleValue)
            {
                // Lot LISIBILITÉ-D : format français « 44,4 % » (virgule, espace insécable), jamais « 44.4% ».
                return Utilities.FigureTexts.Percent(doubleValue, "0.#");
            }

            return value.ToString();
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
