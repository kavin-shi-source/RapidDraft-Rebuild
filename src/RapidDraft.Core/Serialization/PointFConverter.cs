using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RapidDraft.Core.Serialization;

/// <summary>PointF 序列化为 [x, y] 数组。</summary>
public sealed class PointFConverter : JsonConverter<PointF>
{
    public override PointF Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("PointF 应为 [x,y] 数组。");
        }
        reader.Read();
        float x = reader.GetSingle();
        reader.Read();
        float y = reader.GetSingle();
        reader.Read();
        if (!float.IsFinite(x) || !float.IsFinite(y)) throw new JsonException("点坐标超出范围。");
        return new PointF(x, y);
    }

    public override void Write(Utf8JsonWriter writer, PointF value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }
}
