using MooltyMovie.Core.Sync;

namespace MooltyMovie.Mobile;

public sealed class QrCodeView : GraphicsView, IDrawable
{
    private const int Margins = 4;

    public static readonly BindableProperty MatrixProperty =
        BindableProperty.Create(nameof(Matrix), typeof(QrMatrix), typeof(QrCodeView), propertyChanged: (view, _, _) => ((QrCodeView)view).Invalidate());

    public QrCodeView()
    {
        Drawable = this;
    }

    public QrMatrix? Matrix
    {
        get => (QrMatrix?)GetValue(MatrixProperty);
        set => SetValue(MatrixProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        if (Matrix is not { } matrix)
        {
            return;
        }

        canvas.Antialias = false;
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(dirtyRect);
        canvas.FillColor = Colors.Black;
        var density = (float)DeviceDisplay.Current.MainDisplayInfo.Density;
        var module = MathF.Max(1, MathF.Floor(Math.Min(dirtyRect.Width, dirtyRect.Height) * density / (matrix.Size + (2 * Margins)))) / density;
        var left = MathF.Round((dirtyRect.Width - (module * matrix.Size)) / 2 * density) / density;
        var top = MathF.Round((dirtyRect.Height - (module * matrix.Size)) / 2 * density) / density;
        for (var row = 0; row < matrix.Size; row++)
        {
            for (var column = 0; column < matrix.Size; column++)
            {
                if (matrix.IsDark(row, column))
                {
                    canvas.FillRectangle(left + (column * module), top + (row * module), module, module);
                }
            }
        }
    }
}
