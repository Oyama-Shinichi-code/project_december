namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// 案件（Project）の進行状況を表す列挙型。2026-12-21、ユーザー指示により案件管理・社員マッチング
// 機能を追加した際に新規作成。EquipmentStatus（Models/EquipmentStatus.cs）と同じ考え方で、
// 固定の選択肢をenumとして持ち、JSON変換時は文字列（"Recruiting"等）で表現する
// （Controllers/ProjectController.cs、DTOs/ProjectDtos.cs参照）。
/// <summary>
/// 案件の進行状況。
/// </summary>
public enum ProjectStatus
{
    // 募集中（必要な社員をまだ探している状態）。
    Recruiting = 0,

    // 進行中（社員がアサインされ、稼働している状態）。
    InProgress = 1,

    // 終了（案件が完了した状態）。
    Finished = 2,
}
