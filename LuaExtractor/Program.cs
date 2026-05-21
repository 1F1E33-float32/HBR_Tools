namespace HBR_Tools.LuaExtractor;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("usage: Lua <input-bundle-directory> <output-directory>");
            return 1;
        }

        LuaAssetExtractor extractor = new(new LuaAssetDecryptor(), new LocalizeAssetDecoder());
        var result = extractor.Extract(args[0], args[1]);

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
}