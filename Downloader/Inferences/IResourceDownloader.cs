using HBR_Tools.Downloader.Models;

namespace HBR_Tools.Downloader.Inferences;

public interface IResourceDownloader
{
    Task<MResourceUpdateResult> UpdateResourcesAsync(
        MCatalogUpdateResult catalogResult,
        MCatalogRequestOptions catalogOptions,
        MResourceUpdateOptions resourceOptions,
        CancellationToken cancellationToken = default);
}
