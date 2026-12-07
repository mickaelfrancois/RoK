namespace Rok.Converters;

/// <summary>Turns the path of an image file into an image source. A missing or invalid path gives no image, so the control shows its placeholder.</summary>
public partial class FilePathToImageSourceConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, string language)
    {
        string? path = (value as string)?.Trim();

        if (string.IsNullOrEmpty(path))
            return null;

        try
        {
            return new BitmapImage(new Uri(path, UriKind.Absolute));
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}