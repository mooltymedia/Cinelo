using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Cinelo.Core.Profiles;

namespace Cinelo.Views;

public partial class ProfileAvatar : UserControl
{
    public static readonly DependencyProperty ProfileNameProperty = DependencyProperty.Register(
        nameof(ProfileName), typeof(string), typeof(ProfileAvatar), new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(ProfileKind), typeof(ProfileAvatar), new PropertyMetadata(ProfileKind.General, OnChanged));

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

    public ProfileKind Kind
    {
        get => (ProfileKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((ProfileAvatar)sender).Refresh();

    private void Refresh()
    {
        var name = ProfileName?.Trim() ?? string.Empty;
        Initial.Text = name.Length == 0 ? "?" : char.ToUpper(name[0], CultureInfo.CurrentCulture).ToString();
        Initial.FontSize = Math.Max(9, Height * 0.5);
        var isChild = Kind == ProfileKind.Child;
        Disc.Fill = (Brush)FindResource(isChild ? "ChildAvatarBrush" : "AdultAvatarBrush");
        Initial.Foreground = isChild ? Brushes.White : (Brush)FindResource("AdultAvatarTextBrush");
        Ears.Visibility = isChild ? Visibility.Visible : Visibility.Collapsed;
    }
}
