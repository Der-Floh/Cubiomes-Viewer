using Cubiomes_Viewer.Data;

namespace Cubiomes_Viewer.Service.UpdateServ;

/// <summary>Downloads a newer release into a copy of the app that can install it, and installs it when the app closes.</summary>
public interface IAppUpdater
{
    /// <summary>Whether this copy can download and install newer releases by itself, as a copy installed with the Windows setup can.</summary>
    bool CanInstallUpdates { get; }

    /// <summary>The version that is downloaded and waits to be installed, or <see langword="null"/>.</summary>
    string? ReadyVersion { get; }

    /// <summary>Downloads the release and readies it to install when the app closes.</summary>
    /// <returns><see langword="false"/> when the release has no file this copy can install from, such as one without a checksum.</returns>
    /// <exception cref="UpdateException">The release could not be downloaded or readied.</exception>
    Task<bool> PrepareAsync(AppRelease release, CancellationToken cancellationToken = default);

    /// <summary>Closes the app so that the ready update installs, and starts the new version after it.</summary>
    void RestartToInstall();

    /// <summary>
    /// Starts the installer of a ready update, which waits for the app to exit; called as the app exits. With automatic
    /// installs turned off, only Restart now installs it.
    /// </summary>
    void InstallIfReady();
}
