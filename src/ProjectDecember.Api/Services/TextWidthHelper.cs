namespace ProjectDecember.Api.Services;

/// <summary>
/// 文字列の「見た目上の表示幅」を計算する静的ヘルパー。
/// 全角文字（ひらがな・カタカナ・漢字・全角記号など）を2、半角文字（英数字・半角カナなど）を1として
/// 計算することで、「全角だけなら〇文字、半角を混ぜればもっと多く入力できる」という直感的な文字数制限を
/// 実現する（2026-12-16、タイトルの文字数制限・詳細の折り返し幅をこの基準に統一する際にユーザー指示で導入）。
/// 判定基準はUnicodeの East Asian Width 特性のうち Wide/Fullwidth に該当する範囲を全角（幅2）、
/// それ以外（Narrow/Halfwidth/Ambiguous/Neutral）を半角（幅1）として簡略化したもの。
/// </summary>
public static class TextWidthHelper
{
    /// <summary>文字列全体の表示幅（全角=2, 半角=1の合計）を計算する。</summary>
    public static int GetDisplayWidth(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var width = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var codePoint = (int)text[i];

            // サロゲートペア（絵文字等、UTF-16では2要素で1文字を表す）の場合は結合してコードポイントを求める。
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                codePoint = char.ConvertToUtf32(text[i], text[i + 1]);
                i++;
            }

            width += IsWide(codePoint) ? 2 : 1;
        }

        return width;
    }

    /// <summary>
    /// 指定したコードポイントが、Unicode East Asian Width特性のWide/Fullwidth（全角として表示される）
    /// に該当するかどうかを判定する。主要な範囲のみの簡略版（CJK統合漢字・ひらがな・カタカナ・
    /// 全角英数記号・ハングル等）であり、Unicode公式のEastAsianWidth.txtの完全な網羅ではない。
    /// </summary>
    private static bool IsWide(int codePoint)
    {
        return (codePoint >= 0x1100 && codePoint <= 0x115F) // ハングル字母
            || codePoint == 0x2329 || codePoint == 0x232A
            || (codePoint >= 0x2E80 && codePoint <= 0xA4CF && codePoint != 0x303F) // CJK部首・ひらがな・カタカナ・漢字 等
            || (codePoint >= 0xAC00 && codePoint <= 0xD7A3) // ハングル音節
            || (codePoint >= 0xF900 && codePoint <= 0xFAFF) // CJK互換漢字
            || (codePoint >= 0xFE30 && codePoint <= 0xFE6F) // CJK互換形
            || (codePoint >= 0xFF00 && codePoint <= 0xFF60) // 全角英数字・全角記号（半角カナは含まない）
            || (codePoint >= 0xFFE0 && codePoint <= 0xFFE6) // 全角通貨記号等
            || (codePoint >= 0x20000 && codePoint <= 0x3FFFD); // CJK拡張漢字等
    }
}
