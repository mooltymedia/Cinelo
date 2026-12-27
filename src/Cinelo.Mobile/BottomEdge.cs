namespace Cinelo.Mobile;

public static class BottomEdge
{
    public static readonly BindableProperty SpacingProperty =
        BindableProperty.CreateAttached("Spacing", typeof(double), typeof(BottomEdge), 0d, propertyChanged: OnSpacingChanged);

    private const double Overlap = 10;

    public static double GetSpacing(BindableObject view) => (double)view.GetValue(SpacingProperty);

    public static void SetSpacing(BindableObject view, double value) => view.SetValue(SpacingProperty, value);

    private static void OnSpacingChanged(BindableObject bindable, object oldValue, object newValue)
    {
#if IOS
        if (bindable is View view)
        {
            view.Loaded += (_, _) => Apply(view);
            view.SizeChanged += (_, _) => Apply(view);
        }
#endif
    }

#if IOS
    private static void Apply(View view)
    {
        if ((view.Handler?.PlatformView as UIKit.UIView)?.Window is not { } window)
        {
            return;
        }

        var bottom = Math.Max(GetSpacing(view), window.SafeAreaInsets.Bottom - Overlap);
        foreach (var layout in ((IVisualTreeElement)view).GetVisualTreeDescendants().OfType<Layout>().Where(layout => layout != view))
        {
            layout.SafeAreaEdges = SafeAreaEdges.None;
        }

        switch (view)
        {
            case Layout layout:
                layout.SafeAreaEdges = WithoutBottom(layout.SafeAreaEdges);
                layout.Padding = WithBottom(layout.Padding, bottom);
                break;
            case Border border:
                border.SafeAreaEdges = WithoutBottom(border.SafeAreaEdges);
                border.Padding = WithBottom(border.Padding, bottom);
                break;
        }
    }

    private static SafeAreaEdges WithoutBottom(SafeAreaEdges edges) => new(
        edges.Left,
        edges.Top,
        edges.Right,
        edges.Bottom is SafeAreaRegions.All or SafeAreaRegions.SoftInput ? SafeAreaRegions.SoftInput : SafeAreaRegions.None);

    private static Thickness WithBottom(Thickness padding, double bottom) => new(padding.Left, padding.Top, padding.Right, bottom);
#endif
}
