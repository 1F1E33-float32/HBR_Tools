using HBR_Tools.Addressables.Models;
using HBR_Tools.Downloader.Inferences;
using HBR_Tools.Downloader.Models;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace HBR_Tools.Downloader;

public sealed class ResourceDownloader : IResourceDownloader
{
    private readonly HttpClient _httpClient;

    public ResourceDownloader(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public static List<MAssetDownloadItem> BuildDownloadItems(
        MCatalogUpdateResult catalogResult,
        MCatalogRequestOptions catalogOptions,
        MResourceUpdateOptions resourceOptions)
    {
        if (catalogResult.Catalog is null)
        {
            throw new ArgumentException("CatalogResult.Catalog is required.", nameof(catalogResult));
        }

        Uri resourceBaseUri = GetResourceBaseUri(catalogResult, catalogOptions);
        Uri cdnAssetsRootUri = GetCdnAssetsRootUri(catalogResult, catalogOptions);
        return BuildDownloadItems(catalogResult.Catalog, resourceBaseUri, cdnAssetsRootUri, resourceOptions);
    }

    public async Task<MResourceUpdateResult> UpdateResourcesAsync(
        MCatalogUpdateResult catalogResult,
        MCatalogRequestOptions catalogOptions,
        MResourceUpdateOptions resourceOptions,
        CancellationToken cancellationToken = default)
    {
        if (catalogResult.Catalog is null)
        {
            throw new ArgumentException("CatalogResult.Catalog is required.", nameof(catalogResult));
        }

        ValidateOptions(resourceOptions);

        Directory.CreateDirectory(resourceOptions.ResourceDirectory);
        DeleteStaleTempFiles(resourceOptions.ResourceDirectory);
        Uri resourceBaseUri = GetResourceBaseUri(catalogResult, catalogOptions);
        Uri cdnAssetsRootUri = GetCdnAssetsRootUri(catalogResult, catalogOptions);
        List<MAssetDownloadItem> items = BuildDownloadItems(catalogResult, catalogOptions, resourceOptions);

        MResourceUpdateResult result = new()
        {
            ResourceDirectory = resourceOptions.ResourceDirectory,
            TotalBundles = items.Count
        };

        List<MAssetDownloadItem> missingOrInvalid = new();
        foreach (MAssetDownloadItem item in items)
        {
            if (IsLocalBundleSizeValid(item))
            {
                result.UpToDate.Add(item);
            }
            else
            {
                missingOrInvalid.Add(item);
                result.BytesRequired += Math.Max(0, item.BundleSize);
            }
        }

        result.PlannedDownloads.AddRange(missingOrInvalid);

        if (missingOrInvalid.Count > 0)
        {
            await DownloadBundlesAsync(missingOrInvalid, catalogOptions, resourceOptions, result, cancellationToken).ConfigureAwait(false);
        }

        if (resourceOptions.DeleteUnusedBundles && result.Failures.Count == 0 && !HasResourcePathFilter(resourceOptions))
        {
            DeleteUnusedBundles(catalogResult, resourceBaseUri, cdnAssetsRootUri, resourceOptions, items, result);
        }

        return result;
    }

    private async Task DownloadBundlesAsync(
        IReadOnlyCollection<MAssetDownloadItem> items,
        MCatalogRequestOptions catalogOptions,
        MResourceUpdateOptions resourceOptions,
        MResourceUpdateResult result,
        CancellationToken cancellationToken)
    {
        using SemaphoreSlim semaphore = new(Math.Max(1, resourceOptions.MaxConcurrency));
        ConcurrentBag<MAssetDownloadItem> downloaded = new();
        ConcurrentBag<MResourceDownloadFailure> failures = new();
        long bytesDownloaded = 0;
        using CancellationTokenSource progressCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task progressTask = ReportProgressAsync(result.BytesRequired, () => Interlocked.Read(ref bytesDownloaded), progressCancellation.Token);
        bool progressStarted = items.Count > 0;

        IEnumerable<Task> tasks = items.Select(async item =>
        {
            await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await DownloadBundleWithRetryAsync(item, catalogOptions, resourceOptions.RetryCount, bytes => Interlocked.Add(ref bytesDownloaded, bytes), cancellationToken).ConfigureAwait(false);
                downloaded.Add(item);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failures.Add(new MResourceDownloadFailure
                {
                    Item = item,
                    Error = ex.Message
                });
            }
            finally
            {
                semaphore.Release();
            }
        });

        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        finally
        {
            progressCancellation.Cancel();
            await progressTask.ConfigureAwait(false);
            if (progressStarted)
            {
                Console.WriteLine();
            }
        }

        result.BytesDownloaded = Interlocked.Read(ref bytesDownloaded);
        result.Downloaded.AddRange(downloaded.OrderBy(static item => item.LocalPath, StringComparer.Ordinal));
        result.Failures.AddRange(failures.OrderBy(static item => item.Item.LocalPath, StringComparer.Ordinal));
    }

