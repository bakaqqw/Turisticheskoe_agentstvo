using Microsoft.Data.Sqlite;
using TravelAgency.Models;
using TravelAgency.Services;

namespace TravelAgency.Data;

public sealed class AgencyDatabase
{
    public string FilePath { get; }
    public AgencyDatabase(string filePath) => FilePath = filePath;
    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = FilePath, ForeignKeys = true, DefaultTimeout = 20 }.ToString());
        connection.Open();
        return connection;
    }
    public static SqliteCommand Command(SqliteConnection db, string sql, SqliteTransaction? tx = null,
        params (string Name, object? Value)[] values)
    {
        var command = db.CreateCommand(); command.CommandText = sql; command.Transaction = tx;
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }
    public static long Scalar(SqliteConnection db, string sql, SqliteTransaction? tx = null,
        params (string Name, object? Value)[] values)
    {
        using var command = Command(db, sql, tx, values);
        return Convert.ToInt64(command.ExecuteScalar());
    }
    public static int Execute(SqliteConnection db, string sql, SqliteTransaction? tx = null,
        params (string Name, object? Value)[] values)
    {
        using var command = Command(db, sql, tx, values); return command.ExecuteNonQuery();
    }
    public static List<T> Read<T>(SqliteConnection db, string sql, Func<SqliteDataReader, T> map,
        params (string Name, object? Value)[] values)
    {
        using var command = Command(db, sql, null, values); using var reader = command.ExecuteReader();
        var result = new List<T>(); while (reader.Read()) result.Add(map(reader)); return result;
    }
    public Employee? FindEmployee(string? username = null, long? id = null)
    {
        using var db = Open();
        return Read(db, "SELECT id,username,full_name,role,password_hash,is_active FROM employees WHERE " +
            (id.HasValue ? "id=$value" : "username=$value"),
            r => new Employee(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetBoolean(5)),
            ("$value", id.HasValue ? id.Value : username)).SingleOrDefault();
    }
    public List<Client> Clients(string? query = null, long? id = null)
    {
        using var db = Open();
        var q = (query ?? "").Trim();
        var digits = System.Text.RegularExpressions.Regex.IsMatch(q, @"^[0-9+()\s-]+$")
            ? new string(q.Where(char.IsAsciiDigit).ToArray()) : "";
        if (digits.Length == 11 && digits.StartsWith('8')) digits = "7" + digits[1..];
        return Read(db, """
            SELECT id,last_name,first_name,patronymic,phone,email,comments FROM clients
            WHERE ($id IS NULL OR id=$id) AND
              ($q='' OR instr(search_name,$q)>0 OR ($digits<>'' AND instr(phone,$digits)>0))
            ORDER BY last_name,first_name,id
            """, r => new Client(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6)),
            ("$id", id), ("$q", q.ToUpperInvariant()), ("$digits", digits));
    }
}
