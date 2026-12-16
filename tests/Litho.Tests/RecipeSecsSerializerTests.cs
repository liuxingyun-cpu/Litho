using Litho.Core.Recipe;
using Litho.Infrastructure.SecsGem;
using Xunit;

namespace Litho.Tests;

public class RecipeSecsSerializerTests
{
    [Fact]
    public void Serialize_Then_Deserialize_RoundTrips()
    {
        var recipe = new Recipe
        {
            Name = "ExpoRecipe",
            Version = 3,
            Author = "operator",
            Parameters = new List<RecipeParameter>
            {
                new() { Group = "Motion", Key = "StageVelocity", Value = "100" },
                new() { Group = "Process", Key = "ExposureTime", Value = "200" },
            },
        };

        var body = RecipeSecsSerializer.Serialize(recipe);
        var back = RecipeSecsSerializer.Deserialize(body, "ExpoRecipe");

        Assert.Equal("ExpoRecipe", back.Name);
        Assert.Equal(2, back.Parameters.Count);
        Assert.Equal("100", back.Parameters.Single(p => p.Key == "StageVelocity").Value);
        Assert.Equal("Motion", back.Parameters.Single(p => p.Key == "StageVelocity").Group);
        Assert.Equal("200", back.Parameters.Single(p => p.Key == "ExposureTime").Value);
        Assert.Equal("Process", back.Parameters.Single(p => p.Key == "ExposureTime").Group);
    }

    [Fact]
    public void Serialize_UsesPipeAndSemicolon_Delimiters()
    {
        var recipe = new Recipe
        {
            Name = "R",
            Version = 1,
            Parameters = new List<RecipeParameter> { new() { Group = "Process", Key = "Dose", Value = "30" } },
        };

        var body = RecipeSecsSerializer.Serialize(recipe);

        Assert.Equal("R|v1|Process.Dose=30", body);
    }

    [Fact]
    public void Deserialize_DefaultsGroup_ToProcess_WhenNoDot()
    {
        var back = RecipeSecsSerializer.Deserialize("ppid|v1|key=value", "ppid");

        Assert.Single(back.Parameters);
        Assert.Equal("Process", back.Parameters[0].Group);
        Assert.Equal("key", back.Parameters[0].Key);
        Assert.Equal("value", back.Parameters[0].Value);
    }

    [Fact]
    public void Deserialize_HandlesEmptyAndMalformedBody()
    {
        var empty = RecipeSecsSerializer.Deserialize(string.Empty, "ppid");
        Assert.Equal("ppid", empty.Name);
        Assert.Empty(empty.Parameters);

        var noParams = RecipeSecsSerializer.Deserialize("ppid|v2|", "ppid");
        Assert.Empty(noParams.Parameters);

        // 缺 '=' 的片段被跳过
        var malformed = RecipeSecsSerializer.Deserialize("ppid|v1|badsegment;ok=1", "ppid");
        Assert.Single(malformed.Parameters);
        Assert.Equal("1", malformed.Parameters[0].Value);
    }
}
