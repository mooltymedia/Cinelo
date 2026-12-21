using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Cinelo.Views;

public partial class ProfileAvatar : UserControl
{
    public static readonly DependencyProperty ProfileNameProperty = DependencyProperty.Register(
        nameof(ProfileName), typeof(string), typeof(ProfileAvatar), new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty IsChildProperty = DependencyProperty.Register(
        nameof(IsChild), typeof(bool), typeof(ProfileAvatar), new PropertyMetadata(false, OnChanged));

    public ProfileAvatar()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Refresh();
        Refresh();
    }

    public string ProfileName
    {
        get => (string)GetValue(ProfileNameProperty);
        set => SetValue(ProfileNameProperty, value);
    }

    public bool IsChild
    {
        get => (bool)GetValue(IsChildProperty);
        set => SetValue(IsChildProperty, value);
    }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((ProfileAvatar)sender).Refresh();

    private void Refresh()
    {
        var name = ProfileName?.Trim() ?? string.Empty;
        Initial.Text = name.Length == 0 ? "?" : char.ToUpper(name[0], CultureInfo.CurrentCulture).ToString();
        Initial.FontSize = Math.Max(9, Height * 0.5);
        Disc.Fill = (Brush)FindResource(IsChild ? "ChildAvatarBrush" : "AdultAvatarBrush");
        Initial.Foreground = IsChild ? Brushes.White : (Brush)FindResource("AdultAvatarTextBrush");
        Sticker.Visibility = IsChild ? Visibility.Visible : Visibility.Collapsed;
    }
}
