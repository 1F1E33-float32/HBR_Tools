using HBR_Tools.Cli;
using HBR_Tools.Downloader.Models;

using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace HBR_Tools.Downloader;

internal static class Program
{
    private static async Task Main(string[] args)
    {
        CommandLineOptions options;
        try
        {
            options = CommandLineOptions.Parse(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            PrintUsage();
            return;
        }

        if (options.ShowHelp)
        {
            PrintUsage();
            return;
        }

        string? resourceDirectoryOption = options.Get("resource-dir") ?? options.Get("output") ?? options.Arguments.ElementAtOrDefault(0);
        if (resourceDirectoryOption is null || options.Arguments.Count > 2)
        {
            PrintUsage();
            return;
        }

        string resourceDirectory = Path.GetFullPath(resourceDirectoryOption);
        MCatalogRequestOptions catalogOptions = CreateCatalogOptions(resourceDirectory);
        MResourceUpdateOptions resourceOptions = new()
        {
            ResourceDirectory = resourceDirectory,
            ResourcePathFilterPattern = options.Get("filter")
                                        ?? options.Arguments.ElementAtOrDefault(1)
                                        ?? MResourceUpdateOptions.DefaultResourcePathFilterPattern
        };

        using HttpClient httpClient = new();
        CatalogDownloader catalogDownloader = new(httpClient);
        MCatalogUpdateResult catalogResult = await catalogDownloader.UpdateCatalogAsync(catalogOptions).ConfigureAwait(false);

        Console.WriteLine($"catalog-hash: {catalogResult.RemoteHash}");
        Console.WriteLine($"catalog-updated: {catalogResult.Updated}");
        Console.WriteLine($"catalog-path: {catalogResult.CatalogPath}");
        string catalogDumpPath = await DumpCatalogAsync(catalogResult, catalogOptions).ConfigureAwait(false);
        Console.WriteLine($"catalog-dump: {catalogDumpPath}");

        ResourceDownloader resourceDownloader = new(httpClient);
        MResourceUpdateResult resourceResult = await resourceDownloader
            .UpdateResourcesAsync(catalogResult, catalogOptions, resourceOptions)
            .ConfigureAwait(false);

        Console.WriteLine($"resource-dir: {resourceResult.ResourceDirectory}");
        Console.WriteLine($"resource-filter: {resourceOptions.ResourcePathFilterPattern}");
        Console.WriteLine($"resource-total: {resourceResult.TotalBundles}");
        Console.WriteLine($"resource-up-to-date: {resourceResult.UpToDate.Count}");
        Console.WriteLine($"resource-planned-downloads: {resourceResult.PlannedDownloads.Count}");
        Console.WriteLine($"resource-downloaded: {resourceResult.Downloaded.Count}");
        Console.WriteLine($"resource-deleted: {resourceResult.DeletedPaths.Count}");
        Console.WriteLine($"resource-failed: {resourceResult.Failures.Count}");
        Console.WriteLine($"resource-bytes-required: {resourceResult.BytesRequired}");
        Console.WriteLine($"resource-bytes-downloaded: {resourceResult.BytesDownloaded}");

        foreach (MResourceDownloadFailure failure in resourceResult.Failures.Take(20))
        {
            Console.WriteLine($"resource-failure: {failure.Item.RemoteUrl} => {failure.Error}");
        }
    }

    private static async Task<string> DumpCatalogAsync(
        MCatalogUpdateResult catalogResult,
        MCatalogRequestOptions catalogOptions)
    {
        if (catalogResult.RawCatalog is null)
        {
            throw new InvalidOperationException("Catalog is required before dumping.");
        }

        string dumpPath = Path.Combine(catalogOptions.OutputDirectory, "catalog_dump.json");
        JsonSerializer serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            ContractResolver = new CatalogDumpContractResolver { NamingStrategy = new DefaultNamingStrategy() },
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore
        });
        await using FileStream fileStream = new(dumpPath, FileMode.Create, FileAccess.Write, FileShare.Read);
        await using StreamWriter streamWriter = new(fileStream);
        using JsonTextWriter jsonWriter = new(streamWriter);
        serializer.Serialize(jsonWriter, catalogResult.RawCatalog);
        await jsonWriter.FlushAsync().ConfigureAwait(false);
        return dumpPath;
    }

    private static MCatalogRequestOptions CreateCatalogOptions(string resourceDirectory)
    {
        MCatalogRequestOptions options = new()
        {
            AssetVersion = CatalogDefaults.AssetVersion,
            AssetHash = CatalogDefaults.CatalogHash,
            Region = CatalogDefaults.Region,
            Platform = CatalogDefaults.Platform,
            OutputDirectory = Path.Combine(resourceDirectory, ".catalog")
        };

        AddHeader(options, "x-client-version", CatalogDefaults.AssetVersion);
        AddHeader(options, "x-platform", options.Platform.ToLowerInvariant());
        AddHeader(options, "x-os-type", options.Platform);
        AddHeader(options, "x-device", PlatformToDevice(options.Platform));
        AddHeader(options, "x-region", RegionToServerCode(options.Region));
        AddHeader(options, "x-language", "zhTW");
        AddHeader(options, "x-currency", "HKD");
        AddHeader(options, "x-ad-id", "00000000-0000-0000-0000-000000000000");
        AddHeader(options, "x-asset-version", CatalogDefaults.AssetVersion);
        AddHeader(options, "x-asset-hash", CatalogDefaults.CatalogHash);

        return options;
    }

    private static void AddHeader(MCatalogRequestOptions options, string key, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            options.Headers[key] = value;
        }
    }

    private static string RegionToServerCode(string region)
    {
        return region.ToUpperInvariant() switch
        {
            "AP" => "2",
            "KR" => "3",
            _ => "1"
        };
    }

    private static string PlatformToDevice(string platform)
    {
        return platform.ToUpperInvariant() switch
        {
            "ANDROID" => "android-native",
            "IOS" => "ios-native",
            "WINDOWS" or "STANDALONEWINDOWS64" => "windows-native",
            _ => platform.ToLowerInvariant()
        };
    }

    private static void PrintUsage()
    {
        Console.WriteLine("usage:");
        Console.WriteLine("  HBR_Tools.Downloader --resource-dir <directory> [--filter <resource-path-regex>]");
        Console.WriteLine("  HBR_Tools.Downloader <resource-root-directory> [resource-path-regex]");
    }
}