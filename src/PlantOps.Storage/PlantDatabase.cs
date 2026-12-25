using Microsoft.Data.Sqlite;

namespace PlantOps.Storage;

/// <summary>
/// The SQLite file shared by the MCP server and the CLI. WAL mode lets one process read while the
/// other writes; when both write, Microsoft.Data.Sqlite retries until the command timeout.
/// </summary>
public sealed class PlantDatabase
{
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS proposals (
            id            INTEGER PRIMARY KEY AUTOINCREMENT,
            equipment_id  TEXT NOT NULL,
            action        TEXT NOT NULL,
            justification TEXT NOT NULL,
            status        TEXT NOT NULL CHECK (status IN ('Pending', 'Approved', 'Rejected')),
            created_at    TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS proposal_decisions (
            proposal_id INTEGER PRIMARY KEY REFERENCES proposals (id),
            decision    TEXT NOT NULL CHECK (decision IN ('Approved', 'Rejected')),
            decided_by  TEXT NOT NULL,
            decided_at  TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS tool_calls (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            started_at  TEXT NOT NULL,
            tool_name   TEXT NOT NULL,
            arguments   TEXT NOT NULL,
            outcome     TEXT NOT NULL CHECK (outcome IN ('Started', 'Succeeded', 'Failed', 'Cancelled')),
            duration_ms REAL,
            error       TEXT
        );
        CREATE TABLE IF NOT EXISTS manual_chunks (
            position    INTEGER PRIMARY KEY,
            fingerprint TEXT NOT NULL,
            document    TEXT NOT NULL,
            title       TEXT NOT NULL,
            section     TEXT NOT NULL,
            text        TEXT NOT NULL,
            embedding   BLOB NOT NULL
        );
        """;

    private readonly string _connectionString;

    private PlantDatabase(string connectionString) => _connectionString = connectionString;

    /// <summary>
    /// Per-user location outside the repository. It does not depend on the working directory, so
    /// the server and the CLI find the same file.
    /// </summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "PlantOps", "plantops.db");

    /// <summary>Opens the database, creating the file and the tables when missing.</summary>
    public static PlantDatabase Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        var database = new PlantDatabase(new SqliteConnectionStringBuilder { DataSource = fullPath }.ToString());
        using var connection = database.Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode = WAL;";
        command.ExecuteNonQuery();
        command.CommandText = Schema;
        command.ExecuteNonQuery();
        return database;
    }

    internal SqliteConnection Connect()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
