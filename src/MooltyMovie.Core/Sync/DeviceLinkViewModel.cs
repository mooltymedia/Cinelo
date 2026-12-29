using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MooltyMovie.Core.Localization;

namespace MooltyMovie.Core.Sync;

public enum DeviceLinkPage
{
    None,
    Invite,
    Join,
    Place,
    Linked,
    Leave,
}

public sealed partial class DeviceLinkViewModel : ObservableObject, IDisposable
{
    private readonly SyncService _sync;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private CancellationTokenSource? _cancellation;
    private GroupJoin? _group;

    public DeviceLinkViewModel(SyncService sync, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(sync);

        _sync = sync;
        _timeProvider = timeProvider;
        _sync.StatusChanged += OnStatusChanged;
        Refresh();
    }

    public bool IsAvailable => _sync.IsAvailable;

    public ObservableCollection<ProfilePlacementViewModel> Placements { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSwitchToJoin))]
    public partial bool IsLinked { get; private set; }

    [ObservableProperty]
    public partial bool IsWaiting { get; private set; }

    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInvitePage), nameof(CanSwitchToJoin), nameof(IsJoinPage), nameof(IsPlacePage), nameof(IsLinkedPage), nameof(IsLeavePage), nameof(Title))]
    public partial DeviceLinkPage Page { get; private set; }

    [ObservableProperty]
    public partial string Code { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial QrMatrix? Qr { get; private set; }

    [ObservableProperty]
    public partial string Hint { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanRetryInvite { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RequestJoinCommand))]
    public partial string JoinCode { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RequestJoinCommand), nameof(ConfirmPlacementCommand), nameof(LeaveCommand), nameof(EraseCommand))]
    public partial bool IsBusy { get; private set; }

    public string Title => Page switch
    {
        DeviceLinkPage.Linked => Strings.Devices_LinkedDevices,
        DeviceLinkPage.Leave => Strings.Devices_Unlink,
        _ => Strings.Devices_Title,
    };

    public bool IsInvitePage => Page == DeviceLinkPage.Invite;

    public bool CanSwitchToJoin => IsInvitePage && !IsLinked;

    public bool IsJoinPage => Page == DeviceLinkPage.Join;

    public bool IsPlacePage => Page == DeviceLinkPage.Place;

    public bool IsLinkedPage => Page == DeviceLinkPage.Linked;

    public bool IsLeavePage => Page == DeviceLinkPage.Leave;

    public Task OpenAsync()
    {
        if (_sync.IsLinked)
        {
            Show(DeviceLinkPage.Linked);
            return Task.CompletedTask;
        }

        return ShowInviteAsync();
    }

    public void Close()
    {
        CancelCurrent();
        Show(DeviceLinkPage.None);
    }

    public void Dispose()
    {
        _sync.StatusChanged -= OnStatusChanged;
        CancelCurrent();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ShowInviteAsync()
    {
        CancelCurrent();
        Show(DeviceLinkPage.Invite);
        Hint = Strings.Devices_PreparingCode;

        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        var token = cancellation.Token;

        try
        {
            using var invitation = await Task.Run(() => _sync.InviteAsync(token), token);
            bool isLinked;
            try
            {
                if (_cancellation == cancellation)
                {
                    Code = invitation.DisplayCode;
                    Qr = QrMatrix.Create(InviteCode.ToQrText(invitation.Code));
                    var expiry = TimeZoneInfo.ConvertTime(invitation.ExpiresAt, _timeProvider.LocalTimeZone);
                    Hint = TextFormat.Fill(Strings.Devices_CodeValidity, expiry.ToString("t", TextFormat.Culture));
                }

                isLinked = await Task.Run(() => _sync.WaitForGuestAsync(invitation, token), token);
            }
            finally
            {
                await Task.Run(() => _sync.AbandonAsync(invitation), CancellationToken.None);
            }

            if (_cancellation != cancellation)
            {
                return;
            }

            if (isLinked)
            {
                Show(DeviceLinkPage.Linked);
                Message = Strings.Devices_LinkedNow;
            }
            else
            {
                OfferNewCode(Strings.Devices_CodeExpired);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            if (_cancellation == cancellation)
            {
                OfferNewCode(Describe(exception));
            }
        }
        finally
        {
            if (_cancellation == cancellation)
            {
                _cancellation = null;
            }
        }
    }

    [RelayCommand]
    private void ShowJoin()
    {
        CancelCurrent();
        JoinCode = string.Empty;
        Show(DeviceLinkPage.Join);
    }

    private bool CanRequestJoin() => !IsBusy && InviteCode.FromQrText(JoinCode) is not null;

    [RelayCommand(CanExecute = nameof(CanRequestJoin))]
    private Task RequestJoinAsync() => RunAsync(async token =>
    {
        Message = Strings.Devices_Joining;
        var code = InviteCode.FromQrText(JoinCode);
        var result = await Task.Run(() => _sync.RequestJoinAsync(code, token), token);
        Message = string.Empty;

        if (result.Group is not { } group)
        {
            ErrorMessage = result.Outcome switch
            {
                JoinOutcome.UnknownCode => Strings.Devices_UnknownCode,
                JoinOutcome.NoAnswer => Strings.Devices_NoAnswer,
                JoinOutcome.Offline => Strings.Devices_Offline,
                _ => Strings.Devices_Failed,
            };
            return;
        }

        if (group.ProfilesToPlace.Count == 0 || group.AvailableProfiles.Count == 0)
        {
            await FinishJoinAsync(group, new Dictionary<long, string>(), token);
            return;
        }

        _group = group;
        Placements.Clear();
        foreach (var profile in group.ProfilesToPlace)
        {
            Placements.Add(new ProfilePlacementViewModel(profile, group.AvailableProfiles, OnPlacementChanged));
        }

        Show(DeviceLinkPage.Place);
    });

    private bool CanConfirmPlacement()
    {
        var shared = Placements.Select(placement => placement.Selected?.SharedProfileId).OfType<string>().ToList();
        return !IsBusy && Placements.All(placement => placement.Selected is not null) && shared.Distinct(StringComparer.Ordinal).Count() == shared.Count;
    }

    [RelayCommand(CanExecute = nameof(CanConfirmPlacement))]
    private Task ConfirmPlacementAsync() => RunAsync(token => FinishJoinAsync(
        _group!,
        Placements
            .Where(placement => placement.Selected?.SharedProfileId is not null)
            .ToDictionary(placement => placement.ProfileId, placement => placement.Selected!.SharedProfileId!),
        token));

    [RelayCommand]
    private void AskLeave() => Show(DeviceLinkPage.Leave);

    [RelayCommand]
    private void ShowLinked()
    {
        CancelCurrent();
        Show(DeviceLinkPage.Linked);
    }

    private bool IsReady() => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsReady))]
    private Task LeaveAsync() => RunAsync(async token =>
    {
        await Task.Run(() => _sync.LeaveAsync(token), token);
        Show(DeviceLinkPage.None);
    });

    [RelayCommand(CanExecute = nameof(IsReady))]
    private Task EraseAsync() => RunAsync(async token =>
    {
        await Task.Run(() => _sync.EraseAsync(token), token);
        Show(DeviceLinkPage.None);
    });

    private static string Describe(Exception exception) => exception switch
    {
        SyncServerException { Failure: SyncFailure.Offline or SyncFailure.Busy } => Strings.Devices_Offline,
        SyncServerException { Failure: SyncFailure.Full } => Strings.Devices_StatusFull,
        SyncServerException => Strings.Devices_Failed,
        _ => TextFormat.Fill(Strings.Common_Error, exception.Message),
    };

    private async Task FinishJoinAsync(GroupJoin group, IReadOnlyDictionary<long, string> sharedProfileIds, CancellationToken cancellationToken)
    {
        await Task.Run(() => _sync.JoinAsync(group, sharedProfileIds, cancellationToken), cancellationToken);
        Show(DeviceLinkPage.Linked);
        Message = Strings.Devices_LinkedNow;
    }

    private async Task RunAsync(Func<CancellationToken, Task> action)
    {
        CancelCurrent();
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            await action(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Message = string.Empty;
            ErrorMessage = Describe(exception);
        }
        finally
        {
            if (_cancellation == cancellation)
            {
                _cancellation = null;
            }

            IsBusy = false;
        }
    }

    private void OfferNewCode(string message)
    {
        Code = string.Empty;
        Qr = null;
        Hint = string.Empty;
        ErrorMessage = message;
        CanRetryInvite = true;
    }

    private void Show(DeviceLinkPage page)
    {
        Page = page;
        Code = string.Empty;
        Qr = null;
        Hint = string.Empty;
        Message = string.Empty;
        ErrorMessage = string.Empty;
        CanRetryInvite = false;

        if (page != DeviceLinkPage.Place)
        {
            _group = null;
            Placements.Clear();
        }
    }

    private void CancelCurrent()
    {
        var cancellation = _cancellation;
        _cancellation = null;
        cancellation?.Cancel();
    }

    private void OnPlacementChanged(object? sender, PropertyChangedEventArgs change) => ConfirmPlacementCommand.NotifyCanExecuteChanged();

    private void OnStatusChanged(object? sender, EventArgs change)
    {
        if (_context is null)
        {
            Refresh();
        }
        else
        {
            _context.Post(_ => Refresh(), null);
        }
    }

    private void Refresh()
    {
        var status = _sync.Status;
        IsLinked = status != SyncStatus.NotLinked;
        IsWaiting = status is SyncStatus.Waiting or SyncStatus.Full;
        Status = status switch
        {
            SyncStatus.UpToDate => Strings.Devices_StatusUpToDate,
            SyncStatus.Waiting => Strings.Devices_StatusWaiting,
            SyncStatus.Full => Strings.Devices_StatusFull,
            _ => Strings.Devices_StatusNotLinked,
        };

        if (!IsLinked && (IsLinkedPage || IsLeavePage))
        {
            Show(DeviceLinkPage.None);
        }
    }
}
