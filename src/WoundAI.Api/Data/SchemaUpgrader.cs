using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace WoundAI.Api.Data;

/// <summary>
/// EnsureCreated() never alters existing tables, so new columns are added here (SQLite).
/// Replace with real EF migrations before production.
/// </summary>
public static class SchemaUpgrader
{
    private static readonly (string Table, string Column, string Ddl)[] Columns =
    {
        ("Entries", "PainScore", "INTEGER NULL"),
        ("Entries", "Note", "TEXT NULL"),
        ("Entries", "DressingChanged", "INTEGER NOT NULL DEFAULT 0"),
    };

    public static void Run(AppDb db)
    {
        var conn = db.Database.GetDbConnection();
        bool wasClosed = conn.State != ConnectionState.Open;
        if (wasClosed) conn.Open();
        try
        {
            foreach (var (table, column, ddl) in Columns)
            {
                if (HasColumn(conn, table, column)) continue;
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {ddl}";
                cmd.ExecuteNonQuery();
            }
        }
        finally { if (wasClosed) conn.Close(); }
    }

    private static bool HasColumn(DbConnection conn, string table, string column)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info(\"{table}\")";
        using var r = cmd.ExecuteReader();
        while (r.Read())
            if (string.Equals(r.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
