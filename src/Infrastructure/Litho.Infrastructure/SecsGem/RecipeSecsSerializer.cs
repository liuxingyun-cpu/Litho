using Litho.Core.Recipe;

namespace Litho.Infrastructure.SecsGem;

/// <summary>
/// Recipe ↔ S7 PPBODY 文本序列化（自定义 PP-BODY 文本格式）：
/// 格式 "Name|vVersion|Group.Key=Value;Group.Key=Value;..."，便于主机侧解析与单元测试。
/// </summary>
public static class RecipeSecsSerializer
{
    public static string Serialize(Recipe recipe)
    {
        var pairs = recipe.Parameters.Select(p => $"{p.Group}.{p.Key}={p.Value}");
        return $"{recipe.Name}|v{recipe.Version}|{string.Join(";", pairs)}";
    }

    public static Recipe Deserialize(string body, string ppid)
    {
        var parts = body.Split('|');
        var paramStr = parts.Length > 2 ? parts[2] : string.Empty;

        var parameters = new List<RecipeParameter>();
        foreach (var kv in paramStr.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = kv.IndexOf('=');
            if (eq < 0) continue;
            var fullKey = kv[..eq];
            var value = kv[(eq + 1)..];
            var dot = fullKey.IndexOf('.');
            var group = dot > 0 ? fullKey[..dot] : "Process";
            var key = dot > 0 ? fullKey[(dot + 1)..] : fullKey;
            parameters.Add(new RecipeParameter { Group = group, Key = key, Value = value });
        }

        return new Recipe
        {
            Name = ppid,
            Author = "host",
            Description = "主机下载（S7F3）",
            Parameters = parameters,
        };
    }
}
