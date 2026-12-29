using AVFoundation;
using CoreAnimation;
using CoreFoundation;
using Foundation;
using Microsoft.Maui.Handlers;
using ObjCRuntime;
using UIKit;

namespace MooltyMovie.Mobile;

public sealed class QrScannerHandler() : ViewHandler<QrScannerView, QrCameraView>(Mapper)
{
    private static readonly IPropertyMapper<QrScannerView, QrScannerHandler> Mapper =
        new PropertyMapper<QrScannerView, QrScannerHandler>(ViewMapper) { [nameof(QrScannerView.IsScanning)] = MapIsScanning };

    protected override QrCameraView CreatePlatformView() => new();

    protected override void ConnectHandler(QrCameraView platformView)
    {
        base.ConnectHandler(platformView);
        platformView.Found = text => VirtualView?.Report(text);
    }

    protected override void DisconnectHandler(QrCameraView platformView)
    {
        platformView.Found = null;
        platformView.Stop();
        base.DisconnectHandler(platformView);
    }

    private static void MapIsScanning(QrScannerHandler handler, QrScannerView view)
    {
        if (view.IsScanning)
        {
            handler.PlatformView.Start();
        }
        else
        {
            handler.PlatformView.Stop();
        }
    }
}

public sealed class QrCameraView : UIView, IAVCaptureMetadataOutputObjectsDelegate
{
    private readonly DispatchQueue _queue = new("com.mooltymedia.mooltymovie.camera");
    private AVCaptureSession? _session;

    public Action<string>? Found { get; set; }

    [Export("layerClass")]
    public static Class LayerClass() => new(typeof(AVCaptureVideoPreviewLayer));

    public void Start()
    {
        _session ??= CreateSession();
        if (_session is { } session)
        {
            _queue.DispatchAsync(session.StartRunning);
        }
    }

    public void Stop()
    {
        if (_session is { } session)
        {
            _queue.DispatchAsync(session.StopRunning);
        }
    }

    [Export("captureOutput:didOutputMetadataObjects:fromConnection:")]
    public void DidOutputMetadataObjects(AVCaptureMetadataOutput captureOutput, AVMetadataObject[] metadataObjects, AVCaptureConnection connection)
    {
        if (metadataObjects.OfType<AVMetadataMachineReadableCodeObject>().FirstOrDefault()?.StringValue is { Length: > 0 } text)
        {
            Found?.Invoke(text);
        }
    }

    private AVCaptureSession? CreateSession()
    {
        if (AVCaptureDevice.GetDefaultDevice(AVMediaTypes.Video) is not { } device
            || AVCaptureDeviceInput.FromDevice(device, out _) is not { } input)
        {
            return null;
        }

        var session = new AVCaptureSession();
        var output = new AVCaptureMetadataOutput();
        if (!session.CanAddInput(input) || !session.CanAddOutput(output))
        {
            return null;
        }

        session.AddInput(input);
        session.AddOutput(output);
        output.SetDelegate(this, DispatchQueue.MainQueue);
        output.MetadataObjectTypes = AVMetadataObjectType.QRCode;

        var preview = (AVCaptureVideoPreviewLayer)Layer;
        preview.Session = session;
        preview.VideoGravity = AVLayerVideoGravity.ResizeAspectFill;
        return session;
    }
}
