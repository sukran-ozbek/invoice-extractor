using System.Text.Json;
using System.Text.Json.Serialization;

namespace LedgerLens.Api;

public static class Json
{
    /// <summary>The API's JSON settings: camelCase, enums as camelCase strings.</summary>
    public static readonly JsonSerializerOptions Options = Configure(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    public static JsonSerializerOptions Configure(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        return options;
    }
}
