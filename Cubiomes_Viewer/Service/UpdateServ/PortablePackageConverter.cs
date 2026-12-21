using System.IO.Compression;

namespace Cubiomes_Viewer.Service.UpdateServ;

/// <summary>
/// Rebuilds Velopack's full update package from the portable zip of the same release, which holds the same files in
/// another layout: the app's folder <c>current/</c> becomes <c>lib/app/</c>, its <c>sq.version</c> manifest the
/// package's <c>.nuspec</c>, <c>Update.exe</c> the package's <c>Squirrel.exe</c>, and each launcher beside it a stub.
/// </summary>
public static class PortablePackageConverter
{
    private const char ZipSeparator = '/';
    private const string PortableContentFolder = "current/";
    private const string PortableManifestPath = PortableContentFolder + "sq.version";
    private const string PortableUpdaterName = "Update.exe";
    private const string PackageContentFolder = "lib/app/";
    private const string PackageUpdaterPath = PackageContentFolder + "Squirrel.exe";
    private const string PackageStubSuffix = "_ExecutionStub.exe";
    private const string ManifestExtension = ".nuspec";
    private const string ExecutableExtension = ".exe";
    private const string ParentFolderSegment = "..";

    /// <exception cref="InvalidDataException">The file is not a portable app package, or a path in it leads outside the package.</exception>
    public static void ConvertToFullPackage(string portableZipPath, string fullPackagePath, string packageId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(portableZipPath);
        ArgumentException.ThrowIfNullOrEmpty(fullPackagePath);
        ArgumentException.ThrowIfNullOrEmpty(packageId);

        using var portable = ZipFile.OpenRead(portableZipPath);
        var manifest = portable.GetEntry(PortableManifestPath)
            ?? throw new InvalidDataException($"The release file is not a portable app package: it has no {PortableManifestPath}.");

        using var packageFile = File.Create(fullPackagePath);
        using var package = new ZipArchive(packageFile, ZipArchiveMode.Create);
        CopyEntry(manifest, package, packageId + ManifestExtension);
        foreach (var entry in portable.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (GetPackagePath(entry.FullName) is { } packagePath)
                CopyEntry(entry, package, packagePath);
        }
    }

    private static string? GetPackagePath(string portablePath)
    {
        var path = portablePath.Replace('\\', ZipSeparator);
        if (path.EndsWith(ZipSeparator))
            return null;

        EnsureStaysInsidePackage(path);
        if (path.StartsWith(PortableContentFolder, StringComparison.OrdinalIgnoreCase))
            return PackageContentFolder + path[PortableContentFolder.Length..];

        if (path.Contains(ZipSeparator) || !path.EndsWith(ExecutableExtension, StringComparison.OrdinalIgnoreCase))
            return null;

        return path.Equals(PortableUpdaterName, StringComparison.OrdinalIgnoreCase)
            ? PackageUpdaterPath
            : PackageContentFolder + Path.GetFileNameWithoutExtension(path) + PackageStubSuffix;
    }

    private static void EnsureStaysInsidePackage(string path)
    {
        if (Path.IsPathRooted(path) || path.Split(ZipSeparator).Contains(ParentFolderSegment, StringComparer.Ordinal))
            throw new InvalidDataException($"The release file contains an unsafe path: {path}");
    }

    private static void CopyEntry(ZipArchiveEntry source, ZipArchive package, string packagePath)
    {
        var entry = package.CreateEntry(packagePath, CompressionLevel.Optimal);
        entry.LastWriteTime = source.LastWriteTime;
        using var input = source.Open();
        using var output = entry.Open();
        input.CopyTo(output);
    }
}
