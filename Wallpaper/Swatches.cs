using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Wallpaper;

internal static class Swatches
{
    private static readonly Lazy<Bitmap> Sheet = new(() =>
    {
        using var source = AssetLoader.Open(new Uri("avares://Wallpaper/Assets/samples.png"));
        return new Bitmap(source);
    });

    // Порядок ячеек совпадает с исходными ID из Products_import.
    public static IImage? For(int id)
    {
        if (id is < 1 or > 20)
            return null;
        int column = (id - 1) % 4;
        int row = (id - 1) / 4;
        int[] x = [0, 289, 562, 838, 1122];
        int[] y = [0, 280, 560, 840, 1120, 1402];
        return new CroppedBitmap(Sheet.Value, new PixelRect(x[column] + 4, y[row] + 4,
            x[column + 1] - x[column] - 8, y[row + 1] - y[row] - 8));
    }
}
