#pragma warning disable CA1422, CS0618
using Android.Content;
using Android.Graphics;
using Android.Views;
using Microsoft.Maui.Handlers;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;
using Camera = Android.Hardware.Camera;
using Matrix = Android.Graphics.Matrix;

namespace MooltyMovie.Mobile;

public sealed class QrScannerHandler() : ViewHandler<QrScannerView, QrCameraView>(Mapper)
{
    private static readonly IPropertyMapper<QrScannerView, QrScannerHandler> Mapper =
        new PropertyMapper<QrScannerView, QrScannerHandler>(ViewMapper) { [nameof(QrScannerView.IsScanning)] = MapIsScanning };

    protected override QrCameraView CreatePlatformView() => new(Context);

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

public sealed class QrCameraView : TextureView, TextureView.ISurfaceTextureListener, Camera.IPreviewCallback
{
    private const int PreferredPixels = 1280 * 720;

    private Camera? _camera;
    private Camera.Size? _previewSize;
    private int _rotation;
    private bool _isWanted;
    private int _isDecoding;

    public QrCameraView(Context context)
        : base(context)
    {
        SurfaceTextureListener = this;
    }

    public Action<string>? Found { get; set; }

    public void Start()
    {
        _isWanted = true;
        Open();
    }

    public void Stop()
    {
        _isWanted = false;
        Close();
    }

    public void OnSurfaceTextureAvailable(SurfaceTexture surface, int width, int height) => Open();

    public void OnSurfaceTextureSizeChanged(SurfaceTexture surface, int width, int height) => FillView();

    public void OnSurfaceTextureUpdated(SurfaceTexture surface)
    {
    }

    public bool OnSurfaceTextureDestroyed(SurfaceTexture surface)
    {
        Close();
        return true;
    }

    public void OnPreviewFrame(byte[]? data, Camera? camera)
    {
        if (data is null || _previewSize is not { } size || Interlocked.Exchange(ref _isDecoding, 1) == 1)
        {
            return;
        }

        var (width, height) = (size.Width, size.Height);
        _ = Task.Run(() =>
        {
            try
            {
                if (Read(data, width, height) is { } text)
                {
                    Found?.Invoke(text);
                }
            }
            finally
            {
                Volatile.Write(ref _isDecoding, 0);
            }
        });
    }

    private static string? Read(byte[] data, int width, int height)
    {
        var source = new PlanarYUVLuminanceSource(data, width, height, 0, 0, width, height, false);
        try
        {
            return new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source)))?.Text;
        }
        catch (ReaderException)
        {
            return null;
        }
    }

    private void Open()
    {
        if (!_isWanted || _camera is not null || !IsAvailable)
        {
            return;
        }

        try
        {
            var info = new Camera.CameraInfo();
            var index = 0;
            for (var candidate = 0; candidate < Camera.NumberOfCameras; candidate++)
            {
                Camera.GetCameraInfo(candidate, info);
                if (info.Facing == Android.Hardware.CameraFacing.Back)
                {
                    index = candidate;
                    break;
                }
            }

            Camera.GetCameraInfo(index, info);
            _camera = Camera.Open(index);
            if (_camera?.GetParameters() is not { } parameters)
            {
                Close();
                return;
            }

            _previewSize = parameters.SupportedPreviewSizes!.MinBy(size => Math.Abs((size.Width * size.Height) - PreferredPixels))!;
            parameters.SetPreviewSize(_previewSize.Width, _previewSize.Height);
            if (parameters.SupportedFocusModes?.Contains(Camera.Parameters.FocusModeContinuousPicture) == true)
            {
                parameters.FocusMode = Camera.Parameters.FocusModeContinuousPicture;
            }

            _camera.SetParameters(parameters);
            var screen = (int)(Display?.Rotation ?? SurfaceOrientation.Rotation0) * 90;
            _rotation = info.Facing == Android.Hardware.CameraFacing.Front
                ? (360 - ((info.Orientation + screen) % 360)) % 360
                : (info.Orientation - screen + 360) % 360;
            _camera.SetDisplayOrientation(_rotation);
            _camera.SetPreviewTexture(SurfaceTexture);
            FillView();
            _camera.SetPreviewCallback(this);
            _camera.StartPreview();
        }
        catch (Exception exception) when (exception is Java.Lang.RuntimeException or Java.IO.IOException)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
            Close();
        }
    }

    private void Close()
    {
        if (_camera is not { } camera)
        {
            return;
        }

        _camera = null;
        camera.SetPreviewCallback(null);
        camera.StopPreview();
        camera.Release();
        camera.Dispose();
    }

    private void FillView()
    {
        if (_previewSize is not { } size || Width == 0 || Height == 0)
        {
            return;
        }

        var (width, height) = _rotation % 180 == 0 ? (size.Width, size.Height) : (size.Height, size.Width);
        var scale = Math.Max((float)Width / width, (float)Height / height);
        using var matrix = new Matrix();
        matrix.SetScale(width * scale / Width, height * scale / Height, Width / 2f, Height / 2f);
        SetTransform(matrix);
    }
}
