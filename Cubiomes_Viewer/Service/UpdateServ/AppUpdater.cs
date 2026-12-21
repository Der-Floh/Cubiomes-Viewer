using System.ComponentModel;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Service.LifetimeServ;

using Microsoft.Extensions.Logging;

namespace Cubiomes_Viewer.Service.UpdateServ;

public sealed class AppUpdater : IAppUpdater
{
    private readonly IUpdateService _updates;
    private readonly IAppInstallation _installation;
    private readonly IAppLifetimeService _lifetime;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<AppUpdater> _logger;
    private bool _restartAfterInstall;
    private bool _isInstallStarted;

    public AppUpdater(IUpdateService updates, IAppInstallation installation, IAppLifetimeService lifetime, ISettingsService settingsService, ILogger<AppUpdater> logger)
    {
        _updates = updates;
        _installation = installation;
        _lifetime = lifetime;
        _settingsService = settingsService;
        _logger = logger;
    }

    public bool CanInstallUpdates => _installation.CanInstallUpdates;
    public string? ReadyVersion => _installation.PreparedVersion;

    public async Task<bool> PrepareAsync(AppRelease release, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);
        if (release.Version == ReadyVersion)
            return true;

        if (FindInstallableAsset(release) is not { } asset || _installation.UpdateDownloadPath is not { } downloadPath)
            return false;

        try
        {
            await _updates.DownloadAsync(asset, downloadPath, cancellationToken);
            await _installation.PrepareUpdateAsync(downloadPath, release.Version, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            throw new UpdateException(ex.Message, ex);
        }
        finally
        {
            DeleteDownload(downloadPath);
        }

        _logger.LogInformation("Update {Version} is ready to install", release.Version);
        return true;
    }

    public void RestartToInstall()
    {
        _restartAfterInstall = true;
        _lifetime.Shutdown();
    }

    public void InstallIfReady()
    {
        if (ReadyVersion is not { } version || _isInstallStarted || !IsInstallWanted)
            return;

        try
        {
            _installation.InstallPreparedUpdate(_restartAfterInstall);
            _isInstallStarted = true;
            _logger.LogInformation("Installing update {Version} after exit, restart={Restart}", version, _restartAfterInstall);
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or InvalidOperationException)
        {
            _logger.LogError(ex, "The installer of update {Version} could not be started", version);
        }
    }

    private bool IsInstallWanted => _restartAfterInstall || _settingsService.Current.Update.InstallAutomatically;

    /// <summary>The file this copy updates itself from, if the release has it with a checksum to check the download against.</summary>
    private ReleaseAsset? FindInstallableAsset(AppRelease release)
        => _installation.UpdateAssetName is { } name
            ? release.Assets.FirstOrDefault(asset => asset.Sha256 is not null && string.Equals(asset.Name, name, StringComparison.OrdinalIgnoreCase))
            : null;

    private void DeleteDownload(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "The update download {Path} could not be deleted", path);
        }
    }
}
