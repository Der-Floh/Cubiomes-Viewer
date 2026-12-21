using System.Security.Cryptography;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

using Cubiomes_Viewer.Controls;
using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Service.LifetimeServ;
using Cubiomes_Viewer.Service.UpdateServ;
using Cubiomes_Viewer.ViewModels;
using Cubiomes_Viewer.Views;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>The Updates section of the Settings panel, clicked the way a user does.</summary>
public sealed class SettingsUpdatesViewTests : IDisposable
{
    private const string InstallLabel = "Install updates automatically";

    private static readonly AppRelease _installable = new()
    {
        Version = "1.1.0",
        PageUrl = new Uri("https://github.com/Der-Floh/Cubiomes-Viewer/releases/tag/v1.1.0"),
        Assets =
        [
            new ReleaseAsset
            {
                Name = FakeAppInstallation.AssetName,
                DownloadUrl = new Uri($"https://github.com/Der-Floh/Cubiomes-Viewer/releases/download/v1.1.0/{FakeAppInstallation.AssetName}"),
                Size = 3,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData([1, 2, 3])),
            },
        ],
    };

    private ServiceProvider? _services;
    private Window? _window;

    public void Dispose()
    {
        _window?.Close();
        _services?.Dispose();
    }

    [AvaloniaFact]
    public void InstallSwitch_CopyThatInstallsUpdates_FlipsTheOptionAndStoresIt()
    {
        Show(new FakeAppInstallation());

        HeadlessInput.Click(FindSwitch(InstallLabel));

        Assert.False(Stored.Update.InstallAutomatically);
    }

    [AvaloniaFact]
    public void InstallSwitch_CopyThatCannotInstallUpdates_IsHidden()
    {
        Show(new FakeAppInstallation { CanInstallUpdates = false });

        Assert.False(FindSwitch(InstallLabel).IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void RestartNow_NoUpdateReady_IsHidden()
    {
        Show(new FakeAppInstallation());

        Assert.False(FindButton("Restart now").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task RestartNow_UpdateReady_LeadsTheButtonsAndClosesTheAppToInstall()
    {
        var updates = Show(new FakeAppInstallation());

        await updates.CheckCommand.ExecuteAsync(null);
        HeadlessInput.Render();

        Assert.Contains("outlined", FindButton("Open release").Classes);
        HeadlessInput.Click(FindButton("Restart now"));
        Assert.Equal(1, ((RecordingLifetimeService)Services.GetRequiredService<IAppLifetimeService>()).Shutdowns);
    }

    private ServiceProvider Services => _services ?? throw new InvalidOperationException("Show the panel first.");

    private AppSettings Stored => Services.GetRequiredService<ISettingsService>().Current;

    private UpdateViewModel Show(FakeAppInstallation installation)
    {
        _services = TestServices.Create(services => services
            .AddSingleton<IUpdateService>(new FakeUpdateService { Newer = _installable })
            .AddSingleton<IAppInstallation>(installation));
        var settings = _services.GetRequiredService<SettingsViewModel>();
        _window = new Window { Width = 320, Height = 2400, Content = new ScrollViewer { Content = new SettingsView { DataContext = settings } } };
        _window.Show();
        HeadlessInput.Render();
        return settings.Updates;
    }

    private SettingSwitch FindSwitch(string label)
        => Window.GetVisualDescendants().OfType<SettingSwitch>().Single(row => Equals(row.Content, label));

    private Button FindButton(string label)
        => Window.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, label));

    private Window Window => _window ?? throw new InvalidOperationException("Show the panel first.");
}
