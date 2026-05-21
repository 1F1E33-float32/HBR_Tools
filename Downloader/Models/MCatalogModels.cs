using HBR_Tools.Addressables.Models;

namespace HBR_Tools.Downloader.Models;

public sealed class MCatalogRequestOptions
{
    public string Region { get; set; } = CatalogDefaults.Region;

    public string AssetVersion { get; set; } = CatalogDefaults.AssetVersion;

    public string AssetHash { get; set; } = CatalogDefaults.CatalogHash;

    public string Platform { get; set; } = CatalogDefaults.Platform;

    public string OutputDirectory { get; set; } = "catalog";

    public string? AesKeyHex { get; set; }

    public string? AesIvHex { get; set; }

    public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>();
}

public sealed class MCatalogUpdateResult
{
    public MCatalogUrls Urls { get; init; } = null!;

    public string RemoteHash { get; init; } = string.Empty;

    public string? LocalHash { get; init; }

    public bool Updated { get; init; }

    public string HashPath { get; init; } = string.Empty;

    public string CatalogPath { get; init; } = string.Empty;

    public MContentCatalogData? Catalog { get; init; }

    public MContentCatalogData? LocalCatalog { get; init; }

    public object? RawCatalog { get; init; }

    public object? LocalRawCatalog { get; init; }
}

public sealed class MCatalogUrls
{
    public MCatalogUrls(Uri hashUrl, Uri jsonUrl)
    {
        HashUrl = hashUrl;
        JsonUrl = jsonUrl;
    }

    public Uri HashUrl { get; }

    public Uri JsonUrl { get; }
}
