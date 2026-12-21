using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// 社内設備・備品を表すテーブル。2026-12-17、ユーザー指示により追加。
// ユーザー指示により、備品を大きく2種類に分けて登録する設計にしている（IsRentableで区別）。
//   - 共用設備（例: 冷蔵庫、電子レンジ）: IsRentable = false。誰か1人が占有する概念を持たず、
//     CurrentBorrowerIdは常にnullのまま（借りる/返却するボタン自体を画面に出さない）。
//   - 個人貸与備品（例: サブモニター、袖机、パソコン）: IsRentable = true。
//     CurrentBorrowerIdに「今借りている人」のユーザーIDを保持する（nullなら誰も借りていない）。
// 貸出の履歴（過去に誰が借りていたか）は持たず、「現在の貸与者」のみを管理する
// シンプルな設計にしている（ユーザー指示により決定）。
// 追加・編集・削除は管理者のみ（Controllers/EquipmentController.cs側でチェック）。
// 閲覧・借りる/返却する操作はログイン中の全ユーザーが行える。
/// <summary>
/// 社内設備・備品1件を表すテーブル。
/// </summary>
public class Equipment
{
    // 主キー。自動採番される。
    public int Id { get; set; }

    // 備品名（例: "冷蔵庫", "サブモニター 27インチ"）。
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    // レンタル（個人貸与）の概念があるかどうか。falseなら共用設備（CurrentBorrowerIdは常にnull）。
    public bool IsRentable { get; set; }

    // 状態（未使用/使用中/故障中/修理中/廃棄予定）。デフォルトは「未使用」
    // （新規登録した備品はまだ誰も使っていない状態のため。2026-12-17、ユーザー指示により
    // 「使用中」から変更）。個人貸与備品を誰かが「借りる」と自動的に「使用中」へ切り替わる
    // （Controllers/EquipmentController.cs の BorrowEquipment 参照）。
    public EquipmentStatus Status { get; set; } = EquipmentStatus.Unused;

    // 設置場所・保管場所（例: "3階 会議室A"）。任意項目。
    [MaxLength(100)]
    public string? Location { get; set; }

    // 現在の貸与者（IsRentable=trueの備品にのみ意味を持つ）。nullなら誰も借りていない。
    // ユーザーが自分で「借りる」操作をするとここに自分のIDが入り、「返却する」操作でnullに戻る
    // （Controllers/EquipmentController.cs参照）。
    public int? CurrentBorrowerId { get; set; }
    public User? CurrentBorrower { get; set; }

    // 登録日時。UTCで統一して記録する。
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
