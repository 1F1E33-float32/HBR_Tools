using HBR_Tools.Downloader.Models;

namespace HBR_Tools.Downloader.Interfaces;

public interface ICatalogDownloader
{
    Task<MCatalogUpdateResult> UpdateCatalogAsync(MCatalogRequestOptions options, CancellationToken cancellationToken = default);
}