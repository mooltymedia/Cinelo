namespace MooltyMovie.Mobile;

public sealed class QrScannerView : View
{
    public static readonly BindableProperty IsScanningProperty =
        BindableProperty.Create(nameof(IsScanning), typeof(bool), typeof(QrScannerView), false);

    public event EventHandler<string>? Scanned;

    public static bool IsSupported =>
#if ANDROID
        Platform.AppContext.PackageManager?.HasSystemFeature(Android.Content.PM.PackageManager.FeatureCameraAny) == true;
#elif IOS
        AVFoundation.AVCaptureDevice.GetDefaultDevice(AVFoundation.AVMediaTypes.Video) is not null;
#else
        false;
#endif

    public bool IsScanning
    {
        get => (bool)GetValue(IsScanningProperty);
        set => SetValue(IsScanningProperty, value);
    }

    public void Report(string text) => Dispatcher.Dispatch(() =>
    {
        if (IsScanning)
        {
            Scanned?.Invoke(this, text);
        }
    });
}
