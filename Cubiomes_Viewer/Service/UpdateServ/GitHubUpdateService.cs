using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

using Cubiomes_Viewer.Data;

using Microsoft.Extensions.Logging;

namespace Cubiomes_Viewer.Service.UpdateServ;

/// <summary>Compares the running version with the newest release on GitHub, for the desktop and Android apps, and downloads its files.</summary>
public sealed class GitHubUpdateService : IUpdateService, IDisposable
{
    private const string UserAgentProduct = "CubiomesViewer";
    private const string GitHubJsonMediaType = "application/vnd.github+json";
    private const string ReleasePagePath = "/releases/tag/";
    private const string Sha256DigestPrefix = "sha256:";
    private const char TagPrefix = 'v';

    private static readonly TimeSpan _releaseTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _downloadTimeout = TimeSpan.FromMinutes(10);

    private readonly HttpClient _http;
    private readonly ILogger<GitHubUpdateService> _logger;

    public GitHubUpdateService(ILogger<GitHubUpdateService> logger) : this(new HttpClient(), AppVersion.Current, logger)
    {
    }

    internal GitHubUpdateService(HttpClient http, string currentVersion, ILogger<GitHubUpdateService> logger)
    {
        _http = http;
        _logger = logger;
        CurrentVersion = currentVersion;
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(UserAgentProduct, currentVersion));
    }

    public string CurrentVersion { get; }
    public bool CanCheck => CurrentVersion != AppVersion.Unreleased;

    public async Task<AppRelease?> FindNewerReleaseAsync(CancellationToken cancellationToken = default)
    {
        if (!CanCheck)
            throw new InvalidOperationException("A development build has no version to compare with the releases.");

        AppRelease newest;
        try
        {
            newest = await ReadNewestReleaseAsync(cancellationToken);
        }
        catch (Exception ex) when (IsUnreachable(ex, cancellationToken))
        {
            throw new UpdateException(ex.Message, ex);
        }

        _logger.LogInformation("Newest release: {Version}", newest.Version);
        return IsNewer(newest.Version, CurrentVersion) ? newest : null;
    }

    public async Task DownloadAsync(ReleaseAsset asset, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentException.ThrowIfNullOrEmpty(destinationPath);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_downloadTimeout);
        _logger.LogInformation("Downloading {Asset}: bytes={Size}", asset.Name, asset.Size);
        try
        {
            using var response = await _http.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destinationPath))!);
            await using (var download = await response.Content.ReadAsStreamAsync(timeout.Token))
            await using (var file = File.Create(destinationPath))
                await download.CopyToAsync(file, timeout.Token);

            await VerifyAsync(asset, destinationPath, timeout.Token);
        }
        catch (Exception ex) when (IsUnreachable(ex, cancellationToken) || ex is InvalidDataException or UnauthorizedAccessException)
        {
            throw new UpdateException(ex.Message, ex);
        }
    }

    public void Dispose() => _http.Dispose();

    private static async Task VerifyAsync(ReleaseAsset asset, string path, CancellationToken cancellationToken)
    {
        var size = new FileInfo(path).Length;
        if (size != asset.Size)
            throw new InvalidDataException($"The download of {asset.Name} is incomplete: {size} of {asset.Size} bytes arrived.");

        if (asset.Sha256 is null)
            return;

        await using var file = File.OpenRead(path);
        var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken));
        if (!string.Equals(hash, asset.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The download of {asset.Name} does not match the checksum GitHub lists for it.");
    }

    private async Task<AppRelease> ReadNewestReleaseAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_releaseTimeout);

        using var request = new HttpRequestMessage(HttpMethod.Get, Constants.LatestReleaseApiUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(GitHubJsonMediaType));
        using var response = await _http.SendAsync(request, timeout.Token);
        response.EnsureSuccessStatusCode();

        await using var content = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var release = await JsonDocument.ParseAsync(content, cancellationToken: timeout.Token);
        return ReadRelease(release.RootElement);
    }

    /// <summary>The version of the release and the address of its page, both from its tag, and its files.</summary>
    private static AppRelease ReadRelease(JsonElement release)
    {
        var tag = release.ValueKind == JsonValueKind.Object && release.TryGetProperty("tag_name", out var name) && name.ValueKind == JsonValueKind.String
            ? name.GetString()!
            : throw new JsonException("The release has no tag_name.");
        return new AppRelease
        {
            Version = tag.TrimStart(TagPrefix),
            PageUrl = new Uri($"{Constants.RepositoryUrl}{ReleasePagePath}{Uri.EscapeDataString(tag)}"),
            Assets = ReadAssets(release),
        };
    }

    /// <summary>The files of the release that name their download; a release without a list of files has none.</summary>
    private static ReleaseAsset[] ReadAssets(JsonElement release)
        => release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array
            ? [.. assets.EnumerateArray().Select(ReadAsset).OfType<ReleaseAsset>()]
            : [];

    private static ReleaseAsset? ReadAsset(JsonElement asset)
        => asset.ValueKind == JsonValueKind.Object
            && GetString(asset, "name") is { } name
            && GetString(asset, "browser_download_url") is { } url
            && Uri.TryCreate(url, UriKind.Absolute, out var downloadUrl)
            && asset.TryGetProperty("size", out var size) && size.TryGetInt64(out var bytes)
                ? new ReleaseAsset { Name = name, DownloadUrl = downloadUrl, Size = bytes, Sha256 = ReadSha256(asset) }
                : null;

    /// <summary>The SHA-256 checksum from the digest GitHub lists for a file, such as "sha256:3ee6…".</summary>
    private static string? ReadSha256(JsonElement asset)
        => GetString(asset, "digest") is { } digest && digest.StartsWith(Sha256DigestPrefix, StringComparison.OrdinalIgnoreCase)
            ? digest[Sha256DigestPrefix.Length..]
            : null;

    private static string? GetString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>Whether <paramref name="candidate"/> is a later version, a release counting as later than its own prereleases.</summary>
    private static bool IsNewer(string candidate, string current)
    {
        if (!TryParseVersion(candidate, out var candidateNumber, out var isCandidatePrerelease)
            || !TryParseVersion(current, out var currentNumber, out var isCurrentPrerelease))
            return false;

        var order = candidateNumber.CompareTo(currentNumber);
        return order > 0 || (order == 0 && isCurrentPrerelease && !isCandidatePrerelease);
    }

    private static bool TryParseVersion(string text, out Version number, out bool isPrerelease)
    {
        var withoutMetadata = text.Split('+')[0];
        var dash = withoutMetadata.IndexOf('-', StringComparison.Ordinal);
        isPrerelease = dash >= 0;
        var parsed = Version.TryParse(isPrerelease ? withoutMetadata[..dash] : withoutMetadata, out var version);
        number = version ?? new Version();
        return parsed;
    }

    /// <summary>Failures of the network or the answer, which a later check may not run into; a timeout counts, a cancellation does not.</summary>
    private static bool IsUnreachable(Exception exception, CancellationToken cancellationToken)
        => exception is HttpRequestException or WebException or IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
