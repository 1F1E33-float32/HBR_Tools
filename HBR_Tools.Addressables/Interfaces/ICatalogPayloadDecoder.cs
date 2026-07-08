namespace HBR_Tools.Addressables.Interfaces;

public interface ICatalogPayloadDecoder
{
    object Decode(byte[] payload);
}