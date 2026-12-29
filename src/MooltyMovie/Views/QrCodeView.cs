using System.Windows;
using System.Windows.Media;
using MooltyMovie.Core.Sync;

namespace MooltyMovie.Views;

public sealed class QrCodeView : FrameworkElement
{
    public static readonly DependencyProperty MatrixProperty = DependencyProperty.Register(
        nameof(Matrix), typeof(QrMatrix), typeof(QrCodeView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const int QuietZone = 3;
    private const double CornerShare = 0.08;

    private static readonly Brush Ink = CreateInk();

    public QrMatrix? Matrix
    {
        get => (QrMatrix?)GetValue(MatrixProperty);
        set => SetValue(MatrixProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        var side = Math.Min(ActualWidth, ActualHeight);
        if (Matrix is not { } matrix || side <= 0)
        {
            return;
        }

        var left = (ActualWidth - side) / 2;
        var top = (ActualHeight - side) / 2;
        var corner = side * CornerShare;
        drawingContext.DrawRoundedRectangle(Brushes.White, null, new Rect(left, top, side, side), corner, corner);

        var module = side / (matrix.Size + (2 * QuietZone));
        var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var context = geometry.Open())
        {
            for (var row = 0; row < matrix.Size; row++)
            {
                var start = -1;
                for (var column = 0; column <= matrix.Size; column++)
                {
                    if (matrix.IsDark(row, column))
                    {
                        start = start < 0 ? column : start;
                        continue;
                    }

                    if (start < 0)
                    {
                        continue;
                    }

                    var x = left + ((start + QuietZone) * module);
                    var y = top + ((row + QuietZone) * module);
                    var width = (column - start) * module;
                    context.BeginFigure(new Point(x, y), true, true);
                    context.LineTo(new Point(x + width, y), false, false);
                    context.LineTo(new Point(x + width, y + module), false, false);
                    context.LineTo(new Point(x, y + module), false, false);
                    start = -1;
                }
            }
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(Ink, null, geometry);
    }

    private static SolidColorBrush CreateInk()
    {
        var brush = new SolidColorBrush(Color.FromRgb(0x0F, 0x0F, 0x12));
        brush.Freeze();
        return brush;
    }
}
