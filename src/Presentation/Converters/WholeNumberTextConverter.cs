using System.Globalization;
using Microsoft.UI.Xaml.Data;

namespace Rok.Converters;

/// <summary>Binds a number stored as text to a <c>NumberBox</c>. Text that is not a whole number shows as empty and an empty box stores empty text.</summary>
public class WholeNumberTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is string text && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
            return (double)number;

        return double.NaN;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        if (value is double number && !double.IsNaN(number))
            return Math.Round(number, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

        return string.Empty;
    }
}