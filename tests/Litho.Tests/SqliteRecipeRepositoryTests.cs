using Litho.Core.Recipe;
using Litho.Infrastructure.Persistence;
using Xunit;

namespace Litho.Tests;

public class SqliteRecipeRepositoryTests : IDisposable
{
    private readonly string _dbPath;
    private readonly SqliteRecipeRepository _repo;

    public SqliteRecipeRepositoryTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"litho_test_{Guid.NewGuid():N}.db");
        _repo = new SqliteRecipeRepository(_dbPath);
    }

    [Fact]
    public void Save_IncrementsVersion_And_ComputesHash()
    {
        var r1 = _repo.Save(NewRecipe("MyRecipe"));
        Assert.Equal(1, r1.Version);
        Assert.False(string.IsNullOrEmpty(r1.ContentHash));

        var r2 = _repo.Save(NewRecipe("MyRecipe"));
        Assert.Equal(2, r2.Version);
        Assert.NotEqual(r1.Id, r2.Id);   // 不可变：每次保存都是新版本新 Id

        Assert.Equal(2, _repo.GetHistory("MyRecipe").Count);
    }

    [Fact]
    public void Activate_MarksOnlyLatest_And_LogsAudit()
    {
        _repo.Save(NewRecipe("RecipeA"));
        var r2 = _repo.Save(NewRecipe("RecipeA"));
        _repo.Activate(r2.Id);

        var active = _repo.GetActive();
        Assert.NotNull(active);
        Assert.Equal("RecipeA", active!.Name);
        Assert.Equal(2, active.Version);

        Assert.Contains(_repo.GetAuditLog(), e => e.Action == RecipeAuditAction.Activated);
    }

    [Fact]
    public void Delete_RemovesAllVersions()
    {
        _repo.Save(NewRecipe("TempRecipe"));
        _repo.Save(NewRecipe("TempRecipe"));
        _repo.Delete("TempRecipe");

        Assert.Empty(_repo.GetHistory("TempRecipe"));
        Assert.DoesNotContain(_repo.GetSummaries(), s => s.Name == "TempRecipe");
    }

    private static Recipe NewRecipe(string name) => new()
    {
        Name = name,
        Author = "tester",
        Parameters = new List<RecipeParameter>
        {
            new() { Group = "Process", Key = "ExposureTime", Value = "200", Unit = "ms" },
        },
    };

    public void Dispose()
    {
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }
}
