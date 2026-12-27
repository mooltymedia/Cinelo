using System.Net.Http;
using Cinelo.Core.Localization;
using Cinelo.Core.Tmdb;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public sealed partial class TmdbKeyViewModel : ObservableObject
{
    private readonly ITmdbClient _tmdbClient;

    public TmdbKeyViewModel(ITmdbClient tmdbClient, string value)
    {
        _tmdbClient = tmdbClient;
        Value = value;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TestCommand))]
    public partial string Value { get; set; }

    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool? IsValid { get; private set; }

    partial void OnValueChanged(string value)
    {
        IsValid = null;
        Status = string.Empty;
    }

    private bool CanTest() => !string.IsNullOrWhiteSpace(Value);

    [RelayCommand(CanExecute = nameof(CanTest))]
    private async Task TestAsync(CancellationToken cancellationToken)
    {
        var tested = Value;
        IsValid = null;
        Status = Strings.Settings_Checking;

        bool isValid;
        string status;
        try
        {
            isValid = await _tmdbClient.IsApiKeyValidAsync(tested, cancellationToken);
            status = isValid ? Strings.Settings_KeyValid : Strings.Settings_KeyRefused;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            isValid = false;
            status = TextFormat.Fill(Strings.Settings_TmdbUnreachable, exception.Message);
        }

        if (Value == tested)
        {
            IsValid = isValid;
            Status = status;
        }
    }
}
