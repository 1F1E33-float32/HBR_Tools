using HBR_Tools.Downloader.Models;

namespace HBR_Tools.Downloader.Inferences;

public interface ICatalogDownloader
{
    Task<MCatalogUpdateResult> UpdateCatalogAsync(MCatalogRequestOptions options, CancellationToken cancellationToken = default);
}
