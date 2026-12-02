namespace Rok.Converters;

public partial class TimeSpanToDoubleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        return value is TimeSpan timeSpan ? timeSpan.TotalSeconds : 0d;
    }


    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        if (value is double seconds && double.IsFinite(seconds))
            return TimeSpan.FromSeconds(seconds);

        return TimeSpan.Zero;
    }
}