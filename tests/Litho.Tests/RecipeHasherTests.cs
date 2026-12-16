using Litho.Core.Recipe;
using Xunit;

namespace Litho.Tests;

public class RecipeHasherTests
{
    [Fact]
    public void Hash_IsStable_ForSameContent()
    {
        var a = new[] { new RecipeParameter { Group = "Motion", Key = "Vel", Value = "100" } };
        var b = new[] { new RecipeParameter { Group = "Motion", Key = "Vel", Value = "100" } };

        Assert.Equal(RecipeHasher.Compute(a), RecipeHasher.Compute(b));
    }

    [Fact]
    public void Hash_IsOrderIndependent_WithinGroups()
    {
        var a = new[]
        {
            new RecipeParameter { Group = "Motion", Key = "Vel", Value = "100" },
            new RecipeParameter { Group = "Motion", Key = "Acc", Value = "500" },
        };
        var b = new[]
        {
            new RecipeParameter { Group = "Motion", Key = "Acc", Value = "500" },
            new RecipeParameter { Group = "Motion", Key = "Vel", Value = "100" },
        };

        Assert.Equal(RecipeHasher.Compute(a), RecipeHasher.Compute(b));
    }

    [Fact]
    public void Hash_Changes_WhenValueChanges()
    {
        var a = new[] { new RecipeParameter { Group = "Process", Key = "Dose", Value = "30" } };
        var b = new[] { new RecipeParameter { Group = "Process", Key = "Dose", Value = "31" } };

        Assert.NotEqual(RecipeHasher.Compute(a), RecipeHasher.Compute(b));
    }
}
