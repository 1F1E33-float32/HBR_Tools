using HBR_Tools.Addressables.Inferences;
using HBR_Tools.Addressables.Models;
using System.Buffers.Binary;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;
using System.Text;

namespace HBR_Tools.Addressables;

public sealed class AddressablesCatalogParser
{
    private readonly ICatalogPayloadDecoder? _decoder;

    public AddressablesCatalogParser(ICatalogPayloadDecoder? decoder = null)
    {
        _decoder = decoder;
    }

    public MContentCatalogData Parse(byte[] payload)
    {
        object data = DecodePayload(payload);
        return ParseDecoded(data);
    }

    public object DecodePayload(byte[] payload)
    {
        return _decoder is null ? payload : _decoder.Decode(payload);
    }

    public MContentCatalogData ParseDecoded(object data)
    {
        return data switch
        {
            MContentCatalogData catalog => catalog,
            ContentCatalogData catalog => ConvertCatalog(catalog),
            ResourceLocationMap locator => ConvertLocator(locator),
            byte[] bytes => ParsePlain(bytes),
            string text => ParsePlain(Encoding.UTF8.GetBytes(text)),
            _ => throw new InvalidDataException($"Decoded catalog payload type '{data.GetType().FullName}' is not supported.")
        };
    }

    public MContentCatalogData ParsePlain(byte[] data)
    {
        MCatalogFileType fileType = GetCatalogFileType(data);
        return fileType switch
        {
            MCatalogFileType.Json => throw new NotSupportedException("Plain JSON Addressables catalogs are not handled by the UnityEngine BinaryFormatter path."),
            MCatalogFileType.Binary => throw new NotSupportedException("Binary Addressables catalogs are not handled by the UnityEngine BinaryFormatter path."),
            _ => throw new InvalidDataException("Payload is not a recognized Addressables catalog.")
        };
    }

    public static MCatalogFileType GetCatalogFileType(byte[] data)
    {
        if (data.Length < 4)
        {
            return MCatalogFileType.None;
        }

        int possibleMagic = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(0, 4));
        if (possibleMagic is 0x0de38942 or 0x4289e30d)
        {
            return MCatalogFileType.Binary;
        }

        foreach (byte value in data)
        {
            if (value is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
            {
                continue;
            }

            return value == (byte)'{' ? MCatalogFileType.Json : MCatalogFileType.Encrypted;
        }

        return MCatalogFileType.None;
    }

    internal static MContentCatalogData ConvertCatalog(ContentCatalogData catalog)
    {
        return ConvertLocator(catalog.CreateLocator());
    }

    private static MContentCatalogData ConvertLocator(ResourceLocationMap locator)
    {
        MContentCatalogData result = new()
        {
            LocatorId = locator.LocatorId
        };
        Dictionary<IResourceLocation, MResourceLocation> convertedLocations = new();

        foreach ((object key, IList<IResourceLocation> locations) in locator.Locations)
        {
            List<MResourceLocation> values = new(locations.Count);
            foreach (IResourceLocation location in locations)
            {
                values.Add(ConvertLocation(location, convertedLocations));
            }

            result.MutableResources[key] = values;
        }

        return result;
    }

    private static MResourceLocation ConvertLocation(IResourceLocation location, Dictionary<IResourceLocation, MResourceLocation> cache)
    {
        if (cache.TryGetValue(location, out MResourceLocation? cached))
        {
            return cached;
        }

        MResourceLocation converted = new()
        {
            InternalId = location.InternalId,
            ProviderId = location.ProviderId,
            Data = ConvertLocationData(location.Data),
            DependencyHashCode = location.DependencyHashCode,
            PrimaryKey = location.PrimaryKey,
            Type = new MSerializedType
            {
                AssemblyName = location.ResourceType.Assembly.FullName ?? string.Empty,
                ClassName = location.ResourceType.FullName ?? location.ResourceType.Name
            }
        };
        cache[location] = converted;

        if (location.Dependencies is not null)
        {
            converted.Dependencies = location.Dependencies
                .Select(dependency => ConvertLocation(dependency, cache))
                .ToList();
        }

        return converted;
    }

    private static object? ConvertLocationData(object? data)
    {
        return data is UnityEngine.ResourceManagement.ResourceProviders.AssetBundleRequestOptions options
            ? MAssetBundleRequestOptions.FromUnity(options)
            : data;
    }
}
