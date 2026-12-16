using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectDecember.Api.Data;
using ProjectDecember.Api.DTOs;
using ProjectDecember.Api.Models;
using ProjectDecember.Api.Services;

namespace ProjectDecember.Api.Controllers;

/// <summary>
/// タスクを分類するカテゴリー関連のAPIエンドポイントを定義するコントローラー。
/// このコントローラーに属するエンドポイントはすべて /api/categories から始まる。
/// タスク作成時、既存のカテゴリーを選ぶか、ここで新しいカテゴリーを作ってからそのIDを
/// 指定することで「新規登録するか、既存のものを選べる」という要件を満たす。
/// </summary>
[ApiController]
[Route("api/categories")]
public class CategoriesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CurrentUserAccessor _currentUserAccessor;

    public CategoriesController(AppDbContext db, CurrentUserAccessor currentUserAccessor)
    {
        _db = db;
        _currentUserAccessor = currentUserAccessor;
    }

    private static CategoryResponse ToResponse(Category category) => new()
    {
        Id = category.Id,
        Name = category.Name,
    };

    /// <summary>
    /// ログイン中ユーザー自身のカテゴリー一覧を取得する（タスク作成フォームの選択肢、
    /// および一覧画面の絞り込みドロップダウンの表示に使う）。
    /// </summary>
    [HttpGet]
    public async System.Threading.Tasks.Task<IActionResult> ListCategories()
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var categories = await _db.Categories
            .Where(c => c.UserId == currentUser.Id)
            .OrderBy(c => c.Name)
            .ToListAsync();

        return Ok(categories.Select(ToResponse));
    }

    /// <summary>
    /// 新しいカテゴリーを作成する。所有者は常にログイン中のユーザー自身になる。
    /// 同じユーザー内で同名のカテゴリーが既に存在する場合は400を返す（DbContext側の一意制約に対応）。
    /// </summary>
    [HttpPost]
    public async System.Threading.Tasks.Task<IActionResult> CreateCategory([FromBody] CategoryCreateRequest request)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var existing = await _db.Categories
            .FirstOrDefaultAsync(c => c.UserId == currentUser.Id && c.Name == request.Name);
        if (existing is not null)
        {
            return BadRequest(new { detail = "Category already exists" });
        }

        var newCategory = new Category
        {
            UserId = currentUser.Id,
            Name = request.Name,
        };
        _db.Categories.Add(newCategory);
        await _db.SaveChangesAsync();

        return StatusCode(201, ToResponse(newCategory));
    }

    /// <summary>
    /// カテゴリーを削除する。削除してもそのカテゴリーに属していたタスク自体は消えず、
    /// 「未分類」（category_id = null）に戻る（DbContext側の SetNull 設定による）。
    /// </summary>
    [HttpDelete("{categoryId}")]
    public async System.Threading.Tasks.Task<IActionResult> DeleteCategory(int categoryId)
    {
        var currentUser = await _currentUserAccessor.GetCurrentUserAsync();
        if (currentUser is null)
        {
            return Unauthorized(new { detail = "Not authenticated" });
        }

        var category = await _db.Categories.FindAsync(categoryId);
        if (category is null || category.UserId != currentUser.Id)
        {
            return NotFound(new { detail = "Category not found" });
        }

        // DbContext側の OnDelete(DeleteBehavior.SetNull) 設定はSQLiteでは有効だが、
        // EF CoreのInMemoryプロバイダー（テストで使用）では追跡されていない関連エンティティに
        // 対しては効かないことがあるため、ここで明示的にタスク側のCategoryIdをnullにしてから
        // カテゴリーを削除する（プロバイダーに依存せず確実に「未分類に戻す」ことを保証するため）。
        var tasksInCategory = await _db.Tasks.Where(t => t.CategoryId == categoryId).ToListAsync();
        foreach (var task in tasksInCategory)
        {
            task.CategoryId = null;
        }

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
