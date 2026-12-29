using QRCoder;

namespace MooltyMovie.Core.Sync;

public sealed class QrMatrix
{
    private readonly bool[] _modules;

    private QrMatrix(int size, bool[] modules)
    {
        Size = size;
        _modules = modules;
    }

    public int Size { get; }

    public static QrMatrix Create(string text)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        using var data = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        var source = data.ModuleMatrix;

        var margin = 0;
        while (margin < source.Count && !source[margin][margin])
        {
            margin++;
        }

        var size = source.Count - (2 * margin);
        var modules = new bool[size * size];
        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                modules[(row * size) + column] = source[row + margin][column + margin];
            }
        }

        return new QrMatrix(size, modules);
    }

    public bool IsDark(int row, int column) =>
        row >= 0 && column >= 0 && row < Size && column < Size && _modules[(row * Size) + column];
}
