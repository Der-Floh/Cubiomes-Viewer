using Avalonia.Controls.Notifications;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Service.BrowserServ;
using Cubiomes_Viewer.Service.NotificationServ;
using Cubiomes_Viewer.Service.UpdateServ;

using Microsoft.Extensions.Logging;

namespace Cubiomes_Viewer.ViewModels;

/// <summary>
/// Shows the running version and, where the app can tell, looks for a newer release at start or when asked. A copy
/// installed with the Windows setup downloads a newer release by itself and installs it when the app closes, or at once
/// with Restart now; any other copy points the release out with a notice that opens its page.
/// </summary>
public sealed partial class UpdateViewModel : ViewModelBase
{
    public string Title { get; } = "Updates";
    public string CheckAtStartLabel { get; } = "Tell me about new versions at start";
    public string CheckAtStartHint { get; } = "At start the app asks GitHub for the newest release and tells you when a newer one is out.";
    public string InstallAutomaticallyLabel { get; } = "Install updates automatically";
    public string InstallAutomaticallyHint { get; } = "Downloads a newer version in the background and installs it when you close the app.";
    public string CheckLabel { get; } = "Check now";
    public string OpenReleaseLabel { get; } = "Open release";
    public string RestartLabel { get; } = "Restart now";

    public bool CanCheck { get; }

    /// <summary>Whether this copy downloads and installs newer releases by itself.</summary>
    public bool CanInstall { get; }

    public string VersionText { get; }

    [ObservableProperty]
    public partial bool CheckAtStart { get; set; } = true;

    [ObservableProperty]
    public partial bool InstallAutomatically { get; set; } = true;

    [ObservableProperty]
    public partial string StatusText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    public partial bool IsChecking { get; set; }

    /// <summary>The newer release the last check found, if it found one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNewerRelease), nameof(IsUpdateReady))]
    [NotifyCanExecuteChangedFor(nameof(OpenReleaseCommand), nameof(RestartCommand))]
    public partial AppRelease? NewerRelease { get; set; }

    public bool HasNewerRelease => NewerRelease is not null;

    /// <summary>Whether the newer release is downloaded and installs when the app closes.</summary>
    public bool IsUpdateReady => NewerRelease is { } release && release.Version == _updater.ReadyVersion;

    private readonly IUpdateService _updates;
    private readonly IAppUpdater _updater;
    private readonly ISettingsService _settingsService;
    private readonly IBrowserService _browser;
    private readonly INotificationService _notifications;
    private readonly ILogger<UpdateViewModel> _logger;
    private bool _isShowingSettings;

    public UpdateViewModel(IUpdateService updates, IAppUpdater updater, ISettingsService settingsService, IBrowserService browser, INotificationService notifications, ILogger<UpdateViewModel> logger) : base(notifications)
    {
        _updates = updates;
        _updater = updater;
        _settingsService = settingsService;
        _browser = browser;
        _notifications = notifications;
        _logger = logger;
        CanCheck = updates.CanCheck;
        CanInstall = CanCheck && updater.CanInstallUpdates;
        VersionText = $"{Constants.AppName} {updates.CurrentVersion}";
    }

    /// <summary>Shows the stored settings; called once they are loaded.</summary>
    public void ShowSettings()
    {
        _isShowingSettings = true;
        try
        {
            CheckAtStart = _settingsService.Current.Update.CheckAtStart;
            InstallAutomatically = _settingsService.Current.Update.InstallAutomatically;
        }
        finally
        {
            _isShowingSettings = false;
        }
    }

    /// <summary>Looks for a newer release when the settings ask for that at start, and tells about it. A check that fails only says so here.</summary>
    public Task CheckAtStartAsync() => CanCheck && CheckAtStart ? RunGuardedAsync(() => LookForNewerReleaseAsync(atStart: true)) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanCheckNow))]
    private Task CheckAsync() => RunGuardedAsync(() => LookForNewerReleaseAsync(atStart: false));

    [RelayCommand(CanExecute = nameof(HasNewerRelease))]
    private Task OpenReleaseAsync() => RunGuardedAsync(() => NewerRelease is { } release ? _browser.OpenAsync(release.PageUrl) : Task.CompletedTask);

    [RelayCommand(CanExecute = nameof(IsUpdateReady))]
    private void Restart() => _updater.RestartToInstall();

    private bool CanCheckNow() => CanCheck && !IsChecking;

    partial void OnCheckAtStartChanged(bool value) => Store(settings => settings.Update.CheckAtStart = value);

    partial void OnInstallAutomaticallyChanged(bool value)
    {
        Store(settings => settings.Update.InstallAutomatically = value);
        if (IsUpdateReady && NewerRelease is { } release)
            StatusText = ReadyStatus(release);
    }

    private void Store(Action<AppSettings> change)
    {
        if (_isShowingSettings)
            return;

        change(_settingsService.Current);
        _settingsService.RequestSave();
    }

    private async Task LookForNewerReleaseAsync(bool atStart)
    {
        IsChecking = true;
        try
        {
            if (await FindNewerReleaseAsync(atStart) is not { } release)
                return;

            if (await TryGetReadyAsync(release, atStart))
            {
                StatusText = ReadyStatus(release);
                OnPropertyChanged(nameof(IsUpdateReady));
                RestartCommand.NotifyCanExecuteChanged();
                if (atStart)
                    _notifications.ShowUntilClosed(new UpdateReadyNoticeViewModel(release, _updater, _notifications), NotificationType.Success);
            }
            else if (atStart)
            {
                PointOut(release);
            }
        }
        finally
        {
            IsChecking = false;
        }
    }

    /// <summary>Asks for the newest release. A check that fails at start only says so here; one asked for in Settings reports the failure.</summary>
    private async Task<AppRelease?> FindNewerReleaseAsync(bool atStart)
    {
        StatusText = "Looking for a newer version…";
        try
        {
            NewerRelease = await _updates.FindNewerReleaseAsync();
        }
        catch (UpdateException ex)
        {
            StatusText = $"The check for updates failed: {ex.Message}";
            if (!atStart)
                throw;

            _logger.LogWarning(ex, "The check for a newer version at start failed");
            return null;
        }

        StatusText = NewerRelease is { } release ? $"Version {release.Version} is out." : $"{VersionText} is the newest version.";
        return NewerRelease;
    }

    /// <summary>
    /// Downloads the release and readies it to install, where this copy can and the settings ask for it. A download that
    /// fails at start leaves the release to its notice; one asked for in Settings reports the failure.
    /// </summary>
    private async Task<bool> TryGetReadyAsync(AppRelease release, bool atStart)
    {
        if (!CanInstall || !InstallAutomatically)
            return false;

        StatusText = $"Downloading version {release.Version}…";
        try
        {
            if (await _updater.PrepareAsync(release))
                return true;
        }
        catch (UpdateException ex)
        {
            StatusText = $"The download of version {release.Version} failed: {ex.Message}";
            if (!atStart)
                throw;

            _logger.LogWarning(ex, "Update {Version} could not be downloaded at start", release.Version);
            return false;
        }

        StatusText = $"Version {release.Version} is out.";
        return false;
    }

    private string ReadyStatus(AppRelease release)
        => InstallAutomatically
            ? $"Version {release.Version} installs when you close the app."
            : $"Version {release.Version} is downloaded; Restart now installs it.";

    private void PointOut(AppRelease release)
        => _notifications.ShowUntilClosed(new UpdateNoticeViewModel(release, _updates.CurrentVersion, _browser, TurnOffNotices, _notifications), NotificationType.Information);

    private void TurnOffNotices() => CheckAtStart = false;
}
