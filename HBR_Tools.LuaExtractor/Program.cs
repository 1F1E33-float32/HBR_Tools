using HBR_Tools.Cli;

namespace HBR_Tools.LuaExtractor;

public static class Program
{
    public static int Main(string[] args)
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
            return 1;
        }

        if (options.ShowHelp)
        {
            PrintUsage();
            return 0;
        }

        string? inputPath = options.Get("input") ?? options.Arguments.ElementAtOrDefault(0);
        string? outputPath = options.Get("output") ?? options.Arguments.ElementAtOrDefault(1);
        if (inputPath is null || outputPath is null || options.Arguments.Count > 2)
        {
            PrintUsage();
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

    private static void PrintUsage()
    {
        Console.WriteLine("usage:");
        Console.WriteLine("  HBR_Tools.LuaExtractor --input <bundle-directory> --output <directory>");
        Console.WriteLine("  HBR_Tools.LuaExtractor <input-bundle-directory> <output-directory>");
    }
}