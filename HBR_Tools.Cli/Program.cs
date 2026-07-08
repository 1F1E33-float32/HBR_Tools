using HBR_Tools.Downloader;
using HBR_Tools.Downloader.Models;
using HBR_Tools.LuaExtractor;
using HBR_Tools.LuaParser;
using HBR_Tools.LuaParser.Models;

using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

using System.Text.Encodings.Web;
using System.Text.Json;

namespace HBR_Tools.Cli;

internal static class Program
{
    private const string DefaultLuaParserInputPath = @"D:\Project\Game\_JP\Heaven Burns Red\DL\EX\Assets\Lua";
    private const string DefaultLuaParserOutputPath = @"D:\Project\Game\_JP\Heaven Burns Red\DL\lua_dialogues.json";

    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintUsage();
            return 0;
        }

        string moduleName = args[0];
        string[] moduleArgs = args.Skip(1).ToArray();

        CommandLineOptions options;
        try
        {
            options = CommandLineOptions.Parse(moduleArgs);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            PrintModuleUsage(moduleName);
            return 1;
        }

        if (options.ShowHelp)
        {
            PrintModuleUsage(moduleName);
            return 0;
        }

        return moduleName.ToLowerInvariant() switch
        {
            "downloader" or "download" => await RunDownloaderAsync(options.Values, options.Arguments).ConfigureAwait(false),
            "lua-extractor" or "extract-lua" or "extractor" => RunLuaExtractor(options.Values, options.Arguments),
            "lua-parser" or "parse-lua" or "parser" => await RunLuaParserAsync(options.Values, options.Arguments).ConfigureAwait(false),
            _ => PrintUnknownModule(moduleName)
        };
    }

    private static async Task<int> RunDownloaderAsync(
        IReadOnlyDictionary<string, string> options,
        IReadOnlyList<string> arguments)
    {
        string? resourceDirectoryOption = GetOption(options, "resource-dir") ?? GetOption(options, "output") ?? arguments.ElementAtOrDefault(0);
        if (resourceDirectoryOption is null || arguments.Count > 2)
        {
            PrintDownloaderUsage();
            return 1;
        }

        string resourceDirectory = Path.GetFullPath(resourceDirectoryOption);
        MCatalogRequestOptions catalogOptions = CreateCatalogOptions(resourceDirectory);
        MResourceUpdateOptions resourceOptions = new()
        {
            ResourceDirectory = resourceDirectory,
            ResourcePathFilterPattern = GetOption(options, "filter")
                                        ?? arguments.ElementAtOrDefault(1)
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

        return resourceResult.Failures.Count == 0 ? 0 : 2;
    }

    private static int RunLuaExtractor(IReadOnlyDictionary<string, string> options, IReadOnlyList<string> arguments)
    {
        string? inputPath = GetOption(options, "input") ?? arguments.ElementAtOrDefault(0);
        string? outputPath = GetOption(options, "output") ?? arguments.ElementAtOrDefault(1);
        if (inputPath is null || outputPath is null || arguments.Count > 2)
        {
            PrintLuaExtractorUsage();
            return 1;
        }

        LuaAssetExtractor extractor = new(new LuaAssetDecryptor(), new LocalizeAssetDecoder());
        var result = extractor.Extract(inputPath, outputPath);

        Console.WriteLine($"bundle-total: {result.BundleCount}");
        Console.WriteLine($"lua-total: {result.LuaAssetCount}");
        Console.WriteLine($"lua-extracted: {result.ExtractedCount}");
        Console.WriteLine($"lua-decrypted: {result.DecryptedCount}");
        Console.WriteLine($"lua-localize-total: {result.LocalizeAssetCount}");
        Console.WriteLine($"lua-localize-decoded: {result.LocalizeDecodedCount}");
        Console.WriteLine($"lua-raw: {result.RawCount}");
        Console.WriteLine($"lua-skipped-non-textasset: {result.SkippedNonTextAssetCount}");
        Console.WriteLine($"lua-failed: {result.FailedCount}");

        foreach (var failure in result.Failures.Take(20))
        {
            string target = failure.ContainerPath == null
                ? failure.BundlePath
                : $"{failure.BundlePath}::{failure.ContainerPath}";
            Console.WriteLine($"lua-failure: {target} => {failure.Error}");
        }

        return result.FailedCount == 0 ? 0 : 2;
    }

    private static async Task<int> RunLuaParserAsync(
        IReadOnlyDictionary<string, string> options,
        IReadOnlyList<string> arguments)
    {
        if (arguments.Count > 2)
        {
            PrintLuaParserUsage();
            return 1;
        }

        var inputPath = GetOption(options, "input") ?? arguments.ElementAtOrDefault(0) ?? DefaultLuaParserInputPath;
        var outputPath = GetOption(options, "output") ?? arguments.ElementAtOrDefault(1) ?? DefaultLuaParserOutputPath;

        if (!Directory.Exists(inputPath) && !File.Exists(inputPath))
        {
            Console.Error.WriteLine($"input-not-found: {inputPath}");
            return 1;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);

        var analyzer = new LuaStaticDialogueAnalyzer();
        var result = analyzer.Analyze(inputPath);

        await File.WriteAllTextAsync(outputPath, System.Text.Json.JsonSerializer.Serialize(result.Dialogues, CreateJsonOptions()));
        WriteLuaParserSummary(inputPath, outputPath, result);

        return result.Failures.Count == 0 ? 0 : 2;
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
        Newtonsoft.Json.JsonSerializer serializer = Newtonsoft.Json.JsonSerializer.Create(new JsonSerializerSettings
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

    private static JsonSerializerOptions CreateJsonOptions()
    {
        return new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    }

    private static void WriteLuaParserSummary(string inputPath, string outputPath, MLuaDialogueAnalysisResult result)
    {
        Console.WriteLine($"lua-input: {Path.GetFullPath(inputPath)}");
        Console.WriteLine($"lua-files: {result.FileCount}");
        Console.WriteLine($"dialogues: {result.Dialogues.Count}");
        Console.WriteLine($"unresolved: {result.Dialogues.Count(x => x.HasUnresolved)}");
        Console.WriteLine($"failed-files: {result.Failures.Count}");
        Console.WriteLine($"output: {Path.GetFullPath(outputPath)}");

        foreach (var failure in result.Failures.Take(20))
        {
            Console.WriteLine($"failure: {failure.File} => {failure.Message}");
        }
    }

    private static int PrintUnknownModule(string moduleName)
    {
        Console.Error.WriteLine($"unknown-module: {moduleName}");
        PrintUsage();
        return 1;
    }

    private static void PrintModuleUsage(string moduleName)
    {
        switch (moduleName.ToLowerInvariant())
        {
            case "downloader":
            case "download":
                PrintDownloaderUsage();
                break;
            case "lua-extractor":
            case "extract-lua":
            case "extractor":
                PrintLuaExtractorUsage();
                break;
            case "lua-parser":
            case "parse-lua":
            case "parser":
                PrintLuaParserUsage();
                break;
            default:
                PrintUsage();
                break;
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("usage:");
        Console.WriteLine("  HBR_Tools.Cli <mod> [module-options]");
        Console.WriteLine();
        Console.WriteLine("mods:");
        Console.WriteLine("  downloader     Download Addressables catalog and resource bundles");
        Console.WriteLine("  lua-extractor  Extract and decrypt Lua assets from bundles");
        Console.WriteLine("  lua-parser     Analyze Lua dialogue data");
        Console.WriteLine();
        Console.WriteLine("module help:");
        Console.WriteLine("  HBR_Tools.Cli <mod> --help");
    }

    private static void PrintDownloaderUsage()
    {
        Console.WriteLine("usage:");
        Console.WriteLine("  HBR_Tools.Cli downloader --resource-dir <directory> [--filter <resource-path-regex>]");
        Console.WriteLine("  HBR_Tools.Cli downloader <resource-root-directory> [resource-path-regex]");
    }

    private static void PrintLuaExtractorUsage()
    {
        Console.WriteLine("usage:");
        Console.WriteLine("  HBR_Tools.Cli lua-extractor --input <bundle-directory> --output <directory>");
        Console.WriteLine("  HBR_Tools.Cli lua-extractor <input-bundle-directory> <output-directory>");
    }

    private static void PrintLuaParserUsage()
    {
        Console.WriteLine("usage:");
        Console.WriteLine("  HBR_Tools.Cli lua-parser --input <lua-file-or-directory> --output <json-file>");
        Console.WriteLine("  HBR_Tools.Cli lua-parser [input-path] [output-path]");
    }

    private static string? GetOption(IReadOnlyDictionary<string, string> options, string name)
    {
        return options.TryGetValue(name, out string? value) ? value : null;
    }
}
