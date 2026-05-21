#nullable disable
global using FormerlySerializedAs = Newtonsoft.Json.JsonPropertyAttribute;
global using SerializeField = Newtonsoft.Json.JsonRequiredAttribute;

namespace UnityEngine
{
    public static class Addressables
    {
        public static string ResolveInternalId(string id) => id;

        public static void LogErrorFormat(string format, params object[] args) =>
            Debug.LogError(string.Format(format, args));
    }
    public static class Debug
    {
        public static void LogException(object ex)
        {
        }
        public static void LogError(object ex)
        {
        }
    }
}
