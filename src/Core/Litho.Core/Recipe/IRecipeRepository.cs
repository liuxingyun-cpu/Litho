namespace Litho.Core.Recipe;

/// <summary>配方仓储（SQLite 实现见 Litho.Infrastructure）。</summary>
public interface IRecipeRepository
{
    IReadOnlyList<RecipeSummary> GetSummaries();
    IReadOnlyList<Recipe> GetHistory(string name);
    Recipe? GetById(Guid id);
    Recipe? GetActive();

    /// <summary>保存为新版本（不可变）：自动递增版本号并计算哈希。</summary>
    Recipe Save(Recipe recipe);

    void Activate(Guid id);
    void Delete(string name);
    IReadOnlyList<RecipeAuditEntry> GetAuditLog();
}
