using System.Text.Json;
using System.Text.Json.Serialization;

namespace PartnerIntegrationBff.Infrastructure.Serialization;

/// <summary>The single serializer configuration used for every JSON payload this layer touches.</summary>
public static class JsonDefaults
{
    public static JsonSerializerOptions Web { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}
