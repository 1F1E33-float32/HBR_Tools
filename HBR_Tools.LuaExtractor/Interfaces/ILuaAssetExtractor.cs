using HBR_Tools.LuaExtractor.Models;

namespace HBR_Tools.LuaExtractor.Interfaces;

public interface ILuaAssetExtractor
{
    MLuaExtractionResult Extract(string inputDirectory, string outputDirectory);
}