    private async Task DownloadBundleWithRetryAsync(
        MAssetDownloadItem item,
        MCatalogRequestOptions catalogOptions,
        int retryCount,
        Action<long> reportBytes,
        CancellationToken cancellationToken)
    {
        int attempts = Math.Max(1, retryCount);
        Exception? lastException = null;
        for (int attempt = 1; attempt <= attempts; attempt++)
        {
            long attemptBytes = 0;
            try
            {
                await DownloadBundleAsync(
                    item,
                    catalogOptions.Headers,
                    bytes =>
                    {
                        attemptBytes += bytes;
                        reportBytes(bytes);
                    },
                    cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attemptBytes > 0)
                {
                    reportBytes(-attemptBytes);
                }

                lastException = ex;
            }
        }

        throw new IOException($"Failed to download '{item.RemoteUrl}' after {attempts} attempt(s).", lastException);
    }

    private async Task DownloadBundleAsync(
        MAssetDownloadItem item,
        Dictionary<string, string> headers,
        Action<long> reportBytes,
        CancellationToken cancellationToken)
    {
        string directory = Path.GetDirectoryName(item.LocalPath) ?? throw new InvalidDataException($"Invalid local path '{item.LocalPath}'.");
        Directory.CreateDirectory(directory);
        string tempPath = item.LocalPath + ".tmp";

        try
        {
            DeleteIfExists(tempPath);

            using HttpRequestMessage request = CreateRequest(item.RemoteUrl, headers);
            using HttpResponseMessage response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            await using (Stream remote = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (FileStream local = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await CopyToAsync(remote, local, reportBytes, cancellationToken).ConfigureAwait(false);
            }

            FileInfo file = new(tempPath);
            if (item.BundleSize > 0 && file.Length != item.BundleSize)
            {
                throw new InvalidDataException($"Downloaded size mismatch for '{item.LocalPath}'. Expected {item.BundleSize}, got {file.Length}.");
            }

            File.Move(tempPath, item.LocalPath, true);
        }
        catch
        {
            DeleteIfExists(tempPath);
            throw;
        }
    }

    private static List<MAssetDownloadItem> BuildDownloadItems(
        MContentCatalogData catalog,
        Uri resourceBaseUri,
        Uri cdnAssetsRootUri,
        MResourceUpdateOptions resourceOptions)
    {
        Dictionary<string, MAssetDownloadItem> items = new(StringComparer.OrdinalIgnoreCase);
        Regex? resourcePathFilter = CreateResourcePathFilter(resourceOptions);
        IEnumerable<MResourceLocation> sourceLocations = resourcePathFilter is null
            ? catalog.AllLocations()
            : GetFilteredBundleLocations(catalog, resourcePathFilter);

        foreach (MResourceLocation location in sourceLocations)
        {
            if (location.Data is not MAssetBundleRequestOptions options)
            {
                continue;
            }

            if (IsRuntimePathBundle(location))
            {
                continue;
            }

            string hash = GetBundleHash(location, options);
            if (string.IsNullOrWhiteSpace(hash))
            {
                continue;
            }

            Uri remoteUrl = ResolveRemoteUrl(resourceBaseUri, cdnAssetsRootUri, location.InternalId, hash);
            string localPath = Path.Combine(resourceOptions.ResourceDirectory, $"{hash}.bundle");
            string key = Path.GetFullPath(localPath);
            if (items.ContainsKey(key))
            {
                continue;
            }

            items[key] = new MAssetDownloadItem
            {
                BundleName = string.IsNullOrWhiteSpace(options.BundleName) ? hash : options.BundleName,
                Hash = hash,
                Crc = options.Crc,
                BundleSize = options.BundleSize,
                ClearOtherCachedVersionsWhenLoaded = options.ClearOtherCachedVersionsWhenLoaded,
                InternalId = location.InternalId,
                RemoteUrl = remoteUrl,
                LocalPath = localPath
            };
        }

        return items.Values.OrderBy(static item => item.Hash, StringComparer.Ordinal).ToList();
    }

    private static IEnumerable<MResourceLocation> GetFilteredBundleLocations(MContentCatalogData catalog, Regex resourcePathFilter)
    {
        HashSet<MResourceLocation> seen = new();

        foreach ((object key, List<MResourceLocation> locations) in catalog.Resources)
        {
            string? resourcePath = key.ToString();
            if (string.IsNullOrEmpty(resourcePath) || !resourcePathFilter.IsMatch(resourcePath))
            {
                continue;
            }

            foreach (MResourceLocation location in locations)
            {
                foreach (MResourceLocation dependency in EnumerateDependencies(location))
                {
                    if (dependency.Data is MAssetBundleRequestOptions && seen.Add(dependency))
                    {
                        yield return dependency;
                    }
                }

                if (location.Data is MAssetBundleRequestOptions && seen.Add(location))
                {
                    yield return location;
                }
            }
        }
    }

    private static IEnumerable<MResourceLocation> EnumerateDependencies(MResourceLocation location)
    {
        if (location.Dependencies is null)
        {
            yield break;
        }

        foreach (MResourceLocation dependency in location.Dependencies)
        {
            yield return dependency;

            foreach (MResourceLocation child in EnumerateDependencies(dependency))
            {
                yield return child;
            }
        }
    }

    private static Uri GetResourceBaseUri(MCatalogUpdateResult catalogResult, MCatalogRequestOptions catalogOptions)
    {
        Uri catalogUri = catalogResult.Urls.JsonUrl;
        string prefix = $"catalog_{catalogOptions.AssetHash}.json";
        string value = catalogUri.AbsoluteUri;
        if (value.EndsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(value[..^prefix.Length]);
        }

        return new Uri(catalogUri, ".");
    }

    private static Uri GetCdnAssetsRootUri(MCatalogUpdateResult catalogResult, MCatalogRequestOptions catalogOptions)
    {
        Uri catalogUri = catalogResult.Urls.JsonUrl;
        string suffix = $"{catalogOptions.AssetVersion}/{catalogOptions.Platform}/catalog_{catalogOptions.AssetHash}.json";
        string value = catalogUri.AbsoluteUri;
        if (value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(value[..^suffix.Length]);
        }

        return GetResourceBaseUri(catalogResult, catalogOptions);
    }

    private static Uri ResolveRemoteUrl(Uri resourceBaseUri, Uri cdnAssetsRootUri, string internalId, string hash)
    {
        if (!string.IsNullOrWhiteSpace(internalId) && Uri.TryCreate(internalId, UriKind.Absolute, out Uri? absolute))
        {
            if (absolute.Host.Equals("assets", StringComparison.OrdinalIgnoreCase))
            {
                return ResolveAssetsPlaceholderUrl(cdnAssetsRootUri, absolute.AbsolutePath, absolute.Query);
            }

            return absolute;
        }

        string assetsMarker = "/assets/";
        int assetsIndex = internalId.IndexOf(assetsMarker, StringComparison.OrdinalIgnoreCase);
        if (assetsIndex >= 0)
        {
            return ResolveAssetsPlaceholderUrl(cdnAssetsRootUri, internalId[(assetsIndex + assetsMarker.Length)..], string.Empty);
        }

        if (!string.IsNullOrWhiteSpace(internalId) && Uri.TryCreate(resourceBaseUri, internalId, out Uri? relative))
        {
            return relative;
        }

        return new Uri(resourceBaseUri, $"{hash}.bundle");
    }

    private static bool IsRuntimePathBundle(MResourceLocation location)
    {
        return location.InternalId.Contains(
            "{UnityEngine.AddressableAssets.Addressables.RuntimePath}",
            StringComparison.Ordinal);
    }

    private static Uri ResolveAssetsPlaceholderUrl(Uri cdnAssetsRootUri, string path, string query)
    {
        string relativePath = path.TrimStart('/');
        string suffix = string.IsNullOrEmpty(query) ? relativePath : relativePath + query;
        return new Uri(cdnAssetsRootUri, suffix);
    }

    private static string GetBundleHash(MResourceLocation location, MAssetBundleRequestOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.Hash))
        {
            return options.Hash;
        }

