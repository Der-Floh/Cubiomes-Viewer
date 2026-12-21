namespace Cubiomes_Viewer.Service.UpdateServ;

/// <summary>A copy of the app that its setup did not install, such as a portable copy, which cannot update itself.</summary>
public sealed class StandaloneAppInstallation : IAppInstallation
{
    private const string NotInstalledMessage = "This copy of the app was not installed with its setup, so it cannot update itself.";

    public bool CanInstallUpdates => false;
    public string? UpdateAssetName => null;
    public string? UpdateDownloadPath => null;
    public string? PreparedVersion => null;

    public Task PrepareUpdateAsync(string releaseFilePath, string version, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(NotInstalledMessage);

    public void InstallPreparedUpdate(bool restart) => throw new NotSupportedException(NotInstalledMessage);
}
