using System.Windows.Media.Imaging;

namespace ClipboardManager.Services;

internal static class ImageThumbnail
{
    private const int MaxEdge = 160;

    public static byte[] Create(byte[] png)
    {
        using var stream = new MemoryStream(png, writable: false);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var frame = decoder.Frames[0];
        var portrait = frame.PixelHeight > frame.PixelWidth;
        var longestEdge = Math.Max(frame.PixelWidth, frame.PixelHeight);
        if (longestEdge <= MaxEdge) return png;

        using var input = new MemoryStream(png, writable: false);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        if (portrait) image.DecodePixelHeight = MaxEdge;
        else image.DecodePixelWidth = MaxEdge;
        image.StreamSource = input;
        image.EndInit();

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }
}
