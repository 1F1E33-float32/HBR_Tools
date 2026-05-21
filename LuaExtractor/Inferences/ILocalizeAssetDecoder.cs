using HBR_Tools.LuaExtractor.Models;

namespace HBR_Tools.LuaExtractor.Inferences;

public interface ILocalizeAssetDecoder
{
    MLocalizeTableList Decode(byte[] cipherBytes);
}
