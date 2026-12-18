using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RapidDraft.Core.Serialization;

/// <summary>RectangleF 序列化为 [left, top, width, height] 数组。</summary>
public sealed class RectangleFConverter : JsonConverter<RectangleF>
{
    public override RectangleF Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("RectangleF 应为 [left,top,width,height] 数组。");
        }
        reader.Read();
        float l = reader.GetSingle();
        reader.Read();
        float t = reader.GetSingle();
        reader.Read();
        float w = reader.GetSingle();
        reader.Read();
        float h = reader.GetSingle();
        reader.Read();
        if (!float.IsFinite(l + w) || !float.IsFinite(t + h)) throw new JsonException("矩形坐标超出范围。");
        return new RectangleF(l, t, w, h);
    }

    public override void Write(Utf8JsonWriter writer, RectangleF value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Left);
        writer.WriteNumberValue(value.Top);
        writer.WriteNumberValue(value.Width);
        writer.WriteNumberValue(value.Height);
        writer.WriteEndArray();
    }
}
