using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Litho.Core.Recipe;

/// <summary>配方内容哈希：对参数做规范化排序后计算 SHA256，保证一致性与可追溯。</summary>
public static class RecipeHasher
{
    public static string Compute(IEnumerable<RecipeParameter> parameters)
    {
        var ordered = parameters
            .OrderBy(p => p.Group, StringComparer.Ordinal)
            .ThenBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new { p.Group, p.Key, p.Value, p.Unit });

        var json = JsonSerializer.Serialize(ordered);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hash);
    }
}
