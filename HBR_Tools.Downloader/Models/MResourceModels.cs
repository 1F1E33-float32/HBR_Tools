namespace HBR_Tools.Downloader.Models;

public sealed class MResourceUpdateOptions
{
    public const string DefaultResourcePathFilterPattern = "^(Assets/Contents/Sound|Assets/Lua)";

    public string ResourceDirectory { get; set; } = string.Empty;

    public string? ResourcePathFilterPattern { get; set; } = DefaultResourcePathFilterPattern;

    public int MaxConcurrency { get; set; } = 64;

    public int RetryCount { get; set; } = 5;

    public bool DeleteUnusedBundles { get; set; } = true;
}

public sealed class MResourceUpdateResult
{
    public string ResourceDirectory { get; init; } = string.Empty;

    public int TotalBundles { get; init; }

    public long BytesRequired { get; set; }

    public long BytesDownloaded { get; set; }

    public List<MAssetDownloadItem> UpToDate { get; } = new();

    public List<MAssetDownloadItem> Downloaded { get; } = new();

    public List<string> DeletedPaths { get; } = new();

    public List<MResourceDownloadFailure> Failures { get; } = new();

    public bool Succeeded => Failures.Count == 0;

    public List<MAssetDownloadItem> PlannedDownloads { get; } = new();
}

public sealed class MAssetDownloadItem
{
    public string BundleName { get; set; } = string.Empty;

    public string Hash { get; set; } = string.Empty;

    public uint Crc { get; set; }

    public long BundleSize { get; set; }

    public bool ClearOtherCachedVersionsWhenLoaded { get; set; }

    public string InternalId { get; set; } = string.Empty;

    public Uri RemoteUrl { get; set; } = null!;

    public string LocalPath { get; set; } = string.Empty;
}

public sealed class MResourceDownloadFailure
{
    public MAssetDownloadItem Item { get; init; } = null!;

    public string Error { get; init; } = string.Empty;
}