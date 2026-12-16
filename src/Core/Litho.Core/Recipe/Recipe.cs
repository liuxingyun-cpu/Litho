namespace Litho.Core.Recipe;

/// <summary>配方（不可变版本化：每次编辑生成新版本，历史保留，哈希校验完整性）。</summary>
public class Recipe
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public string Author { get; set; } = "operator";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public string Description { get; set; } = string.Empty;
    public List<RecipeParameter> Parameters { get; set; } = new();

    /// <summary>参数内容的 SHA256 哈希（可追溯/防篡改）。</summary>
    public string ContentHash { get; set; } = string.Empty;
}

public class RecipeParameter
{
    public string Group { get; set; } = string.Empty;   // Motion / Process / Io
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class RecipeSummary
{
    public string Name { get; set; } = string.Empty;
    public int LatestVersion { get; set; }
    public int? ActiveVersion { get; set; }
    public DateTimeOffset LastUpdated { get; set; }
}

public enum RecipeAuditAction
{
    Created,
    NewVersion,
    Activated,
    Deleted,
}

public class RecipeAuditEntry
{
    public long Id { get; set; }
    public string RecipeName { get; set; } = string.Empty;
    public int? FromVersion { get; set; }
    public int? ToVersion { get; set; }
    public RecipeAuditAction Action { get; set; }
    public string Author { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }
    public string Summary { get; set; } = string.Empty;
}
