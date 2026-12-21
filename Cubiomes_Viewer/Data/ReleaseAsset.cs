namespace Cubiomes_Viewer.Data;

/// <summary>A file of a release, as GitHub lists it.</summary>
public sealed record ReleaseAsset
{
    public required string Name { get; init; }

    public required Uri DownloadUrl { get; init; }

    /// <summary>The size of the file in bytes.</summary>
    public required long Size { get; init; }

    /// <summary>The SHA-256 checksum GitHub lists for the file, in hexadecimal, or <see langword="null"/> when it lists none.</summary>
    public string? Sha256 { get; init; }
}
