namespace HBR_Tools.Addressables.Inferences;

public interface ICatalogPayloadDecoder
{
    object Decode(byte[] payload);
}
