using System.Security.Cryptography;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Service.LifetimeServ;
using Cubiomes_Viewer.Service.UpdateServ;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Service;

/// <summary>A newer release downloaded into a copy installed with the Windows setup, and installed as the app closes.</summary>
public sealed class AppUpdaterTests : IDisposable
{
    private static readonly ReleaseAsset _portableZip = new()
    {
        Name = FakeAppInstallation.AssetName,
        DownloadUrl = new Uri($"https://github.com/Der-Floh/Cubiomes-Viewer/releases/download/v1.1.0/{FakeAppInstallation.AssetName}"),
        Size = 3,
        Sha256 = Convert.ToHexStringLower(SHA256.HashData([1, 2, 3])),
    };

    private static readonly AppRelease _release = new()
    {
        Version = "1.1.0",
        PageUrl = new Uri("https://github.com/Der-Floh/Cubiomes-Viewer/releases/tag/v1.1.0"),
        Assets = [_portableZip with { Name = "CubiomesViewer.apk" }, _portableZip],
    };

    private readonly FakeUpdateService _updates = new();
    private readonly FakeAppInstallation _installation = new();
    private ServiceProvider? _services;

    public void Dispose() => _services?.Dispose();

    [Fact]
    public async Task Prepare_ReleaseWithTheFileThisCopyUpdatesFrom_DownloadsAndReadiesIt()
    {
        var updater = Create();

        Assert.True(await updater.PrepareAsync(_release, TestContext.Current.CancellationToken));

        Assert.Equal([_portableZip], _updates.Downloads);
        Assert.Equal(("1.1.0", true), Assert.Single(_installation.Prepared));
        Assert.Equal("1.1.0", updater.ReadyVersion);
        Assert.False(File.Exists(_installation.UpdateDownloadPath), "The download was left behind.");
    }

    [Theory]
    [InlineData(FakeAppInstallation.AssetName, false)]
    [InlineData("CubiomesViewer-osx-arm64-Portable.zip", true)]
    public async Task Prepare_ReleaseWithoutTheFileThisCopyUpdatesFromWithAChecksum_DownloadsNothing(string name, bool hasChecksum)
    {
        var updater = Create();
        var release = _release with { Assets = [_portableZip with { Name = name, Sha256 = hasChecksum ? _portableZip.Sha256 : null }] };

        Assert.False(await updater.PrepareAsync(release, TestContext.Current.CancellationToken));

        Assert.Empty(_updates.Downloads);
        Assert.Null(updater.ReadyVersion);
    }

    [Fact]
    public async Task Prepare_CopyThatCannotInstallUpdates_DownloadsNothing()
    {
        var updater = Create(installation: new FakeAppInstallation { CanInstallUpdates = false });

        Assert.False(updater.CanInstallUpdates);
        Assert.False(await updater.PrepareAsync(_release, TestContext.Current.CancellationToken));
        Assert.Empty(_updates.Downloads);
    }

    [Fact]
    public async Task Prepare_DownloadFails_IsAnUpdateExceptionAndReadiesNothing()
    {
        var updater = Create(updates: new FakeUpdateService { DownloadFailure = "Connection reset." });

        var exception = await Assert.ThrowsAsync<UpdateException>(() => updater.PrepareAsync(_release, TestContext.Current.CancellationToken));

        Assert.Equal("Connection reset.", exception.Message);
        Assert.Empty(_installation.Prepared);
        Assert.Null(updater.ReadyVersion);
    }

    [Fact]
    public async Task Prepare_DownloadHoldsNoUpdateOfThisApp_IsAnUpdateExceptionAndDeletesTheDownload()
    {
        var installation = new FakeAppInstallation { PreparationFailure = "The package is for another app." };
        var updater = Create(installation: installation);

        var exception = await Assert.ThrowsAsync<UpdateException>(() => updater.PrepareAsync(_release, TestContext.Current.CancellationToken));

        Assert.Equal("The package is for another app.", exception.Message);
        Assert.Null(updater.ReadyVersion);
        Assert.False(File.Exists(installation.UpdateDownloadPath), "The download was left behind.");
    }

    [Fact]
    public async Task Prepare_ReleaseAlreadyReady_DownloadsItOnlyOnce()
    {
        var updater = Create();
        await updater.PrepareAsync(_release, TestContext.Current.CancellationToken);

        Assert.True(await updater.PrepareAsync(_release, TestContext.Current.CancellationToken));

        Assert.Single(_updates.Downloads);
    }

    [Fact]
    public async Task InstallIfReady_UpdateReady_InstallsItOnceWithoutARestart()
    {
        var updater = await CreateWithReadyUpdateAsync();

        updater.InstallIfReady();
        updater.InstallIfReady();

        Assert.Equal([false], _installation.Installs);
        Assert.Equal(0, Lifetime.Shutdowns);
    }

    [Fact]
    public void InstallIfReady_NothingReady_InstallsNothing()
    {
        var updater = Create();

        updater.InstallIfReady();

        Assert.Empty(_installation.Installs);
    }

    [Fact]
    public async Task InstallIfReady_AutomaticInstallsTurnedOff_InstallsNothing()
    {
        var updater = await CreateWithReadyUpdateAsync();
        Settings.Current.Update.InstallAutomatically = false;

        updater.InstallIfReady();

        Assert.Empty(_installation.Installs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RestartToInstall_UpdateReady_ClosesTheAppAndInstallsWithARestart(bool installAutomatically)
    {
        var updater = await CreateWithReadyUpdateAsync();
        Settings.Current.Update.InstallAutomatically = installAutomatically;

        updater.RestartToInstall();
        updater.InstallIfReady();

        Assert.Equal(1, Lifetime.Shutdowns);
        Assert.Equal([true], _installation.Installs);
    }

    private RecordingLifetimeService Lifetime => (RecordingLifetimeService)Services.GetRequiredService<IAppLifetimeService>();

    private ISettingsService Settings => Services.GetRequiredService<ISettingsService>();

    private ServiceProvider Services => _services ?? throw new InvalidOperationException("Create the updater first.");

    private IAppUpdater Create(FakeUpdateService? updates = null, FakeAppInstallation? installation = null)
    {
        _services = TestServices.Create(services => services
            .AddSingleton<IUpdateService>(updates ?? _updates)
            .AddSingleton<IAppInstallation>(installation ?? _installation));
        return _services.GetRequiredService<IAppUpdater>();
    }

    private async Task<IAppUpdater> CreateWithReadyUpdateAsync()
    {
        var updater = Create();
        await updater.PrepareAsync(_release, TestContext.Current.CancellationToken);
        return updater;
    }
}
