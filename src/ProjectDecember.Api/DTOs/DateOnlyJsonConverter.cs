using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProjectDecember.Api.DTOs;

/// <summary>
/// DateOnly? を "yyyy-MM-dd" 形式の文字列としてJSONに出力するためのコンバーター。
/// 標準のSystem.Text.JsonはDateOnlyのシリアライズ形式が環境依存になりやすいため、
/// 元のPython実装（due_dateが"2026-12-20"のような文字列で返る）と同じ形式に固定する。
/// </summary>
public class DateOnlyJsonConverter : JsonConverter<DateOnly?>
{
    private const string DateFormat = "yyyy-MM-dd";

    public override DateOnly? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        var value = reader.GetString();
        return string.IsNullOrEmpty(value) ? null : DateOnly.ParseExact(value, DateFormat);
    }

    public override void Write(Utf8JsonWriter writer, DateOnly? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value.Value.ToString(DateFormat));
        }
    }
}
