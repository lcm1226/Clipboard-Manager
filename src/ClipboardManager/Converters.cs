using System.Globalization; using System.Windows; using System.Windows.Data; using System.Windows.Media.Imaging; using ClipboardManager.Core;
namespace ClipboardManager;
public sealed class ByteImageConverter : IValueConverter
{
    internal Services.HistoryStore? Store { get; set; }

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not ClipboardEntry { Kind: ClipboardEntryKind.Image } entry || Store is null) return null;
        try
        {
            using var stream = new MemoryStream(Store.ReadThumbnail(entry), writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (Services.HistoryStore.IsStorageFailure(ex))
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
public sealed class FileVisibilityConverter : IValueConverter { public object Convert(object v,Type t,object p,CultureInfo c)=>v is ClipboardEntryKind.FileList?Visibility.Visible:Visibility.Collapsed; public object ConvertBack(object v,Type t,object p,CultureInfo c)=>throw new NotSupportedException(); }
public sealed class BoolVisibilityConverter : IValueConverter { public object Convert(object v,Type t,object p,CultureInfo c)=>v is true?Visibility.Visible:Visibility.Collapsed; public object ConvertBack(object v,Type t,object p,CultureInfo c)=>throw new NotSupportedException(); }
