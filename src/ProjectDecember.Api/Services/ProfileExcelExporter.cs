using ClosedXML.Excel;
using ProjectDecember.Api.Models;

namespace ProjectDecember.Api.Services;

// === このファイルについて ===
// プロフィール（スキルシート）の内容を、案件提案先企業に送るためのExcelファイル(.xlsx)として
// 出力する処理をまとめたサービス。ProfileController（自分のプロフィール）とAdminController
// （管理者が他ユーザーのプロフィールを見る画面）の両方から呼ばれるため、変換ロジックを
// ここに1箇所にまとめて重複を防いでいる。
//
// 出力項目について: プロフィール画面には「自己PR・希望」タブに本人希望記入欄（勤務形態/通勤時間/
// 業務内容/使用環境/自由記述）があるが、これは自社の管理者が案件マッチングを検討する際の参考情報
// であり、企業に送る資料には含めない（ユーザー指示）。それ以外の項目（自己PRを含む）は、
// 旧来のExcelスキルシートを踏襲してすべて出力する。
//
// レイアウトの決め方について: Claude（このコードを書いたAI）はExcelファイルを画像として
// 目視確認できないため、まずHTML/CSSでレイアウト案を作りユーザーがブラウザで見た目を確認した上で、
// 承認を得た案をこのExcel出力コードに落とし込んでいる（2026-12-21、ユーザーとのやり取りで決定）。
// 基本情報をラベル/値の表、スキルをカテゴリ縦結合の一覧表にする構成はそのHTML案を踏襲したもの。
// 作業経歴は列数が多くA4縦1ページの基本情報シートに同居させると狭くなりすぎるため、別シートに分けている
// （HTML案でも作業経歴だけ2ページ目に分離する方針で合意した）。
public static class ProfileExcelExporter
{
    // 「スキルシート」シートの列数（A〜H列の8列構成）。
    // 基本情報を「ラベル1列＋値1列」のペアで統一し、1行に2ペア(計4列)を2組＝8列で揃えることで、
    // 行によって列の区切り位置がズレて罫線が欠けて見える問題（2026-12-21、見た目確認で発覚）を防ぐ。
    private const int MainSheetColumns = 8;

