using System.Text.Encodings.Web;
using System.Text.Json;

using HBR_Tools.Cli;
using HBR_Tools.LuaParser.Models;

namespace HBR_Tools.LuaParser;

public static class Program
{
    private const string DefaultInputPath = @"D:\Project\Game\_JP\Heaven Burns Red\DL\EX\Assets\Lua";
    private const string DefaultOutputPath = @"D:\Project\Game\_JP\Heaven Burns Red\DL\lua_dialogues.json";

    public static async Task<int> Main(string[] args)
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

        if (options.Arguments.Count > 2)
        {
            PrintUsage();
            return 1;
        }

        var inputPath = options.Get("input") ?? options.Arguments.ElementAtOrDefault(0) ?? DefaultInputPath;
        var outputPath = options.Get("output") ?? options.Arguments.ElementAtOrDefault(1) ?? DefaultOutputPath;

        if (!Directory.Exists(inputPath) && !File.Exists(inputPath))
        {
            Console.Error.WriteLine($"input-not-found: {inputPath}");
            return 1;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);

        var analyzer = new LuaStaticDialogueAnalyzer();
        var result = analyzer.Analyze(inputPath);

        await File.WriteAllTextAsync(outputPath, JsonSerializer.Serialize(result.Dialogues, CreateJsonOptions()));
        WriteSummary(inputPath, outputPath, result);

        return result.Failures.Count == 0 ? 0 : 2;
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        return new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    }

    private static void WriteSummary(string inputPath, string outputPath, MLuaDialogueAnalysisResult result)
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

    private static void PrintUsage()
    {
        Console.WriteLine("usage:");
        Console.WriteLine("  HBR_Tools.LuaParser --input <lua-file-or-directory> --output <json-file>");
        Console.WriteLine("  HBR_Tools.LuaParser [input-path] [output-path]");
    }
}