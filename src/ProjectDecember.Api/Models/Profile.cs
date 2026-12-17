using System.ComponentModel.DataAnnotations;

namespace ProjectDecember.Api.Models;

// === このファイルについて ===
// 旧来Excelで管理していた「スキルシート」をこのアプリで扱うためのモデル。
// 1ユーザーにつき1件のプロフィールを持つ（UserIdで紐づけ、UserId自体を主キーにしている）。
// スキル・資格・作業経歴は件数が可変のため、別テーブル（ProfileSkill / ProfileCertification /
// ProfileWorkHistory）に分けて1対多で持たせている（詳細は各ファイル参照）。
/// <summary>
/// ユーザー1人につき1件持つプロフィール（スキルシート）本体。
/// 基本情報・自己PR・希望などの単一項目をまとめて持つ。
/// </summary>
public class Profile
{
    // 主キー兼外部キー。Userの主キー(Id)をそのままこちらの主キーとしても使う（1:1の関係を表現するため）。
    [Key]
    public int UserId { get; set; }

    // 1:1の相手であるUserへのナビゲーションプロパティ。
    public User Owner { get; set; } = null!;

    // ---- 基本情報 ----
    [MaxLength(50)]
    public string? FuriganaName { get; set; } // フリガナ

    [MaxLength(50)]
    public string? FullName { get; set; } // 氏名

    [MaxLength(200)]
    public string? Email { get; set; } // メールアドレス（2026-12-17追加、ユーザー指示）

    // 性別は固定の選択肢にせず自由記述にしている（多様な回答を妨げないため）。
    [MaxLength(20)]
    public string? Gender { get; set; }

    // 生年月日。年齢は保存せずこの値から都度計算して表示する（日付が変われば年齢も自動的に正しくなるため）。
    public DateOnly? BirthDate { get; set; }

    [MaxLength(200)]
    public string? Address { get; set; } // 現住所

    [MaxLength(50)]
    public string? NearestStation { get; set; } // 最寄駅

    // 最寄駅からの所要時間（分）。徒歩・バス等の内訳までは持たず、分数のみのシンプルな項目とする。
    public int? MinutesFromNearestStation { get; set; }

    [MaxLength(200)]
    public string? Hometown { get; set; } // 帰省先

    [MaxLength(100)]
    public string? Education { get; set; } // 最終学歴

    [MaxLength(50)]
    public string? MaritalStatus { get; set; } // 婚姻

    // 運転免許の所持有無。
    public bool? HasDrivingLicense { get; set; }

    // 車の所持・通勤利用可否（"なし", "所持（通勤利用可）", "所持（通勤利用不可）"のいずれかを想定）。
    // フロントエンド側で固定の選択肢として入力させるため、自由記述ではなく1つの文字列項目にまとめている。
    [MaxLength(30)]
    public string? CarOwnershipStatus { get; set; }

    // 扶養家族の人数（配偶者を除く）。
    public int? DependentsCount { get; set; }

    // ---- 自己PR・希望 ----
    // 2026-12-17、自由記述系の項目すべてに[MaxLength(1000)]を追加した（ユーザー指示）。
    // これが無いと「大量に文字を入力すると保存に失敗するが、どの項目が原因か画面上で分からない」
    // 問題が起きる（[ApiController]の自動バリデーションがHTTP 400を返すだけで、原因項目が
    // 画面に表示されていなかったため）。合わせてcshtml側の<textarea>にも同じ上限をmaxlength属性で
    // 設定し、サーバーに送る前にブラウザ側で入力を止められるようにしている（ProfileController参照）。
    [MaxLength(1000)]
    public string? SelfPr { get; set; } // 自己PR

    [MaxLength(1000)]
    public string? HobbiesAndSkills { get; set; } // 趣味・特技など

    // 本人希望記入欄。2026-12-17に単一の自由記述欄から5項目へ分割した
    // （ユーザー指示により、希望内容を項目ごとに整理して書けるようにするため）。
    [MaxLength(1000)]
    public string? DesiredWorkStyle { get; set; } // 勤務形態（例: 常駐/リモート可否など）の希望

    [MaxLength(1000)]
    public string? DesiredCommuteTime { get; set; } // 通勤時間の希望

    [MaxLength(1000)]
    public string? DesiredWorkContent { get; set; } // 業務内容の希望

    [MaxLength(1000)]
    public string? DesiredEnvironment { get; set; } // 使用環境（言語・OS等）の希望

    [MaxLength(1000)]
    public string? RequestFreeText { get; set; } // 上記に当てはまらない自由記述

    // 最終更新日時。編集のたびに更新する（UTC統一）。
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // このプロフィールに紐づくスキル・資格・作業経歴・学歴・職歴（複数件）。
    public List<ProfileSkill> Skills { get; set; } = new();
    public List<ProfileCertification> Certifications { get; set; } = new();
    public List<ProfileWorkHistory> WorkHistories { get; set; } = new();
    public List<ProfileEducation> Educations { get; set; } = new();
    public List<ProfileEmployment> Employments { get; set; } = new();
}
