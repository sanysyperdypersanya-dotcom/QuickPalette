using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickPalette.Core.Settings;

/// <summary>Serializes Glass as "Glass" and accepts the legacy "Apple" name when reading old settings.</summary>
public sealed class VisualStyleJsonConverter : JsonConverter<VisualStyle>
{
    public override VisualStyle Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var value = reader.GetString();
            if (string.Equals(value, nameof(VisualStyle.Glass), StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "Apple", StringComparison.OrdinalIgnoreCase))
            {
                return VisualStyle.Glass;
            }

            if (string.Equals(value, nameof(VisualStyle.Standard), StringComparison.OrdinalIgnoreCase))
            {
                return VisualStyle.Standard;
            }
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number))
        {
            return (VisualStyle)number;
        }

        throw new JsonException("Unknown visual style.");
    }

    public override void Write(Utf8JsonWriter writer, VisualStyle value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value == VisualStyle.Glass ? nameof(VisualStyle.Glass) : nameof(VisualStyle.Standard));
}
