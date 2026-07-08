using HBR_Tools.LuaExtractor.Models;

namespace HBR_Tools.LuaExtractor.Interfaces;

public interface ILocalizeAssetDecoder
{
    MLocalizeTableList Decode(byte[] cipherBytes);
}