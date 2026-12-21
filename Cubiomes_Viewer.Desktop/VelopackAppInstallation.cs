using System.Runtime.Versioning;

using Cubiomes_Viewer.Service.UpdateServ;

using Microsoft.Extensions.Logging;

using Velopack;
using Velopack.Locators;
using Velopack.NuGet;

namespace Cubiomes_Viewer.Desktop;

/// <summary>
/// A copy installed with the Windows setup, which updates itself from the portable zip of a newer release: the zip is
/// rebuilt into Velopack's full package and handed to Velopack's updater once the app exits. A portable copy only
/// points newer releases out.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class VelopackAppInstallation : IAppInstallation
{
    private const string PortablePackageSuffix = "-Portable.zip";
    private const string FullPackageSuffix = "-full.nupkg";
    private const string PackageExtension = ".nupkg";
    private const string PartialExtension = ".partial";

    private readonly IVelopackLocator _locator;
    private readonly ILogger<VelopackAppInstallation> _logger;
    private readonly UpdateLocation? _updateLocation;
    private VelopackAsset? _preparedPackage;

    public VelopackAppInstallation(IVelopackLocator locator, ILogger<VelopackAppInstallation> logger)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(logger);
        if (locator.CurrentlyInstalledVersion is null)
            throw new ArgumentException("This copy of the app was not installed by Velopack.", nameof(locator));

        _locator = locator;
        _logger = logger;
        _updateLocation = FindUpdateLocation(locator);
    }

    public bool CanInstallUpdates => _updateLocation is not null;
    public string? UpdateAssetName => _updateLocation is { } location ? GetAssetName(location) : null;
    public string? UpdateDownloadPath => _updateLocation is { } location ? Path.Combine(location.PackagesDir, GetAssetName(location) + PartialExtension) : null;
    public string? PreparedVersion => _preparedPackage?.Version.ToString();

    public async Task PrepareUpdateAsync(string releaseFilePath, string version, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(releaseFilePath);
        ArgumentException.ThrowIfNullOrEmpty(version);
        var location = _updateLocation ?? throw new InvalidOperationException("This copy of the app cannot install updates by itself.");

        _preparedPackage = await Task.Run(() => PreparePackage(location, releaseFilePath, version, cancellationToken), cancellationToken);
    }

    public void InstallPreparedUpdate(bool restart)
    {
        var package = _preparedPackage ?? throw new InvalidOperationException("No update has been downloaded yet.");
        UpdateExe.Apply(_locator, package, silent: !restart, _locator.Process.GetCurrentProcessId(), restart);
    }

    private VelopackAsset PreparePackage(UpdateLocation location, string releaseFilePath, string version, CancellationToken cancellationToken)
    {
        var packagePath = Path.Combine(location.PackagesDir, $"{location.AppId}-{version}{FullPackageSuffix}");
        var partialPath = packagePath + PartialExtension;
        try
        {
            PortablePackageConverter.ConvertToFullPackage(releaseFilePath, partialPath, location.AppId, cancellationToken);
            var package = new ZipPackage(partialPath, loadUpdateExe: true);
            EnsureMatchesThisApp(package, location, version);
            File.Move(partialPath, packagePath, overwrite: true);
            ReplaceUpdateExe(package.UpdateExeBytes, location.UpdateExePath);
        }
        finally
        {
            DeleteFile(partialPath);
        }

        DeletePackagesExcept(location.PackagesDir, packagePath);
        _logger.LogInformation("Prepared update package {Package}", packagePath);
        return VelopackAsset.FromNupkgNoChecksum(packagePath);
    }

    private static void EnsureMatchesThisApp(PackageManifest package, UpdateLocation location, string version)
    {
        if (!string.Equals(package.Id, location.AppId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The release file contains the app '{package.Id}' instead of '{location.AppId}'.");

        if (!string.Equals(package.Channel, location.Channel, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The release file is built for {package.Channel} instead of {location.Channel}.");

        if (package.Version?.ToString() != version)
            throw new InvalidDataException($"The release file contains version {package.Version} instead of {version}.");
    }

    /// <summary>Puts the updater of the new release in place of the installed one, which applies the update with it.</summary>
    private void ReplaceUpdateExe(byte[]? updateExe, string updateExePath)
    {
        if (updateExe is null)
        {
            _logger.LogWarning("The update package has no Update.exe; the installed one applies it");
            return;
        }

        var partialPath = updateExePath + PartialExtension;
        try
        {
            File.WriteAllBytes(partialPath, updateExe);
            File.Move(partialPath, updateExePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "{UpdateExe} could not be replaced; the installed one applies the update", updateExePath);
            DeleteFile(partialPath);
        }
    }

    private void DeletePackagesExcept(string packagesDir, string packageToKeep)
    {
        foreach (var path in Directory.GetFiles(packagesDir).Where(path => IsLeftoverPackage(path, packageToKeep)))
            DeleteFile(path);
    }

    private static bool IsLeftoverPackage(string path, string packageToKeep)
        => !string.Equals(path, packageToKeep, StringComparison.OrdinalIgnoreCase)
            && (path.EndsWith(PackageExtension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(PartialExtension, StringComparison.OrdinalIgnoreCase));

    private void DeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "{Path} could not be deleted", path);
        }
    }

    private static UpdateLocation? FindUpdateLocation(IVelopackLocator locator)
        => locator is { IsPortable: false, AppId: { } appId, Channel: { } channel, RootAppDir: not null, PackagesDir: { } packagesDir, UpdateExePath: { } updateExePath }
            ? new UpdateLocation(appId, channel, packagesDir, updateExePath)
            : null;

    private static string GetAssetName(UpdateLocation location) => $"{location.AppId}-{location.Channel}{PortablePackageSuffix}";

    private sealed record UpdateLocation(string AppId, string Channel, string PackagesDir, string UpdateExePath);
}
