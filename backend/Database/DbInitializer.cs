using Microsoft.Data.Sqlite;

public static class DbInitializer
{
    public static void Initialize(string connectionString, string schemaPath, string seedPath)
    {
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        ExecuteScript(connection, File.ReadAllText(schemaPath));

        var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Usuarios";
        var count = (long)cmd.ExecuteScalar()!;

        if (count == 0)
            ExecuteScript(connection, File.ReadAllText(seedPath));
    }

    private static void ExecuteScript(SqliteConnection connection, string sql)
    {
        var statements = sql.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var stmt in statements)
        {
            if (string.IsNullOrWhiteSpace(stmt)) continue;
            using var cmd = connection.CreateCommand();
            cmd.CommandText = stmt;
            cmd.ExecuteNonQuery();
        }
    }
}
