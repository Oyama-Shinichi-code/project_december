namespace ProjectDecember.Api.Models;

/// <summary>
/// 設備・備品の状態区分（2026-12-17、ユーザー指示により社内設備・備品管理機能を追加した際に新設）。
/// 「使用中」が通常状態で、それ以外は貸出・利用に支障がある状態（画面側で注意喚起する想定）。
/// JSON上は Program.cs の JsonStringEnumConverter 設定により、数値ではなく
/// "InUse" / "Broken" / "UnderRepair" / "ScheduledForDisposal" / "Unused" の文字列としてやり取りする
/// （他のenum（TaskPriority等）と同じ扱い）。
/// </summary>
public enum EquipmentStatus
{
    // 使用中（通常の状態）。個人貸与備品を誰かが「借りる」と、自動的にこの状態に切り替わる
    // （Controllers/EquipmentController.cs の BorrowEquipment 参照。2026-12-17、ユーザー指示により追加）。
    InUse = 0,

    // 故障中。
    Broken = 1,

    // 修理中。
    UnderRepair = 2,

    // 廃棄予定。
    ScheduledForDisposal = 3,

    // 未使用（2026-12-17、ユーザー指示により追加）。既存の値(0〜3)の番号がずれると、
    // 既にDBに保存済みの値（整数で保存されている）の意味が変わってしまうため、
    // 末尾(4)に追加する（他のenum（RecurrenceType等）に新しい値を追加する際も同様の注意が必要）。
    Unused = 4,
}
