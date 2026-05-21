using HBR_Tools.LuaExtractor.Models;

namespace HBR_Tools.LuaExtractor.Inferences;

public interface ILuaAssetExtractor
{
    MLuaExtractionResult Extract(string inputDirectory, string outputDirectory);
}
