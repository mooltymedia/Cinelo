using MooltyMovie.Core.Sync;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace MooltyMovie.Tests.Sync;

internal static class QrReader
{
    private const int Scale = 6;
    private const int QuietZone = 4;

    private static readonly Dictionary<DecodeHintType, object> Hints = new() { [DecodeHintType.PURE_BARCODE] = true };

    public static string? Read(QrMatrix matrix)
    {
        var side = (matrix.Size + (2 * QuietZone)) * Scale;
        var pixels = new byte[side * side];
        Array.Fill(pixels, byte.MaxValue);

        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                if (matrix.IsDark((y / Scale) - QuietZone, (x / Scale) - QuietZone))
                {
                    pixels[(y * side) + x] = 0;
                }
            }
        }

        var source = new RGBLuminanceSource(pixels, side, side, RGBLuminanceSource.BitmapFormat.Gray8);
        return new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source)), Hints)?.Text;
    }
}
