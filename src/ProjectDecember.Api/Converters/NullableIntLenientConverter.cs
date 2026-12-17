using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProjectDecember.Api.Converters;

// === このファイルについて ===
// System.Text.Jsonは、JSONの値が空文字列("")のとき、既定ではint?型への変換に失敗し
// 400エラー（JSON value could not be converted to System.Nullable`1[System.Int32]）になる。
// プロフィール画面の数値入力欄（最寄駅までの時間、扶養家族数）は、未入力のまま保存すると
// JS側の実装次第では空文字列がそのまま送られてしまう可能性があり、その場合に原因不明の
// 保存失敗が起きていた（2026-12-17、ユーザー報告により発覚）。
// このコンバーターを適用したプロパティでは、JSON側が空文字列や空白のみの文字列でも
// null として扱い、数値の文字列（"10"等）が来た場合はintとしてパースする
// （クライアント側のバグの有無に関わらずサーバー側で安全に受け止めるための防御策）。
/// <summary>
/// JSON側が空文字列/文字列化された数値でも許容する、int?（Nullable&lt;int&gt;）用のJsonConverter。
/// </summary>
public class NullableIntLenientConverter : JsonConverter<int?>
{
    public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            var stringValue = reader.GetString();
            if (string.IsNullOrWhiteSpace(stringValue))
            {
                return null;
            }

            return int.TryParse(stringValue, out var parsed) ? parsed : null;
        }

        return reader.GetInt32();
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteNumberValue(value.Value);
        }
    }
}
