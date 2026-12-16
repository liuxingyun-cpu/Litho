using System.Globalization;
using Litho.Core.Recipe;
using Microsoft.Data.Sqlite;

namespace Litho.Infrastructure.Persistence;

/// <summary>基于 SQLite 的配方仓储：版本化 + 哈希 + 审计日志，保证一致性与可追溯。</summary>
public class SqliteRecipeRepository : IRecipeRepository
{
    private readonly string _connectionString;

    public SqliteRecipeRepository(string dbPath)
    {
        var dir = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        _connectionString = new SqliteConnectionStringBuilder { DataSource = dbPath, Pooling = false }.ToString();
        InitializeSchema();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private void InitializeSchema()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS recipes (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                Version INTEGER NOT NULL,
                Author TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                Description TEXT,
                ContentHash TEXT NOT NULL,
                IsActive INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS recipe_parameters (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                RecipeId TEXT NOT NULL,
                GroupName TEXT NOT NULL,
                Key TEXT NOT NULL,
                Value TEXT NOT NULL,
                Unit TEXT,
                Description TEXT
            );
            CREATE TABLE IF NOT EXISTS recipe_audit_log (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                RecipeName TEXT NOT NULL,
                FromVersion INTEGER,
                ToVersion INTEGER,
                Action TEXT NOT NULL,
                Author TEXT NOT NULL,
                Timestamp TEXT NOT NULL,
                Summary TEXT
            );
            CREATE INDEX IF NOT EXISTS idx_recipes_name ON recipes(Name);
            """;
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<RecipeSummary> GetSummaries()
    {
        var result = new List<RecipeSummary>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Name,
                   MAX(Version) AS LatestVersion,
                   MAX(CASE WHEN IsActive = 1 THEN Version END) AS ActiveVersion,
                   MAX(CreatedAt) AS LastUpdated
            FROM recipes
            GROUP BY Name
            ORDER BY Name;
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new RecipeSummary
            {
                Name = reader.GetString(0),
                LatestVersion = reader.GetInt32(1),
                ActiveVersion = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                LastUpdated = Parse(reader.GetString(3)),
            });
        }
        return result;
    }

    public IReadOnlyList<Recipe> GetHistory(string name)
    {
        var ids = new List<Guid>();
        using (var conn = Open())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT Id FROM recipes WHERE Name = @name ORDER BY Version DESC;";
            cmd.Parameters.AddWithValue("@name", name);
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) ids.Add(Guid.Parse(reader.GetString(0)));
        }

        var recipes = new List<Recipe>();
        foreach (var id in ids)
        {
            var r = GetById(id);
            if (r is not null) recipes.Add(r);
        }
        return recipes;
    }

    public Recipe? GetById(Guid id)
    {
        Recipe? recipe = null;
        using var conn = Open();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, Name, Version, Author, CreatedAt, Description, ContentHash FROM recipes WHERE Id = @id;";
            cmd.Parameters.AddWithValue("@id", id.ToString());
            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return null;

            recipe = new Recipe
            {
                Id = Guid.Parse(reader.GetString(0)),
                Name = reader.GetString(1),
                Version = reader.GetInt32(2),
                Author = reader.GetString(3),
                CreatedAt = Parse(reader.GetString(4)),
                Description = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                ContentHash = reader.GetString(6),
            };
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT GroupName, Key, Value, Unit, Description FROM recipe_parameters WHERE RecipeId = @id ORDER BY Id;";
            cmd.Parameters.AddWithValue("@id", id.ToString());
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                recipe!.Parameters.Add(new RecipeParameter
                {
                    Group = reader.GetString(0),
                    Key = reader.GetString(1),
                    Value = reader.GetString(2),
                    Unit = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                    Description = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                });
            }
        }

        return recipe;
    }

    public Recipe? GetActive()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id FROM recipes WHERE IsActive = 1 LIMIT 1;";
        var id = cmd.ExecuteScalar() as string;
        return id is null ? null : GetById(Guid.Parse(id));
    }

    public Recipe Save(Recipe recipe)
    {
        var saved = new Recipe
        {
            Id = Guid.NewGuid(),
            Name = recipe.Name,
            Version = GetNextVersion(recipe.Name),
            Author = recipe.Author,
            CreatedAt = DateTimeOffset.Now,
            Description = recipe.Description,
            Parameters = recipe.Parameters,
            ContentHash = RecipeHasher.Compute(recipe.Parameters),
        };

        using var conn = Open();
        using var tx = conn.BeginTransaction();

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO recipes (Id, Name, Version, Author, CreatedAt, Description, ContentHash, IsActive)
                VALUES (@id, @name, @version, @author, @created, @desc, @hash, 0);
                """;
            cmd.Parameters.AddWithValue("@id", saved.Id.ToString());
            cmd.Parameters.AddWithValue("@name", saved.Name);
            cmd.Parameters.AddWithValue("@version", saved.Version);
            cmd.Parameters.AddWithValue("@author", saved.Author);
            cmd.Parameters.AddWithValue("@created", Fmt(saved.CreatedAt));
            cmd.Parameters.AddWithValue("@desc", (object?)saved.Description ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@hash", saved.ContentHash);
            cmd.ExecuteNonQuery();
        }

        foreach (var p in saved.Parameters)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO recipe_parameters (RecipeId, GroupName, Key, Value, Unit, Description)
                VALUES (@rid, @g, @k, @v, @u, @d);
                """;
            cmd.Parameters.AddWithValue("@rid", saved.Id.ToString());
            cmd.Parameters.AddWithValue("@g", p.Group);
            cmd.Parameters.AddWithValue("@k", p.Key);
            cmd.Parameters.AddWithValue("@v", p.Value);
            cmd.Parameters.AddWithValue("@u", (object?)p.Unit ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@d", (object?)p.Description ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        InsertAudit(conn, tx, new RecipeAuditEntry
        {
            RecipeName = saved.Name,
            FromVersion = saved.Version > 1 ? saved.Version - 1 : null,
            ToVersion = saved.Version,
            Action = saved.Version == 1 ? RecipeAuditAction.Created : RecipeAuditAction.NewVersion,
            Author = saved.Author,
            Timestamp = saved.CreatedAt,
            Summary = saved.Description ?? string.Empty,
        });

        tx.Commit();
        return saved;
    }

    public void Activate(Guid id)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();

        string? name = null;
        int version = 0;
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT Name, Version FROM recipes WHERE Id = @id;";
            cmd.Parameters.AddWithValue("@id", id.ToString());
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                name = reader.GetString(0);
                version = reader.GetInt32(1);
            }
        }

        if (name is null)
        {
            tx.Rollback();
            return;
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "UPDATE recipes SET IsActive = 0 WHERE Name = @name;";
            cmd.Parameters.AddWithValue("@name", name);
            cmd.ExecuteNonQuery();
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "UPDATE recipes SET IsActive = 1 WHERE Id = @id;";
            cmd.Parameters.AddWithValue("@id", id.ToString());
            cmd.ExecuteNonQuery();
        }

        InsertAudit(conn, tx, new RecipeAuditEntry
        {
            RecipeName = name,
            ToVersion = version,
            Action = RecipeAuditAction.Activated,
            Author = "operator",
            Timestamp = DateTimeOffset.Now,
            Summary = $"激活 {name} v{version}",
        });

        tx.Commit();
    }

    public void Delete(string name)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();

        var ids = new List<string>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT Id FROM recipes WHERE Name = @name;";
            cmd.Parameters.AddWithValue("@name", name);
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) ids.Add(reader.GetString(0));
        }

        foreach (var id in ids)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM recipe_parameters WHERE RecipeId = @id;";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM recipes WHERE Name = @name;";
            cmd.Parameters.AddWithValue("@name", name);
            cmd.ExecuteNonQuery();
        }

        InsertAudit(conn, tx, new RecipeAuditEntry
        {
            RecipeName = name,
            Action = RecipeAuditAction.Deleted,
            Author = "operator",
            Timestamp = DateTimeOffset.Now,
            Summary = $"删除 {name}",
        });

        tx.Commit();
    }

    public IReadOnlyList<RecipeAuditEntry> GetAuditLog()
    {
        var list = new List<RecipeAuditEntry>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, RecipeName, FromVersion, ToVersion, Action, Author, Timestamp, Summary
            FROM recipe_audit_log ORDER BY Id DESC;
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new RecipeAuditEntry
            {
                Id = reader.GetInt64(0),
                RecipeName = reader.GetString(1),
                FromVersion = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                ToVersion = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                Action = Enum.Parse<RecipeAuditAction>(reader.GetString(4)),
                Author = reader.GetString(5),
                Timestamp = Parse(reader.GetString(6)),
                Summary = reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
            });
        }
        return list;
    }

    private int GetNextVersion(string name)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(MAX(Version), 0) + 1 FROM recipes WHERE Name = @name;";
        cmd.Parameters.AddWithValue("@name", name);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void InsertAudit(SqliteConnection conn, SqliteTransaction tx, RecipeAuditEntry entry)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO recipe_audit_log (RecipeName, FromVersion, ToVersion, Action, Author, Timestamp, Summary)
            VALUES (@name, @from, @to, @action, @author, @ts, @summary);
            """;
        cmd.Parameters.AddWithValue("@name", entry.RecipeName);
        cmd.Parameters.AddWithValue("@from", (object?)entry.FromVersion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@to", (object?)entry.ToVersion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@action", entry.Action.ToString());
        cmd.Parameters.AddWithValue("@author", entry.Author);
        cmd.Parameters.AddWithValue("@ts", Fmt(entry.Timestamp));
        cmd.Parameters.AddWithValue("@summary", (object?)entry.Summary ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    private static string Fmt(DateTimeOffset d) => d.ToString("O");

    private static DateTimeOffset Parse(string s) =>
        DateTimeOffset.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
