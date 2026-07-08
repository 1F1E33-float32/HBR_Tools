namespace HBR_Tools.LuaExtractor.Interfaces;

public interface ILuaAssetDecryptor
{
    byte[] DecryptToBytes(string cipherText);
}