using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Updates;
using MooltyMovie.Services;

namespace MooltyMovie.ViewModels;

public partial class UpdateViewModel(IAppUpdater appUpdater, IAppRestarter appRestarter) : ObservableObject
{
    private AppUpdate? _update;
    private ProcessStartInfo? _installer;

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ActionLabel { get; private set; } = Strings.Update_Install;

    [ObservableProperty]
    public partial bool IsDownloading { get; private set; }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            _update = await appUpdater.FindAsync(cancellationToken);
        }
        catch (Exception)
        {
            return;
        }

        if (_update is not null)
        {
            Message = TextFormat.Fill(Strings.Update_Available, _update.Version);
            IsVisible = true;
        }
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task InstallAsync(CancellationToken cancellationToken)
    {
        if (_installer is not null)
        {
            appRestarter.CloseAndStart(_installer);
            return;
        }

        if (_update is null)
        {
            return;
        }

        IsDownloading = true;
        ShowProgress(0);
        var progress = new Progress<double>(ShowProgress);

        try
        {
            _installer = await appUpdater.PrepareAsync(_update, progress, cancellationToken);
            IsDownloading = false;
            Message = TextFormat.Fill(Strings.Update_Ready, _update.Version);
            ActionLabel = Strings.Update_Restart;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            IsDownloading = false;
            Message = TextFormat.Fill(Strings.Update_Available, _update.Version);
        }
        catch (Exception exception)
        {
            IsDownloading = false;
            Message = TextFormat.Fill(Strings.Update_Failed, exception.Message);
            ActionLabel = Strings.Update_Retry;
        }
    }

    private void ShowProgress(double value)
    {
        if (IsDownloading && _update is not null)
        {
            Message = TextFormat.Fill(Strings.Update_Downloading, _update.Version, (int)(value * 100));
        }
    }

    [RelayCommand]
    private void OpenPage()
    {
        if (_update is not null)
        {
            Process.Start(new ProcessStartInfo(_update.PageUrl) { UseShellExecute = true })?.Dispose();
        }
    }

    [RelayCommand]
    private void Hide()
    {
        InstallCancelCommand.Execute(null);
        IsVisible = false;
    }
}
