using System.IO.Compression;
using System.Text;

using Cubiomes_Viewer.Service.UpdateServ;

namespace Cubiomes_Viewer.Tests.Service;

/// <summary>The portable zip of a release turned into the full package Velopack installs updates from.</summary>
public sealed class PortablePackageConverterTests : IDisposable
{
    private const string PackageId = "CubiomesViewer";
    private const string Manifest = "<package><metadata><id>CubiomesViewer</id><version>5.3.0</version></metadata></package>";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cubiomes-viewer-tests", Guid.NewGuid().ToString("N"));

    public PortablePackageConverterTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Convert_PortableZip_PutsTheAppTheUpdaterAndTheLauncherWhereThePackageHasThem()
    {
        var portable = CreatePortableZip(
            ("current/sq.version", Manifest),
            ("current/Cubiomes_Viewer.Desktop.exe", "app"),
            ("current/Assets/icon.png", "icon"),
            ("Update.exe", "updater"),
            ("Cubiomes Viewer.exe", "launcher"),
            (".portable", string.Empty));

        var package = Convert(portable);

        Assert.Equal(new Dictionary<string, string>
        {
            ["CubiomesViewer.nuspec"] = Manifest,
            ["lib/app/sq.version"] = Manifest,
            ["lib/app/Cubiomes_Viewer.Desktop.exe"] = "app",
            ["lib/app/Assets/icon.png"] = "icon",
            ["lib/app/Squirrel.exe"] = "updater",
            ["lib/app/Cubiomes Viewer_ExecutionStub.exe"] = "launcher",
        }, ReadEntries(package));
    }

    [Fact]
    public void Convert_ZipWithoutTheAppsManifest_IsRefused()
    {
        var portable = CreatePortableZip(("current/Cubiomes_Viewer.Desktop.exe", "app"));

        Assert.Throws<InvalidDataException>(() => Convert(portable));
    }

    [Fact]
    public void Convert_PathLeadingOutOfThePackage_IsRefused()
    {
        var portable = CreatePortableZip(("current/sq.version", Manifest), ("current/../../evil.exe", "evil"));

        Assert.Throws<InvalidDataException>(() => Convert(portable));
    }

    private string Convert(string portable)
    {
        var package = Path.Combine(_directory, "package.nupkg");
        PortablePackageConverter.ConvertToFullPackage(portable, package, PackageId, TestContext.Current.CancellationToken);
        return package;
    }

    private string CreatePortableZip(params (string Path, string Content)[] entries)
    {
        var path = Path.Combine(_directory, "portable.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryPath, content) in entries)
        {
            using var stream = zip.CreateEntry(entryPath).Open();
            stream.Write(Encoding.UTF8.GetBytes(content));
        }

        return path;
    }

    private static Dictionary<string, string> ReadEntries(string package)
    {
        using var zip = ZipFile.OpenRead(package);
        return zip.Entries.ToDictionary(entry => entry.FullName, entry =>
        {
            using var reader = new StreamReader(entry.Open());
            return reader.ReadToEnd();
        });
    }
}