    /// <summary>
    /// プロフィール1件分をスキルシート形式のExcelブックに変換する。
    /// 「スキルシート」シート（基本情報〜学歴・職歴まで）と「作業経歴」シートの2枚構成。
    /// </summary>
    /// <param name="profile">出力対象のプロフィール（Skills等のナビゲーションプロパティも読み込み済みであること）。</param>
    /// <returns>Excelファイルのバイト列（.xlsx形式）。</returns>
    public static byte[] Export(Profile profile)
    {
        using var workbook = new XLWorkbook();

        var mainSheet = workbook.Worksheets.Add("スキルシート");
        BuildMainSheet(mainSheet, profile);

        var workHistorySheet = workbook.Worksheets.Add("作業経歴");
        BuildWorkHistorySheet(workHistorySheet, profile);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // ---- 「スキルシート」シート（基本情報〜学歴・職歴） ----
    private static void BuildMainSheet(IXLWorksheet sheet, Profile profile)
    {
        // 列幅: ラベル列(1,3,5,7列目)を狭く、値列(2,4,6,8列目)を広くする
        // （HTML案のth{width:90px}相当。ラベル列が広すぎて値のスペースを圧迫しないようにする）。
        for (var col = 1; col <= MainSheetColumns; col++)
        {
            sheet.Column(col).Width = col % 2 == 1 ? 11 : 13;
        }

        var row = 1;
        row = WriteTitle(sheet, row, MainSheetColumns, "スキルシート");
        row = WriteBasicInfo(sheet, row, profile);
        row = WriteSelfPrAndHobbies(sheet, row, profile);
        row = WriteSkills(sheet, row, profile);
        row = WriteCertifications(sheet, row, profile);
        WriteEducationsAndEmployments(sheet, row, profile);

        ApplyPrintSettings(sheet);
    }

    // ---- 「作業経歴」シート ----
    // 「期間／工程／役割／H・W・OS・DB／使用言語,ツール」の5列表。列数が多いため専用シートに分離する。
    private static void BuildWorkHistorySheet(IXLWorksheet sheet, Profile profile)
    {
        sheet.Column(1).Width = 14; // 期間
        sheet.Column(2).Width = 14; // 工程
        sheet.Column(3).Width = 10; // 役割
        sheet.Column(4).Width = 20; // H/W・OS・DB
        sheet.Column(5).Width = 30; // 使用言語・ツール

        var row = 1;
        row = WriteTitle(sheet, row, 5, "作業経歴");

        if (profile.WorkHistories.Count == 0)
        {
            sheet.Cell(row, 1).Value = "登録されている作業経歴はありません";
        }
        else
        {
            var headers = new[] { "期間", "工程", "役割", "H/W・OS・DB", "使用言語・ツール" };
            var spans = new[] { 1, 1, 1, 1, 1 };
            row = WriteTableHeader(sheet, row, headers, spans);

            foreach (var wh in profile.WorkHistories.OrderBy(w => w.PeriodFrom))
            {
                var period = $"{FormatYearMonth(wh.PeriodFrom)}\n〜{FormatYearMonth(wh.PeriodTo)}";
                WriteTableRow(sheet, row, new[] { period, OrDash(wh.Process), OrDash(wh.Role), OrDash(wh.HardwareOsDb), OrDash(wh.LanguagesAndTools) }, spans);
                sheet.Row(row).Height = 36; // 工程・使用環境等は文字量が多いため折り返し前提でやや広めに取る。
                row++;
            }
        }

        ApplyPrintSettings(sheet);
    }

    // 印刷設定: PDF変換後も1ページ幅に収まりやすいよう、A4縦・幅1ページ・余白を標準より狭めにする。
    private static void ApplyPrintSettings(IXLWorksheet sheet)
    {
        sheet.PageSetup.PageOrientation = XLPageOrientation.Portrait;
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.FitToPages(1, 0); // 横は1ページに収める。縦は内容量に応じて複数ページを許可。
        sheet.PageSetup.Margins.Top = 0.5;
        sheet.PageSetup.Margins.Bottom = 0.5;
        sheet.PageSetup.Margins.Left = 0.5;
        sheet.PageSetup.Margins.Right = 0.5;
        sheet.PageSetup.CenterHorizontally = true;
    }

    // シート上部の大見出し（タイトル）を書き込む（罫線は付けない見出しのため、通常のMergeでよい）。
    private static int WriteTitle(IXLWorksheet sheet, int row, int totalColumns, string title)
    {
        var titleCell = sheet.Range(row, 1, row, totalColumns).Merge().FirstCell();
        titleCell.Value = title;
        titleCell.Style.Font.Bold = true;
        titleCell.Style.Font.FontSize = 16;
        titleCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        sheet.Row(row).Height = 24;
        return row + 2;
    }

    // セクション見出し（「基本情報」「スキル」等）を書き込み、次の行番号を返す。
    // HTML案のcaption（濃い緑背景・白文字）に合わせた配色にする。
    private static int WriteSectionHeader(IXLWorksheet sheet, int row, string title)
    {
        var cell = sheet.Range(row, 1, row, MainSheetColumns).Merge().FirstCell();
        cell.Value = title;
        cell.Style.Font.Bold = true;
        cell.Style.Font.FontColor = XLColor.White;
        cell.Style.Fill.BackgroundColor = XLColor.FromArgb(0x2D, 0x6A, 0x4F);
        return row + 1;
    }

    // セル（単一セルの範囲）に4辺とも罫線を引く。
    private static void ApplyGridBorder(IXLCell cell)
    {
        ApplyGridBorder(sheet: cell.Worksheet, cell.Address.RowNumber, cell.Address.ColumnNumber, cell.Address.RowNumber, cell.Address.ColumnNumber);
    }

    // 指定した矩形範囲(firstRow,firstCol)〜(lastRow,lastCol)の「それぞれのセル」に4辺の罫線を引く。
    //
    // 重要: ClosedXMLで複数セルを結合する(Range().Merge())場合、Excelはその結合セルの外枠を
    // 結合範囲の各セルの罫線情報から描画する（結合後の代表セル=FirstCellだけに罫線を設定しても、
    // 結合範囲の2セル目以降には罫線が付かず、右端・下端の線が欠けて見える）。
    // そのため、罫線は必ず「結合する前のRange全体」に対して先にこのメソッドで設定し、
    // その後でMerge()する、という順序を守る必要がある
    // （2026-12-21、実機のスクリーンショットで罫線の欠落が発覚し、ClosedXMLでの検証用に
    // 小さな再現コードを書いて原因を特定した）。
    private static void ApplyGridBorder(IXLWorksheet sheet, int firstRow, int firstCol, int lastRow, int lastCol)
    {
        var range = sheet.Range(firstRow, firstCol, lastRow, lastCol);
        range.Style.Border.TopBorder = XLBorderStyleValues.Thin;
        range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        range.Style.Border.LeftBorder = XLBorderStyleValues.Thin;
        range.Style.Border.RightBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
    }

    // 指定した矩形範囲に罫線を引いたうえで結合し、代表セル(FirstCell)を返す。
    // 単一セル（firstRow==lastRow かつ firstCol==lastCol）の場合はMergeを呼ばない
    // （ClosedXMLで1セルだけのRangeをMergeすると警告になることがあるため）。
    private static IXLCell MergeWithBorder(IXLWorksheet sheet, int firstRow, int firstCol, int lastRow, int lastCol)
    {
        ApplyGridBorder(sheet, firstRow, firstCol, lastRow, lastCol);
        var range = sheet.Range(firstRow, firstCol, lastRow, lastCol);
        return firstRow == lastRow && firstCol == lastCol ? range.FirstCell() : range.Merge().FirstCell();
    }

    // 1行に2ペア並べるときの、1ペア分が占める列数（ラベル1列＋値3列＝4列。これを2つ並べてMainSheetColumns=8列）。
    private const int LabelValuePairColumns = 4;

    // 「ラベル: 値」の1ペアを書き込む（ラベル1列＋値3列）。
    // pairIndex: 0なら1ペア目(A〜D列)、1なら2ペア目(E〜H列)に配置する。
    // 全行で同じ列区切り(1,5列目=ラベル開始)を使うことで、行によって罫線の区切り位置がズレる問題を防ぐ。
    private static void WriteLabelValueRow(IXLWorksheet sheet, int row, int pairIndex, string label, string value)
    {
        var startCol = 1 + pairIndex * LabelValuePairColumns;

        var labelCell = MergeWithBorder(sheet, row, startCol, row, startCol);
        labelCell.Value = label;
        labelCell.Style.Font.Bold = true;
        labelCell.Style.Fill.BackgroundColor = XLColor.FromArgb(0xF0, 0xF3, 0xF0);

        var valueCell = MergeWithBorder(sheet, row, startCol + 1, row, startCol + LabelValuePairColumns - 1);
        valueCell.Value = value;
        valueCell.Style.Alignment.WrapText = true;
    }

    // 1行まるごと「ラベル1列＋値を残り全列」にまたがせる行を書き込む（フリガナ・氏名・現住所等で使用）。
    private static void WriteFullWidthLabelValueRow(IXLWorksheet sheet, int row, string label, string value)
    {
        var labelCell = MergeWithBorder(sheet, row, 1, row, 1);
        labelCell.Value = label;
        labelCell.Style.Font.Bold = true;
        labelCell.Style.Fill.BackgroundColor = XLColor.FromArgb(0xF0, 0xF3, 0xF0);

        var valueCell = MergeWithBorder(sheet, row, 2, row, MainSheetColumns);
        valueCell.Value = value;
        valueCell.Style.Alignment.WrapText = true;
    }

    // 空文字列と区別せず、未入力は"-"として表示する（企業側が見たときに空欄と未入力を区別しやすくするため）。
    private static string OrDash(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value;

    private static string FormatDate(DateOnly? date) => date?.ToString("yyyy/MM/dd") ?? "-";

    private static string FormatYearMonth(DateOnly? date) => date?.ToString("yyyy/MM") ?? "-";

    // ---- 基本情報セクション ----
    // 婚姻・扶養家族数・帰省先も含め、旧来のExcelスキルシートにあった項目をすべて出力する
    // （ユーザー指示により、企業向け資料でもこれらを踏襲する）。
    // HTML案に合わせ、フリガナ・氏名・現住所・帰省先は1行全幅、それ以外は2項目を1行に並べる。
    private static int WriteBasicInfo(IXLWorksheet sheet, int row, Profile profile)
    {
        row = WriteSectionHeader(sheet, row, "基本情報");

        var age = CalculateAge(profile.BirthDate);
        var ageText = age is null ? "" : $"（{age}歳）";

        WriteFullWidthLabelValueRow(sheet, row++, "フリガナ", OrDash(profile.FuriganaName));

        var fullNameRow = row++;
        WriteFullWidthLabelValueRow(sheet, fullNameRow, "氏名", OrDash(profile.FullName));
        sheet.Cell(fullNameRow, 2).Style.Font.FontSize = 14;
        sheet.Cell(fullNameRow, 2).Style.Font.Bold = true;

        WriteLabelValueRow(sheet, row, 0, "性別", OrDash(profile.Gender));
        WriteLabelValueRow(sheet, row, 1, "生年月日", $"{FormatDate(profile.BirthDate)}{ageText}");
        row++;

        WriteFullWidthLabelValueRow(sheet, row++, "現住所", OrDash(profile.Address));

        WriteLabelValueRow(sheet, row, 0, "最寄駅", $"{OrDash(profile.NearestStation)}（徒歩{(profile.MinutesFromNearestStation is null ? "-" : profile.MinutesFromNearestStation + "分")}）");
        WriteLabelValueRow(sheet, row, 1, "最終学歴", OrDash(profile.Education));
        row++;

        WriteLabelValueRow(sheet, row, 0, "婚姻", OrDash(profile.MaritalStatus));
        WriteLabelValueRow(sheet, row, 1, "扶養家族数", profile.DependentsCount is null ? "-" : $"{profile.DependentsCount}人");
        row++;

        WriteLabelValueRow(sheet, row, 0, "運転免許", profile.HasDrivingLicense is null ? "-" : (profile.HasDrivingLicense.Value ? "あり" : "なし"));
        WriteLabelValueRow(sheet, row, 1, "車の所持", OrDash(profile.CarOwnershipStatus));
        row++;

        WriteFullWidthLabelValueRow(sheet, row++, "帰省先", OrDash(profile.Hometown));

        return row + 1;
    }

    private static int? CalculateAge(DateOnly? birthDate)
    {
        if (birthDate is null)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - birthDate.Value.Year;
        if (today < birthDate.Value.AddYears(age))
        {
            age--;
        }
        return age;
    }

    // ---- 自己PR・趣味特技セクション ----
    // 本人希望記入欄（勤務形態/通勤時間/業務内容/使用環境/自由記述）は自社管理者向けの参考情報
    // であり企業向け資料には含めない方針のため、ここでは出力しない。
    private static int WriteSelfPrAndHobbies(IXLWorksheet sheet, int row, Profile profile)
    {
        row = WriteWrappedTextBlock(sheet, row, "自己PR", profile.SelfPr);
        row = WriteWrappedTextBlock(sheet, row, "趣味・特技", profile.HobbiesAndSkills);

        return row + 1;
    }

    // 自由記述の長文項目を「見出し行（緑背景）＋本文行（結合セル）」の形で書き込む（HTML案のcaption+text-block相当）。
    private static int WriteWrappedTextBlock(IXLWorksheet sheet, int row, string label, string? text)
    {
        row = WriteSectionHeader(sheet, row, label);

        var bodyCell = MergeWithBorder(sheet, row, 1, row, MainSheetColumns);
        bodyCell.Value = OrDash(text);
        bodyCell.Style.Alignment.WrapText = true;
        bodyCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;

        // 改行数とおおよその全角文字数から必要な行数を見積もり、1行あたり15pt換算で高さを設定する
        // （ClosedXMLには自動計算の仕組みが無いため、文字数からの概算で代用する）。
        var content = text ?? "-";
        var lineBreakCount = content.Count(c => c == '\n') + 1;
        var estimatedWrapLines = (content.Length / 60) + 1; // 8列×約7.5文字/列 ≒ 60文字で折り返される想定
        var estimatedLines = Math.Max(lineBreakCount, estimatedWrapLines);
        sheet.Row(row).Height = Math.Min(Math.Max(estimatedLines * 15, 30), 200);

        return row + 1;
    }

    // ---- スキルセクション ----
    // カテゴリごとに行をまとめ、同じカテゴリが連続する場合はカテゴリ列を縦結合する
    // （HTML案でrowspanを使ったのと同じ見た目をExcelの「セル結合」で再現する）。
    private static int WriteSkills(IXLWorksheet sheet, int row, Profile profile)
    {
        row = WriteSectionHeader(sheet, row, "スキル");

        if (profile.Skills.Count == 0)
        {
            sheet.Cell(row, 1).Value = "登録されているスキルはありません";
            return row + 2;
        }

        var headers = new[] { "カテゴリ", "項目", "レベル" };
        var spans = new[] { 2, 4, 2 };
        row = WriteTableHeader(sheet, row, headers, spans);

        // カテゴリ列(1〜2列目)は、WriteTableRowで行ごとに横結合された上で、さらにここで同じカテゴリの
        // 行をまたいで縦結合する。縦結合もMerge()より前に対象範囲全体へ罫線を引く必要があるため
        // （ApplyGridBorderのコメント参照）、WriteTableRowで項目・レベル列だけ書き、カテゴリ列
        // (1〜2列目)はこのループの後でまとめて書き込む2段構えにする。
        var orderedSkills = profile.Skills.OrderBy(s => s.Category).ToList();
        var categoryStartRow = row;
        for (var i = 0; i < orderedSkills.Count; i++)
        {
            var skill = orderedSkills[i];
            WriteTableRow(sheet, row, new[] { "", skill.Name, OrDash(skill.Level) }, spans);

            var isLastInCategory = i == orderedSkills.Count - 1 || orderedSkills[i + 1].Category != skill.Category;
            if (isLastInCategory)
            {
                var categoryCell = MergeWithBorder(sheet, categoryStartRow, 1, row, 2);
                categoryCell.Value = skill.Category;
                categoryCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                categoryStartRow = row + 1;
            }

            row++;
        }

        return row + 1;
    }

    // ---- 資格セクション ----
    private static int WriteCertifications(IXLWorksheet sheet, int row, Profile profile)
    {
        row = WriteSectionHeader(sheet, row, "資格");

        if (profile.Certifications.Count == 0)
        {
            sheet.Cell(row, 1).Value = "登録されている資格はありません";
            return row + 2;
        }

        row = WriteTableHeader(sheet, row, new[] { "取得日", "資格名" }, new[] { 2, 6 });

        foreach (var cert in profile.Certifications.OrderBy(c => c.AcquiredDate))
        {
            WriteTableRow(sheet, row++, new[] { FormatDate(cert.AcquiredDate), cert.Name }, new[] { 2, 6 });
        }

        return row + 1;
    }

    // ---- 学歴・職歴セクション ----
    // 学歴・職歴は「年月／名称／区分」の時系列の一覧のため、まとめて1つの表にする
    // （元のExcelシートでも学歴・職歴は同じ形式の連続した表だったことを踏襲）。
    private static void WriteEducationsAndEmployments(IXLWorksheet sheet, int row, Profile profile)
    {
        row = WriteSectionHeader(sheet, row, "学歴・職歴");

        var events = profile.Educations
            .Select(e => (Date: e.OccurredOn, Name: e.SchoolName + (string.IsNullOrWhiteSpace(e.Department) ? "" : " " + e.Department), EventType: e.EventType))
            .Concat(profile.Employments.Select(e => (Date: e.OccurredOn, Name: e.CompanyName, EventType: e.EventType)))
            .OrderBy(e => e.Date)
            .ToList();

        if (events.Count == 0)
        {
            sheet.Cell(row, 1).Value = "登録されている学歴・職歴はありません";
            return;
        }

        row = WriteTableHeader(sheet, row, new[] { "年月", "名称", "区分" }, new[] { 2, 4, 2 });

        foreach (var ev in events)
        {
            WriteTableRow(sheet, row++, new[] { FormatYearMonth(ev.Date), ev.Name, ev.EventType }, new[] { 2, 4, 2 });
        }
    }

    // 表のヘッダー行を書き込む（列ごとに幅配分=colSpansを指定し、MainSheetColumns列に収まるようにする）。
    private static int WriteTableHeader(IXLWorksheet sheet, int row, string[] headers, int[] colSpans)
    {
        var col = 1;
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = MergeWithBorder(sheet, row, col, row, col + colSpans[i] - 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromArgb(0xD9, 0xE4, 0xDD);
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            col += colSpans[i];
        }
        return row + 1;
    }

    // 表の1データ行を書き込む（ヘッダーと同じ列配分=colSpansを使う）。
    private static void WriteTableRow(IXLWorksheet sheet, int row, string[] values, int[] colSpans)
    {
        var col = 1;
        for (var i = 0; i < values.Length; i++)
        {
            var cell = MergeWithBorder(sheet, row, col, row, col + colSpans[i] - 1);
            cell.Value = values[i];
            cell.Style.Alignment.WrapText = true;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            col += colSpans[i];
        }
    }
}
