using CommunityToolkit.Mvvm.Input;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Service.NotificationServ;
using Cubiomes_Viewer.Service.UpdateServ;

namespace Cubiomes_Viewer.ViewModels;

/// <summary>The notice that a newer release is downloaded and installs when the app closes, or at once with Restart now.</summary>
public sealed partial class UpdateReadyNoticeViewModel : ViewModelBase
{
    public string Title { get; } = "Update ready";
    public string Message { get; }
    public string RestartLabel { get; } = "Restart now";
    public string LaterLabel { get; } = "Later";

    private readonly IAppUpdater _updater;

    public UpdateReadyNoticeViewModel(AppRelease release, IAppUpdater updater, INotificationService notifications) : base(notifications)
    {
        _updater = updater;
        Message = $"{Constants.AppName} {release.Version} installs when you close the app.";
    }

    [RelayCommand]
    private void Restart() => _updater.RestartToInstall();
}
