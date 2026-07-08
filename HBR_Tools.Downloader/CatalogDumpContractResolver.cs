using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

using System.Reflection;

namespace HBR_Tools.Downloader;

internal sealed class CatalogDumpContractResolver : DefaultContractResolver
{
    protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization)
    {
        List<JsonProperty> properties = new();

        foreach (FieldInfo field in GetSerializableFields(type))
        {
            JsonProperty property = CreateProperty(field, memberSerialization);
            property.Readable = true;
            property.Writable = false;
            property.Required = Required.Default;
            property.NullValueHandling = NullValueHandling.Include;
            properties.Add(property);
        }

        return properties.Count > 0 ? properties : base.CreateProperties(type, memberSerialization);
    }

    private static IEnumerable<FieldInfo> GetSerializableFields(Type type)
    {
        const BindingFlags bindingFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        for (Type? current = type; current is not null && current != typeof(object); current = current.BaseType)
        {
            foreach (FieldInfo field in current.GetFields(bindingFlags))
            {
                if (field.IsStatic || field.IsDefined(typeof(NonSerializedAttribute), inherit: true))
                {
                    continue;
                }

                if (field.Name.Contains("k__BackingField", StringComparison.Ordinal))
                {
                    continue;
                }

                yield return field;
            }
        }
    }
}