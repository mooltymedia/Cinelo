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
        Disc.Fill = (Brush)FindResource(Kind switch
        {
            ProfileKind.Child => "ChildAvatarBrush",
            ProfileKind.Arthouse => "ArthouseAvatarBrush",
            _ => "AdultAvatarBrush",
        });
        Initial.Foreground = Kind switch
        {
            ProfileKind.Child => Brushes.White,
            ProfileKind.Arthouse => (Brush)FindResource("ArthouseAvatarTextBrush"),
            _ => (Brush)FindResource("AdultAvatarTextBrush"),
        };
        Initial.FontFamily = Kind == ProfileKind.Arthouse ? new FontFamily("Georgia") : FontFamily;
        Initial.FontStyle = Kind == ProfileKind.Arthouse ? FontStyles.Italic : FontStyles.Normal;
        Ears.Visibility = Kind == ProfileKind.Child ? Visibility.Visible : Visibility.Collapsed;
    }
}
