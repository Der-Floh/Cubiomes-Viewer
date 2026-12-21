using System.Net;
using System.Security.Cryptography;
using System.Text;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Service.UpdateServ;

using Microsoft.Extensions.Logging.Abstractions;

namespace Cubiomes_Viewer.Tests.Service;

public sealed class GitHubUpdateServiceTests : IDisposable
{
    private const string PortableZip = "CubiomesViewer-win-x64-Portable.zip";
    private const string Download = "portable";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cubiomes-viewer-tests", Guid.NewGuid().ToString("N"));

    public GitHubUpdateServiceTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [InlineData("v5.2.0", "5.1.0", "5.2.0")]
    [InlineData("v10.0.0", "9.9.9", "10.0.0")]
    [InlineData("v5.1.0", "5.1.0-beta.2", "5.1.0")]
    [InlineData("v5.1.0", "5.1.0", null)]
    [InlineData("v5.0.0", "5.1.0", null)]
    public async Task FindNewerRelease_NewestReleaseOnGitHub_IsOnlyFoundWhenItIsNewer(string tag, string running, string? expected)
    {
        using var service = Create(new StubHandler(HttpStatusCode.OK, $$"""{"tag_name":"{{tag}}","html_url":"https://example.com"}"""), running);

        var release = await service.FindNewerReleaseAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, release?.Version);
    }

    [Fact]
    public async Task FindNewerRelease_Found_LinksToThePageOfItsTagOnTheRepository()
    {
        using var service = Create(new StubHandler(HttpStatusCode.OK, """{"tag_name":"v5.2.0","html_url":"https://example.com/elsewhere"}"""), "5.1.0");

        var release = await service.FindNewerReleaseAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new Uri("https://github.com/Der-Floh/Cubiomes-Viewer/releases/tag/v5.2.0"), release?.PageUrl);
    }

    [Fact]
    public async Task FindNewerRelease_AsksGitHubForItsNewestRelease()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"tag_name":"v5.1.0"}""");
        using var service = Create(handler, "5.1.0");

        await service.FindNewerReleaseAsync(TestContext.Current.CancellationToken);

        var request = Assert.IsType<HttpRequestMessage>(handler.Request);
        Assert.Equal(new Uri(Constants.LatestReleaseApiUrl), request.RequestUri);
        Assert.Contains("application/vnd.github+json", request.Headers.Accept.Select(accept => accept.MediaType));
        Assert.Contains(request.Headers.UserAgent, agent => agent.Product is { Name: "CubiomesViewer", Version: "5.1.0" });
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, "not a release")]
    [InlineData(HttpStatusCode.Forbidden, """{"message":"API rate limit exceeded"}""")]
    public async Task FindNewerRelease_AnswerWithoutARelease_IsAnUpdateException(HttpStatusCode status, string body)
    {
        using var service = Create(new StubHandler(status, body), "5.1.0");

        await Assert.ThrowsAsync<UpdateException>(() => service.FindNewerReleaseAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FindNewerRelease_Found_ListsTheFilesOfTheReleaseWithTheirChecksums()
    {
        const string release = $$"""
            {"tag_name":"v5.2.0","assets":[
              {"name":"{{PortableZip}}","browser_download_url":"https://example.com/portable.zip","size":1234,"digest":"sha256:3ee6a1"},
              {"name":"CubiomesViewer.apk","browser_download_url":"https://example.com/app.apk","size":99,"digest":null},
              {"name":"listed without an address","size":5}
            ]}
            """;
        using var service = Create(new StubHandler(HttpStatusCode.OK, release), "5.1.0");

        var found = await service.FindNewerReleaseAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
        [
            new ReleaseAsset { Name = PortableZip, DownloadUrl = new Uri("https://example.com/portable.zip"), Size = 1234, Sha256 = "3ee6a1" },
            new ReleaseAsset { Name = "CubiomesViewer.apk", DownloadUrl = new Uri("https://example.com/app.apk"), Size = 99 },
        ], found?.Assets ?? []);
    }

    [Fact]
    public async Task Download_FileAsListed_IsSavedWhereAsked()
    {
        var handler = new StubHandler(HttpStatusCode.OK, Download);
        using var service = Create(handler, "5.1.0");
        var asset = AssetOf(Download);

        await service.DownloadAsync(asset, DownloadPath, TestContext.Current.CancellationToken);

        Assert.Equal(asset.DownloadUrl, handler.Request?.RequestUri);
        Assert.Equal(Download, await File.ReadAllTextAsync(DownloadPath, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "tampered", "checksum")]
    [InlineData(HttpStatusCode.OK, "port", "incomplete")]
    [InlineData(HttpStatusCode.NotFound, Download, "404")]
    public async Task Download_NotTheFileAsListed_IsAnUpdateException(HttpStatusCode status, string body, string reason)
    {
        using var service = Create(new StubHandler(status, body), "5.1.0");

        var exception = await Assert.ThrowsAsync<UpdateException>(() => service.DownloadAsync(AssetOf(Download), DownloadPath, TestContext.Current.CancellationToken));

        Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FindNewerRelease_OfADevelopmentBuild_IsRefused()
    {
        using var service = Create(new StubHandler(HttpStatusCode.OK, """{"tag_name":"v5.1.0"}"""), AppVersion.Unreleased);

        Assert.False(service.CanCheck);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.FindNewerReleaseAsync(TestContext.Current.CancellationToken));
    }

    private string DownloadPath => Path.Combine(_directory, "packages", PortableZip);

    private static ReleaseAsset AssetOf(string content) => new()
    {
        Name = PortableZip,
        DownloadUrl = new Uri($"https://github.com/Der-Floh/Cubiomes-Viewer/releases/download/v5.2.0/{PortableZip}"),
        Size = Encoding.UTF8.GetByteCount(content),
        Sha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content))),
    };

    private static GitHubUpdateService Create(StubHandler handler, string running)
        => new(new HttpClient(handler), running, NullLogger<GitHubUpdateService>.Instance);

    /// <summary>Answers every request with one status and body, and keeps the last request.</summary>
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
