using Cubiomes_Viewer.Service.UpdateServ;

namespace Cubiomes_Viewer.Tests;

/// <summary>A copy installed with the Windows setup, or one that cannot update itself, which records what it was asked to prepare and install.</summary>
internal sealed class FakeAppInstallation : IAppInstallation
{
    public const string AssetName = "CubiomesViewer-win-x64-Portable.zip";

    private readonly string _downloadPath;

    public FakeAppInstallation()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cubiomes-viewer-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        _downloadPath = Path.Combine(directory, AssetName + ".partial");
    }

    public bool CanInstallUpdates { get; init; } = true;
    public string? UpdateAssetName => CanInstallUpdates ? AssetName : null;
    public string? UpdateDownloadPath => CanInstallUpdates ? _downloadPath : null;
    public string? PreparedVersion { get; private set; }

    /// <summary>Why the next preparation fails, or <see langword="null"/> when it succeeds.</summary>
    public string? PreparationFailure { get; init; }

    /// <summary>The versions prepared, with whether the downloaded file was there to prepare them from.</summary>
    public List<(string Version, bool HadFile)> Prepared { get; } = [];

    /// <summary>Whether each install that was started restarts the app afterwards.</summary>
    public List<bool> Installs { get; } = [];

    public Task PrepareUpdateAsync(string releaseFilePath, string version, CancellationToken cancellationToken = default)
    {
        Prepared.Add((version, File.Exists(releaseFilePath)));
        if (PreparationFailure is { } failure)
            throw new InvalidDataException(failure);

        PreparedVersion = version;
        return Task.CompletedTask;
    }

    public void InstallPreparedUpdate(bool restart) => Installs.Add(restart);
}
