namespace Rok.Converters;

public partial class LongToTimespanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        long longValue = value is long l ? l : 0;
        TimeSpan ts = TimeSpan.FromSeconds(longValue);
        return $"{(long)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        return 0L;
    }
}