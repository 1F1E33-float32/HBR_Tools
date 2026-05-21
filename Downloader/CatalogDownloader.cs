using HBR_Tools.Addressables;
using HBR_Tools.Addressables.Catalog;
using HBR_Tools.Addressables.Inferences;
using HBR_Tools.Addressables.Models;
using HBR_Tools.Downloader.Inferences;
using HBR_Tools.Downloader.Models;

namespace HBR_Tools.Downloader;

public sealed class CatalogDownloader : ICatalogDownloader
{
    private readonly HttpClient _httpClient;

    public CatalogDownloader(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<MCatalogUpdateResult> UpdateCatalogAsync(MCatalogRequestOptions options, CancellationToken cancellationToken = default)
    {
        ValidateOptions(options);

        MCatalogUrls urls = CatalogUrlBuilder.Build(options);
        Directory.CreateDirectory(options.OutputDirectory);

        string hashPath = Path.Combine(options.OutputDirectory, $"catalog_{options.AssetHash}.hash");
        string catalogPath = Path.Combine(options.OutputDirectory, $"catalog_{options.AssetHash}.json");
        MContentCatalogData? localCatalog = null;
        object? localRawCatalog = null;
        if (File.Exists(catalogPath))
        {
            byte[] localPayload = await File.ReadAllBytesAsync(catalogPath, cancellationToken).ConfigureAwait(false);
            (localCatalog, localRawCatalog) = ParseCatalog(localPayload, options);
        }

        string remoteHash = (await GetStringAsync(urls.HashUrl, options.Headers, cancellationToken).ConfigureAwait(false)).Trim();
        string? localHash = File.Exists(hashPath)
            ? (await File.ReadAllTextAsync(hashPath, cancellationToken).ConfigureAwait(false)).Trim()
            : null;

        bool shouldUpdate = !StringComparer.Ordinal.Equals(remoteHash, localHash) || !File.Exists(catalogPath);
        if (!shouldUpdate)
        {
            return new MCatalogUpdateResult
            {
                Urls = urls,
                RemoteHash = remoteHash,
                LocalHash = localHash,
                Updated = false,
                HashPath = hashPath,
                CatalogPath = catalogPath,
                Catalog = localCatalog,
                LocalCatalog = localCatalog,
                RawCatalog = localRawCatalog,
                LocalRawCatalog = localRawCatalog
            };
        }

        byte[] payload = await DownloadCatalogWithProgressAsync(urls.JsonUrl, options.Headers, catalogPath, cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(hashPath, remoteHash, cancellationToken).ConfigureAwait(false);

        return new MCatalogUpdateResult
        {
            Urls = urls,
            RemoteHash = remoteHash,
            LocalHash = localHash,
            Updated = true,
            HashPath = hashPath,
            CatalogPath = catalogPath,
            Catalog = ParseCatalog(payload, options, out object rawCatalog),
            LocalCatalog = localCatalog,
            RawCatalog = rawCatalog,
            LocalRawCatalog = localRawCatalog
        };
    }

    private static MContentCatalogData ParseCatalog(byte[] payload, MCatalogRequestOptions options, out object rawCatalog)
    {
        (MContentCatalogData catalog, rawCatalog) = ParseCatalog(payload, options);
        return catalog;
    }

    private static (MContentCatalogData Catalog, object RawCatalog) ParseCatalog(byte[] payload, MCatalogRequestOptions options)
    {
        ICatalogPayloadDecoder? decoder = null;
        if (!string.IsNullOrWhiteSpace(options.AesKeyHex) && !string.IsNullOrWhiteSpace(options.AesIvHex))
        {
            decoder = new EncryptedObjectProviderCatalogDecoder(
                EncryptedObjectProviderKeys.FromHex(options.AesKeyHex),
                EncryptedObjectProviderKeys.FromHex(options.AesIvHex));
        }
        else if (AddressablesCatalogParser.GetCatalogFileType(payload) == MCatalogFileType.Encrypted)
        {
            decoder = new HbrEncryptedCatalogDecoder();
        }

        AddressablesCatalogParser parser = new(decoder);
        object rawCatalog = parser.DecodePayload(payload);
        return (parser.ParseDecoded(rawCatalog), rawCatalog);
    }

    private async Task<string> GetStringAsync(Uri uri, Dictionary<string, string> headers, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = CreateRequest(uri, headers);
        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<byte[]> DownloadCatalogWithProgressAsync(
        Uri uri,
        Dictionary<string, string> headers,
        string outputPath,
        CancellationToken cancellationToken)
    {
        string tempPath = outputPath + ".tmp";
        DeleteIfExists(tempPath);

        using HttpRequestMessage request = CreateRequest(uri, headers);
        using HttpResponseMessage response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long totalBytes = response.Content.Headers.ContentLength ?? -1;
        long downloadedBytes = 0;
        using CancellationTokenSource progressCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task progressTask = ReportProgressAsync("catalog", totalBytes, () => Interlocked.Read(ref downloadedBytes), progressCancellation.Token);

        try
        {
            await using (Stream remote = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (FileStream local = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[1024 * 128];
                while (true)
                {
                    int read = await remote.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }

                    await local.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    Interlocked.Add(ref downloadedBytes, read);
                }
            }
        }
        catch
        {
            DeleteIfExists(tempPath);
            throw;
        }
        finally
        {
            progressCancellation.Cancel();
            await progressTask.ConfigureAwait(false);
            Console.WriteLine();
        }

        byte[] payload = await File.ReadAllBytesAsync(tempPath, cancellationToken).ConfigureAwait(false);
        File.Move(tempPath, outputPath, true);
        return payload;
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

    private static async Task ReportProgressAsync(string label, long totalBytes, Func<long> getDownloadedBytes, CancellationToken cancellationToken)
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

            string totalText = totalBytes >= 0 ? $"{ToMiB(totalBytes):F2} MiB" : "unknown";
            Console.Write($"\r{label}: {ToMiB(currentBytes):F2} MiB / {totalText}, {ToMiB(speedBytes):F2} MiB/s");
        }
    }

    private static double ToMiB(double bytes)
    {
        return bytes / 1024D / 1024D;
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static void ValidateOptions(MCatalogRequestOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.AssetVersion))
        {
            throw new ArgumentException("AssetVersion is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.AssetHash))
        {
            throw new ArgumentException("AssetHash is required.", nameof(options));
        }
    }
}
