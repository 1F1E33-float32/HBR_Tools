using UnityEngine.ResourceManagement.ResourceProviders;

namespace HBR_Tools.Addressables.Models;

public sealed class MAssetBundleRequestOptions
{
    public string Hash { get; set; } = string.Empty;

    public uint Crc { get; set; }

    public string BundleName { get; set; } = string.Empty;

    public long BundleSize { get; set; }

    public bool ClearOtherCachedVersionsWhenLoaded { get; set; }

    internal static MAssetBundleRequestOptions FromUnity(AssetBundleRequestOptions value)
    {
        return new MAssetBundleRequestOptions
        {
            Hash = value.Hash,
            Crc = value.Crc,
            BundleName = value.BundleName,
            BundleSize = value.BundleSize,
            ClearOtherCachedVersionsWhenLoaded = value.ClearOtherCachedVersionsWhenLoaded
        };
    }
}
