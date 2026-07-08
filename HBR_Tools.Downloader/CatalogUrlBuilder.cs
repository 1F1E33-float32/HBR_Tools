using HBR_Tools.Downloader.Models;

namespace HBR_Tools.Downloader;

public static class CatalogUrlBuilder
{
    public static MCatalogUrls Build(MCatalogRequestOptions options)
    {
        string baseUrl = GetCdnBaseUrl(options.Region).TrimEnd('/');
        string path = $"{options.AssetVersion}/{options.Platform}/catalog_{options.AssetHash}";
        return new MCatalogUrls(
            new Uri($"{baseUrl}/{path}.hash"),
            new Uri($"{baseUrl}/{path}.json"));
    }

    private static string GetCdnBaseUrl(string region)
    {
        return region.ToUpperInvariant() switch
        {
            "AP" => "https://heaven-burns-red-assets-ap.akamaized.net/prod/assets",
            "KR" => "https://heaven-burns-red-assets-kr.akamaized.net/prod/assets",
            _ => "https://heaven-burns-red-assets.akamaized.net/prod/assets"
        };
    }
}