        string fileName = Path.GetFileName(location.InternalId);
        return fileName.EndsWith(".bundle", StringComparison.OrdinalIgnoreCase)
            ? fileName[..^".bundle".Length]
            : fileName;
    }

    private static bool IsLocalBundleSizeValid(MAssetDownloadItem item)
    {
        if (!File.Exists(item.LocalPath))
        {
            return false;
        }

        FileInfo file = new(item.LocalPath);
        if (item.BundleSize > 0 && file.Length != item.BundleSize)
        {
            return false;
        }

        return true;
    }

    private static void DeleteUnusedBundles(
        MCatalogUpdateResult catalogResult,
        Uri resourceBaseUri,
        Uri cdnAssetsRootUri,
        MResourceUpdateOptions resourceOptions,
        IReadOnlyCollection<MAssetDownloadItem> currentItems,
        MResourceUpdateResult result)
    {
        HashSet<string> keepPaths = currentItems
            .Select(static item => Path.GetFullPath(item.LocalPath))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string> deletedPaths = new(StringComparer.OrdinalIgnoreCase);

        if (catalogResult.LocalCatalog is not null && !ReferenceEquals(catalogResult.LocalCatalog, catalogResult.Catalog))
        {
            foreach (MAssetDownloadItem oldItem in BuildDownloadItems(catalogResult.LocalCatalog, resourceBaseUri, cdnAssetsRootUri, resourceOptions))
            {
                DeleteIfUnused(oldItem.LocalPath, keepPaths, deletedPaths, resourceOptions, result);
            }
        }

        foreach (string path in Directory.EnumerateFiles(resourceOptions.ResourceDirectory, "*.bundle", SearchOption.TopDirectoryOnly))
        {
            DeleteIfUnused(path, keepPaths, deletedPaths, resourceOptions, result);
        }
    }

    private static void DeleteIfUnused(
        string path,
        HashSet<string> keepPaths,
        HashSet<string> deletedPaths,
        MResourceUpdateOptions resourceOptions,
        MResourceUpdateResult result)
    {
        string fullPath = Path.GetFullPath(path);
        if (keepPaths.Contains(fullPath) || !deletedPaths.Add(fullPath) || !File.Exists(path))
        {
            return;
        }

        result.DeletedPaths.Add(path);
        File.Delete(path);
    }

    private static HttpRequestMessage CreateRequest(Uri uri, Dictionary<string, string> headers)
    {
        HttpRequestMessage request = new(HttpMethod.Get, uri);
        foreach ((string key, string value) in headers)
        {
            request.Headers.TryAddWithoutValidation(key, value);
        }

        return request;
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static void DeleteStaleTempFiles(string resourceDirectory)
    {
        foreach (string path in Directory.EnumerateFiles(resourceDirectory, "*.bundle.tmp", SearchOption.TopDirectoryOnly))
        {
            DeleteIfExists(path);
        }
    }

    private static async Task CopyToAsync(Stream source, Stream destination, Action<long> reportBytes, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[1024 * 128];
        while (true)
        {
            int read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return;
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            reportBytes(read);
        }
    }

    private static async Task ReportProgressAsync(long totalBytes, Func<long> getDownloadedBytes, CancellationToken cancellationToken)
    {
        long previousBytes = getDownloadedBytes();
        DateTime previousTime = DateTime.UtcNow;

        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ContinueWith(static _ => { }).ConfigureAwait(false);

            long currentBytes = getDownloadedBytes();
            DateTime currentTime = DateTime.UtcNow;
            double seconds = Math.Max(0.001, (currentTime - previousTime).TotalSeconds);
            double speedBytes = (currentBytes - previousBytes) / seconds;
            previousBytes = currentBytes;
            previousTime = currentTime;

            Console.Write($"\rdownload: {ToMiB(currentBytes):F2} MiB / {ToMiB(totalBytes):F2} MiB, {ToMiB(speedBytes):F2} MiB/s");
        }
    }

    private static double ToMiB(double bytes)
    {
        return bytes / 1024D / 1024D;
    }

    private static void ValidateOptions(MResourceUpdateOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ResourceDirectory))
        {
            throw new ArgumentException("ResourceDirectory is required.", nameof(options));
        }

        if (options.MaxConcurrency < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxConcurrency must be at least 1.");
        }

        if (!string.IsNullOrWhiteSpace(options.ResourcePathFilterPattern))
        {
            _ = CreateResourcePathFilter(options);
        }
    }

    private static bool HasResourcePathFilter(MResourceUpdateOptions options)
    {
        return !string.IsNullOrWhiteSpace(options.ResourcePathFilterPattern);
    }

    private static Regex? CreateResourcePathFilter(MResourceUpdateOptions options)
    {
        return string.IsNullOrWhiteSpace(options.ResourcePathFilterPattern)
            ? null
            : new Regex(options.ResourcePathFilterPattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
    }
}
