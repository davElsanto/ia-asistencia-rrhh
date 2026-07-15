using Microsoft.Data.Sqlite;
using System.Text;

public class MarcacionesRepository(string connectionString)
{
    public async Task<string> ExecuteSelectAsync(string sql)
    {
        var readOnly = new SqliteConnectionStringBuilder(connectionString)
        {
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        await using var conn = new SqliteConnection(readOnly);
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;

        await using var reader = await cmd.ExecuteReaderAsync();

        if (!reader.HasRows)
            return "Sin resultados para esa consulta.";

        var sb = new StringBuilder();
        var cols = Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetName(i)).ToArray();
        sb.AppendLine(string.Join(" | ", cols));

        int rows = 0;
        while (await reader.ReadAsync() && rows++ < 200)
        {
            var vals = Enumerable.Range(0, reader.FieldCount)
                .Select(i => reader.IsDBNull(i) ? "—" : reader.GetValue(i)?.ToString() ?? "—")
                .ToArray();
            sb.AppendLine(string.Join(" | ", vals));
        }

        return sb.ToString().TrimEnd();
    }
}
